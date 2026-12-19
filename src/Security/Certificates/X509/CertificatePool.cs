// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

/// <summary>
/// The certificates of one validation. Each occurs once, also if it was given several times.
/// </summary>
internal sealed class CertificatePool
{
    private readonly Dictionary<X509Name, List<PathCertificate>> _anchors = [];
    private readonly Dictionary<X509Name, List<PathCertificate>> _intermediates = [];
    private readonly Dictionary<X509Name, List<PathCertificate>> _others = [];

    public CertificatePool(ChainValidationOptions options)
    {
        foreach (X509Certificate anchor in options.TrustAnchors) Add(_anchors, Create(anchor, isAnchor: true));

        foreach (X509Certificate intermediate in options.Intermediates)
        {
            PathCertificate certificate = Create(intermediate, isAnchor: false);
            if (Find(_anchors, certificate) is null) Add(_intermediates, certificate);
        }

        static PathCertificate Create(X509Certificate certificate, bool isAnchor) =>
            new(certificate ?? throw new ArgumentException("A certificate is null.", nameof(options)), isAnchor);
    }

    /// <summary>
    /// Gets the object for a certificate. It cannot issue others unless it is one of the options.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    public PathCertificate Get(X509Certificate certificate)
    {
        var other = new PathCertificate(certificate);
        return Find(_anchors, other) ?? Find(_intermediates, other) ?? Add(_others, other);
    }

    /// <summary>
    /// Gets the certificates with a name, trust anchors first.
    /// </summary>
    /// <param name="subject">The name.</param>
    public IEnumerable<PathCertificate> Find(X509Name subject) => Find(_anchors, subject).Concat(Find(_intermediates, subject));

    /// <summary>
    /// Gets the certificates that may have issued another one, trust anchors first.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <remarks>A key identifier is a hint, so it only changes the order (RFC 5280 §4.2.1.1).</remarks>
    public IEnumerable<PathCertificate> GetIssuers(X509Certificate certificate)
    {
        if (certificate.Issuer.RelativeNames.Count == 0) return [];

        ReadOnlyMemory<byte>? keyIdentifier = TryGet<X509AuthorityKeyIdentifierExtension>(certificate)?.KeyIdentifier;
        return Find(_anchors, certificate.Issuer).OrderBy(HasOtherKey).Concat(Find(_intermediates, certificate.Issuer).OrderBy(HasOtherKey));

        bool HasOtherKey(PathCertificate issuer) =>
            keyIdentifier is { } expected
                && TryGet<X509SubjectKeyIdentifierExtension>(issuer.Certificate) is { } actual
                && !actual.SubjectKeyIdentifierBytes.Span.SequenceEqual(expected.Span);
    }

    private static PathCertificate Add(Dictionary<X509Name, List<PathCertificate>> certificates, PathCertificate certificate)
    {
        if (Find(certificates, certificate) is { } known) return known;

        X509Name subject = certificate.Certificate.Subject;
        if (!certificates.TryGetValue(subject, out List<PathCertificate>? list)) certificates.Add(subject, list = []);
        list.Add(certificate);
        return certificate;
    }

    private static List<PathCertificate> Find(Dictionary<X509Name, List<PathCertificate>> certificates, X509Name subject) =>
        certificates.TryGetValue(subject, out List<PathCertificate>? list) ? list : [];

    private static PathCertificate? Find(Dictionary<X509Name, List<PathCertificate>> certificates, PathCertificate certificate) =>
        Find(certificates, certificate.Certificate.Subject).Find(certificate.IsSameAs);

    private static T? TryGet<T>(X509Certificate certificate) where T : X509Extension
    {
        try
        {
            return certificate.Extensions.Get<T>();
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}

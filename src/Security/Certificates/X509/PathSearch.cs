// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

/// <summary>
/// Searches a valid path from a certificate to a trust anchor.
/// </summary>
internal sealed class PathSearch
{
    private readonly ChainValidationOptions _options;
    private readonly PathValidator _validator;
    private readonly ValidationLimits _limits = new();
    private readonly Dictionary<X509Name, List<PathCertificate>> _anchors = [];
    private readonly Dictionary<X509Name, List<PathCertificate>> _intermediates = [];
    private readonly List<PathCertificate> _path = [];

    private PathCertificate[]? _bestPath;
    private ChainValidationStatus[]? _bestStatus;
    private PathCertificate[] _longestIncompletePath = [];

    public PathSearch(ChainValidationOptions options)
    {
        _options = options;
        _validator = new PathValidator(options, _limits);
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
    /// Searches a path and describes the best one.
    /// </summary>
    /// <param name="certificate">The certificate at the start of the path.</param>
    public ChainValidationResult Run(X509Certificate certificate)
    {
        var start = new PathCertificate(certificate);
        _path.Add(Find(_anchors, start) ?? start);
        Search();

        PathCertificate[] path = _bestPath ?? (_longestIncompletePath.Length > 0 ? _longestIncompletePath : [.. _path]);
        ChainValidationStatus[] status = _bestStatus ?? _validator.Validate(path);
        PathCertificate last = path[^1];
        if (!last.IsAnchor) status[path.Length - 1] |= ChainValidationStatus.UntrustedRoot;
        if (_limits.IsExceeded) status[0] |= ChainValidationStatus.LimitExceeded;

        ChainElement[] elements = [.. path.Select((element, i) => new ChainElement(element.Certificate, status[i] | GetRevocationStatus(element)))];
        return new ChainValidationResult(Array.AsReadOnly(elements), last.IsAnchor ? last.Certificate : null);
    }

    // Returns true to stop, because the path is valid or a limit is exceeded.
    private bool Search()
    {
        if (!_limits.TryUseStep()) return true;

        PathCertificate last = _path[^1];
        if (last.IsAnchor) return ValidatePath();

        bool hasIssuer = false;
        if (_path.Count < _options.MaxPathLength)
        {
            foreach (PathCertificate issuer in GetIssuers(last.Certificate))
            {
                if (_path.Exists(issuer.IsSameAs)) continue;

                hasIssuer = true;
                _path.Add(issuer);
                if (Search()) return true;
                _path.RemoveAt(_path.Count - 1);
            }
        }

        if (!hasIssuer && _path.Count > _longestIncompletePath.Length) _longestIncompletePath = [.. _path];
        return false;
    }

    private bool ValidatePath()
    {
        ChainValidationStatus[] status = _validator.Validate(_path);
        if (_bestStatus is null || CountProblems(status) < CountProblems(_bestStatus))
        {
            _bestPath = [.. _path];
            _bestStatus = status;
        }

        return _limits.IsExceeded || Array.TrueForAll(status, static s => s == ChainValidationStatus.Valid);
    }

    // A key identifier is a hint, so it only changes the order (RFC 5280 §4.2.1.1).
    private IEnumerable<PathCertificate> GetIssuers(X509Certificate certificate)
    {
        if (certificate.Issuer.RelativeNames.Count == 0) return [];

        ReadOnlyMemory<byte>? keyIdentifier = TryGet<X509AuthorityKeyIdentifierExtension>(certificate)?.KeyIdentifier;
        return GetCertificates(_anchors).Concat(GetCertificates(_intermediates));

        IEnumerable<PathCertificate> GetCertificates(Dictionary<X509Name, List<PathCertificate>> certificates) =>
            certificates.TryGetValue(certificate.Issuer, out List<PathCertificate>? issuers) ? issuers.OrderBy(HasOtherKey) : [];

        bool HasOtherKey(PathCertificate issuer) =>
            keyIdentifier is { } expected
                && TryGet<X509SubjectKeyIdentifierExtension>(issuer.Certificate) is { } actual
                && !actual.SubjectKeyIdentifierBytes.Span.SequenceEqual(expected.Span);
    }

    private ChainValidationStatus GetRevocationStatus(PathCertificate certificate) =>
        _options.Revocation == RevocationRequirement.None || certificate.IsAnchor
            ? ChainValidationStatus.Valid
            : ChainValidationStatus.RevocationStatusUnknown;

    // Below a wrong signature nothing is checked, so it is worse than any number of other problems.
    private static int CountProblems(ChainValidationStatus[] status)
    {
        int count = 0;
        foreach (ChainValidationStatus element in status)
        {
            if ((element & ChainValidationStatus.InvalidSignature) != 0) return int.MaxValue;
            for (int flags = (int)element; flags != 0; flags &= flags - 1) count++;
        }

        return count;
    }

    private static void Add(Dictionary<X509Name, List<PathCertificate>> certificates, PathCertificate certificate)
    {
        if (Find(certificates, certificate) is not null) return;

        X509Name subject = certificate.Certificate.Subject;
        if (!certificates.TryGetValue(subject, out List<PathCertificate>? list)) certificates.Add(subject, list = []);
        list.Add(certificate);
    }

    private static PathCertificate? Find(Dictionary<X509Name, List<PathCertificate>> certificates, PathCertificate certificate) =>
        certificates.TryGetValue(certificate.Certificate.Subject, out List<PathCertificate>? list) ? list.Find(certificate.IsSameAs) : null;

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

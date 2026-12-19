// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// A certificate with what several paths need of it, so that it is decoded and verified once.
/// </summary>
internal sealed class PathCertificate
{
    private static readonly HashSet<string> _processedExtensions = [
        X509BasicConstraintsExtension.ExtensionOid,
        X509KeyUsageExtension.ExtensionOid,
        X509EnhancedKeyUsageExtension.ExtensionOid,
        X509SubjectAlternativeNameExtension.ExtensionOid,
        X509NameConstraintsExtension.ExtensionOid,
        X509SubjectKeyIdentifierExtension.ExtensionOid,
        X509AuthorityKeyIdentifierExtension.ExtensionOid,
        X509CrlDistributionPointsExtension.ExtensionOid
    ];

    private readonly Dictionary<CertificatePublicKey, bool> _signatures = [];
    private readonly Lazy<DecodedExtensions> _extensions;

    public PathCertificate(X509Certificate certificate, bool isAnchor = false)
    {
        Certificate = certificate;
        IsAnchor = isAnchor;
        _extensions = new(() => new DecodedExtensions(certificate.Extensions));
    }

    public X509Certificate Certificate { get; }

    public bool IsAnchor { get; }

    public X509BasicConstraintsExtension? BasicConstraints => _extensions.Value.BasicConstraints;

    public X509KeyUsageExtension? KeyUsage => _extensions.Value.KeyUsage;

    public X509EnhancedKeyUsageExtension? Purposes => _extensions.Value.Purposes;

    public X509SubjectAlternativeNameExtension? AlternativeNames => _extensions.Value.AlternativeNames;

    public X509NameConstraintsExtension? NameConstraints => _extensions.Value.NameConstraints;

    /// <summary>Gets the problems of the extensions. A malformed extension is <c>null</c>.</summary>
    public ChainValidationStatus ExtensionStatus => _extensions.Value.Status;

    /// <summary>
    /// Checks whether two certificates have the same encoding.
    /// </summary>
    /// <param name="other">The other certificate.</param>
    public bool IsSameAs(PathCertificate other) =>
        ReferenceEquals(Certificate, other.Certificate) || Certificate.RawDer.Span.SequenceEqual(other.Certificate.RawDer.Span);

    /// <summary>
    /// Verifies the signature.
    /// </summary>
    /// <param name="issuer">The issuer.</param>
    /// <param name="limits">The limits. The result has no meaning if they are exceeded.</param>
    public bool IsSignedBy(PathCertificate issuer, ValidationLimits limits)
    {
        if (issuer.Certificate.TryGetPublicKey() is not { } key) return false;
        if (_signatures.TryGetValue(key, out bool isValid)) return isValid;
        if (!limits.TryUseSignature()) return false;

        isValid = Certificate.VerifySignature(key);
        _signatures.Add(key, isValid);
        return isValid;
    }

    private sealed class DecodedExtensions
    {
        public DecodedExtensions(X509ExtensionCollection extensions)
        {
            BasicConstraints = Get<X509BasicConstraintsExtension>(extensions);
            KeyUsage = Get<X509KeyUsageExtension>(extensions);
            Purposes = Get<X509EnhancedKeyUsageExtension>(extensions);
            AlternativeNames = Get<X509SubjectAlternativeNameExtension>(extensions);
            NameConstraints = Get<X509NameConstraintsExtension>(extensions);

            foreach (X509Extension extension in extensions)
            {
                if (extension.OidValue == X509PrecertificatePoisonExtension.ExtensionOid) Status |= ChainValidationStatus.Precertificate;
                else if (extension.Critical && !_processedExtensions.Contains(extension.OidValue)) Status |= ChainValidationStatus.UnknownCriticalExtension;
            }
        }

        public X509BasicConstraintsExtension? BasicConstraints { get; }

        public X509KeyUsageExtension? KeyUsage { get; }

        public X509EnhancedKeyUsageExtension? Purposes { get; }

        public X509SubjectAlternativeNameExtension? AlternativeNames { get; }

        public X509NameConstraintsExtension? NameConstraints { get; }

        public ChainValidationStatus Status { get; private set; }

        private T? Get<T>(X509ExtensionCollection extensions) where T : X509Extension
        {
            try
            {
                return extensions.Get<T>();
            }
            catch (CryptographicException)
            {
                Status |= ChainValidationStatus.MalformedExtension;
                return null;
            }
        }
    }
}

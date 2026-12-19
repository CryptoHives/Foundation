// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// Checks a path from its last certificate down (RFC 5280 §6.1).
/// </summary>
internal sealed class PathValidator
{
    private const X509KeyUsageFlags Signing = X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation;

    private readonly ChainValidationOptions _options;
    private readonly ValidationLimits _limits;
    private readonly DateTimeOffset _time;

    public PathValidator(ChainValidationOptions options, ValidationLimits limits)
    {
        _options = options;
        _limits = limits;
        _time = options.Time ?? DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Checks a path. The last certificate is taken as trusted.
    /// </summary>
    /// <param name="path">The certificates, each issued by the next one according to the names.</param>
    /// <returns>The problems of each certificate. They are not complete if a limit is exceeded.</returns>
    public ChainValidationStatus[] Validate(IReadOnlyList<PathCertificate> path)
    {
        var status = new ChainValidationStatus[path.Count];
        var nameConstraints = new NameConstraintChecker(_limits);
        int last = path.Count - 1;
        int remainingAuthorities = int.MaxValue;

        for (int i = last; i >= 0; i--)
        {
            PathCertificate certificate = path[i];
            bool isSelfIssued = certificate.Certificate.IsSelfSigned;

            PathCertificate? issuer = i < last ? path[i + 1] : last == 0 && isSelfIssued ? certificate : null;
            if (issuer is not null && !certificate.IsSignedBy(issuer, _limits))
            {
                if (!_limits.IsExceeded) status[i] |= ChainValidationStatus.InvalidSignature;
                return status;
            }

            status[i] |= GetStatus(certificate, isLast: i == last);
            if (i < last && (i == 0 || !isSelfIssued)) status[i] |= CheckNames(certificate, nameConstraints);
            if (_limits.IsExceeded) return status;

            if (i == 0)
            {
                status[i] |= GetLeafStatus(certificate);
                break;
            }

            status[i] |= GetAuthorityStatus(certificate);
            if (i < last && !isSelfIssued)
            {
                if (remainingAuthorities == 0) status[i] |= ChainValidationStatus.PathLengthExceeded;
                else remainingAuthorities--;
            }

            if (certificate.BasicConstraints is { CertificateAuthority: true, HasPathLengthConstraint: true } constraints)
                remainingAuthorities = Math.Min(remainingAuthorities, constraints.PathLengthConstraint);

            if (certificate.NameConstraints is { } names) nameConstraints.Add(names);
        }

        return status;
    }

    private ChainValidationStatus GetStatus(PathCertificate certificate, bool isLast)
    {
        ChainValidationStatus status = certificate.ExtensionStatus;
        X509Certificate content = certificate.Certificate;
        if (content.NotBefore - _time > _options.ClockTolerance || _time - content.NotAfter > _options.ClockTolerance)
            status |= ChainValidationStatus.NotTimeValid;

        bool isWeak = !IsStrongKey(content.TryGetPublicKey())
            || (!isLast && !_options.AllowLegacyAlgorithms && content.SignatureHashAlgorithm == HashAlgorithmName.SHA1);
        return isWeak ? status | ChainValidationStatus.WeakAlgorithm : status;
    }

    private bool IsStrongKey(CertificatePublicKey? key) =>
        key is not null
            && (key.Algorithm != CertificateKeyAlgorithm.Rsa
                || key.KeySizeBits >= (_options.AllowLegacyAlgorithms ? CertificatePublicKey.MinLegacyRsaSigningBits : CertificatePublicKey.MinRsaSigningBits));

    private static ChainValidationStatus CheckNames(PathCertificate certificate, NameConstraintChecker constraints) =>
        constraints.Check(certificate.Certificate.Subject, certificate.AlternativeNames?.Names) == NameConstraintResult.Forbidden
            ? ChainValidationStatus.NameConstraintViolation
            : ChainValidationStatus.Valid;

    private ChainValidationStatus GetAuthorityStatus(PathCertificate certificate)
    {
        // Older roots have version 1. The caller trusts them explicitly.
        bool isAuthority = certificate.Certificate.Version == 3
            ? certificate.BasicConstraints is { CertificateAuthority: true }
            : certificate.IsAnchor;

        ChainValidationStatus status = isAuthority ? ChainValidationStatus.Valid : ChainValidationStatus.InvalidBasicConstraints;
        if (certificate.KeyUsage is { } usage && (usage.KeyUsages & X509KeyUsageFlags.KeyCertSign) == 0)
            status |= ChainValidationStatus.InvalidKeyUsage;

        bool hasPurpose = _options.Purpose is null || certificate.Purposes is null || HasPurpose(certificate.Purposes, allowAny: true);
        return hasPurpose ? status : status | ChainValidationStatus.WrongPurpose;
    }

    private ChainValidationStatus GetLeafStatus(PathCertificate certificate)
    {
        ChainValidationStatus status = ChainValidationStatus.Valid;
        if (_options.Purpose is not null)
        {
            bool mustBeNamed = _options.Purpose is X509EnhancedKeyUsageExtension.OidCodeSigning
                or X509EnhancedKeyUsageExtension.OidTimeStamping
                or X509EnhancedKeyUsageExtension.OidOcspSigning;
            bool hasPurpose = certificate.Purposes is null ? !mustBeNamed : HasPurpose(certificate.Purposes, allowAny: !mustBeNamed);
            if (!hasPurpose || !HasKeyUsageFor(certificate, _options.Purpose)) status |= ChainValidationStatus.WrongPurpose;
        }

        if (_options.Hostname is not null && !HostName.IsMatch(certificate.AlternativeNames?.Names ?? [], _options.Hostname, allowWildcards: true))
            status |= ChainValidationStatus.HostNameMismatch;

        return status;
    }

    private bool HasPurpose(X509EnhancedKeyUsageExtension purposes, bool allowAny)
    {
        foreach (string purpose in purposes.Purposes)
        {
            if (purpose == _options.Purpose || (allowAny && purpose == X509EnhancedKeyUsageExtension.OidAnyExtendedKeyUsage)) return true;
        }

        return false;
    }

    // One of these key usages is needed (RFC 5280 §4.2.1.12).
    private static bool HasKeyUsageFor(PathCertificate certificate, string purpose)
    {
        X509KeyUsageFlags? allowed = purpose switch {
            X509EnhancedKeyUsageExtension.OidServerAuthentication =>
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment | X509KeyUsageFlags.KeyAgreement,
            X509EnhancedKeyUsageExtension.OidClientAuthentication => X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyAgreement,
            X509EnhancedKeyUsageExtension.OidCodeSigning => X509KeyUsageFlags.DigitalSignature,
            X509EnhancedKeyUsageExtension.OidEmailProtection => Signing | X509KeyUsageFlags.KeyEncipherment | X509KeyUsageFlags.KeyAgreement,
            X509EnhancedKeyUsageExtension.OidTimeStamping or X509EnhancedKeyUsageExtension.OidOcspSigning => Signing,
            _ => null
        };
        return allowed is null || certificate.KeyUsage is null || (certificate.KeyUsage.KeyUsages & allowed.Value) != 0;
    }
}

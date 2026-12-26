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
    private readonly string? _purpose;
    private readonly string? _hostname;
    private readonly bool _isForCaller;

    /// <summary>
    /// Creates a validator.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="limits">The limits of the validation.</param>
    /// <param name="time">The time at which the certificates are used.</param>
    /// <param name="isForCaller">Whether the purpose, the host name and the policies of the options apply. They do not for the
    /// signer of a CRL.</param>
    public PathValidator(ChainValidationOptions options, ValidationLimits limits, DateTimeOffset time, bool isForCaller = true)
    {
        _options = options;
        _limits = limits;
        _time = time;
        _purpose = isForCaller ? options.Purpose : null;
        _hostname = isForCaller ? options.Hostname : null;
        _isForCaller = isForCaller;
    }

    /// <summary>
    /// Checks a path. The last certificate is taken as trusted.
    /// </summary>
    /// <param name="path">The certificates, each issued by the next one according to the names.</param>
    /// <param name="policies">The certificate policies that are valid for the path, if it has no problem.</param>
    /// <returns>The problems of each certificate. They are not complete if a limit is exceeded.</returns>
    public ChainValidationStatus[] Validate(IReadOnlyList<PathCertificate> path, out IReadOnlyList<string> policies)
    {
        var status = new ChainValidationStatus[path.Count];
        var nameConstraints = new NameConstraintChecker(_limits);
        var policyChecker = new PolicyChecker(_isForCaller ? _options : null, _limits);
        policies = [];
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
                status[i] |= GetLeafStatus(certificate) | policyChecker.CheckLeaf(certificate);
                policies = policyChecker.Policies;
                break;
            }

            status[i] |= GetAuthorityStatus(certificate);
            if (i == last) policyChecker.AddAnchor(certificate);
            else status[i] |= policyChecker.CheckAuthority(certificate, isSelfIssued);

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

    /// <summary>
    /// Returns whether a key can be used to verify signatures.
    /// </summary>
    /// <param name="key">The key, or <c>null</c> if it is not supported.</param>
    /// <param name="allowLegacy">Whether legacy algorithms are allowed.</param>
    public static bool IsStrong(CertificatePublicKey? key, bool allowLegacy) =>
        key is not null
            && (key.Algorithm != CertificateKeyAlgorithm.Rsa
                || key.KeySizeBits >= (allowLegacy ? CertificatePublicKey.MinLegacyRsaSigningBits : CertificatePublicKey.MinRsaSigningBits));

    /// <summary>
    /// Returns whether the hash algorithm of a signature can be used.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm, or <c>null</c> if the signature algorithm has no choice.</param>
    /// <param name="allowLegacy">Whether legacy algorithms are allowed.</param>
    public static bool IsStrong(HashAlgorithmName? hashAlgorithm, bool allowLegacy) =>
        allowLegacy || hashAlgorithm != HashAlgorithmName.SHA1;

    private ChainValidationStatus GetStatus(PathCertificate certificate, bool isLast)
    {
        ChainValidationStatus status = certificate.ExtensionStatus;
        X509Certificate content = certificate.Certificate;
        if (content.NotBefore - _time > _options.ClockTolerance || _time - content.NotAfter > _options.ClockTolerance)
            status |= ChainValidationStatus.NotTimeValid;

        bool isStrong = IsStrong(content.TryGetPublicKey(), _options.AllowLegacyAlgorithms)
            && (isLast || IsStrong(content.SignatureHashAlgorithm, _options.AllowLegacyAlgorithms));
        return isStrong ? status : status | ChainValidationStatus.WeakAlgorithm;
    }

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

        bool hasPurpose = _purpose is null || certificate.Purposes is null || HasPurpose(certificate.Purposes, allowAny: true);
        return hasPurpose ? status : status | ChainValidationStatus.WrongPurpose;
    }

    private ChainValidationStatus GetLeafStatus(PathCertificate certificate)
    {
        ChainValidationStatus status = ChainValidationStatus.Valid;
        if (_purpose is not null)
        {
            bool mustBeNamed = _purpose is X509EnhancedKeyUsageExtension.OidCodeSigning
                or X509EnhancedKeyUsageExtension.OidTimeStamping
                or X509EnhancedKeyUsageExtension.OidOcspSigning;
            bool hasPurpose = certificate.Purposes is null ? !mustBeNamed : HasPurpose(certificate.Purposes, allowAny: !mustBeNamed);
            if (!hasPurpose || !HasKeyUsageFor(certificate, _purpose)) status |= ChainValidationStatus.WrongPurpose;
        }

        if (_hostname is not null && !HostName.IsMatch(certificate.AlternativeNames?.Names ?? [], _hostname, allowWildcards: true))
            status |= ChainValidationStatus.HostNameMismatch;

        return status;
    }

    private bool HasPurpose(X509EnhancedKeyUsageExtension purposes, bool allowAny)
    {
        foreach (string purpose in purposes.Purposes)
        {
            if (purpose == _purpose || (allowAny && purpose == X509EnhancedKeyUsageExtension.OidAnyExtendedKeyUsage)) return true;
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

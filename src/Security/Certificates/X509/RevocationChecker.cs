// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

/// <summary>
/// Checks with CRLs and OCSP responses whether the certificates of a path are revoked (RFC 5280 §6.3.3, RFC 6960 §3.2).
/// </summary>
internal sealed class RevocationChecker
{
    private readonly ChainValidationOptions _options;
    private readonly CertificatePool _certificates;
    private readonly PathValidator _signerValidator;
    private readonly ValidationLimits _limits;
    private readonly DateTimeOffset _time;
    private readonly OcspVerificationOptions _ocspOptions;
    private readonly Dictionary<X509Name, List<RevocationList>> _crls = [];

    private readonly Dictionary<(PathCertificate, PathCertificate, PathCertificate), RevocationInformation> _known = [];
    private readonly Dictionary<(PathCertificate, PathCertificate, PathCertificate), int> _active = [];

    // The outermost active check whose missing result was needed, or the maximum.
    private int _outermostLoop = int.MaxValue;

    public RevocationChecker(ChainValidationOptions options, CertificatePool certificates, ValidationLimits limits, DateTimeOffset time)
    {
        _options = options;
        _certificates = certificates;
        _limits = limits;
        _time = time;
        _signerValidator = new PathValidator(options, limits, time, checksPurpose: false);
        _ocspOptions = new OcspVerificationOptions {
            Time = time,
            ClockTolerance = options.ClockTolerance,
            TrustedResponders = options.TrustedResponders
        };

        foreach (X509Crl crl in options.Crls)
        {
            if (crl is null) throw new ArgumentException("A CRL is null.", nameof(options));
            if (!_crls.TryGetValue(crl.Issuer, out List<RevocationList>? list)) _crls.Add(crl.Issuer, list = []);
            list.Add(new RevocationList(crl));
        }

        if (options.OcspResponses.Contains(null!)) throw new ArgumentException("An OCSP response is null.", nameof(options));
        if (options.TrustedResponders.Contains(null!)) throw new ArgumentException("A certificate is null.", nameof(options));
    }

    /// <summary>
    /// Checks a path from its last certificate down.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="status">The problems of the certificates. Those of the revocation are added.</param>
    /// <param name="isForCaller">Whether this is the path for the certificate of the caller, and not for the issuer of a CRL.</param>
    /// <returns>What is known about each certificate.</returns>
    public RevocationInformation[] CheckPath(PathCertificate[] path, ChainValidationStatus[] status, bool isForCaller)
    {
        var result = new RevocationInformation[path.Length];
        if (_options.Revocation == RevocationRequirement.None) return result;

        // What a CA says has no meaning without a path, or after it was revoked itself.
        PathCertificate anchor = path[^1];
        bool isTrusted = anchor.IsAnchor && !Array.Exists(status, static s => (s & ChainValidationStatus.InvalidSignature) != 0);
        for (int i = path.Length - 1; i >= 0 && !_limits.IsExceeded; i--)
        {
            PathCertificate certificate = path[i];
            if (certificate.IsAnchor) continue;

            X509Certificate content = certificate.Certificate;
            TryGet<X509CrlDistributionPointsExtension>(content, ref status[i]);
            if (TryGet<X509NoRevocationAvailableExtension>(content, ref status[i]) is not null)
            {
                if (HasRevocationAddress(content, ref status[i]) || certificate.BasicConstraints is { CertificateAuthority: true })
                    status[i] |= ChainValidationStatus.InvalidRevocationInformation;
                continue;
            }

            if (isTrusted) result[i] = Check(certificate, path[i + 1], anchor);
            if (result[i].State == CertificateRevocationState.Revoked)
            {
                status[i] |= ChainValidationStatus.Revoked;
                isTrusted = false;
            }
            else if (result[i].State == CertificateRevocationState.Unknown
                && _options.Revocation == RevocationRequirement.Required
                && !(isForCaller && i == 0 && IsShortLived(certificate)))
            {
                status[i] |= ChainValidationStatus.RevocationStatusUnknown;
            }
        }

        return result;
    }

    private bool IsShortLived(PathCertificate certificate)
    {
        // The end is inclusive.
        X509Certificate content = certificate.Certificate;
        return certificate.BasicConstraints is not { CertificateAuthority: true }
            && content.NotAfter - content.NotBefore < _options.MaxLifetimeWithoutRevocation;
    }

    private static bool HasRevocationAddress(X509Certificate certificate, ref ChainValidationStatus status) =>
        certificate.Extensions.HasExtension(X509CrlDistributionPointsExtension.ExtensionOid)
            || certificate.Extensions.HasExtension(X509FreshestCrlExtension.ExtensionOid)
            || (TryGet<X509AuthorityInformationAccessExtension>(certificate, ref status) is { } access
                && access.Descriptions.Any(description => description.Method == X509AccessDescription.OidOcsp));

    private static T? TryGet<T>(X509Certificate certificate, ref ChainValidationStatus status) where T : X509Extension
    {
        try
        {
            return certificate.Extensions.Get<T>();
        }
        catch (CryptographicException)
        {
            status |= ChainValidationStatus.MalformedExtension;
            return null;
        }
    }

    private RevocationInformation Check(PathCertificate certificate, PathCertificate issuer, PathCertificate anchor)
    {
        (PathCertificate, PathCertificate, PathCertificate) key = (certificate, issuer, anchor);
        if (_known.TryGetValue(key, out RevocationInformation known)) return known;
        if (_active.TryGetValue(key, out int active))
        {
            _outermostLoop = Math.Min(_outermostLoop, active);
            return default;
        }

        int depth = _active.Count;
        int outerLoop = _outermostLoop;
        _outermostLoop = int.MaxValue;
        _active.Add(key, depth);
        RevocationInformation result = Find(certificate, issuer, anchor);
        _active.Remove(key);

        // Inside a loop the result can be incomplete, so it is not kept.
        if (_outermostLoop >= depth)
        {
            _known.Add(key, result);
            _outermostLoop = outerLoop;
        }
        else
        {
            _outermostLoop = Math.Min(_outermostLoop, outerLoop);
        }

        return result;
    }

    private RevocationInformation Find(PathCertificate certificate, PathCertificate issuer, PathCertificate anchor)
    {
        RevocationInformation crlResult = FindInCrls(certificate.Certificate, issuer, anchor);
        if (crlResult.State == CertificateRevocationState.Revoked) return crlResult;

        RevocationInformation ocspResult = FindInOcspResponses(certificate.Certificate, issuer, anchor);
        return ocspResult.State == CertificateRevocationState.Unknown ? crlResult : ocspResult;
    }

    private RevocationInformation FindInCrls(X509Certificate certificate, PathCertificate issuer, PathCertificate anchor)
    {
        List<RevocationList> crls = [.. CrlCoverage.GetIssuers(certificate)
            .SelectMany(name => _crls.TryGetValue(name, out List<RevocationList>? list) ? list : [])
            .TakeWhile(_ => _limits.TryUseComparison())
            .Where(crl => crl.Crl.Find(certificate).IsCovered)];

        var complete = new List<RevocationList>();
        CrlReasons reasons = CrlReasons.None;
        foreach (RevocationList crl in crls.Where(crl => crl.Crl.BaseNumber is null))
        {
            if (FindSigner(crl, issuer, anchor) is not { } signer) continue;

            complete.Add(crl);
            X509Crl? delta = crls
                .Where(other => crl.Crl.CanBeUpdatedBy(other.Crl) && CanUse(other, signer))
                .OrderByDescending(other => other.Crl.Number)
                .FirstOrDefault()?.Crl;
            CrlLookup found = crl.Crl.Find(certificate, delta);
            if (found.Entry is { } entry) return RevocationInformation.Revoked(entry.Reason, entry.RevocationDate);
            reasons |= found.Reasons;
        }

        foreach (RevocationList delta in crls.Where(crl => crl.Crl.BaseNumber is not null))
        {
            // Otherwise it is used above, or the complete CRL is newer.
            if (complete.Exists(crl => crl.Crl.CanBeUpdatedBy(delta.Crl))) continue;

            if (delta.Crl.Find(certificate).Entry is { } entry && FindSigner(delta, issuer, anchor) is not null)
                return RevocationInformation.Revoked(entry.Reason, entry.RevocationDate);
        }

        return reasons == CrlCoverage.AllReasons ? RevocationInformation.NotRevoked : default;
    }

    // The issuer is trusted as part of the path. Others need their own path to the same anchor.
    private PathCertificate? FindSigner(RevocationList crl, PathCertificate issuer, PathCertificate anchor)
    {
        if (CanUse(crl, issuer)) return issuer;

        foreach (PathCertificate signer in _certificates.Find(crl.Crl.Issuer))
        {
            if (signer != issuer && CanUse(crl, signer) && HasValidPath(signer, anchor)) return signer;
        }

        return null;
    }

    private bool CanUse(RevocationList crl, PathCertificate signer) =>
        crl.Crl.VerifyContent(signer.Certificate, _time, _options.ClockTolerance) == CrlVerificationStatus.Valid
            && IsStrong(signer.Certificate, crl.Crl.SignatureHashAlgorithm)
            && crl.Signatures.IsSignedBy(signer.Certificate, _limits);

    private bool HasValidPath(PathCertificate signer, PathCertificate anchor) =>
        new PathSearch(_options, _certificates, _signerValidator, this, _limits, anchor).HasValidPath(signer);

    private RevocationInformation FindInOcspResponses(X509Certificate certificate, PathCertificate issuer, PathCertificate anchor)
    {
        RevocationInformation result = default;
        foreach (OcspResponse response in _options.OcspResponses)
        {
            foreach (OcspSingleResponse single in response.Responses ?? [])
            {
                if (!_limits.TryUseComparison()) return default;
                if (single.Status == OcspCertStatus.Unknown
                    || !certificate.SerialNumber.Span.SequenceEqual(single.CertId.SerialNumber)
                    || !CanUse(response, single, issuer, anchor))
                {
                    continue;
                }

                if (single.Status == OcspCertStatus.Revoked) return RevocationInformation.Revoked(single.RevocationReason, single.RevocationTime);
                result = RevocationInformation.NotRevoked;
            }
        }

        return result;
    }

    private bool CanUse(OcspResponse response, OcspSingleResponse single, PathCertificate issuer, PathCertificate anchor)
    {
        OcspVerificationStatus status = response.VerifySingle(single.CertId, single, issuer.Certificate, _ocspOptions, _limits, out X509Certificate? signer);
        if (status != OcspVerificationStatus.Valid || !IsStrong(signer!, response.SignatureHashAlgorithm)) return false;
        if (signer == issuer.Certificate || _options.TrustedResponders.Contains(signer)) return true;

        // The CA has authorized the responder directly.
        if (!PathValidator.IsStrong(signer!.SignatureHashAlgorithm, _options.AllowLegacyAlgorithms)) return false;
        if (HasNoCheck(signer)) return true;

        CertificateRevocationState state = Check(_certificates.Get(signer), issuer, anchor).State;
        return state == CertificateRevocationState.NotRevoked
            || (state == CertificateRevocationState.Unknown && _options.Revocation == RevocationRequirement.WhenKnown);
    }

    private static bool HasNoCheck(X509Certificate responder)
    {
        ChainValidationStatus status = default;
        return TryGet<X509OcspNoCheckExtension>(responder, ref status) is not null;
    }

    private bool IsStrong(X509Certificate signer, HashAlgorithmName? signatureHash) =>
        PathValidator.IsStrong(signer.TryGetPublicKey(), _options.AllowLegacyAlgorithms)
            && PathValidator.IsStrong(signatureHash, _options.AllowLegacyAlgorithms);

    private sealed class RevocationList(X509Crl crl)
    {
        public X509Crl Crl => crl;

        public SignatureCache Signatures { get; } = new(crl.VerifySignature);
    }
}

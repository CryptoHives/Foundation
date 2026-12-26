// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;

/// <summary>
/// Represents an X.509 certificate revocation list (CRL) per RFC 5280 §5.
/// </summary>
/// <remarks>
/// <para>
/// Instances are immutable and created by <see cref="X509CrlParser"/>
/// or <see cref="X509CrlBuilder"/>.
/// </para>
/// <para>
/// The raw DER bytes and TBS CertList bytes are retained for
/// signature verification.
/// </para>
/// </remarks>
public sealed class X509Crl
{
    private readonly SignedData _signedData;
    private readonly bool _hasUnknownCriticalEntryExtension;
    private readonly X509IssuingDistributionPointExtension? _issuingDistributionPoint;
    private CrlEntryIndex? _index;
    private string? _signatureAlgorithmOid;

    /// <summary>
    /// Gets the CRL version (1 or 2).
    /// </summary>
    public int Version { get; }

    /// <summary>
    /// Gets the CRL issuer name.
    /// </summary>
    public X509Name Issuer { get; }

    /// <summary>
    /// Gets the date and time this CRL was issued.
    /// </summary>
    public DateTimeOffset ThisUpdate { get; }

    /// <summary>
    /// Gets the date and time the next CRL is expected, or <c>null</c> if not specified.
    /// </summary>
    public DateTimeOffset? NextUpdate { get; }

    /// <summary>
    /// Gets the list of revoked certificate entries.
    /// </summary>
    public IReadOnlyList<X509CrlEntry> RevokedCertificates { get; }

    /// <summary>
    /// Gets the number of the CRL, or <c>null</c> if it has none.
    /// </summary>
    public BigInteger? Number { get; }

    /// <summary>
    /// Gets the number of the CRL that this one updates, or <c>null</c> if this is not a delta CRL.
    /// </summary>
    public BigInteger? BaseNumber { get; }

    /// <summary>
    /// Gets the CRL extensions collection.
    /// </summary>
    public X509ExtensionCollection Extensions { get; }

    /// <summary>
    /// Gets the signature algorithm OID.
    /// </summary>
    public string SignatureAlgorithmOid => _signatureAlgorithmOid ??= _signedData.Algorithm.ToString();

    /// <summary>
    /// Gets the raw signature value bytes.
    /// </summary>
    public ReadOnlyMemory<byte> SignatureValue { get; }

    /// <summary>
    /// Gets the raw DER-encoded TBS (To Be Signed) CertList.
    /// </summary>
    public ReadOnlyMemory<byte> TbsCertListDer { get; }

    /// <summary>
    /// Gets the complete raw DER-encoded CRL.
    /// </summary>
    public ReadOnlyMemory<byte> RawDer { get; }

    internal X509Crl(
        int version,
        X509Name issuer,
        DateTimeOffset thisUpdate,
        DateTimeOffset? nextUpdate,
        IReadOnlyList<X509CrlEntry> revokedCertificates,
        bool hasUnknownCriticalEntryExtension,
        X509ExtensionCollection extensions,
        SignedData signedData,
        ReadOnlyMemory<byte> rawDer)
    {
        Version = version;
        Issuer = issuer;
        ThisUpdate = thisUpdate;
        NextUpdate = nextUpdate;
        RevokedCertificates = revokedCertificates;
        _hasUnknownCriticalEntryExtension = hasUnknownCriticalEntryExtension;
        Extensions = extensions;
        Number = extensions.Get<X509CrlNumberExtension>()?.Number;
        BaseNumber = extensions.Get<X509DeltaCrlIndicatorExtension>()?.BaseCrlNumber;
        _issuingDistributionPoint = extensions.Get<X509IssuingDistributionPointExtension>();
        SignatureValue = signedData.Signature;
        TbsCertListDer = signedData.Content;
        _signedData = signedData;
        RawDer = rawDer;
    }

    /// <summary>
    /// Exports the CRL as a DER-encoded byte array.
    /// </summary>
    /// <returns>A copy of the raw DER-encoded CRL.</returns>
    public byte[] ExportDer() => RawDer.ToArray();

    /// <summary>
    /// Exports the CRL as a PEM-encoded string with the "X509 CRL" label.
    /// </summary>
    /// <returns>The PEM-encoded CRL string.</returns>
    public string ExportPem() => PemHelper.Encode(RawDer.Span, "X509 CRL");

    /// <summary>
    /// Verifies the signature only, with the public key of another certificate.
    /// </summary>
    /// <param name="issuer">The certificate of the issuer.</param>
    /// <returns><c>true</c> if the signature is valid. It does not mean that the CRL can be trusted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="issuer"/> is <c>null</c>.</exception>
    public bool VerifySignature(X509Certificate issuer)
    {
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));
        return _signedData.Verify(issuer.TryGetPublicKey());
    }

    /// <summary>
    /// Verifies the signature only, with a public key.
    /// </summary>
    /// <param name="key">The public key of the issuer.</param>
    /// <returns><c>true</c> if the signature is valid. It does not mean that the CRL can be trusted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    public bool VerifySignature(CertificatePublicKey key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return _signedData.Verify(key);
    }

    /// <summary>
    /// Checks whether the CRL can be used: its signature, issuer, times and critical extensions.
    /// </summary>
    /// <param name="issuer">The certificate of the issuer. Whether it is trusted is not checked.</param>
    /// <param name="time">The time at which the CRL is used, or <c>null</c> for now.</param>
    /// <returns>The problems, or <see cref="CrlVerificationStatus.Valid"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="issuer"/> is <c>null</c>.</exception>
    public CrlVerificationStatus Verify(X509Certificate issuer, DateTimeOffset? time = null)
    {
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));

        CrlVerificationStatus status = VerifyContent(issuer, time ?? DateTimeOffset.UtcNow, TimeSpan.Zero);
        return VerifySignature(issuer) ? status : status | CrlVerificationStatus.InvalidSignature;
    }

    /// <summary>
    /// Gets the hash algorithm of the signature, or <c>null</c> if it is part of the algorithm or not supported.
    /// </summary>
    internal HashAlgorithmName? SignatureHashAlgorithm => CertificateSignatureAlgorithm.TryDecode(_signedData.EncodedAlgorithm)?.HashAlgorithm;

    /// <summary>
    /// Checks everything but the signature.
    /// </summary>
    /// <param name="issuer">The certificate of the issuer.</param>
    /// <param name="time">The time at which the CRL is used.</param>
    /// <param name="clockTolerance">How much the clocks may differ.</param>
    internal CrlVerificationStatus VerifyContent(X509Certificate issuer, DateTimeOffset time, TimeSpan clockTolerance)
    {
        var status = CrlVerificationStatus.Valid;
        AddIf(!Issuer.Equals(issuer.Subject), CrlVerificationStatus.IssuerMismatch);
        AddIf(!AllowsSigningCrls(issuer), CrlVerificationStatus.IssuerCannotSignCrls);
        AddIf(!HasKeyOf(issuer), CrlVerificationStatus.AuthorityKeyMismatch);
        AddIf(ThisUpdate - time > clockTolerance, CrlVerificationStatus.NotYetValid);
        AddIf(time - NextUpdate > clockTolerance, CrlVerificationStatus.Expired);
        AddIf(NextUpdate is null, CrlVerificationStatus.NoNextUpdate);
        AddIf(
            _hasUnknownCriticalEntryExtension || Extensions.Any(e => e.Critical && !CrlExtensionRules.IsProcessed(e)),
            CrlVerificationStatus.UnknownCriticalExtension);
        return status;

        void AddIf(bool condition, CrlVerificationStatus flag)
        {
            if (condition) status |= flag;
        }
    }

    /// <summary>
    /// Looks up a certificate.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>What the CRL says about the certificate. A delta CRL alone does not tell that a certificate is not revoked.</returns>
    /// <remarks>Use <see cref="Verify"/> first. This method does not check whether the CRL can be trusted.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> is <c>null</c>.</exception>
    public CertificateRevocationStatus GetStatus(X509Certificate certificate)
    {
        if (certificate is null) throw new ArgumentNullException(nameof(certificate));

        CertificateRevocationStatus status = Find(certificate).ToStatus();
        return BaseNumber is not null && status.State == CertificateRevocationState.NotRevoked ? default : status;
    }

    /// <summary>
    /// Looks up a certificate in this CRL and a delta CRL that updates it.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="delta">The delta CRL. If it is not newer than this CRL, it is ignored. If it does not fit this CRL, the certificate
    /// is only reported as revoked or unknown.</param>
    /// <returns>What the two CRLs say about the certificate.</returns>
    /// <remarks>Use <see cref="Verify"/> for both first. This method does not check whether the CRLs can be trusted.</remarks>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">This is a delta CRL, or <paramref name="delta"/> is none.</exception>
    public CertificateRevocationStatus GetStatus(X509Certificate certificate, X509Crl delta)
    {
        if (certificate is null) throw new ArgumentNullException(nameof(certificate));
        if (delta is null) throw new ArgumentNullException(nameof(delta));
        if (BaseNumber is not null || delta.BaseNumber is null)
            throw new ArgumentException("A complete CRL can only be combined with a delta CRL.", nameof(delta));

        bool fits = CanBeUpdatedBy(delta);
        CertificateRevocationStatus status = Find(certificate, fits ? delta : null).ToStatus();
        return fits || status.State == CertificateRevocationState.Revoked ? status : default;
    }

    /// <summary>
    /// Returns whether a delta CRL can be used with this complete CRL (RFC 5280 section 5.2.4).
    /// </summary>
    /// <param name="delta">The other CRL.</param>
    /// <returns><c>true</c> if it can, also if this CRL is newer. <c>false</c> if the other is not a delta CRL.</returns>
    internal bool CanBeUpdatedBy(X509Crl delta) =>
        Number >= delta.BaseNumber
        && delta.Number is not null
        && Issuer.Equals(delta.Issuer)
        && HasSameValue(_issuingDistributionPoint, delta._issuingDistributionPoint)
        && HasSameValue(
            Extensions.GetExtension(X509AuthorityKeyIdentifierExtension.ExtensionOid),
            delta.Extensions.GetExtension(X509AuthorityKeyIdentifierExtension.ExtensionOid));

    /// <summary>
    /// Looks up a certificate.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="delta">A delta CRL that can be used with this one, or <c>null</c>.</param>
    internal CrlLookup Find(X509Certificate certificate, X509Crl? delta = null)
    {
        CrlLookup found = FindEntry(certificate);
        if (delta is null || delta.Number <= Number) return found;

        CrlLookup change = delta.FindEntry(certificate);
        if (change.Entry is not null || change.IsRemoved) return change;

        return found.Entry is not null ? found : new CrlLookup(null, found.Reasons & change.Reasons);
    }

    private static bool AllowsSigningCrls(X509Certificate issuer)
    {
        try
        {
            return issuer.Extensions.Get<X509KeyUsageExtension>() is not { } usage || (usage.KeyUsages & X509KeyUsageFlags.CrlSign) != 0;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private bool HasKeyOf(X509Certificate issuer)
    {
        try
        {
            if (Extensions.Get<X509AuthorityKeyIdentifierExtension>() is not { } authority) return true;

            bool isSameKey = authority.KeyIdentifier is not { } expected
                || issuer.Extensions.Get<X509SubjectKeyIdentifierExtension>() is not { } actual
                || expected.Span.SequenceEqual(actual.SubjectKeyIdentifierBytes.Span);
            bool isSameCertificate = authority.SerialNumber is not { } serialNumber
                || (serialNumber.Span.SequenceEqual(issuer.SerialNumber.Span)
                    && authority.CertificateIssuer.Any(name => issuer.Issuer.Equals(name.DirectoryName)));
            return isSameKey && isSameCertificate;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static bool HasSameValue(X509Extension? x, X509Extension? y) =>
        x is null || y is null ? x is null && y is null : x.RawDataMemory.Span.SequenceEqual(y.RawDataMemory.Span);

    private CrlLookup FindEntry(X509Certificate certificate)
    {
        if (!CrlCoverage.Covers(this, _issuingDistributionPoint, certificate, out CrlReasons reasons)) return default;

        bool isRemoved = false;
        _index ??= new CrlEntryIndex(RevokedCertificates);
        foreach (X509CrlEntry entry in _index.Find(certificate.SerialNumber))
        {
            if (entry.CertificateIssuer.Any(name => certificate.Issuer.Equals(name.DirectoryName)))
            {
                if (entry.Reason != X509RevocationReason.RemoveFromCrl) return new CrlLookup(entry, reasons);
                isRemoved = true;
            }
            else if (!entry.CertificateIssuer.Any(name => name.DirectoryName is not null))
            {
                // The other kinds of names do not tell which certificate it is.
                reasons = CrlReasons.None;
            }
        }

        return new CrlLookup(null, reasons, isRemoved);
    }
}

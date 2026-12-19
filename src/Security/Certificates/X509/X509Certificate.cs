// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Security.Cryptography;
using CH = CryptoHives.Foundation.Security.Cryptography;

/// <summary>
/// Represents an X.509 v1/v2/v3 certificate per RFC 5280.
/// </summary>
/// <remarks>
/// <para>
/// Instances are immutable and created by <see cref="X509CertificateParser"/>
/// or <see cref="X509CertificateBuilder"/>.
/// </para>
/// <para>
/// The raw DER bytes and TBS certificate bytes are retained for
/// signature verification.
/// </para>
/// </remarks>
public sealed class X509Certificate
{
    private readonly SignedData _signedData;
    private readonly ObjectIdentifier _subjectPublicKeyAlgorithm;
    private string? _signatureAlgorithmOid;
    private string? _subjectPublicKeyAlgorithmOid;
    private CertificatePublicKey? _publicKey;

    /// <summary>
    /// Gets the certificate version (1, 2, or 3).
    /// </summary>
    public int Version { get; }

    /// <summary>
    /// Gets the serial number as a big-endian two's complement integer. A received one can be zero or negative.
    /// </summary>
    public ReadOnlyMemory<byte> SerialNumber { get; }

    /// <summary>
    /// Gets the signature algorithm OID.
    /// </summary>
    public string SignatureAlgorithmOid => _signatureAlgorithmOid ??= _signedData.Algorithm.ToString();

    /// <summary>
    /// Gets the certificate issuer name.
    /// </summary>
    public X509Name Issuer { get; }

    /// <summary>
    /// Gets the earliest time at which the certificate is valid.
    /// </summary>
    public DateTimeOffset NotBefore { get; }

    /// <summary>
    /// Gets the latest time at which the certificate is valid.
    /// </summary>
    public DateTimeOffset NotAfter { get; }

    /// <summary>
    /// Gets the certificate subject name.
    /// </summary>
    public X509Name Subject { get; }

    /// <summary>
    /// Gets the raw DER-encoded SubjectPublicKeyInfo structure.
    /// </summary>
    public ReadOnlyMemory<byte> SubjectPublicKeyInfoDer { get; }

    /// <summary>
    /// Gets the public key.
    /// </summary>
    /// <exception cref="CryptographicException">The key is malformed.</exception>
    /// <exception cref="NotSupportedException">The key algorithm, curve or size is not supported.</exception>
    public CertificatePublicKey PublicKey => _publicKey ??= CertificatePublicKey.Decode(SubjectPublicKeyInfoDer);

    /// <summary>
    /// Gets the certificate extensions collection.
    /// </summary>
    public X509ExtensionCollection Extensions { get; }

    /// <summary>
    /// Gets the raw signature value bytes.
    /// </summary>
    public ReadOnlyMemory<byte> SignatureValue { get; }

    /// <summary>
    /// Gets the raw DER-encoded TBS (To Be Signed) certificate.
    /// </summary>
    public ReadOnlyMemory<byte> TbsCertificateDer { get; }

    /// <summary>
    /// Gets the complete raw DER-encoded certificate.
    /// </summary>
    public ReadOnlyMemory<byte> RawDer { get; }

    /// <summary>
    /// Gets the OID of the public key algorithm from the SubjectPublicKeyInfo.
    /// </summary>
    public string SubjectPublicKeyAlgorithmOid => _subjectPublicKeyAlgorithmOid ??= _subjectPublicKeyAlgorithm.ToString();

    /// <summary>
    /// Gets a value indicating whether this certificate is self-signed
    /// (issuer equals subject).
    /// </summary>
    public bool IsSelfSigned => Issuer.Equals(Subject);

    /// <summary>
    /// Gets a value indicating whether this certificate is currently valid
    /// based on NotBefore and NotAfter.
    /// </summary>
    public bool IsValid
    {
        get
        {
            var now = DateTimeOffset.UtcNow;
            return now >= NotBefore && now <= NotAfter;
        }
    }

    /// <summary>
    /// Gets the SHA-256 thumbprint of the certificate as a lowercase hex string.
    /// </summary>
    public string Thumbprint
    {
        get
        {
            using var sha = CH.Hash.SHA256.Create();
            byte[] hash = new byte[32];
            sha.TryComputeHash(RawDer.Span, hash, out _);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
    }

    internal X509Certificate(
        int version,
        ReadOnlyMemory<byte> serialNumber,
        X509Name issuer,
        DateTimeOffset notBefore,
        DateTimeOffset notAfter,
        X509Name subject,
        ReadOnlyMemory<byte> subjectPublicKeyInfoDer,
        ObjectIdentifier subjectPublicKeyAlgorithm,
        X509ExtensionCollection extensions,
        SignedData signedData,
        ReadOnlyMemory<byte> rawDer)
    {
        Version = version;
        SerialNumber = serialNumber;
        Issuer = issuer;
        NotBefore = notBefore;
        NotAfter = notAfter;
        Subject = subject;
        SubjectPublicKeyInfoDer = subjectPublicKeyInfoDer;
        Extensions = extensions;
        SignatureValue = signedData.Signature;
        TbsCertificateDer = signedData.Content;
        RawDer = rawDer;
        _signedData = signedData;
        _subjectPublicKeyAlgorithm = subjectPublicKeyAlgorithm;
    }

    /// <summary>
    /// Exports the certificate as a DER-encoded byte array.
    /// </summary>
    /// <returns>A copy of the raw DER-encoded certificate.</returns>
    public byte[] ExportDer() => RawDer.ToArray();

    /// <summary>
    /// Exports the certificate as a PEM-encoded string with the "CERTIFICATE" label.
    /// </summary>
    /// <returns>The PEM-encoded certificate string.</returns>
    public string ExportPem() => PemHelper.Encode(RawDer.Span, "CERTIFICATE");

    /// <summary>
    /// Extracts the raw public key bytes from the SubjectPublicKeyInfo structure.
    /// </summary>
    /// <returns>The raw public key bytes.</returns>
    public byte[] GetPublicKey()
    {
        return Spki.Read(SubjectPublicKeyInfoDer.Span, out _, out _);
    }

    /// <summary>
    /// Pairs the certificate with its private key, which stays the caller's to dispose.
    /// </summary>
    /// <param name="key">The private key.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key does not belong to the certificate.</exception>
    public CertificateWithKey WithKey(CertificateKey key) => new(this, key);

    /// <summary>
    /// Verifies the signature only, with the public key of another certificate.
    /// </summary>
    /// <param name="issuer">The certificate of the issuer.</param>
    /// <returns><c>true</c> if the signature is valid. It does not mean that the certificate can be trusted.</returns>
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
    /// <returns><c>true</c> if the signature is valid. It does not mean that the certificate can be trusted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    public bool VerifySignature(CertificatePublicKey key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return _signedData.Verify(key);
    }

    /// <summary>
    /// Verifies the signature only, with the public key of the certificate itself.
    /// </summary>
    /// <returns><c>true</c> if the signature is valid. It does not mean that the certificate can be trusted.</returns>
    public bool VerifySelfSigned() => VerifySignature(this);

    /// <summary>
    /// Checks whether the certificate is for a host, with its DNS names and IP addresses (RFC 9525).
    /// </summary>
    /// <param name="hostname">The DNS name, also an international one, or the IP address.</param>
    /// <param name="allowWildcards">Whether a wildcard in the certificate matches. It stands for exactly one label.</param>
    /// <returns><c>true</c> if a subject alternative name matches. It does not mean that the certificate can be trusted.</returns>
    /// <remarks>Unlike the method of .NET with the same name, this one never uses the common name.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="hostname"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="hostname"/> is neither a DNS name nor an IP address.</exception>
    /// <exception cref="CryptographicException">The subject alternative names are malformed.</exception>
    public bool MatchesHostname(string hostname, bool allowWildcards = true)
    {
        if (hostname is null) throw new ArgumentNullException(nameof(hostname));
        return HostName.IsMatch(Extensions.Get<X509SubjectAlternativeNameExtension>()?.Names ?? [], hostname, allowWildcards);
    }

    /// <summary>
    /// Gets the hash of the signature, or <c>null</c> if the algorithm has none or is not known.
    /// </summary>
    internal HashAlgorithmName? SignatureHashAlgorithm => CertificateSignatureAlgorithm.TryDecode(_signedData.EncodedAlgorithm)?.HashAlgorithm;

    /// <summary>
    /// Gets the public key, or <c>null</c> if it is malformed or not supported.
    /// </summary>
    internal CertificatePublicKey? TryGetPublicKey() => _publicKey ??= CertificatePublicKey.TryDecode(SubjectPublicKeyInfoDer);
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asn1;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using System;
using System.Formats.Asn1;
using System.Security.Cryptography;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;
using MLDsa = CryptoHives.Foundation.Security.Cryptography.Dsa.MLDsa;
using MLDsaAlgorithm = CryptoHives.Foundation.Security.Cryptography.Dsa.MLDsaAlgorithm;
using MLKem = CryptoHives.Foundation.Security.Cryptography.Kem.MLKem;
using SlhDsa = CryptoHives.Foundation.Security.Cryptography.Dsa.SlhDsa;
using SlhDsaAlgorithm = CryptoHives.Foundation.Security.Cryptography.Dsa.SlhDsaAlgorithm;

/// <summary>
/// The kinds of key that a certificate can hold.
/// </summary>
public enum CertificateKeyAlgorithm
{
    /// <summary>RSA for signatures with any padding and for encryption.</summary>
    Rsa,

    /// <summary>RSA for RSASSA-PSS signatures only (RFC 4055).</summary>
    RsaPss,

    /// <summary>An elliptic curve key, for ECDSA.</summary>
    ECDsa,

    /// <summary>Ed25519.</summary>
    Ed25519,

    /// <summary>Ed448.</summary>
    Ed448,

    /// <summary>X25519, for key agreement only.</summary>
    X25519,

    /// <summary>X448, for key agreement only.</summary>
    X448,

    /// <summary>ML-DSA (FIPS 204).</summary>
    MLDsa,

    /// <summary>SLH-DSA (FIPS 205).</summary>
    SlhDsa,

    /// <summary>ML-KEM (FIPS 203), for key encapsulation only.</summary>
    MLKem
}

/// <summary>
/// The public key of a certificate. Instances are immutable.
/// </summary>
public sealed class CertificatePublicKey : IEquatable<CertificatePublicKey>
{
    internal const int MinRsaSigningBits = 2048;
    internal const int MinLegacyRsaSigningBits = 1024;
    private const int MinRsaBits = 512;

    // The RSA code works on the stack, so the size of an untrusted key must be limited.
    internal const int MaxRsaModulusBytes = 2048;
    private const int MaxRsaExponentBytes = 8;

    private const int CurveKeySize25519 = 32;
    private const int X448KeySize = 56;

    private const byte UncompressedPoint = 0x04;

    private RSAKeyParameters? _rsaKey;
    private WeierstrassCurve? _curve;
    private MLDsaAlgorithm? _mlDsa;
    private SlhDsaAlgorithm? _slhDsa;

    private CertificatePublicKey(ObjectIdentifier oid, ReadOnlyMemory<byte> encoded, ReadOnlyMemory<byte> keyBits)
    {
        Oid = oid;
        SubjectPublicKeyInfo = encoded;
        KeyBits = keyBits;
    }

    /// <summary>
    /// Gets the kind of key.
    /// </summary>
    public CertificateKeyAlgorithm Algorithm { get; private set; }

    /// <summary>
    /// Gets the DER-encoded <c>SubjectPublicKeyInfo</c>.
    /// </summary>
    public ReadOnlyMemory<byte> SubjectPublicKeyInfo { get; }

    /// <summary>
    /// Gets the content of the BIT STRING that holds the key.
    /// </summary>
    public ReadOnlyMemory<byte> KeyBits { get; }

    /// <summary>
    /// Gets a value indicating whether the key can verify signatures, which X25519, X448 and ML-KEM keys cannot.
    /// </summary>
    public bool CanVerify =>
        Algorithm is not (CertificateKeyAlgorithm.X25519 or CertificateKeyAlgorithm.X448 or CertificateKeyAlgorithm.MLKem);

    internal ObjectIdentifier Oid { get; }

    /// <summary>Gets the size of an RSA or EC key, otherwise 0.</summary>
    internal int KeySizeBits { get; private set; }

    internal bool IsRsa => Algorithm is CertificateKeyAlgorithm.Rsa or CertificateKeyAlgorithm.RsaPss;

    /// <summary>Gets the DER-encoded parameters of the key algorithm, which can be empty.</summary>
    internal ReadOnlyMemory<byte> AlgorithmParameters { get; private set; }

    /// <summary>Gets the only hash that an RSA key for PSS allows, or <c>null</c> if it allows any.</summary>
    internal HashAlgorithmName? PssHash { get; private set; }

    /// <summary>Gets the shortest salt that an RSA key for PSS allows, if it has a <see cref="PssHash"/>.</summary>
    internal int MinPssSaltLength { get; private set; }

    internal bool IsNistCurve =>
        _curve == WeierstrassCurve.P256 || _curve == WeierstrassCurve.P384 || _curve == WeierstrassCurve.P521;

    internal WeierstrassCurve? Curve => _curve;

    /// <summary>
    /// Reads a key from a DER-encoded <c>SubjectPublicKeyInfo</c>.
    /// </summary>
    /// <param name="source">The encoded key.</param>
    /// <returns>The key.</returns>
    /// <exception cref="CryptographicException">The data is malformed, or the key is not valid.</exception>
    /// <exception cref="NotSupportedException">The algorithm, curve, point format or key size is not supported.</exception>
    public static CertificatePublicKey FromSubjectPublicKeyInfo(ReadOnlySpan<byte> source) => Decode(source.ToArray());

    /// <summary>
    /// Reads a key from PEM text with the label "PUBLIC KEY".
    /// </summary>
    /// <param name="source">The PEM text, which may have other blocks.</param>
    /// <returns>The key.</returns>
    /// <exception cref="CryptographicException">There is no public key, or it is malformed.</exception>
    /// <exception cref="NotSupportedException">The algorithm, curve, point format or key size is not supported.</exception>
    public static CertificatePublicKey FromPem(ReadOnlySpan<char> source) => Decode(PemHelper.Decode(source, "PUBLIC KEY"));

    /// <summary>
    /// Verifies a signature over data.
    /// </summary>
    /// <param name="data">The signed data.</param>
    /// <param name="signature">The signature in the encoding that certificates use, which is a DER SEQUENCE for ECDSA.</param>
    /// <param name="algorithm">The signature algorithm.</param>
    /// <returns><c>true</c> if the signature is valid; <c>false</c> if it is wrong or malformed, or if the algorithm does not
    /// fit the key.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="algorithm"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">The key cannot verify signatures.</exception>
    public bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, CertificateSignatureAlgorithm algorithm)
    {
        if (algorithm is null) throw new ArgumentNullException(nameof(algorithm));
        if (!CanVerify) throw new InvalidOperationException($"A key for {Algorithm} cannot verify signatures.");

        if (!algorithm.Fits(this)) return false;
        if (algorithm.HashAlgorithm is { } hash) return VerifyDigest(CryptoHelper.HashData(hash, data), signature, algorithm);

        switch (Algorithm)
        {
            case CertificateKeyAlgorithm.Ed25519:
                return EdDsaCore.Verify(EdwardsCurve.Ed25519, KeyBits.Span, default, data, signature);
            case CertificateKeyAlgorithm.Ed448:
                return EdDsaCore.Verify(EdwardsCurve.Ed448, KeyBits.Span, default, data, signature);
            case CertificateKeyAlgorithm.MLDsa:
                using (MLDsa mlDsa = MLDsa.ImportMLDsaPublicKey(_mlDsa!, KeyBits.Span)) return mlDsa.VerifyData(data, signature);
            default:
                using (SlhDsa slhDsa = SlhDsa.ImportSlhDsaPublicKey(_slhDsa!, KeyBits.Span)) return slhDsa.VerifyData(data, signature);
        }
    }

    /// <inheritdoc/>
    public bool Equals(CertificatePublicKey? other) =>
        other is not null && SubjectPublicKeyInfo.Span.SequenceEqual(other.SubjectPublicKeyInfo.Span);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CertificatePublicKey);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (byte b in KeyBits.Span) hash.Add(b);
        return hash.ToHashCode();
    }

    /// <summary>
    /// Reads a key that refers to the given memory.
    /// </summary>
    /// <param name="encoded">The encoded key, which must not change afterwards.</param>
    internal static CertificatePublicKey Decode(ReadOnlyMemory<byte> encoded)
    {
        try
        {
            return Parse(encoded);
        }
        catch (AsnContentException e)
        {
            throw new CryptographicException("The public key is malformed.", e);
        }
    }

    /// <summary>
    /// Reads a key that refers to the given memory, and returns <c>null</c> if it is malformed or not supported.
    /// </summary>
    /// <param name="encoded">The encoded key, which must not change afterwards.</param>
    internal static CertificatePublicKey? TryDecode(ReadOnlyMemory<byte> encoded)
    {
        try
        {
            return Decode(encoded);
        }
        catch (Exception e) when (e is CryptographicException or NotSupportedException)
        {
            return null;
        }
    }

    internal static CertificatePublicKey FromRsa(ReadOnlySpan<byte> modulus, ReadOnlySpan<byte> exponent) =>
        FromRsa(KnownOids.RsaEncryption, X509DerEncoding.Null, modulus, exponent);

    internal static CertificatePublicKey FromRsa(
        ReadOnlySpan<byte> oid, ReadOnlySpan<byte> parameters, ReadOnlySpan<byte> modulus, ReadOnlySpan<byte> exponent)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            writer.WriteIntegerUnsigned(X509DerEncoding.TrimLeadingZeros(modulus));
            writer.WriteIntegerUnsigned(X509DerEncoding.TrimLeadingZeros(exponent));
        }

        return Create(oid, parameters, writer.Encode());
    }

    internal static CertificatePublicKey FromPoint(WeierstrassCurve curve, ReadOnlySpan<byte> x, ReadOnlySpan<byte> y)
    {
        byte[] point = new byte[1 + x.Length + y.Length];
        point[0] = UncompressedPoint;
        x.CopyTo(point.AsSpan(1));
        y.CopyTo(point.AsSpan(1 + x.Length));

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        writer.WriteObjectIdentifier(KnownOids.ForCurve(curve));
        return Create(KnownOids.ECPublicKey, writer.Encode(), point);
    }

    internal static CertificatePublicKey Create(ReadOnlySpan<byte> oid, ReadOnlySpan<byte> parameters, ReadOnlySpan<byte> keyBits)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            writer.WriteAlgorithmIdentifier(oid, parameters);
            writer.WriteBitString(keyBits);
        }

        return Decode(writer.Encode());
    }

    /// <summary>
    /// Verifies an RSA or ECDSA signature over a digest, with an algorithm that fits the key.
    /// </summary>
    /// <param name="digest">The digest.</param>
    /// <param name="signature">The signature.</param>
    /// <param name="algorithm">The signature algorithm.</param>
    internal bool VerifyDigest(ReadOnlySpan<byte> digest, ReadOnlySpan<byte> signature, CertificateSignatureAlgorithm algorithm)
    {
        HashAlgorithmName hash = algorithm.HashAlgorithm!.Value;
        return algorithm.Scheme switch {
            SignatureScheme.RsaPkcs1 => RSAPkcs1.Verify(digest, signature, hash, _rsaKey!),
            SignatureScheme.RsaPss => RSAPss.Verify(digest, signature, hash, _rsaKey!, algorithm.SaltLength),
            _ => VerifyECDsa(digest, signature)
        };
    }

    private bool VerifyECDsa(ReadOnlySpan<byte> digest, ReadOnlySpan<byte> signature)
    {
        int fieldSize = _curve!.FieldSize;
        byte[] r = new byte[fieldSize];
        byte[] s = new byte[fieldSize];
        if (!X509DerDecoding.TryReadECDsaSignature(signature, r, s)) return false;

        ReadOnlySpan<byte> point = KeyBits.Span.Slice(1);
        return ECDsaCore.Verify(digest, r, s, point.Slice(0, fieldSize), point.Slice(fieldSize), _curve);
    }

    private static CertificatePublicKey Parse(ReadOnlyMemory<byte> encoded)
    {
        var reader = new AsnReader(encoded, AsnEncodingRules.DER);
        AsnReader sequence = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        ObjectIdentifier oid = sequence.ReadAlgorithmIdentifier(out _, out ReadOnlyMemory<byte> parameters);
        ReadOnlyMemory<byte> keyBits = sequence.ReadBitStringBytes();
        sequence.ThrowIfNotEmpty();

        var key = new CertificatePublicKey(oid, encoded, keyBits) { AlgorithmParameters = parameters };
        ReadOnlySpan<byte> content = oid.Content;

        if (content.SequenceEqual(KnownOids.RsaEncryption))
        {
            Check(parameters.Span.SequenceEqual(X509DerEncoding.Null), "The parameters of an RSA key have to be NULL.");
            key.ReadRsa(CertificateKeyAlgorithm.Rsa);
        }
        else if (content.SequenceEqual(KnownOids.RsaPss))
        {
            if (!parameters.IsEmpty)
            {
                CertificateSignatureAlgorithm.ReadPssParameters(parameters, out HashAlgorithmName hash, out int saltLength);
                key.PssHash = hash;
                key.MinPssSaltLength = saltLength;
            }

            key.ReadRsa(CertificateKeyAlgorithm.RsaPss);
        }
        else if (content.SequenceEqual(KnownOids.ECPublicKey))
        {
            key.ReadPoint(parameters);
        }
        else
        {
            key.ReadOther(content);
            Check(parameters.IsEmpty, "The key algorithm must not have parameters.");
        }

        return key;
    }

    private void ReadRsa(CertificateKeyAlgorithm algorithm)
    {
        var reader = new AsnReader(KeyBits, AsnEncodingRules.DER);
        AsnReader sequence = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        byte[] modulus = sequence.ReadUnsignedInteger().ToArray();
        byte[] exponent = sequence.ReadUnsignedInteger().ToArray();
        sequence.ThrowIfNotEmpty();

        if (modulus.Length > MaxRsaModulusBytes || exponent.Length > MaxRsaExponentBytes)
            throw new NotSupportedException("The RSA key is too large.");

        bool isExponentOne = exponent.Length == 1 && exponent[0] == 1;
        Check((modulus[^1] & 1) != 0 && (exponent[^1] & 1) != 0 && !isExponentOne, "The RSA key is not valid.");

        Algorithm = algorithm;
        KeySizeBits = RSAPss.GetBitLength(modulus);
        if (KeySizeBits < MinRsaBits) throw new NotSupportedException("The RSA key is too small.");
        _rsaKey = new RSAKeyParameters(modulus, exponent);
    }

    private void ReadPoint(ReadOnlyMemory<byte> parameters)
    {
        Check(!parameters.IsEmpty, "The curve is missing.");
        var reader = new AsnReader(parameters, AsnEncodingRules.DER);
        Check(reader.IsNext(Asn1Tag.ObjectIdentifier), "The curve has to be a named curve.");
        ObjectIdentifier curveOid = ObjectIdentifier.Read(reader);
        _curve = KnownOids.GetCurve(curveOid.Content)
            ?? throw new NotSupportedException($"The curve {curveOid} is not supported.");

        ReadOnlySpan<byte> point = KeyBits.Span;
        int fieldSize = _curve.FieldSize;
        if (point.Length == 1 + fieldSize && point[0] is 0x02 or 0x03)
            throw new NotSupportedException("Compressed EC points are not supported.");

        Check(point.Length == 1 + (2 * fieldSize) && point[0] == UncompressedPoint, "The EC point is malformed.");
        Check(
            new ECMath(_curve).IsOnCurve(point.Slice(1, fieldSize), point.Slice(1 + fieldSize)),
            "The EC point is not on the curve.");

        Algorithm = CertificateKeyAlgorithm.ECDsa;
        KeySizeBits = _curve.FieldBits;
    }

    private void ReadOther(ReadOnlySpan<byte> oid)
    {
        int expectedLength;
        if (oid.SequenceEqual(KnownOids.Ed25519))
        {
            Algorithm = CertificateKeyAlgorithm.Ed25519;
            expectedLength = CurveKeySize25519;
        }
        else if (oid.SequenceEqual(KnownOids.Ed448))
        {
            Algorithm = CertificateKeyAlgorithm.Ed448;
            expectedLength = Ed448.PublicKeySizeInBytes;
        }
        else if (oid.SequenceEqual(KnownOids.X25519))
        {
            Algorithm = CertificateKeyAlgorithm.X25519;
            expectedLength = CurveKeySize25519;
        }
        else if (oid.SequenceEqual(KnownOids.X448))
        {
            Algorithm = CertificateKeyAlgorithm.X448;
            expectedLength = X448KeySize;
        }
        else if (PqcOids.GetMLDsa(oid) is { } mlDsa)
        {
            Algorithm = CertificateKeyAlgorithm.MLDsa;
            _mlDsa = mlDsa;
            expectedLength = mlDsa.PublicKeySizeInBytes;
        }
        else if (PqcOids.GetSlhDsa(oid) is { } slhDsa)
        {
            Algorithm = CertificateKeyAlgorithm.SlhDsa;
            _slhDsa = slhDsa;
            expectedLength = slhDsa.PublicKeySizeInBytes;
        }
        else if (PqcOids.GetMLKem(oid) is { } mlKem)
        {
            Algorithm = CertificateKeyAlgorithm.MLKem;
            expectedLength = mlKem.EncapsulationKeySizeInBytes;

            // The import checks that all coefficients are in range (FIPS 203 section 7.2).
            if (KeyBits.Length == expectedLength) MLKem.ImportEncapsulationKey(mlKem, KeyBits.Span).Dispose();
        }
        else
        {
            throw new NotSupportedException($"The key algorithm {Oid} is not supported.");
        }

        Check(KeyBits.Length == expectedLength, "The key has the wrong length.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new AsnContentException(message);
    }
}

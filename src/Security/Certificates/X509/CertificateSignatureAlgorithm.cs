// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;
using System.Security.Cryptography;
using MLDsaAlgorithm = CryptoHives.Foundation.Security.Cryptography.Dsa.MLDsaAlgorithm;
using SlhDsaAlgorithm = CryptoHives.Foundation.Security.Cryptography.Dsa.SlhDsaAlgorithm;

/// <summary>
/// The algorithm identifier of a signature: an object identifier with its encoded parameters.
/// </summary>
/// <remarks>
/// Two instances are equal if their encodings are.
/// </remarks>
public sealed class CertificateSignatureAlgorithm : IEquatable<CertificateSignatureAlgorithm>
{
    private const int Sha1Length = 20;

    // The platform has no names for these on all targets. The algorithms below need them, so they come first.
    private static readonly HashAlgorithmName _sha224 = new("SHA224");
    private static readonly HashAlgorithmName _sha3_256 = new("SHA3-256");
    private static readonly HashAlgorithmName _sha3_384 = new("SHA3-384");
    private static readonly HashAlgorithmName _sha3_512 = new("SHA3-512");

    private readonly ObjectIdentifier _oid;
    private string? _oidString;

    private CertificateSignatureAlgorithm(
        ObjectIdentifier oid, ReadOnlyMemory<byte> encoded, SignatureScheme scheme, HashAlgorithmName? hashAlgorithm, int saltLength = 0)
    {
        _oid = oid;
        EncodedAlgorithmIdentifier = encoded;
        Scheme = scheme;
        HashAlgorithm = hashAlgorithm;
        SaltLength = saltLength;
    }

    /// <summary>
    /// Gets RSA PKCS#1 v1.5 with SHA-1, for devices that support nothing else. Only a key from
    /// <see cref="CertificateKey.CreateLegacy"/> signs with it.
    /// </summary>
    public static CertificateSignatureAlgorithm RsaPkcs1Sha1 { get; } = CreateRsaPkcs1(KnownOids.Sha1WithRsa);

    /// <summary>Gets RSA PKCS#1 v1.5 with SHA-256.</summary>
    public static CertificateSignatureAlgorithm RsaPkcs1Sha256 { get; } = CreateRsaPkcs1(KnownOids.Sha256WithRsa);

    /// <summary>Gets RSA PKCS#1 v1.5 with SHA-384.</summary>
    public static CertificateSignatureAlgorithm RsaPkcs1Sha384 { get; } = CreateRsaPkcs1(KnownOids.Sha384WithRsa);

    /// <summary>Gets RSA PKCS#1 v1.5 with SHA-512.</summary>
    public static CertificateSignatureAlgorithm RsaPkcs1Sha512 { get; } = CreateRsaPkcs1(KnownOids.Sha512WithRsa);

    /// <summary>Gets RSA PKCS#1 v1.5 with SHA3-256.</summary>
    public static CertificateSignatureAlgorithm RsaPkcs1Sha3_256 { get; } = CreateRsaPkcs1(KnownOids.Sha3_256WithRsa);

    /// <summary>Gets RSA PKCS#1 v1.5 with SHA3-384.</summary>
    public static CertificateSignatureAlgorithm RsaPkcs1Sha3_384 { get; } = CreateRsaPkcs1(KnownOids.Sha3_384WithRsa);

    /// <summary>Gets RSA PKCS#1 v1.5 with SHA3-512.</summary>
    public static CertificateSignatureAlgorithm RsaPkcs1Sha3_512 { get; } = CreateRsaPkcs1(KnownOids.Sha3_512WithRsa);

    /// <summary>Gets RSASSA-PSS with SHA-256 and a salt of the hash length.</summary>
    public static CertificateSignatureAlgorithm RsaPssSha256 { get; } = CreateRsaPss(KnownOids.Sha256, 32);

    /// <summary>Gets RSASSA-PSS with SHA-384 and a salt of the hash length.</summary>
    public static CertificateSignatureAlgorithm RsaPssSha384 { get; } = CreateRsaPss(KnownOids.Sha384, 48);

    /// <summary>Gets RSASSA-PSS with SHA-512 and a salt of the hash length.</summary>
    public static CertificateSignatureAlgorithm RsaPssSha512 { get; } = CreateRsaPss(KnownOids.Sha512, 64);

    /// <summary>Gets RSASSA-PSS with SHA3-256 and a salt of the hash length.</summary>
    public static CertificateSignatureAlgorithm RsaPssSha3_256 { get; } = CreateRsaPss(KnownOids.Sha3_256, 32);

    /// <summary>Gets RSASSA-PSS with SHA3-384 and a salt of the hash length.</summary>
    public static CertificateSignatureAlgorithm RsaPssSha3_384 { get; } = CreateRsaPss(KnownOids.Sha3_384, 48);

    /// <summary>Gets RSASSA-PSS with SHA3-512 and a salt of the hash length.</summary>
    public static CertificateSignatureAlgorithm RsaPssSha3_512 { get; } = CreateRsaPss(KnownOids.Sha3_512, 64);

    /// <summary>Gets ECDSA with SHA-256.</summary>
    public static CertificateSignatureAlgorithm ECDsaSha256 { get; } = CreateWithoutParameters(KnownOids.ECDsaWithSha256);

    /// <summary>Gets ECDSA with SHA-384.</summary>
    public static CertificateSignatureAlgorithm ECDsaSha384 { get; } = CreateWithoutParameters(KnownOids.ECDsaWithSha384);

    /// <summary>Gets ECDSA with SHA-512.</summary>
    public static CertificateSignatureAlgorithm ECDsaSha512 { get; } = CreateWithoutParameters(KnownOids.ECDsaWithSha512);

    /// <summary>Gets ECDSA with SHA3-256.</summary>
    public static CertificateSignatureAlgorithm ECDsaSha3_256 { get; } = CreateWithoutParameters(KnownOids.ECDsaWithSha3_256);

    /// <summary>Gets ECDSA with SHA3-384.</summary>
    public static CertificateSignatureAlgorithm ECDsaSha3_384 { get; } = CreateWithoutParameters(KnownOids.ECDsaWithSha3_384);

    /// <summary>Gets ECDSA with SHA3-512.</summary>
    public static CertificateSignatureAlgorithm ECDsaSha3_512 { get; } = CreateWithoutParameters(KnownOids.ECDsaWithSha3_512);

    /// <summary>Gets Ed25519.</summary>
    public static CertificateSignatureAlgorithm Ed25519 { get; } = CreateWithoutParameters(KnownOids.Ed25519);

    /// <summary>Gets Ed448.</summary>
    public static CertificateSignatureAlgorithm Ed448 { get; } = CreateWithoutParameters(KnownOids.Ed448);

    /// <summary>
    /// Gets the object identifier in dotted-decimal form.
    /// </summary>
    public string Oid => _oidString ??= _oid.ToString();

    /// <summary>
    /// Gets the DER-encoded <c>AlgorithmIdentifier</c>.
    /// </summary>
    public ReadOnlyMemory<byte> EncodedAlgorithmIdentifier { get; }

    /// <summary>
    /// Gets the hash of the data that is signed, or <c>null</c> if the whole message is signed or the algorithm is not known.
    /// </summary>
    public HashAlgorithmName? HashAlgorithm { get; }

    /// <summary>
    /// Gets the RSA padding, or <c>null</c> if this is not an RSA algorithm.
    /// </summary>
    public RSASignaturePadding? RsaPadding => Scheme switch {
        SignatureScheme.RsaPkcs1 => RSASignaturePadding.Pkcs1,
        SignatureScheme.RsaPss => RSASignaturePadding.Pss,
        _ => null
    };

    internal SignatureScheme Scheme { get; }

    internal int SaltLength { get; }

    /// <summary>
    /// Gets a value indicating whether a key that is limited to this PSS algorithm can sign.
    /// </summary>
    internal bool CanLimitKey =>
        Scheme == SignatureScheme.RsaPss && GetRsaPss(HashAlgorithm!.Value) is { } supported && SaltLength <= supported.SaltLength;

    /// <summary>
    /// Gets the algorithm for an ML-DSA parameter set.
    /// </summary>
    /// <param name="algorithm">The parameter set.</param>
    /// <exception cref="ArgumentNullException"><paramref name="algorithm"/> is <c>null</c>.</exception>
    public static CertificateSignatureAlgorithm ForMLDsa(MLDsaAlgorithm algorithm)
    {
        if (algorithm is null) throw new ArgumentNullException(nameof(algorithm));
        return CreateWithoutParameters(ObjectIdentifier.FromString(PqcKeyOids.ForMLDsa(algorithm.Name)).Content);
    }

    /// <summary>
    /// Gets the algorithm for an SLH-DSA parameter set.
    /// </summary>
    /// <param name="algorithm">The parameter set.</param>
    /// <exception cref="ArgumentNullException"><paramref name="algorithm"/> is <c>null</c>.</exception>
    public static CertificateSignatureAlgorithm ForSlhDsa(SlhDsaAlgorithm algorithm)
    {
        if (algorithm is null) throw new ArgumentNullException(nameof(algorithm));
        return CreateWithoutParameters(ObjectIdentifier.FromString(PqcKeyOids.ForSlhDsa(algorithm.Name)).Content);
    }

    /// <summary>
    /// Decodes an <c>AlgorithmIdentifier</c>. An algorithm that is not known is accepted, but verifies nothing.
    /// </summary>
    /// <param name="algorithmIdentifier">The DER encoding.</param>
    /// <exception cref="CryptographicException">The data is malformed, or has parameters that do not fit the algorithm.</exception>
    public static CertificateSignatureAlgorithm Decode(ReadOnlySpan<byte> algorithmIdentifier)
    {
        try
        {
            return Parse(algorithmIdentifier.ToArray());
        }
        catch (AsnContentException e)
        {
            throw new CryptographicException("The algorithm identifier is malformed.", e);
        }
    }

    /// <inheritdoc/>
    public bool Equals(CertificateSignatureAlgorithm? other) =>
        other is not null && EncodedAlgorithmIdentifier.Span.SequenceEqual(other.EncodedAlgorithmIdentifier.Span);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CertificateSignatureAlgorithm);

    /// <inheritdoc/>
    public override int GetHashCode() => _oid.GetHashCode();

    /// <inheritdoc/>
    public override string ToString() => Oid;

    /// <summary>
    /// Decodes without a copy, and returns <c>null</c> if the data is malformed.
    /// </summary>
    /// <param name="encoded">The DER encoding, which must not change afterwards.</param>
    internal static CertificateSignatureAlgorithm? TryDecode(ReadOnlyMemory<byte> encoded)
    {
        try
        {
            return Parse(encoded);
        }
        catch (AsnContentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Gets the algorithm that a key uses if the caller does not choose one.
    /// </summary>
    /// <param name="key">The public key.</param>
    /// <returns>The algorithm, or <c>null</c> if the key cannot sign or is only supported for verification.</returns>
    internal static CertificateSignatureAlgorithm? GetDefault(CertificatePublicKey key) => key.Algorithm switch {
        _ when key.IsRsa && key.KeySizeBits < CertificatePublicKey.MinRsaSigningBits => null,
        CertificateKeyAlgorithm.Rsa => RsaPkcs1Sha256,
        CertificateKeyAlgorithm.RsaPss => GetRsaPss(key.PssHash ?? HashAlgorithmName.SHA256) is { } pss && pss.Fits(key) ? pss : null,
        CertificateKeyAlgorithm.ECDsa => key.KeySizeBits switch {
            _ when !key.IsNistCurve => null,
            256 => ECDsaSha256,
            384 => ECDsaSha384,
            _ => ECDsaSha512
        },
        CertificateKeyAlgorithm.Ed25519 => Ed25519,
        CertificateKeyAlgorithm.Ed448 => Ed448,
        CertificateKeyAlgorithm.MLDsa or CertificateKeyAlgorithm.SlhDsa => CreateWithoutParameters(key.Oid.Content),
        _ => null
    };

    /// <summary>
    /// Returns whether a signature of this algorithm can come from a key.
    /// </summary>
    /// <param name="key">The public key.</param>
    internal bool Fits(CertificatePublicKey key) => Scheme switch {
        SignatureScheme.RsaPkcs1 => key.Algorithm == CertificateKeyAlgorithm.Rsa,
        // RFC 4055 section 3.3
        SignatureScheme.RsaPss => key.IsRsa && (key.PssHash is null || (key.PssHash == HashAlgorithm && SaltLength >= key.MinPssSaltLength)),
        SignatureScheme.ECDsa => key.Algorithm == CertificateKeyAlgorithm.ECDsa,
        SignatureScheme.Message => _oid.Equals(key.Oid),
        _ => false
    };

    /// <summary>
    /// Returns whether new signatures with a key may use this algorithm.
    /// </summary>
    /// <param name="key">The public key.</param>
    /// <param name="allowLegacy">Whether the caller has opted in to short RSA keys and SHA-1.</param>
    internal bool CanSignWith(CertificatePublicKey key, bool allowLegacy = false) => Fits(key) && (allowLegacy || GetDefault(key) is not null) && Scheme switch {
        SignatureScheme.RsaPkcs1 => Equals(GetRsaPkcs1(HashAlgorithm!.Value, allowLegacy)),
        SignatureScheme.RsaPss => Equals(GetRsaPss(HashAlgorithm!.Value)),
        SignatureScheme.ECDsa => !IsLegacyHash(HashAlgorithm),
        _ => true
    };

    /// <summary>
    /// Returns whether a hash is only accepted for older devices and certificates.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm, or <c>null</c> if the signature algorithm has no choice.</param>
    internal static bool IsLegacyHash(HashAlgorithmName? hashAlgorithm) =>
        hashAlgorithm == HashAlgorithmName.SHA1 || hashAlgorithm == _sha224;

    /// <summary>
    /// Returns the DER-encoded parameters, or nothing if there are none.
    /// </summary>
    internal ReadOnlyMemory<byte> GetParameters()
    {
        new AsnReader(EncodedAlgorithmIdentifier, AsnEncodingRules.DER).ReadAlgorithmIdentifier(out _, out ReadOnlyMemory<byte> parameters);
        return parameters;
    }

    /// <summary>
    /// Reads <c>RSASSA-PSS-params</c> (RFC 4055 section 3.1), which a signature or a key has.
    /// </summary>
    /// <param name="parameters">The DER encoding.</param>
    /// <param name="hash">The hash, which the mask generation function uses too.</param>
    /// <param name="saltLength">The salt length in bytes.</param>
    /// <exception cref="AsnContentException">The parameters are malformed or not supported.</exception>
    internal static void ReadPssParameters(ReadOnlyMemory<byte> parameters, out HashAlgorithmName hash, out int saltLength)
    {
        AsnReader reader = new AsnReader(parameters, AsnEncodingRules.DER).ReadSequence();
        hash = HashAlgorithmName.SHA1;
        saltLength = Sha1Length;

        if (TryReadField(reader, 0) is { } hashReader)
        {
            hash = ReadHash(hashReader);
            hashReader.ThrowIfNotEmpty();
        }

        HashAlgorithmName maskHash = HashAlgorithmName.SHA1;
        if (TryReadField(reader, 1) is { } maskReader)
        {
            ObjectIdentifier mask = maskReader.ReadAlgorithmIdentifier(out _, out ReadOnlyMemory<byte> maskParameters);
            maskReader.ThrowIfNotEmpty();
            if (!mask.Content.SequenceEqual(KnownOids.Mgf1)) throw new AsnContentException("The mask generation function is not supported.");

            var maskHashReader = new AsnReader(maskParameters, AsnEncodingRules.DER);
            maskHash = ReadHash(maskHashReader);
        }

        if (TryReadField(reader, 2) is { } saltReader)
        {
            if (!saltReader.TryReadInt32(out saltLength) || saltLength < 0 || saltLength > CertificatePublicKey.MaxRsaModulusBytes)
                throw new AsnContentException("The salt length is not supported.");

            saltReader.ThrowIfNotEmpty();
        }

        if (TryReadField(reader, 3) is { } trailerReader)
        {
            if (!trailerReader.TryReadInt32(out int trailer) || trailer != 1)
                throw new AsnContentException("The trailer field is not supported.");

            trailerReader.ThrowIfNotEmpty();
        }

        reader.ThrowIfNotEmpty();
        if (hash != maskHash) throw new AsnContentException("The mask generation function has to use the hash of the signature.");
    }

    private static CertificateSignatureAlgorithm? GetRsaPkcs1(HashAlgorithmName hash, bool allowLegacy) => hash.Name switch {
        "SHA1" => allowLegacy ? RsaPkcs1Sha1 : null,
        "SHA256" => RsaPkcs1Sha256,
        "SHA384" => RsaPkcs1Sha384,
        "SHA512" => RsaPkcs1Sha512,
        "SHA3-256" => RsaPkcs1Sha3_256,
        "SHA3-384" => RsaPkcs1Sha3_384,
        "SHA3-512" => RsaPkcs1Sha3_512,
        _ => null
    };

    private static CertificateSignatureAlgorithm? GetRsaPss(HashAlgorithmName hash) => hash.Name switch {
        "SHA256" => RsaPssSha256,
        "SHA384" => RsaPssSha384,
        "SHA512" => RsaPssSha512,
        "SHA3-256" => RsaPssSha3_256,
        "SHA3-384" => RsaPssSha3_384,
        "SHA3-512" => RsaPssSha3_512,
        _ => null
    };

    private static CertificateSignatureAlgorithm Parse(ReadOnlyMemory<byte> encoded)
    {
        var reader = new AsnReader(encoded, AsnEncodingRules.DER);
        ObjectIdentifier oid = reader.ReadAlgorithmIdentifier(out ReadOnlyMemory<byte> value, out ReadOnlyMemory<byte> parameters);
        reader.ThrowIfNotEmpty();

        ReadOnlySpan<byte> content = oid.Content;
        if (GetRsaPkcs1Hash(content) is { } rsaHash)
        {
            CheckNullOrAbsent(parameters);
            return new CertificateSignatureAlgorithm(oid, value, SignatureScheme.RsaPkcs1, rsaHash);
        }

        if (content.SequenceEqual(KnownOids.RsaPss))
        {
            if (parameters.IsEmpty) throw new AsnContentException("The RSASSA-PSS parameters are missing.");

            ReadPssParameters(parameters, out HashAlgorithmName pssHash, out int saltLength);
            return new CertificateSignatureAlgorithm(oid, value, SignatureScheme.RsaPss, pssHash, saltLength);
        }

        HashAlgorithmName? ecdsaHash = GetECDsaHash(content);
        bool signsMessage = content.SequenceEqual(KnownOids.Ed25519)
            || content.SequenceEqual(KnownOids.Ed448)
            || PqcOids.GetMLDsa(content) is not null
            || PqcOids.GetSlhDsa(content) is not null;
        if (ecdsaHash is null && !signsMessage)
            return new CertificateSignatureAlgorithm(oid, value, SignatureScheme.Unknown, null);

        if (!parameters.IsEmpty) throw new AsnContentException("The algorithm must not have parameters.");
        return new CertificateSignatureAlgorithm(
            oid, value, signsMessage ? SignatureScheme.Message : SignatureScheme.ECDsa, ecdsaHash);
    }

    private static AsnReader? TryReadField(AsnReader reader, int tagNumber)
    {
        var tag = new Asn1Tag(TagClass.ContextSpecific, tagNumber, isConstructed: true);
        return reader.IsNext(tag) ? reader.ReadSequence(tag) : null;
    }

    private static HashAlgorithmName ReadHash(AsnReader reader)
    {
        ReadOnlySpan<byte> content = reader.ReadAlgorithmIdentifier(out _, out ReadOnlyMemory<byte> parameters).Content;
        CheckNullOrAbsent(parameters);

        if (content.SequenceEqual(KnownOids.Sha256)) return HashAlgorithmName.SHA256;
        if (content.SequenceEqual(KnownOids.Sha384)) return HashAlgorithmName.SHA384;
        if (content.SequenceEqual(KnownOids.Sha512)) return HashAlgorithmName.SHA512;
        if (content.SequenceEqual(KnownOids.Sha3_256)) return _sha3_256;
        if (content.SequenceEqual(KnownOids.Sha3_384)) return _sha3_384;
        if (content.SequenceEqual(KnownOids.Sha3_512)) return _sha3_512;
        if (content.SequenceEqual(KnownOids.Sha224)) return _sha224;
        if (content.SequenceEqual(KnownOids.Sha1)) return HashAlgorithmName.SHA1;
        throw new AsnContentException("The hash algorithm is not supported.");
    }

    private static void CheckNullOrAbsent(ReadOnlyMemory<byte> parameters)
    {
        if (!parameters.IsEmpty && !parameters.Span.SequenceEqual(X509DerEncoding.Null))
            throw new AsnContentException("The algorithm parameters have to be NULL or absent.");
    }

    private static HashAlgorithmName? GetRsaPkcs1Hash(ReadOnlySpan<byte> oid)
    {
        if (oid.SequenceEqual(KnownOids.Sha256WithRsa)) return HashAlgorithmName.SHA256;
        if (oid.SequenceEqual(KnownOids.Sha384WithRsa)) return HashAlgorithmName.SHA384;
        if (oid.SequenceEqual(KnownOids.Sha512WithRsa)) return HashAlgorithmName.SHA512;
        if (oid.SequenceEqual(KnownOids.Sha3_256WithRsa)) return _sha3_256;
        if (oid.SequenceEqual(KnownOids.Sha3_384WithRsa)) return _sha3_384;
        if (oid.SequenceEqual(KnownOids.Sha3_512WithRsa)) return _sha3_512;
        if (oid.SequenceEqual(KnownOids.Sha224WithRsa)) return _sha224;
        if (oid.SequenceEqual(KnownOids.Sha1WithRsa)) return HashAlgorithmName.SHA1;
        return null;
    }

    private static HashAlgorithmName? GetECDsaHash(ReadOnlySpan<byte> oid)
    {
        if (oid.SequenceEqual(KnownOids.ECDsaWithSha256)) return HashAlgorithmName.SHA256;
        if (oid.SequenceEqual(KnownOids.ECDsaWithSha384)) return HashAlgorithmName.SHA384;
        if (oid.SequenceEqual(KnownOids.ECDsaWithSha512)) return HashAlgorithmName.SHA512;
        if (oid.SequenceEqual(KnownOids.ECDsaWithSha3_256)) return _sha3_256;
        if (oid.SequenceEqual(KnownOids.ECDsaWithSha3_384)) return _sha3_384;
        if (oid.SequenceEqual(KnownOids.ECDsaWithSha3_512)) return _sha3_512;
        if (oid.SequenceEqual(KnownOids.ECDsaWithSha224)) return _sha224;
        if (oid.SequenceEqual(KnownOids.ECDsaWithSha1)) return HashAlgorithmName.SHA1;
        return null;
    }

    private static CertificateSignatureAlgorithm CreateWithoutParameters(ReadOnlySpan<byte> oid) => Create(oid, default);

    private static CertificateSignatureAlgorithm CreateRsaPkcs1(ReadOnlySpan<byte> oid) => Create(oid, X509DerEncoding.Null);

    private static CertificateSignatureAlgorithm CreateRsaPss(ReadOnlySpan<byte> hashOid, int saltLength)
    {
        // Without NULL, as RFC 4055 section 2.1 prefers.
        byte[] hash = X509DerEncoding.EncodeAlgorithmIdentifier(hashOid, default);
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0))) writer.WriteEncodedValue(hash);
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 1)))
                writer.WriteEncodedValue(X509DerEncoding.EncodeAlgorithmIdentifier(KnownOids.Mgf1, hash));
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 2))) writer.WriteInteger(saltLength);
        }

        return Create(KnownOids.RsaPss, writer.Encode());
    }

    private static CertificateSignatureAlgorithm Create(ReadOnlySpan<byte> oid, ReadOnlySpan<byte> parameters) =>
        Parse(X509DerEncoding.EncodeAlgorithmIdentifier(oid, parameters));
}

/// <summary>
/// How the signature of an algorithm is computed.
/// </summary>
internal enum SignatureScheme
{
    /// <summary>Not known.</summary>
    Unknown,

    /// <summary>RSASSA-PKCS1-v1_5.</summary>
    RsaPkcs1,

    /// <summary>RSASSA-PSS.</summary>
    RsaPss,

    /// <summary>ECDSA.</summary>
    ECDsa,

    /// <summary>The whole message is signed, and the algorithm is the one of the key.</summary>
    Message
}

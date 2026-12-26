// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using CryptoHives.Foundation.Security.Cryptography.Dsa;
using System;

/// <summary>
/// An Ed25519 or Ed448 key.
/// </summary>
internal sealed class EdDsaCertificateKey : CertificateKey
{
    private readonly byte[] _seed;

    private EdDsaCertificateKey(CertificatePublicKey publicKey, ReadOnlySpan<byte> seed) : base(publicKey) => _seed = seed.ToArray();

    /// <inheritdoc/>
    public override bool CanSign => true;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm? DefaultSignatureAlgorithm => CertificateSignatureAlgorithm.GetDefault(PublicKey);

    private protected override bool ChecksSignatures => true;

    /// <summary>
    /// Creates an Ed25519 key.
    /// </summary>
    /// <param name="seed">The private key.</param>
    public static EdDsaCertificateKey FromEd25519Seed(ReadOnlySpan<byte> seed)
    {
        if (seed.Length != Ed25519.PrivateKeySizeInBytes)
            throw new ArgumentException($"An Ed25519 seed has {Ed25519.PrivateKeySizeInBytes} bytes.", nameof(seed));

        byte[] publicKey = new byte[Ed25519.PublicKeySizeInBytes];
        EdDsaCore.DerivePublicKey(EdwardsCurve.Ed25519, seed, publicKey);
        return new EdDsaCertificateKey(CertificatePublicKey.Create(KnownOids.Ed25519, default, publicKey), seed);
    }

    /// <summary>
    /// Creates an Ed448 key.
    /// </summary>
    /// <param name="seed">The private key.</param>
    public static EdDsaCertificateKey FromEd448Seed(ReadOnlySpan<byte> seed)
    {
        if (seed.Length != Ed448.PrivateKeySizeInBytes)
            throw new ArgumentException($"An Ed448 seed has {Ed448.PrivateKeySizeInBytes} bytes.", nameof(seed));

        byte[] publicKey = new byte[Ed448.PublicKeySizeInBytes];
        EdDsaCore.DerivePublicKey(EdwardsCurve.Ed448, seed, publicKey);
        return new EdDsaCertificateKey(CertificatePublicKey.Create(KnownOids.Ed448, default, publicKey), seed);
    }

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm)
    {
        EdwardsCurve curve = PublicKey.Algorithm == CertificateKeyAlgorithm.Ed25519 ? EdwardsCurve.Ed25519 : EdwardsCurve.Ed448;
        byte[] signature = new byte[2 * curve.EncodedSize];
        EdDsaCore.Sign(curve, _seed, PublicKey.KeyBits.Span, default, data, signature);
        return signature;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing) => CryptographicOperations.ZeroMemory(_seed);

    private protected override byte[] EncodePkcs8() => CertificateKeyFormat.WriteEdDsa(PublicKey.Algorithm, _seed);
}

/// <summary>
/// An ML-DSA key.
/// </summary>
internal sealed class MLDsaCertificateKey : CertificateKey
{
    private readonly MLDsa _key;
    private readonly bool _ownsKey;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="ownsKey">Whether to dispose the key.</param>
    public MLDsaCertificateKey(MLDsa key, bool ownsKey = false) : base(CertificatePublicKey.Decode(key.ExportSubjectPublicKeyInfo()))
    {
        if (!key.HasPrivateKey) throw new ArgumentException("The key has no private part.", nameof(key));
        _key = key;
        _ownsKey = ownsKey;
    }

    /// <inheritdoc/>
    public override bool CanSign => true;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm? DefaultSignatureAlgorithm => CertificateSignatureAlgorithm.GetDefault(PublicKey);

    private protected override bool ChecksSignatures => true;

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm) => _key.SignData(data);

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (_ownsKey) _key.Dispose();
    }

    private protected override byte[] EncodePkcs8() => _key.ExportPkcs8PrivateKey();
}

/// <summary>
/// An SLH-DSA key.
/// </summary>
internal sealed class SlhDsaCertificateKey : CertificateKey
{
    private readonly SlhDsa _key;
    private readonly bool _ownsKey;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="ownsKey">Whether to dispose the key.</param>
    public SlhDsaCertificateKey(SlhDsa key, bool ownsKey = false) : base(CertificatePublicKey.Decode(key.ExportSubjectPublicKeyInfo()))
    {
        if (!key.HasPrivateKey) throw new ArgumentException("The key has no private part.", nameof(key));
        _key = key;
        _ownsKey = ownsKey;
    }

    /// <inheritdoc/>
    public override bool CanSign => true;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm? DefaultSignatureAlgorithm => CertificateSignatureAlgorithm.GetDefault(PublicKey);

    private protected override bool ChecksSignatures => true;

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm) => _key.SignData(data);

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (_ownsKey) _key.Dispose();
    }

    private protected override byte[] EncodePkcs8() => _key.ExportPkcs8PrivateKey();
}

/// <summary>
/// An ML-KEM, X25519 or X448 key, which cannot sign.
/// </summary>
internal sealed class KeyEstablishmentCertificateKey : CertificateKey
{
    private readonly Func<byte[]> _exportPkcs8;
    private readonly IDisposable? _ownedKey;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="subjectPublicKeyInfo">The encoded public key.</param>
    /// <param name="exportPkcs8">Exports the private key.</param>
    /// <param name="ownedKey">The key to dispose with this instance, or <c>null</c>.</param>
    public KeyEstablishmentCertificateKey(byte[] subjectPublicKeyInfo, Func<byte[]> exportPkcs8, IDisposable? ownedKey)
        : base(CertificatePublicKey.Decode(subjectPublicKeyInfo))
    {
        _exportPkcs8 = exportPkcs8;
        _ownedKey = ownedKey;
    }

    /// <inheritdoc/>
    public override bool CanSign => false;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm? DefaultSignatureAlgorithm => null;

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm) =>
        throw new InvalidOperationException($"The {PublicKey.Algorithm} key cannot sign.");

    /// <inheritdoc/>
    protected override void Dispose(bool disposing) => _ownedKey?.Dispose();

    private protected override byte[] EncodePkcs8() => _exportPkcs8();
}

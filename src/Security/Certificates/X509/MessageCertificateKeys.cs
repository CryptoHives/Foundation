// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC;
using CryptoHives.Foundation.Security.Cryptography.Dsa;
using CryptoHives.Foundation.Security.Cryptography.Kem;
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
        if (seed.Length != Ed25519.SeedSize)
            throw new ArgumentException($"An Ed25519 seed has {Ed25519.SeedSize} bytes.", nameof(seed));

        byte[] publicKey = new byte[Ed25519.PublicKeySize];
        Ed25519.PublicKeyFromSeed(seed, publicKey);
        return new EdDsaCertificateKey(CertificatePublicKey.Create(KnownOids.Ed25519, default, publicKey), seed);
    }

    /// <summary>
    /// Creates an Ed448 key.
    /// </summary>
    /// <param name="seed">The private key.</param>
    public static EdDsaCertificateKey FromEd448Seed(ReadOnlySpan<byte> seed)
    {
        if (seed.Length != Ed448.SeedSize)
            throw new ArgumentException($"An Ed448 seed has {Ed448.SeedSize} bytes.", nameof(seed));

        byte[] publicKey = new byte[Ed448.PublicKeySize];
        Ed448.PublicKeyFromSeed(seed, publicKey);
        return new EdDsaCertificateKey(CertificatePublicKey.Create(KnownOids.Ed448, default, publicKey), seed);
    }

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm) =>
        PublicKey.Algorithm == CertificateKeyAlgorithm.Ed25519 ? Ed25519.Sign(_seed, data) : Ed448.Sign(_seed, data);

    /// <inheritdoc/>
    protected override void Dispose(bool disposing) => CryptographicOperations.ZeroMemory(_seed);
}

/// <summary>
/// An ML-DSA key of the caller.
/// </summary>
internal sealed class MLDsaCertificateKey : CertificateKey
{
    private readonly MLDsa _key;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="key">The key, which is not disposed.</param>
    public MLDsaCertificateKey(MLDsa key) : base(CertificatePublicKey.Decode(key.ExportSubjectPublicKeyInfo()))
    {
        if (!key.HasPrivateKey) throw new ArgumentException("The key has no private part.", nameof(key));
        _key = key;
    }

    /// <inheritdoc/>
    public override bool CanSign => true;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm? DefaultSignatureAlgorithm => CertificateSignatureAlgorithm.GetDefault(PublicKey);

    private protected override bool ChecksSignatures => true;

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm) => _key.SignData(data);
}

/// <summary>
/// An SLH-DSA key of the caller.
/// </summary>
internal sealed class SlhDsaCertificateKey : CertificateKey
{
    private readonly SlhDsa _key;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="key">The key, which is not disposed.</param>
    public SlhDsaCertificateKey(SlhDsa key) : base(CertificatePublicKey.Decode(key.ExportSubjectPublicKeyInfo()))
    {
        if (!key.HasPrivateKey) throw new ArgumentException("The key has no private part.", nameof(key));
        _key = key;
    }

    /// <inheritdoc/>
    public override bool CanSign => true;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm? DefaultSignatureAlgorithm => CertificateSignatureAlgorithm.GetDefault(PublicKey);

    private protected override bool ChecksSignatures => true;

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm) => _key.SignData(data);
}

/// <summary>
/// An ML-KEM key of the caller, which cannot sign.
/// </summary>
internal sealed class MLKemCertificateKey : CertificateKey
{
    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="key">The key, of which only the public part is read.</param>
    public MLKemCertificateKey(MLKem key) : base(CertificatePublicKey.Decode(key.ExportSubjectPublicKeyInfo()))
    {
    }

    /// <inheritdoc/>
    public override bool CanSign => false;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm? DefaultSignatureAlgorithm => null;

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm) =>
        throw new InvalidOperationException("An ML-KEM key cannot sign.");
}

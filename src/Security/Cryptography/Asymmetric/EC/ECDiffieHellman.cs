// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462 && !NETSTANDARD2_0
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using Bcl = System.Security.Cryptography;

/// <summary>
/// A fully managed ECDH implementation that inherits from <see cref="Bcl.ECDiffieHellman"/>
/// for drop-in compatibility with the .NET BCL cryptography API.
/// </summary>
/// <remarks>
/// <para>
/// A new key is generated on first use, unless a key is imported before. Supports the NIST and Brainpool curves and
/// secp256k1, but no explicit curve parameters.
/// </para>
/// <para>
/// <see cref="Bcl.ECDiffieHellman.DeriveKeyTls(Bcl.ECDiffieHellmanPublicKey, byte[], byte[])"/>, the key derivation of TLS 1.1 and
/// older, is not supported.
/// </para>
/// </remarks>
public sealed class ECDiffieHellman : Bcl.ECDiffieHellman
{
    private readonly ECManagedKey _key;

    private ECDiffieHellman(ECCurve curve)
    {
        _key = new ECManagedKey(curve);
        LegalKeySizesValue = ECManagedKey.LegalKeySizes;
        KeySizeValue = _key.Curve.FieldBits;
    }

    /// <summary>
    /// Creates an <see cref="ECDiffieHellman"/> with P-256.
    /// </summary>
    /// <returns>The new instance.</returns>
    public static new ECDiffieHellman Create() => new(ECCurve.NamedCurves.nistP256);

    /// <summary>
    /// Creates an <see cref="ECDiffieHellman"/> with the specified curve.
    /// </summary>
    /// <param name="curve">The elliptic curve to use.</param>
    /// <returns>The new instance.</returns>
    /// <exception cref="Bcl.CryptographicException">The curve is not supported.</exception>
    public static ECDiffieHellman Create(ECCurve curve) => new(curve);

    /// <summary>
    /// Creates an <see cref="ECDiffieHellman"/> with a copy of the specified key.
    /// </summary>
    /// <param name="parameters">The key.</param>
    /// <returns>The new instance.</returns>
    /// <exception cref="Bcl.CryptographicException">The curve is not supported, or the key is not valid.</exception>
    public static ECDiffieHellman Create(ECParameters parameters)
    {
        var key = new ECDiffieHellman(parameters.Curve);
        key.ImportParameters(parameters);
        return key;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A different size discards the current key and selects the NIST curve of that size.
    /// </remarks>
    public override int KeySize
    {
        get => base.KeySize;
        set
        {
            if (value == KeySizeValue) return;

            base.KeySize = value;
            _key.Reset(value);
        }
    }

    /// <inheritdoc />
    public override Bcl.ECParameters ExportParameters(bool includePrivateParameters) => _key.Export(includePrivateParameters);

    /// <inheritdoc />
    public override void ImportParameters(Bcl.ECParameters parameters)
    {
        _key.Import(parameters);
        KeySizeValue = _key.Curve.FieldBits;
    }

    /// <inheritdoc />
    public override void GenerateKey(Bcl.ECCurve curve)
    {
        _key.Generate(curve);
        KeySizeValue = _key.Curve.FieldBits;
    }

    /// <inheritdoc />
    public override Bcl.ECDiffieHellmanPublicKey PublicKey => new ManagedPublicKey(_key.Export(includePrivateKey: false));

    /// <inheritdoc />
    public override byte[] DeriveKeyMaterial(Bcl.ECDiffieHellmanPublicKey otherPartyPublicKey) =>
        DeriveKeyFromHash(otherPartyPublicKey, HashAlgorithmName.SHA256, null, null);

    /// <inheritdoc />
    public override byte[] DeriveKeyFromHash(
        Bcl.ECDiffieHellmanPublicKey otherPartyPublicKey,
        Bcl.HashAlgorithmName hashAlgorithm,
        byte[]? secretPrepend,
        byte[]? secretAppend)
    {
        byte[] secret = DeriveRawSecretAgreement(otherPartyPublicKey);
        using var secretBuffer = new SecretBuffer<byte>(secret);
        byte[] data = Concat(secretPrepend, secret, secretAppend);
        using var dataBuffer = new SecretBuffer<byte>(data);

        return CryptoHelper.HashData(hashAlgorithm, data);
    }

    /// <inheritdoc />
    public override byte[] DeriveKeyFromHmac(
        Bcl.ECDiffieHellmanPublicKey otherPartyPublicKey,
        Bcl.HashAlgorithmName hashAlgorithm,
        byte[]? hmacKey,
        byte[]? secretPrepend,
        byte[]? secretAppend)
    {
        byte[] secret = DeriveRawSecretAgreement(otherPartyPublicKey);
        using var secretBuffer = new SecretBuffer<byte>(secret);
        byte[] data = Concat(secretPrepend, secret, secretAppend);
        using var dataBuffer = new SecretBuffer<byte>(data);

        // Without a key, the in-box types use the secret as the key.
        return CryptoHelper.HmacCompute(hashAlgorithm, hmacKey ?? secret, data);
    }

    /// <summary>
    /// Derives the raw shared secret from the private key and the other party's public key.
    /// </summary>
    /// <param name="otherPartyPublicKey">The other party's public key.</param>
    /// <returns>The shared secret X coordinate (big-endian bytes).</returns>
    /// <exception cref="ArgumentException">The keys have different curves.</exception>
    /// <exception cref="Bcl.CryptographicException">The public key is not a point on the curve, or there is no private key.</exception>
#if NET8_0_OR_GREATER
    public override byte[] DeriveRawSecretAgreement(Bcl.ECDiffieHellmanPublicKey otherPartyPublicKey)
#else
    public byte[] DeriveRawSecretAgreement(Bcl.ECDiffieHellmanPublicKey otherPartyPublicKey)
#endif
    {
        if (otherPartyPublicKey is null) throw new ArgumentNullException(nameof(otherPartyPublicKey));

        return DeriveRawSecretAgreement(otherPartyPublicKey.ExportParameters());
    }

    /// <summary>
    /// Derives the raw shared secret from the private key and the other party's public key.
    /// </summary>
    /// <param name="otherPartyPublicKey">The other party's public key parameters.</param>
    /// <returns>The shared secret X coordinate (big-endian bytes).</returns>
    /// <exception cref="ArgumentException">The keys have different curves.</exception>
    /// <exception cref="Bcl.CryptographicException">The public key is not a point on the curve, or there is no private key.</exception>
    public byte[] DeriveRawSecretAgreement(ECParameters otherPartyPublicKey)
    {
        byte[] privateKey = _key.PrivateKey;
        if (!ReferenceEquals(ECManagedKey.ResolveCurve(otherPartyPublicKey.Curve), _key.Curve))
            throw new ArgumentException("The keys have different curves.", nameof(otherPartyPublicKey));

        return ECMath.DeriveSharedSecret(_key.Curve, privateKey, otherPartyPublicKey.Q.X, otherPartyPublicKey.Q.Y);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing) _key.Dispose();

        base.Dispose(disposing);
    }

    private static byte[] Concat(byte[]? prepend, byte[] secret, byte[]? append)
    {
        int prependLength = prepend?.Length ?? 0;
        byte[] result = new byte[prependLength + secret.Length + (append?.Length ?? 0)];
        prepend?.CopyTo(result, 0);
        secret.CopyTo(result, prependLength);
        append?.CopyTo(result, prependLength + secret.Length);
        return result;
    }

    private sealed class ManagedPublicKey : Bcl.ECDiffieHellmanPublicKey
    {
        private readonly ECParameters _parameters;

#if NET8_0_OR_GREATER
        public ManagedPublicKey(ECParameters parameters) => _parameters = parameters;
#else
        public ManagedPublicKey(ECParameters parameters) : base([]) => _parameters = parameters;

        public override byte[] ToByteArray() => throw new NotSupportedException("Use ExportParameters instead.");
#endif

        public override Bcl.ECParameters ExportParameters() => new() {
            Curve = _parameters.Curve,
            Q = new Bcl.ECPoint { X = (byte[])_parameters.Q.X!.Clone(), Y = (byte[])_parameters.Q.Y!.Clone() }
        };
    }
}
#endif

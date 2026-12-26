// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462 && !NETSTANDARD2_0
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using Bcl = System.Security.Cryptography;

/// <summary>
/// A fully managed ECDSA implementation that inherits from <see cref="Bcl.ECDsa"/>
/// for drop-in compatibility with the .NET BCL cryptography API.
/// </summary>
/// <remarks>
/// <para>
/// Unlike the default <see cref="Bcl.ECDsa.Create()"/> which delegates to the OS, this implementation is fully managed and
/// works identically across all platforms. A new key is generated on first use, unless a key is imported before.
/// </para>
/// <para>
/// Supports the NIST and Brainpool curves and secp256k1, but no explicit curve parameters.
/// Uses RFC 6979 deterministic nonce generation for signing.
/// </para>
/// </remarks>
public sealed class ECDsa : Bcl.ECDsa
{
    private readonly ECManagedKey _key;

    private ECDsa(ECCurve curve)
    {
        _key = new ECManagedKey(curve);
        LegalKeySizesValue = ECManagedKey.LegalKeySizes;
        KeySizeValue = _key.Curve.FieldBits;
    }

    /// <summary>
    /// Creates an <see cref="ECDsa"/> with P-256.
    /// </summary>
    /// <returns>The new instance.</returns>
    public static new ECDsa Create() => new(ECCurve.NamedCurves.nistP256);

    /// <summary>
    /// Creates an <see cref="ECDsa"/> with the specified curve.
    /// </summary>
    /// <param name="curve">The elliptic curve to use.</param>
    /// <returns>The new instance.</returns>
    /// <exception cref="Bcl.CryptographicException">The curve is not supported.</exception>
    public static ECDsa Create(ECCurve curve) => new(curve);

    /// <summary>
    /// Creates an <see cref="ECDsa"/> with a copy of the specified key.
    /// </summary>
    /// <param name="parameters">The key.</param>
    /// <returns>The new instance.</returns>
    /// <exception cref="Bcl.CryptographicException">The curve is not supported, or the key is not valid.</exception>
    public static ECDsa Create(ECParameters parameters)
    {
        var key = new ECDsa(parameters.Curve);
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
    public override byte[] SignHash(byte[] hash)
    {
        if (hash is null) throw new ArgumentNullException(nameof(hash));

        byte[] privateKey = _key.PrivateKey;
        HashAlgorithmName nonceHash = _key.Curve.FieldBits switch {
            <= 256 => HashAlgorithmName.SHA256,
            <= 384 => HashAlgorithmName.SHA384,
            _ => HashAlgorithmName.SHA512
        };

        var (r, s) = ECDsaCore.Sign(hash, privateKey, _key.Curve, nonceHash);

        byte[] signature = new byte[r.Length + s.Length];
        r.CopyTo(signature, 0);
        s.CopyTo(signature, r.Length);
        return signature;
    }

    /// <inheritdoc />
    public override bool VerifyHash(byte[] hash, byte[] signature)
    {
        if (hash is null) throw new ArgumentNullException(nameof(hash));
        if (signature is null) throw new ArgumentNullException(nameof(signature));

        ECPoint publicKey = _key.PublicKey;
        int fieldSize = _key.Curve.FieldSize;
        if (signature.Length != fieldSize * 2) return false;

        return ECDsaCore.Verify(
            hash, signature.AsSpan(0, fieldSize), signature.AsSpan(fieldSize), publicKey.X, publicKey.Y, _key.Curve);
    }

    /// <inheritdoc />
    protected override byte[] HashData(byte[] data, int offset, int count, Bcl.HashAlgorithmName hashAlgorithm) =>
        CryptoHelper.HashData(hashAlgorithm, data.AsSpan(offset, count));

    /// <inheritdoc />
    protected override byte[] HashData(System.IO.Stream data, Bcl.HashAlgorithmName hashAlgorithm) =>
        CryptoHelper.HashData(hashAlgorithm, data);

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing) _key.Dispose();

        base.Dispose(disposing);
    }
}
#endif

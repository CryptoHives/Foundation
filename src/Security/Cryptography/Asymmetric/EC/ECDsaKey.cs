// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using System.Security.Cryptography;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;

/// <summary>
/// A fully managed, cross-platform ECDSA implementation.
/// </summary>
/// <remarks>
/// <para>
/// Delegates to <see cref="ECDsaCore"/> for signature generation and verification,
/// and to <see cref="ECMath"/> for elliptic curve arithmetic.
/// </para>
/// <para>
/// Key generation uses <see cref="RandomNumberGenerator"/> to produce a random scalar d
/// in [1, n-1], then computes the public key Q = d · G via <see cref="ECMath.ScalarMulBase"/>.
/// </para>
/// <para>
/// Supported curves: nistP256, nistP384, nistP521, secp256k1,
/// brainpoolP256r1, brainpoolP384r1, brainpoolP512r1, and their OID forms.
/// </para>
/// </remarks>
internal sealed class ECDsaKey : IDisposable
{
    private WeierstrassCurve? _curve;
    private byte[]? _privateKey;
    private byte[]? _publicKeyX;
    private byte[]? _publicKeyY;

    /// <summary>
    /// Gets the curve name (e.g., "P-256").
    /// </summary>
    public string CurveName => _curve?.Name ?? string.Empty;

    /// <summary>
    /// Gets the key size in bits.
    /// </summary>
    public int KeySizeBits => _curve?.FieldBits ?? 0;

    /// <summary>
    /// Gets a value indicating whether this instance contains a private key.
    /// </summary>
    public bool HasPrivateKey => _privateKey is not null;

    /// <summary>
    /// Initializes a new <see cref="ECDsaKey"/> with no key.
    /// </summary>
    public ECDsaKey()
    {
    }

    /// <summary>
    /// Initializes a new <see cref="ECDsaKey"/> and generates a key pair for the specified curve.
    /// </summary>
    /// <param name="curveName">The curve name or OID (e.g., "nistP256").</param>
    /// <exception cref="CryptographicException">The curve is not supported.</exception>
    public ECDsaKey(string curveName)
    {
        GenerateKey(curveName);
    }

    /// <summary>
    /// Imports a full key pair (private and public).
    /// </summary>
    /// <param name="privateKey">The private key scalar d (big-endian).</param>
    /// <param name="publicKeyX">The public key X coordinate (big-endian).</param>
    /// <param name="publicKeyY">The public key Y coordinate (big-endian).</param>
    /// <param name="curveName">The curve name or OID.</param>
    /// <exception cref="System.Security.Cryptography.CryptographicException">
    /// The curve is not supported, a value is out of range, or the keys do not belong together.
    /// </exception>
    public void ImportKey(byte[] privateKey, byte[] publicKeyX, byte[] publicKeyY, string curveName)
    {
        if (privateKey is null) throw new ArgumentNullException(nameof(privateKey));
        if (publicKeyX is null) throw new ArgumentNullException(nameof(publicKeyX));
        if (publicKeyY is null) throw new ArgumentNullException(nameof(publicKeyY));
        if (curveName is null) throw new ArgumentNullException(nameof(curveName));

        Import(privateKey, publicKeyX, publicKeyY, curveName);
    }

    /// <summary>
    /// Imports a public key only.
    /// </summary>
    /// <param name="publicKeyX">The public key X coordinate (big-endian).</param>
    /// <param name="publicKeyY">The public key Y coordinate (big-endian).</param>
    /// <param name="curveName">The curve name or OID.</param>
    /// <exception cref="System.Security.Cryptography.CryptographicException">
    /// The curve is not supported, or the public key is not a point on the curve.
    /// </exception>
    public void ImportPublicKey(byte[] publicKeyX, byte[] publicKeyY, string curveName)
    {
        if (publicKeyX is null) throw new ArgumentNullException(nameof(publicKeyX));
        if (publicKeyY is null) throw new ArgumentNullException(nameof(publicKeyY));
        if (curveName is null) throw new ArgumentNullException(nameof(curveName));

        Import(null, publicKeyX, publicKeyY, curveName);
    }

    /// <summary>
    /// Exports the public key coordinates.
    /// </summary>
    /// <returns>A tuple of the X and Y coordinates as big-endian byte arrays.</returns>
    /// <exception cref="CryptographicException">No key has been imported.</exception>
    public (byte[] x, byte[] y) ExportPublicKey()
    {
        if (_publicKeyX is null || _publicKeyY is null)
            throw new CryptographicException("No key imported.");
        return ((byte[])_publicKeyX.Clone(), (byte[])_publicKeyY.Clone());
    }

    /// <summary>
    /// Exports the private key scalar, or <c>null</c> if no private key is available.
    /// </summary>
    /// <returns>The private key d as a big-endian byte array, or <c>null</c>.</returns>
    public byte[]? ExportPrivateKey() =>
        _privateKey is not null ? (byte[])_privateKey.Clone() : null;

    /// <summary>
    /// Signs a hash using ECDSA.
    /// </summary>
    /// <param name="hash">The hash value to sign.</param>
    /// <returns>The signature in IEEE P1363 format (r || s).</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">No private key is available.</exception>
    public byte[] SignHash(ReadOnlySpan<byte> hash)
    {
        if (_privateKey is null) throw new CryptographicException("Private key required for signing.");
        if (_curve is null) throw new CryptographicException("No key imported.");

        HashAlgorithmName hashAlg = GetDefaultHashAlgorithm(_curve);
        var (r, s) = ECDsaCore.Sign(hash, _privateKey, _curve, hashAlg);

        int fs = _curve.FieldSize;
        byte[] signature = new byte[fs * 2];
        PadCopyTo(r, signature.AsSpan(0, fs));
        PadCopyTo(s, signature.AsSpan(fs, fs));
        return signature;
    }

    /// <summary>
    /// Verifies an ECDSA signature against a hash.
    /// </summary>
    /// <param name="hash">The hash value to verify.</param>
    /// <param name="signature">The signature in IEEE P1363 format (r || s).</param>
    /// <returns><c>true</c> if the signature is valid; otherwise, <c>false</c>.</returns>
    public bool VerifyHash(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature)
    {
        if (_publicKeyX is null || _publicKeyY is null || _curve is null)
        {
            throw new CryptographicException("No key imported.");
        }

        int fs = _curve.FieldSize;
        if (signature.Length != fs * 2)
        {
            return false;
        }

        return ECDsaCore.Verify(
            hash,
            signature[..fs],
            signature[fs..],
            _publicKeyX,
            _publicKeyY,
            _curve);
    }

    /// <inheritdoc />
    public void Dispose() => ErasePrivateKey();

    /// <summary>
    /// Resolves a curve name or OID to a <see cref="WeierstrassCurve"/> instance.
    /// </summary>
    /// <param name="curveName">The curve name or OID.</param>
    /// <returns>The resolved curve.</returns>
    /// <exception cref="CryptographicException">The curve is not supported.</exception>
    internal static WeierstrassCurve ResolveCurve(string curveName) => curveName switch {
        "nistP256" or "P-256" or "secp256r1" or "prime256v1" or "ECDSA_P256"
            or "1.2.840.10045.3.1.7" => WeierstrassCurve.P256,
        "nistP384" or "P-384" or "secp384r1" or "ECDSA_P384"
            or "1.3.132.0.34" => WeierstrassCurve.P384,
        "nistP521" or "P-521" or "secp521r1" or "ECDSA_P521"
            or "1.3.132.0.35" => WeierstrassCurve.P521,
        "secp256k1" or "secP256k1"
            or "1.3.132.0.10" => WeierstrassCurve.Secp256k1,
        "brainpoolP256r1"
            or "1.3.36.3.3.2.8.1.1.7" => WeierstrassCurve.BrainpoolP256r1,
        "brainpoolP384r1"
            or "1.3.36.3.3.2.8.1.1.11" => WeierstrassCurve.BrainpoolP384r1,
        "brainpoolP512r1"
            or "1.3.36.3.3.2.8.1.1.13" => WeierstrassCurve.BrainpoolP512r1,
        _ => throw new CryptographicException($"Unsupported curve: {curveName}")
    };

    private void GenerateKey(string curveName)
    {
        var curve = ResolveCurve(curveName);
        ErasePrivateKey();
        (_privateKey, _publicKeyX, _publicKeyY) = ECMath.GenerateKeyPair(curve);
        _curve = curve;
    }

    private void Import(byte[]? privateKey, byte[] publicKeyX, byte[] publicKeyY, string curveName)
    {
        // A key that is not valid must leave the current key in place.
        WeierstrassCurve curve = ResolveCurve(curveName);
        var (d, x, y) = ECMath.ImportKey(curve, privateKey, publicKeyX, publicKeyY);
        ErasePrivateKey();
        (_curve, _privateKey, _publicKeyX, _publicKeyY) = (curve, d, x, y);
    }

    private void ErasePrivateKey()
    {
        if (_privateKey is not null) CryptographicOperations.ZeroMemory(_privateKey);
        _privateKey = null;
    }

    private static HashAlgorithmName GetDefaultHashAlgorithm(WeierstrassCurve curve)
    {
        return curve.FieldBits switch {
            <= 256 => HashAlgorithmName.SHA256,
            <= 384 => HashAlgorithmName.SHA384,
            _ => HashAlgorithmName.SHA512
        };
    }

    private static void PadCopyTo(byte[] src, Span<byte> dst)
    {
        if (src.Length >= dst.Length)
        {
            src.AsSpan(src.Length - dst.Length).CopyTo(dst);
        }
        else
        {
            dst.Clear();
            src.CopyTo(dst[(dst.Length - src.Length)..]);
        }
    }
}

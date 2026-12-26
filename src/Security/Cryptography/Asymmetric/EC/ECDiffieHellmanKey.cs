// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using System.Security.Cryptography;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;

/// <summary>
/// A fully managed, cross-platform ECDH implementation.
/// </summary>
/// <remarks>
/// <para>
/// Delegates to <see cref="ECMath"/> for elliptic curve arithmetic.
/// Key generation uses <see cref="Rng.RandomNumberGenerator"/> to produce a random scalar d
/// in [1, n-1], then computes the public key Q = d · G via <see cref="ECMath.ScalarMulBase"/>.
/// </para>
/// <para>
/// The shared secret is the X coordinate of the point S = d · Q, where d is the local
/// private key and Q is the remote public key.
/// </para>
/// </remarks>
internal sealed class ECDiffieHellmanKey : IDisposable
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
    /// Initializes a new <see cref="ECDiffieHellmanKey"/> with no key.
    /// </summary>
    public ECDiffieHellmanKey()
    {
    }

    /// <summary>
    /// Generates a new ephemeral key pair for the specified curve.
    /// </summary>
    /// <param name="curveName">The curve name or OID (e.g., "nistP256").</param>
    public void GenerateKeyPair(string curveName)
    {
        if (curveName is null) throw new ArgumentNullException(nameof(curveName));

        var curve = ECDsaKey.ResolveCurve(curveName);
        ErasePrivateKey();
        (_privateKey, _publicKeyX, _publicKeyY) = ECMath.GenerateKeyPair(curve);
        _curve = curve;
    }

    /// <summary>
    /// Exports the public key coordinates.
    /// </summary>
    /// <returns>A tuple of the X and Y coordinates as big-endian byte arrays.</returns>
    /// <exception cref="CryptographicException">No key has been generated.</exception>
    public (byte[] x, byte[] y) ExportPublicKey()
    {
        if (_publicKeyX is null || _publicKeyY is null)
            throw new CryptographicException("No key generated.");
        return ((byte[])_publicKeyX.Clone(), (byte[])_publicKeyY.Clone());
    }

    /// <summary>
    /// Derives the raw shared secret from the local private key and the other party's public key.
    /// </summary>
    /// <param name="otherPublicKeyX">The other party's public key X coordinate (big-endian).</param>
    /// <param name="otherPublicKeyY">The other party's public key Y coordinate (big-endian).</param>
    /// <returns>The shared secret X coordinate as big-endian bytes.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">
    /// No private key is available, or the public key is not on the curve.
    /// </exception>
    public byte[] DeriveSharedSecret(byte[] otherPublicKeyX, byte[] otherPublicKeyY)
    {
        if (otherPublicKeyX is null) throw new ArgumentNullException(nameof(otherPublicKeyX));
        if (otherPublicKeyY is null) throw new ArgumentNullException(nameof(otherPublicKeyY));
        if (_privateKey is null || _curve is null)
            throw new CryptographicException("Private key required.");

        return ECMath.DeriveSharedSecret(_curve, _privateKey, otherPublicKeyX, otherPublicKeyY);
    }

    /// <inheritdoc />
    public void Dispose() => ErasePrivateKey();

    private void ErasePrivateKey()
    {
        if (_privateKey is not null) CryptographicOperations.ZeroMemory(_privateKey);
        _privateKey = null;
    }
}

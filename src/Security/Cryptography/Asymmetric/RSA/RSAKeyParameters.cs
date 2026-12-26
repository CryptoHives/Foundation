// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using System.Security.Cryptography;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;

/// <summary>
/// Represents an RSA key pair containing both public and private key components.
/// </summary>
/// <remarks>
/// <para>
/// All parameters are stored as big-endian byte arrays, consistent with standard
/// RSA key encoding formats (PKCS#1, PKCS#8, X.509 SPKI).
/// </para>
/// <para>
/// Private keys include the CRT (Chinese Remainder Theorem) parameters
/// <see cref="Dp"/>, <see cref="Dq"/>, and <see cref="QInv"/> for efficient
/// decryption and signing.
/// </para>
/// <para>
/// The arrays are not copied, and <see cref="Dispose"/> erases the private ones.
/// </para>
/// </remarks>
internal sealed class RSAKeyParameters : IDisposable
{
    /// <summary>
    /// The largest modulus in bytes. The arithmetic takes its buffers from the stack, so the size of a key from
    /// an untrusted source needs a limit.
    /// </summary>
    internal const int MaxModulusBytes = 2048;

    private bool _disposed;

    /// <summary>
    /// Gets the RSA modulus n = p · q.
    /// </summary>
    public byte[] Modulus { get; }

    /// <summary>
    /// Gets the public exponent e (typically 65537).
    /// </summary>
    public byte[] PublicExponent { get; }

    /// <summary>
    /// Gets the private exponent d, or <c>null</c> for public-only keys.
    /// </summary>
    public byte[]? PrivateExponent { get; }

    /// <summary>
    /// Gets the first prime factor p, or <c>null</c> for public-only keys.
    /// </summary>
    public byte[]? P { get; }

    /// <summary>
    /// Gets the second prime factor q, or <c>null</c> for public-only keys.
    /// </summary>
    public byte[]? Q { get; }

    /// <summary>
    /// Gets the CRT exponent dp = d mod (p-1), or <c>null</c> for public-only keys.
    /// </summary>
    public byte[]? Dp { get; }

    /// <summary>
    /// Gets the CRT exponent dq = d mod (q-1), or <c>null</c> for public-only keys.
    /// </summary>
    public byte[]? Dq { get; }

    /// <summary>
    /// Gets the CRT coefficient qInv = q⁻¹ mod p, or <c>null</c> for public-only keys.
    /// </summary>
    public byte[]? QInv { get; }

    /// <summary>
    /// Gets a value indicating whether this key contains private key material.
    /// </summary>
    public bool HasPrivateKey => PrivateExponent is not null;

    /// <summary>
    /// Gets the key size in bits (the bit length of the modulus).
    /// </summary>
    public int KeySizeBits => RSAPss.GetBitLength(Modulus);

    /// <summary>
    /// Initializes a new <see cref="RSAKeyParameters"/> with public key components only.
    /// </summary>
    /// <param name="modulus">The RSA modulus n (big-endian).</param>
    /// <param name="publicExponent">The public exponent e (big-endian).</param>
    /// <exception cref="ArgumentNullException">A parameter is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The modulus is empty or longer than 16384 bits, or the exponent is longer than the modulus.</exception>
    public RSAKeyParameters(byte[] modulus, byte[] publicExponent)
    {
        if (modulus is null) throw new ArgumentNullException(nameof(modulus));
        if (publicExponent is null) throw new ArgumentNullException(nameof(publicExponent));
        if (modulus.Length is 0 or > MaxModulusBytes) throw new CryptographicException("The size of the RSA modulus is not supported.");
        CheckLength(publicExponent, modulus);

        Modulus = modulus;
        PublicExponent = publicExponent;
    }

    /// <summary>
    /// Initializes a new <see cref="RSAKeyParameters"/> with full private key components.
    /// </summary>
    /// <param name="modulus">The RSA modulus n (big-endian).</param>
    /// <param name="publicExponent">The public exponent e (big-endian).</param>
    /// <param name="privateExponent">The private exponent d (big-endian).</param>
    /// <param name="p">The first prime factor (big-endian).</param>
    /// <param name="q">The second prime factor (big-endian).</param>
    /// <param name="dp">The CRT exponent dp (big-endian).</param>
    /// <param name="dq">The CRT exponent dq (big-endian).</param>
    /// <param name="qInv">The CRT coefficient qInv (big-endian).</param>
    /// <exception cref="ArgumentNullException">A parameter is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The modulus is empty or longer than 16384 bits, or another parameter is longer than the modulus.</exception>
    public RSAKeyParameters(
        byte[] modulus,
        byte[] publicExponent,
        byte[] privateExponent,
        byte[] p,
        byte[] q,
        byte[] dp,
        byte[] dq,
        byte[] qInv) : this(modulus, publicExponent)
    {
        if (privateExponent is null) throw new ArgumentNullException(nameof(privateExponent));
        if (p is null) throw new ArgumentNullException(nameof(p));
        if (q is null) throw new ArgumentNullException(nameof(q));
        if (dp is null) throw new ArgumentNullException(nameof(dp));
        if (dq is null) throw new ArgumentNullException(nameof(dq));
        if (qInv is null) throw new ArgumentNullException(nameof(qInv));
        CheckLength(privateExponent, modulus);
        CheckLength(p, modulus);
        CheckLength(q, modulus);
        CheckLength(dp, modulus);
        CheckLength(dq, modulus);
        CheckLength(qInv, modulus);

        PrivateExponent = privateExponent;
        P = p;
        Q = q;
        Dp = dp;
        Dq = dq;
        QInv = qInv;
    }

    /// <summary>
    /// Creates a public-only copy of this key, stripping private components.
    /// </summary>
    /// <returns>A new <see cref="RSAKeyParameters"/> containing only the modulus and public exponent.</returns>
    public RSAKeyParameters ToPublicKey() => new(
        (byte[])Modulus.Clone(),
        (byte[])PublicExponent.Clone());

    /// <summary>
    /// Creates a copy of this key that does not share its arrays.
    /// </summary>
    internal RSAKeyParameters Copy() => !HasPrivateKey ? ToPublicKey() : new(
        (byte[])Modulus.Clone(),
        (byte[])PublicExponent.Clone(),
        (byte[])PrivateExponent!.Clone(),
        (byte[])P!.Clone(),
        (byte[])Q!.Clone(),
        (byte[])Dp!.Clone(),
        (byte[])Dq!.Clone(),
        (byte[])QInv!.Clone());

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (PrivateExponent is not null) CryptographicOperations.ZeroMemory(PrivateExponent);
        if (P is not null) CryptographicOperations.ZeroMemory(P);
        if (Q is not null) CryptographicOperations.ZeroMemory(Q);
        if (Dp is not null) CryptographicOperations.ZeroMemory(Dp);
        if (Dq is not null) CryptographicOperations.ZeroMemory(Dq);
        if (QInv is not null) CryptographicOperations.ZeroMemory(QInv);
    }

    private static void CheckLength(byte[] value, byte[] modulus)
    {
        if (value.Length > modulus.Length) throw new CryptographicException("An RSA parameter is longer than the modulus.");
    }
}

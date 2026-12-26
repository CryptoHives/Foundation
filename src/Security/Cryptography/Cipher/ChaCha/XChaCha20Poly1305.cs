// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Cipher;

using System;
using System.Runtime.CompilerServices;
using OS = System.Security.Cryptography;

/// <summary>
/// XChaCha20-Poly1305 authenticated encryption with extended nonce.
/// </summary>
/// <remarks>
/// <para>
/// XChaCha20-Poly1305 extends ChaCha20-Poly1305 with a 192-bit (24-byte) nonce,
/// providing better resistance to nonce misuse. It uses HChaCha20 to derive a subkey
/// from the key and first 16 bytes of the nonce, then uses standard ChaCha20-Poly1305
/// with the subkey and remaining 8 bytes of the nonce.
/// </para>
/// <para>
/// <b>Specification:</b> draft-irtf-cfrg-xchacha-03
/// </para>
/// <para>
/// <b>Security properties:</b>
/// <list type="bullet">
///   <item><description>256-bit security level</description></item>
///   <item><description>192-bit nonce (safe for random nonces)</description></item>
///   <item><description>128-bit authentication tag</description></item>
///   <item><description>Resistant to timing attacks</description></item>
/// </list>
/// </para>
/// <para>
/// <b>Nonce generation:</b> The 24-byte nonce can be randomly generated for each
/// message. The probability of collision is negligible (2^-32 after 2^80 messages).
/// </para>
/// <para>
/// <b>Example usage:</b>
/// <code>
/// using var aead = XChaCha20Poly1305.Create(key);
///
/// // Generate random 24-byte nonce
/// byte[] nonce = new byte[24];
/// RandomNumberGenerator.Fill(nonce);
///
/// // Encrypt with associated data
/// byte[] ciphertext = aead.Encrypt(nonce, plaintext, associatedData);
///
/// // Decrypt and verify
/// byte[] plaintext = aead.Decrypt(nonce, ciphertext, associatedData);
/// </code>
/// </para>
/// </remarks>
public sealed class XChaCha20Poly1305 : IAeadCipher
{
    /// <summary>
    /// Key size in bytes (256 bits).
    /// </summary>
    public const int KeySizeBytesConst = 32;

    /// <summary>
    /// Nonce size in bytes (192 bits = 24 bytes).
    /// </summary>
    public const int NonceSizeBytesConst = 24;

    /// <summary>
    /// Tag size in bytes (128 bits).
    /// </summary>
    public const int TagSizeBytesConst = 16;

    private readonly byte[] _key;
    private ChaChaCore _chaChaCore;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="XChaCha20Poly1305"/> class.
    /// </summary>
    /// <param name="key">The 32-byte key.</param>
    public XChaCha20Poly1305(byte[] key) : this(ChaCha20.ChaCha20Default, key)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="XChaCha20Poly1305"/> class with forced SIMD support.
    /// </summary>
    /// <param name="simdSupport">The SIMD instruction set to use.</param>
    /// <param name="key">The 32-byte key.</param>
    internal XChaCha20Poly1305(SimdSupport simdSupport, byte[] key)
    {
        if (key == null) throw new ArgumentNullException(nameof(key));
        if (key.Length != KeySizeBytesConst) throw new ArgumentException($"Key must be {KeySizeBytesConst} bytes.", nameof(key));

        _chaChaCore = new ChaChaCore(simdSupport);
        _key = new byte[KeySizeBytesConst];
        Buffer.BlockCopy(key, 0, _key, 0, KeySizeBytesConst);
    }

    /// <inheritdoc/>
    public string AlgorithmName => "XChaCha20-Poly1305";

    /// <inheritdoc/>
    public int KeySizeBytes => KeySizeBytesConst;

    /// <inheritdoc/>
    public int NonceSizeBytes => NonceSizeBytesConst;

    /// <inheritdoc/>
    public int TagSizeBytes => TagSizeBytesConst;

    /// <summary>
    /// Gets the SIMD instruction sets supported by XChaCha20-Poly1305 on the current platform.
    /// </summary>
    internal static SimdSupport SimdSupport => ChaChaCore.SimdSupport;

    /// <summary>
    /// Creates a new XChaCha20-Poly1305 instance.
    /// </summary>
    /// <param name="key">The 32-byte key.</param>
    /// <returns>A new XChaCha20-Poly1305 instance.</returns>
    public static XChaCha20Poly1305 Create(byte[] key) => new(key);

    /// <summary>
    /// Creates a new XChaCha20-Poly1305 instance with forced SIMD support.
    /// </summary>
    /// <param name="simdSupport">The SIMD instruction set to use.</param>
    /// <param name="key">The 32-byte key.</param>
    /// <returns>A new XChaCha20-Poly1305 instance.</returns>
    internal static XChaCha20Poly1305 Create(SimdSupport simdSupport, byte[] key) => new(simdSupport, key);

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    [SkipLocalsInit]
    public void Encrypt(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> plaintext,
        Span<byte> ciphertext,
        Span<byte> tag,
        ReadOnlySpan<byte> associatedData = default)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(XChaCha20Poly1305));
        if (nonce.Length != NonceSizeBytesConst)
            throw new ArgumentException($"Nonce must be {NonceSizeBytesConst} bytes.", nameof(nonce));
        if (ciphertext.Length < plaintext.Length)
            throw new ArgumentException("Ciphertext buffer too small.", nameof(ciphertext));
        if (tag.Length < TagSizeBytesConst)
            throw new ArgumentException($"Tag buffer must be at least {TagSizeBytesConst} bytes.", nameof(tag));

        // Derive subkey using HChaCha20
        Span<byte> subkey = stackalloc byte[ChaChaCore.KeySizeBytes];
        ChaChaCore.HChaCha20(_key, nonce.Slice(0, ChaChaCore.HNonceSizeBytes), subkey);

        // Construct ChaCha20 nonce: 4 zero bytes + last 8 bytes of XChaCha20 nonce
        Span<byte> chacha20Nonce = stackalloc byte[ChaChaCore.NonceSizeBytes];
        chacha20Nonce.Clear();
        nonce.Slice(ChaChaCore.HNonceSizeBytes, 8).CopyTo(chacha20Nonce.Slice(4));

        // Generate Poly1305 key using first ChaCha20 block (counter = 0)
        Span<byte> poly1305Key = stackalloc byte[ChaChaCore.BlockSizeBytes];
        _chaChaCore.Block(subkey, chacha20Nonce, 0, poly1305Key);

        // Encrypt plaintext with ChaCha20 (starting from counter = 1)
        _chaChaCore.Transform(subkey, chacha20Nonce, 1, plaintext, ciphertext);

        // Compute Poly1305 MAC over AAD and ciphertext
        Poly1305Core.ComputeAeadTag(poly1305Key.Slice(0, Poly1305Core.KeySizeBytes),
            associatedData, ciphertext.Slice(0, plaintext.Length), tag);

        CryptographicOperations.ZeroMemory(poly1305Key);
        CryptographicOperations.ZeroMemory(subkey);
    }

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    [SkipLocalsInit]
    public bool Decrypt(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> ciphertext,
        ReadOnlySpan<byte> tag,
        Span<byte> plaintext,
        ReadOnlySpan<byte> associatedData = default)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(XChaCha20Poly1305));
        if (nonce.Length != NonceSizeBytesConst)
            throw new ArgumentException($"Nonce must be {NonceSizeBytesConst} bytes.", nameof(nonce));
        if (tag.Length != TagSizeBytesConst)
            throw new ArgumentException($"Tag must be {TagSizeBytesConst} bytes.", nameof(tag));
        if (plaintext.Length < ciphertext.Length)
            throw new ArgumentException("Plaintext buffer too small.", nameof(plaintext));

        // Derive subkey using HChaCha20
        Span<byte> subkey = stackalloc byte[ChaChaCore.KeySizeBytes];
        ChaChaCore.HChaCha20(_key, nonce.Slice(0, ChaChaCore.HNonceSizeBytes), subkey);

        // Construct ChaCha20 nonce: 4 zero bytes + last 8 bytes of XChaCha20 nonce
        Span<byte> chacha20Nonce = stackalloc byte[ChaChaCore.NonceSizeBytes];
        chacha20Nonce.Clear();
        nonce.Slice(ChaChaCore.HNonceSizeBytes, 8).CopyTo(chacha20Nonce.Slice(4));

        // Generate Poly1305 key using first ChaCha20 block (counter = 0)
        Span<byte> poly1305Key = stackalloc byte[ChaChaCore.BlockSizeBytes];
        _chaChaCore.Block(subkey, chacha20Nonce, 0, poly1305Key);

        // Verify Poly1305 MAC
        Span<byte> computedTag = stackalloc byte[TagSizeBytesConst];
        Poly1305Core.ComputeAeadTag(poly1305Key.Slice(0, Poly1305Core.KeySizeBytes),
                                     associatedData, ciphertext, computedTag);
        CryptographicOperations.ZeroMemory(poly1305Key);

        // Constant-time comparison
        bool authentic = CryptographicOperations.FixedTimeEquals(tag, computedTag);
        CryptographicOperations.ZeroMemory(computedTag);
        if (!authentic)
        {
            CryptographicOperations.ZeroMemory(subkey);
            plaintext.Clear();
            return false;
        }

        // Decrypt ciphertext with ChaCha20 (starting from counter = 1)
        _chaChaCore.Transform(subkey, chacha20Nonce, 1, ciphertext, plaintext);
        CryptographicOperations.ZeroMemory(subkey);
        return true;
    }

    /// <inheritdoc/>
    public byte[] Encrypt(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> plaintext,
        ReadOnlySpan<byte> associatedData = default)
    {
        byte[] result = new byte[plaintext.Length + TagSizeBytesConst];
        Encrypt(nonce, plaintext, result.AsSpan(0, plaintext.Length),
            result.AsSpan(plaintext.Length, TagSizeBytesConst), associatedData);
        return result;
    }

    /// <inheritdoc/>
    public byte[] Decrypt(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> ciphertextWithTag,
        ReadOnlySpan<byte> associatedData = default)
    {
        if (ciphertextWithTag.Length < TagSizeBytesConst)
            throw new OS.CryptographicException("Ciphertext too short.");

        int ciphertextLength = ciphertextWithTag.Length - TagSizeBytesConst;
        byte[] plaintext = new byte[ciphertextLength];

        if (!Decrypt(nonce, ciphertextWithTag.Slice(0, ciphertextLength),
            ciphertextWithTag.Slice(ciphertextLength, TagSizeBytesConst),
            plaintext, associatedData))
        {
            throw new OS.CryptographicException("Authentication tag mismatch.");
        }

        return plaintext;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            CryptographicOperations.ZeroMemory(_key);
            _disposed = true;
        }
    }
}

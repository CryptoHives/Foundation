// SPDX-FileCopyrightText: 2025 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Cipher;

using System;
using System.Runtime.CompilerServices;
using OS = System.Security.Cryptography;

/// <summary>
/// ChaCha20-Poly1305 authenticated encryption as specified in RFC 8439.
/// </summary>
/// <remarks>
/// <para>
/// ChaCha20-Poly1305 is an AEAD construction that combines ChaCha20 stream cipher
/// with Poly1305 message authentication code. It is widely used in TLS 1.3,
/// WireGuard, and other modern protocols.
/// </para>
/// <para>
/// <b>Security properties:</b>
/// <list type="bullet">
///   <item><description>256-bit security level</description></item>
///   <item><description>128-bit authentication tag</description></item>
///   <item><description>Resistant to timing attacks</description></item>
///   <item><description>High performance on all platforms</description></item>
/// </list>
/// </para>
/// <para>
/// <b>Important:</b> Never reuse a (key, nonce) pair. Each encryption must use
/// a unique 96-bit (12-byte) nonce.
/// </para>
/// <para>
/// <b>Example usage:</b>
/// <code>
/// using var aead = ChaCha20Poly1305.Create(key);
///
/// // Encrypt with associated data
/// byte[] ciphertext = aead.Encrypt(nonce, plaintext, associatedData);
///
/// // Decrypt and verify
/// byte[] plaintext = aead.Decrypt(nonce, ciphertext, associatedData);
/// </code>
/// </para>
/// </remarks>
public sealed class ChaCha20Poly1305 : IAeadCipher
{
    private const int KeySizeBits = 256;
    private const int NonceSizeBits = 96;
    private const int TagSizeBits = 128;

    /// <summary>
    /// Key size in bytes (256 bits).
    /// </summary>
    public const int KeySizeBytesConst = KeySizeBits / 8;

    /// <summary>
    /// Nonce size in bytes (96 bits).
    /// </summary>
    public const int NonceSizeBytesConst = NonceSizeBits / 8;

    /// <summary>
    /// Tag size in bytes (128 bits).
    /// </summary>
    public const int TagSizeBytesConst = TagSizeBits / 8;

    private readonly byte[] _key;
    private ChaChaCore _chaChaCore;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChaCha20Poly1305"/> class.
    /// </summary>
    /// <param name="key">The 32-byte key.</param>
    public ChaCha20Poly1305(byte[] key) : this(ChaCha20.ChaCha20Default, key)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChaCha20Poly1305"/> class with forced SIMD support.
    /// </summary>
    /// <param name="simdSupport">The SIMD instruction set to use.</param>
    /// <param name="key">The 32-byte key.</param>
    internal ChaCha20Poly1305(SimdSupport simdSupport, byte[] key)
    {
        if (key == null)
            throw new ArgumentNullException(nameof(key));
        if (key.Length != KeySizeBytesConst)
            throw new ArgumentException($"Key must be {KeySizeBytesConst} bytes.", nameof(key));

        _chaChaCore = new ChaChaCore(simdSupport);
        _key = new byte[KeySizeBytesConst];
        Buffer.BlockCopy(key, 0, _key, 0, KeySizeBytesConst);
    }

    /// <inheritdoc/>
    public string AlgorithmName => "ChaCha20-Poly1305";

    /// <inheritdoc/>
    public int KeySizeBytes => KeySizeBytesConst;

    /// <inheritdoc/>
    public int NonceSizeBytes => NonceSizeBytesConst;

    /// <inheritdoc/>
    public int TagSizeBytes => TagSizeBytesConst;

    /// <summary>
    /// Gets the SIMD instruction sets supported by ChaCha20-Poly1305 on the current platform.
    /// </summary>
    internal static SimdSupport SimdSupport => ChaChaCore.SimdSupport;

    /// <summary>
    /// Creates a new ChaCha20-Poly1305 instance.
    /// </summary>
    /// <param name="key">The 32-byte key.</param>
    /// <returns>A new ChaCha20-Poly1305 instance.</returns>
    public static ChaCha20Poly1305 Create(byte[] key) => new(key);

    /// <summary>
    /// Creates a new ChaCha20-Poly1305 instance with forced SIMD support.
    /// </summary>
    /// <param name="simdSupport">The SIMD instruction set to use.</param>
    /// <param name="key">The 32-byte key.</param>
    /// <returns>A new ChaCha20-Poly1305 instance.</returns>
    internal static ChaCha20Poly1305 Create(SimdSupport simdSupport, byte[] key) => new(simdSupport, key);

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    [SkipLocalsInit]
    public void Encrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext,
                        Span<byte> ciphertext, Span<byte> tag,
                        ReadOnlySpan<byte> associatedData = default)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(ChaCha20Poly1305));
        if (nonce.Length != NonceSizeBytesConst)
            throw new ArgumentException($"Nonce must be {NonceSizeBytesConst} bytes.", nameof(nonce));
        if (ciphertext.Length < plaintext.Length)
            throw new ArgumentException("Ciphertext buffer too small.", nameof(ciphertext));
        if (tag.Length < TagSizeBytesConst)
            throw new ArgumentException($"Tag buffer must be at least {TagSizeBytesConst} bytes.", nameof(tag));

        // Generate Poly1305 key using ChaCha20 with counter = 0
        Span<byte> polyKey = stackalloc byte[ChaChaCore.BlockSizeBytes];
        _chaChaCore.Block(_key, nonce, 0, polyKey);

        // Encrypt plaintext using ChaCha20 with counter = 1
        _chaChaCore.Transform(_key, nonce, 1, plaintext, ciphertext);

        // Compute Poly1305 tag over (AAD || pad || ciphertext || pad || lengths)
        Poly1305Core.ComputeAeadTag(polyKey.Slice(0, Poly1305Core.KeySizeBytes), associatedData,
                                     ciphertext.Slice(0, plaintext.Length), tag);
        CryptographicOperations.ZeroMemory(polyKey);
    }

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    [SkipLocalsInit]
    public bool Decrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertext,
                        ReadOnlySpan<byte> tag, Span<byte> plaintext,
                        ReadOnlySpan<byte> associatedData = default)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(ChaCha20Poly1305));
        if (nonce.Length != NonceSizeBytesConst)
            throw new ArgumentException($"Nonce must be {NonceSizeBytesConst} bytes.", nameof(nonce));
        if (tag.Length != TagSizeBytesConst)
            throw new ArgumentException($"Tag must be {TagSizeBytesConst} bytes.", nameof(tag));
        if (plaintext.Length < ciphertext.Length)
            throw new ArgumentException("Plaintext buffer too small.", nameof(plaintext));

        // Generate Poly1305 key
        Span<byte> polyKey = stackalloc byte[ChaChaCore.BlockSizeBytes];
        _chaChaCore.Block(_key, nonce, 0, polyKey);

        // Compute expected tag
        Span<byte> expectedTag = stackalloc byte[TagSizeBytesConst];
        Poly1305Core.ComputeAeadTag(polyKey.Slice(0, Poly1305Core.KeySizeBytes), associatedData, ciphertext, expectedTag);
        CryptographicOperations.ZeroMemory(polyKey);

        // Verify tag in constant time
        bool authentic = CryptographicOperations.FixedTimeEquals(tag, expectedTag);
        CryptographicOperations.ZeroMemory(expectedTag);
        if (!authentic)
        {
            plaintext.Slice(0, ciphertext.Length).Clear();
            return false;
        }

        // Decrypt ciphertext
        _chaChaCore.Transform(_key, nonce, 1, ciphertext, plaintext);

        return true;
    }

    /// <inheritdoc/>
    public byte[] Encrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext,
                          ReadOnlySpan<byte> associatedData = default)
    {
        byte[] result = new byte[plaintext.Length + TagSizeBytesConst];
        Span<byte> ciphertext = result.AsSpan(0, plaintext.Length);
        Span<byte> tag = result.AsSpan(plaintext.Length, TagSizeBytesConst);

        Encrypt(nonce, plaintext, ciphertext, tag, associatedData);

        return result;
    }

    /// <inheritdoc/>
    public byte[] Decrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertextWithTag,
                          ReadOnlySpan<byte> associatedData = default)
    {
        if (ciphertextWithTag.Length < TagSizeBytesConst)
            throw new OS.CryptographicException("Ciphertext too short.");

        int ciphertextLength = ciphertextWithTag.Length - TagSizeBytesConst;
        ReadOnlySpan<byte> ciphertext = ciphertextWithTag.Slice(0, ciphertextLength);
        ReadOnlySpan<byte> tag = ciphertextWithTag.Slice(ciphertextLength, TagSizeBytesConst);

        byte[] plaintext = new byte[ciphertextLength];

        if (!Decrypt(nonce, ciphertext, tag, plaintext, associatedData))
        {
            throw new OS.CryptographicException("Authentication failed.");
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

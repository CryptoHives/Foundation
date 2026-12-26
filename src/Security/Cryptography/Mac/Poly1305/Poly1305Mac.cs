// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Mac;

using CryptoHives.Foundation.Security.Cryptography.Cipher;
using System;

/// <summary>
/// Computes the Poly1305 message authentication code as defined in RFC 8439.
/// </summary>
/// <remarks>
/// <para>
/// Poly1305 is a high-speed, one-time authenticator designed by Daniel J. Bernstein.
/// It takes a 32-byte one-time key and a message to produce a 16-byte tag.
/// </para>
/// <para>
/// <b>Important:</b> The key must be unique for every message. Reusing a key across
/// multiple messages completely compromises authenticity. In practice, the key is
/// typically derived from a session key and nonce (e.g., by ChaCha20-Poly1305).
/// </para>
/// <para>
/// This class provides a streaming <see cref="IMac"/> interface for incremental
/// hashing. For stack-only, zero-allocation usage, see <see cref="Poly1305Core"/>.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// byte[] key = new byte[32]; // 32-byte one-time key
/// byte[] data = Encoding.UTF8.GetBytes("Hello, World!");
///
/// using var mac = Poly1305Mac.Create(key);
/// mac.Update(data);
/// byte[] tag = new byte[16];
/// mac.Finalize(tag);
/// </code>
/// </example>
public sealed class Poly1305Mac : IMac
{
    /// <summary>
    /// The MAC output size in bytes.
    /// </summary>
    public const int TagSizeBytes = Poly1305Core.TagSizeBytes;

    /// <summary>
    /// The required key size in bytes.
    /// </summary>
    public const int KeySizeBytes = Poly1305Core.KeySizeBytes;

    private const int BlockSize = Poly1305Core.BlockSize;

    private MacState _state;
    private readonly byte[] _buffer;
    private int _bufferLength;
    private bool _finalized;
    private bool _disposed;

    private struct MacState
    {
#if NET8_0_OR_GREATER
        // Donna-64 state
        public ulong H0, H1, H2;
        public ulong R0, R1, R2, S1, S2;
        public ulong PadLo, PadHi;
#else
        // Donna-32 state
        public uint H0, H1, H2, H3, H4;
        public uint R0, R1, R2, R3, R4;
        public uint S1, S2, S3, S4;
        public uint Pad0, Pad1, Pad2, Pad3;
#endif
    }

    /// <inheritdoc/>
    public string AlgorithmName => "Poly1305";

    /// <inheritdoc/>
    public int MacSize => TagSizeBytes;

    /// <summary>
    /// Initializes a new instance of the <see cref="Poly1305Mac"/> class.
    /// </summary>
    /// <param name="key">The 32-byte one-time key.</param>
    /// <exception cref="ArgumentException">The key is not 32 bytes.</exception>
    public Poly1305Mac(byte[] key) : this(key.AsSpan())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Poly1305Mac"/> class.
    /// </summary>
    /// <param name="key">The 32-byte one-time key.</param>
    /// <exception cref="ArgumentException">The key is not 32 bytes.</exception>
    public Poly1305Mac(ReadOnlySpan<byte> key)
    {
        if (key.Length != KeySizeBytes)
            throw new ArgumentException($"Key must be {KeySizeBytes} bytes.", nameof(key));

#if NET8_0_OR_GREATER
        _state.H0 = _state.H1 = _state.H2 = 0;
        Poly1305Core.LoadKey64(key, out _state.R0, out _state.R1, out _state.R2, out _state.S1, out _state.S2, out _state.PadLo, out _state.PadHi);
#else
        _state.H0 = _state.H1 = _state.H2 = _state.H3 = _state.H4 = 0;
        Poly1305Core.LoadKey32(key,
            out _state.R0, out _state.R1, out _state.R2, out _state.R3, out _state.R4,
            out _state.S1, out _state.S2, out _state.S3, out _state.S4,
            out _state.Pad0, out _state.Pad1, out _state.Pad2, out _state.Pad3);
#endif

        _buffer = new byte[BlockSize];
        _bufferLength = 0;
    }

    /// <summary>
    /// Creates a new instance of the <see cref="Poly1305Mac"/> class.
    /// </summary>
    /// <param name="key">The 32-byte one-time key.</param>
    /// <returns>A new Poly1305 MAC instance.</returns>
    public static Poly1305Mac Create(byte[] key) => new(key);

    /// <summary>
    /// Creates a new instance of the <see cref="Poly1305Mac"/> class.
    /// </summary>
    /// <param name="key">The 32-byte one-time key.</param>
    /// <returns>A new Poly1305 MAC instance.</returns>
    public static Poly1305Mac Create(ReadOnlySpan<byte> key) => new(key);

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    public void Update(ReadOnlySpan<byte> input)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(Poly1305Mac));
        if (_finalized) throw new InvalidOperationException("Cannot update after finalization. Call Reset() first.");

        int offset = 0;

        // Fill the buffer if we have partial data
        if (_bufferLength > 0)
        {
            int needed = BlockSize - _bufferLength;
            if (input.Length < needed)
            {
                input.CopyTo(_buffer.AsSpan(_bufferLength));
                _bufferLength += input.Length;
                return;
            }

            input.Slice(0, needed).CopyTo(_buffer.AsSpan(_bufferLength));
            ProcessFullBlock(_buffer);
            _bufferLength = 0;
            offset = needed;
        }

        // Process full blocks directly from input
#if NET8_0_OR_GREATER
        // The accumulator stays in locals across the loop: field-held, it takes a store and a
        // reload on the critical path of every block.
        ulong h0 = _state.H0, h1 = _state.H1, h2 = _state.H2;
        while (offset + BlockSize <= input.Length)
        {
            Poly1305Core.AddFullBlock64(input.Slice(offset, BlockSize), ref h0, ref h1, ref h2);
            Poly1305Core.MulReduce64(ref h0, ref h1, ref h2, _state.R0, _state.R1, _state.R2, _state.S1, _state.S2);
            offset += BlockSize;
        }

        _state.H0 = h0; _state.H1 = h1; _state.H2 = h2;
#else
        while (offset + BlockSize <= input.Length)
        {
            ProcessFullBlock(input.Slice(offset, BlockSize));
            offset += BlockSize;
        }
#endif

        // Buffer remaining data
        int remaining = input.Length - offset;
        if (remaining > 0)
        {
            input.Slice(offset, remaining).CopyTo(_buffer.AsSpan(0));
            _bufferLength = remaining;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    public void Finalize(Span<byte> destination)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(Poly1305Mac));
        if (destination.Length < TagSizeBytes) throw new ArgumentException("Destination buffer is too small.", nameof(destination));
        if (_finalized) throw new InvalidOperationException("Already finalized. Call Reset() first.");

#if NET8_0_OR_GREATER
        ulong h0 = _state.H0, h1 = _state.H1, h2 = _state.H2;
#endif

        // Process remaining buffered data as a partial block
        if (_bufferLength > 0)
        {
#if NET8_0_OR_GREATER
            Poly1305Core.AddPartialBlock64(_buffer.AsSpan(0, _bufferLength), ref h0, ref h1, ref h2);
            Poly1305Core.MulReduce64(ref h0, ref h1, ref h2, _state.R0, _state.R1, _state.R2, _state.S1, _state.S2);
#else
            Poly1305Core.ProcessPartialBlock32(_buffer.AsSpan(0, _bufferLength),
                ref _state.H0, ref _state.H1, ref _state.H2, ref _state.H3, ref _state.H4,
                _state.R0, _state.R1, _state.R2, _state.R3, _state.R4, _state.S1, _state.S2, _state.S3, _state.S4);
#endif
        }

        // Finalize and write tag
#if NET8_0_OR_GREATER
        Poly1305Core.Finalize64(h0, h1, h2, _state.PadLo, _state.PadHi, destination);
#else
        Poly1305Core.Finalize32(ref _state.H0, ref _state.H1, ref _state.H2, ref _state.H3, ref _state.H4,
            _state.Pad0, _state.Pad1, _state.Pad2, _state.Pad3, destination);
#endif

        _finalized = true;
    }

    /// <inheritdoc/>
    public void Reset()
    {
        _finalized = false;
#if NET8_0_OR_GREATER
        _state.H0 = _state.H1 = _state.H2 = 0;
#else
        _state.H0 = _state.H1 = _state.H2 = _state.H3 = _state.H4 = 0;
#endif
        // A plain clear is safe here, as the next message uses the memory again.
        _buffer.AsSpan(0, BlockSize).Clear();
        _bufferLength = 0;
    }

    /// <summary>
    /// Computes the Poly1305 tag for the given data in a single operation.
    /// </summary>
    /// <param name="data">The data to authenticate.</param>
    /// <returns>The 16-byte MAC tag.</returns>
    public byte[] ComputeHash(ReadOnlySpan<byte> data)
    {
        Reset();
        Update(data);
        byte[] result = new byte[TagSizeBytes];
        Finalize(result);
        return result;
    }

    /// <summary>
    /// Computes the Poly1305 tag for the given data in a single operation.
    /// </summary>
    /// <param name="data">The data to authenticate.</param>
    /// <returns>The 16-byte MAC tag.</returns>
    public byte[] ComputeHash(byte[] data)
    {
        return ComputeHash(data.AsSpan());
    }

    /// <summary>
    /// Computes the Poly1305 tag for the specified key and data in a single operation.
    /// </summary>
    /// <param name="key">The 32-byte one-time key.</param>
    /// <param name="data">The data to authenticate.</param>
    /// <returns>The 16-byte MAC tag.</returns>
    public static byte[] Hash(byte[] key, byte[] data)
    {
        using var mac = new Poly1305Mac(key);
        return mac.ComputeHash(data);
    }

    /// <inheritdoc/>
    public unsafe void Dispose()
    {
        if (!_disposed)
        {
            fixed (MacState* state = &_state)
            {
                CryptographicOperations.ZeroMemory(state, 1);
            }

            CryptographicOperations.ZeroMemory(_buffer);
            _disposed = true;
        }
    }

    private void ProcessFullBlock(ReadOnlySpan<byte> block)
    {
#if NET8_0_OR_GREATER
        ulong h0 = _state.H0, h1 = _state.H1, h2 = _state.H2;
        Poly1305Core.AddFullBlock64(block, ref h0, ref h1, ref h2);
        Poly1305Core.MulReduce64(ref h0, ref h1, ref h2, _state.R0, _state.R1, _state.R2, _state.S1, _state.S2);
        _state.H0 = h0; _state.H1 = h1; _state.H2 = h2;
#else
        Poly1305Core.ProcessFullBlock32(block,
            ref _state.H0, ref _state.H1, ref _state.H2, ref _state.H3, ref _state.H4,
            _state.R0, _state.R1, _state.R2, _state.R3, _state.R4, _state.S1, _state.S2, _state.S3, _state.S4);
#endif
    }
}

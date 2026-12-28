// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Cipher;

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using OS = System.Security.Cryptography;

/// <summary>
/// ChaCha20 cipher transform for encryption or decryption operations.
/// </summary>
/// <remarks>
/// <para>
/// ChaCha20 is a stream cipher, so encryption and decryption are identical operations
/// (XOR with keystream). The same transform can be used for both.
/// </para>
/// </remarks>
internal sealed class ChaCha20CipherTransform : ICipherTransform
{
    private const int KeystreamExhausted = -1;

    private readonly byte[] _key;
    private readonly byte[] _nonce;
    private readonly byte[] _keystreamBuffer;

    private uint _counter;
    private readonly uint _initialCounter;
    private ChaChaCore _chaChaCore;
    private int _keystreamPosition;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChaCha20CipherTransform"/> class.
    /// </summary>
    /// <param name="key">The 32-byte key.</param>
    /// <param name="nonce">The 12-byte nonce.</param>
    /// <param name="initialCounter">The initial block counter (usually 0 or 1).</param>
    public ChaCha20CipherTransform(ReadOnlySpan<byte> key, ReadOnlySpan<byte> nonce, uint initialCounter = 0)
        : this(ChaCha20.ChaCha20Default, key, nonce, initialCounter)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChaCha20CipherTransform"/> class with forced SIMD support.
    /// </summary>
    /// <param name="simdSupport">The SIMD instruction set to use.</param>
    /// <param name="key">The 32-byte key.</param>
    /// <param name="nonce">The 12-byte nonce.</param>
    /// <param name="initialCounter">The initial block counter (usually 0 or 1).</param>
    internal ChaCha20CipherTransform(SimdSupport simdSupport, ReadOnlySpan<byte> key, ReadOnlySpan<byte> nonce, uint initialCounter = 0)
    {
        if (key.Length != ChaChaCore.KeySizeBytes)
            throw new ArgumentException($"Key must be {ChaChaCore.KeySizeBytes} bytes.", nameof(key));
        if (nonce.Length != ChaChaCore.NonceSizeBytes)
            throw new ArgumentException($"Nonce must be {ChaChaCore.NonceSizeBytes} bytes.", nameof(nonce));

        _chaChaCore = new ChaChaCore(simdSupport);
        _key = new byte[ChaChaCore.KeySizeBytes];
        _nonce = new byte[ChaChaCore.NonceSizeBytes];
        key.Slice(0, ChaChaCore.KeySizeBytes).CopyTo(_key);
        nonce.Slice(0, ChaChaCore.NonceSizeBytes).CopyTo(_nonce);

        _counter = initialCounter;
        _initialCounter = initialCounter;
        _keystreamBuffer = new byte[ChaChaCore.BlockSizeBytes];
        _keystreamPosition = ChaChaCore.BlockSizeBytes; // Force generation on first use
    }

    /// <inheritdoc/>
    public int BlockSize => 1; // Stream cipher - can process any byte count

    /// <inheritdoc/>
    int OS.ICryptoTransform.InputBlockSize => 1;

    /// <inheritdoc/>
    int OS.ICryptoTransform.OutputBlockSize => 1;

    /// <inheritdoc/>
    public bool CanTransformMultipleBlocks => true;

    /// <inheritdoc/>
    public bool CanReuseTransform => true;

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The data needs more blocks than the 32-bit block counter allows.</exception>
    public int TransformBlock(ReadOnlySpan<byte> input, Span<byte> output)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(ChaCha20CipherTransform));
        if (output.Length < input.Length)
            throw new ArgumentException("Output buffer too small.", nameof(output));
        if (input.IsEmpty)
            return 0;
        if (_keystreamPosition == KeystreamExhausted)
            throw new OS.CryptographicException("The data exceeds the limit of the 32-bit block counter for one key and nonce.");

        int available = ChaChaCore.BlockSizeBytes - _keystreamPosition;
        if (input.Length > available)
        {
            int length = input.Length - available;
            uint blocks = (uint)length / ChaChaCore.BlockSizeBytes;
            if ((length & (ChaChaCore.BlockSizeBytes - 1)) != 0)
            {
                blocks++;
            }

            // With keystream left from a generated block, a zero counter has wrapped around.
            bool wrapped = _counter == 0 && available > 0;
            if (wrapped || _counter + (blocks - 1) < _counter)
            {
                _keystreamPosition = KeystreamExhausted;
                throw new OS.CryptographicException("The data exceeds the limit of the 32-bit block counter for one key and nonce.");
            }
        }

        int processed = 0;

        // Drain any leftover keystream from a previous partial block
        if (available > 0)
        {
            int toProcess = Math.Min(available, input.Length);
            ref byte inRef = ref MemoryMarshal.GetReference(input);
            ref byte outRef = ref MemoryMarshal.GetReference(output);
            ref byte ksRef = ref _keystreamBuffer[_keystreamPosition];
            for (int i = 0; i < toProcess; i++)
            {
                Unsafe.Add(ref outRef, i) = (byte)(Unsafe.Add(ref inRef, i) ^ Unsafe.Add(ref ksRef, i));
            }

            processed = toProcess;
            _keystreamPosition += toProcess;
        }

        // Bulk path: delegate full blocks to ChaChaCore.Transform
        int remaining = input.Length - processed;
        int bulkBytes = remaining & ~(ChaChaCore.BlockSizeBytes - 1); // round down to block boundary

        if (bulkBytes > 0)
        {
            int blocksProcessed = bulkBytes / ChaChaCore.BlockSizeBytes;
            _chaChaCore.Transform(_key, _nonce, _counter, input.Slice(processed, bulkBytes), output.Slice(processed, bulkBytes));
            _counter += (uint)blocksProcessed;
            processed += bulkBytes;
        }

        // Handle trailing partial block
        remaining = input.Length - processed;
        if (remaining > 0)
        {
            _chaChaCore.Block(_key, _nonce, _counter, _keystreamBuffer);
            _counter++;
            _keystreamPosition = 0;

            ref byte trailInRef = ref Unsafe.Add(ref MemoryMarshal.GetReference(input), processed);
            ref byte trailOutRef = ref Unsafe.Add(ref MemoryMarshal.GetReference(output), processed);
            ref byte trailKsRef = ref _keystreamBuffer[0];
            for (int i = 0; i < remaining; i++)
            {
                Unsafe.Add(ref trailOutRef, i) = (byte)(Unsafe.Add(ref trailInRef, i) ^ Unsafe.Add(ref trailKsRef, i));
            }

            _keystreamPosition = remaining;
            processed += remaining;
        }

        if (_counter == 0 && _keystreamPosition == ChaChaCore.BlockSizeBytes)
        {
            _keystreamPosition = KeystreamExhausted;
        }

        return processed;
    }

    /// <inheritdoc/>
    public int TransformBlock(byte[] inputBuffer, int inputOffset, int inputCount, byte[] outputBuffer, int outputOffset)
    {
        return TransformBlock(inputBuffer.AsSpan(inputOffset, inputCount), outputBuffer.AsSpan(outputOffset));
    }

    /// <inheritdoc/>
    public int TransformFinalBlock(ReadOnlySpan<byte> input, Span<byte> output)
    {
        // For stream ciphers, final block is the same as regular transform
        return TransformBlock(input, output);
    }

    /// <inheritdoc/>
    public byte[] TransformFinalBlock(byte[] inputBuffer, int inputOffset, int inputCount)
    {
        byte[] output = new byte[inputCount];
        TransformFinalBlock(inputBuffer.AsSpan(inputOffset, inputCount), output);
        return output;
    }

    /// <inheritdoc/>
    public void Reset()
    {
        _counter = _initialCounter;
        _keystreamPosition = ChaChaCore.BlockSizeBytes; // Force regeneration
        // A plain clear is safe here, as the next message uses the memory again.
        _keystreamBuffer.AsSpan().Clear();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            CryptographicOperations.ZeroMemory(_key);
            CryptographicOperations.ZeroMemory(_keystreamBuffer);
            _disposed = true;
        }
    }
}

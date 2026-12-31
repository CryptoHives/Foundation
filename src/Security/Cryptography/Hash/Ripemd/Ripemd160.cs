// SPDX-FileCopyrightText: 2025 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Hash;

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;

/// <summary>
/// Computes the RIPEMD-160 hash for the input data.
/// </summary>
/// <remarks>
/// <para>
/// RIPEMD-160 is a 160-bit cryptographic hash function designed by Hans Dobbertin,
/// Antoon Bosselaers, and Bart Preneel. It is widely used in cryptocurrency systems,
/// particularly Bitcoin for address generation (in combination with SHA-256).
/// </para>
/// <para>
/// This is a fully managed implementation that does not rely on OS or hardware
/// cryptographic APIs, ensuring deterministic behavior across all platforms.
/// </para>
/// <para>
/// <strong>Note:</strong> While RIPEMD-160 is still considered secure for its design goals,
/// SHA-256 or SHA-3 are recommended for new applications requiring 128+ bit security.
/// </para>
/// </remarks>
public sealed class Ripemd160 : HashAlgorithm
{
    /// <summary>
    /// The hash size in bits.
    /// </summary>
    public const int HashSizeBits = 160;

    /// <summary>
    /// The hash size in bytes.
    /// </summary>
    public const int HashSizeBytes = HashSizeBits / 8;

    /// <summary>
    /// The block size in bytes.
    /// </summary>
    public const int BlockSizeBytes = 64;

    // Initial hash values
    private const uint H0 = 0x67452301;
    private const uint H1 = 0xEFCDAB89;
    private const uint H2 = 0x98BADCFE;
    private const uint H3 = 0x10325476;
    private const uint H4 = 0xC3D2E1F0;

    private uint _h0, _h1, _h2, _h3, _h4;
    private readonly byte[] _buffer;
    private int _bufferLength;
    private ulong _totalLength;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="Ripemd160"/> class.
    /// </summary>
    public Ripemd160()
    {
        HashSizeValue = HashSizeBits;
        _buffer = new byte[BlockSizeBytes];
        Initialize();
    }

    /// <inheritdoc/>
    public override string AlgorithmName => "RIPEMD-160";

    /// <inheritdoc/>
    public override int BlockSize => BlockSizeBytes;

    /// <summary>
    /// Creates a new instance of the <see cref="Ripemd160"/> class.
    /// </summary>
    /// <returns>A new RIPEMD-160 hash algorithm instance.</returns>
    public static new Ripemd160 Create() => new();

    /// <summary>
    /// Computes the RIPEMD-160 hash of <paramref name="source"/> and writes it into <paramref name="destination"/>.
    /// </summary>
    /// <param name="source">The input data to hash.</param>
    /// <param name="destination">The buffer to receive the hash value. Must be at least <see cref="HashSizeBytes"/> bytes.</param>
    /// <param name="bytesWritten">When this method returns, the number of bytes written into <paramref name="destination"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="destination"/> was large enough; otherwise, <see langword="false"/>.</returns>
    public static bool TryHashData(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        => HashAlgorithmPool<Ripemd160>.TryHashData(source, destination, out bytesWritten);

    /// <summary>
    /// Computes the RIPEMD-160 hash of <paramref name="source"/> and returns it as a new byte array.
    /// </summary>
    /// <param name="source">The input data to hash.</param>
    /// <returns>A new byte array containing the RIPEMD-160 hash.</returns>
    public static byte[] HashData(ReadOnlySpan<byte> source)
        => HashAlgorithmPool<Ripemd160>.HashData(source);

    /// <summary>
    /// Computes the RIPEMD-160 hash of <paramref name="source"/> and writes it into <paramref name="destination"/>.
    /// </summary>
    /// <param name="source">The (possibly multi-segment) input sequence to hash.</param>
    /// <param name="destination">The buffer to receive the hash value. Must be at least <see cref="HashSizeBytes"/> bytes.</param>
    /// <param name="bytesWritten">When this method returns, the number of bytes written into <paramref name="destination"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="destination"/> was large enough; otherwise, <see langword="false"/>.</returns>
    public static bool TryHashData(in ReadOnlySequence<byte> source, Span<byte> destination, out int bytesWritten)
        => HashAlgorithmPool<Ripemd160>.TryHashData(source, destination, out bytesWritten);

    /// <summary>
    /// Computes the RIPEMD-160 hash of <paramref name="source"/> and returns it as a new byte array.
    /// </summary>
    /// <param name="source">The (possibly multi-segment) input sequence to hash.</param>
    /// <returns>A new byte array containing the RIPEMD-160 hash.</returns>
    public static byte[] HashData(in ReadOnlySequence<byte> source)
        => HashAlgorithmPool<Ripemd160>.HashData(source);

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    public override void Initialize()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(Ripemd160));
        _h0 = H0;
        _h1 = H1;
        _h2 = H2;
        _h3 = H3;
        _h4 = H4;
        // A plain clear is safe here, as the next message uses the memory again.
        _buffer.AsSpan().Clear();
        _bufferLength = 0;
        _totalLength = 0;
    }

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    protected override void HashCore(ReadOnlySpan<byte> source)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(Ripemd160));
        _totalLength += (ulong)source.Length;
        int offset = 0;

        if (_bufferLength > 0)
        {
            int toCopy = Math.Min(BlockSizeBytes - _bufferLength, source.Length);
            source.Slice(0, toCopy).CopyTo(_buffer.AsSpan(_bufferLength));
            _bufferLength += toCopy;
            offset += toCopy;

            if (_bufferLength == BlockSizeBytes)
            {
                ProcessBlock(_buffer);
                _bufferLength = 0;
            }
        }

        while (offset + BlockSizeBytes <= source.Length)
        {
            ProcessBlock(source.Slice(offset, BlockSizeBytes));
            offset += BlockSizeBytes;
        }

        if (offset < source.Length)
        {
            source.Slice(offset).CopyTo(_buffer.AsSpan(_bufferLength));
            _bufferLength += source.Length - offset;
        }
    }

    /// <inheritdoc/>
    [SkipLocalsInit]
    protected override bool TryHashFinal(Span<byte> destination, out int bytesWritten)
    {
        if (destination.Length < HashSizeBytes)
        {
            bytesWritten = 0;
            return false;
        }

        ulong bitLength = _totalLength * 8;
        int padLength = (_bufferLength < 56) ? (56 - _bufferLength) : (120 - _bufferLength);

        Span<byte> padding = stackalloc byte[padLength + 8];
        padding[0] = 0x80;
        padding.Slice(1, padLength - 1).Clear();

        // Append length in bits as little-endian 64-bit
        BinaryPrimitives.WriteUInt64LittleEndian(padding.Slice(padLength), bitLength);

        HashCore(padding);

        // Output hash (little-endian)
        BinaryPrimitives.WriteUInt32LittleEndian(destination, _h0);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(sizeof(UInt32)), _h1);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(2 * sizeof(UInt32)), _h2);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(3 * sizeof(UInt32)), _h3);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(4 * sizeof(UInt32)), _h4);

        bytesWritten = HashSizeBytes;
        return true;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ClearBuffer(_buffer);
            _h0 = _h1 = _h2 = _h3 = _h4 = 0;
            _disposed = true;
        }
        base.Dispose(disposing);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void L0(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + (b ^ c ^ d) + x, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void L1(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + ((b & c) | (~b & d)) + x + 0x5A827999, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void L2(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + ((b | ~c) ^ d) + x + 0x6ED9EBA1, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void L3(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + ((b & d) | (c & ~d)) + x + 0x8F1BBCDC, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void L4(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + (b ^ (c | ~d)) + x + 0xA953FD4E, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void R0(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + (b ^ (c | ~d)) + x + 0x50A28BE6, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void R1(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + ((b & d) | (c & ~d)) + x + 0x5C4DD124, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void R2(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + ((b | ~c) ^ d) + x + 0x6D703EF3, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void R3(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + ((b & c) | (~b & d)) + x + 0x7A6D76E9, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void R4(ref uint a, uint b, ref uint c, uint d, uint e, uint x, int s)
    {
        a = BitOperations.RotateLeft(a + (b ^ c ^ d) + x, s) + e;
        c = BitOperations.RotateLeft(c, 10);
    }

    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private void ProcessBlock(ReadOnlySpan<byte> block)
    {
        Span<uint> x = stackalloc uint[16];

        unchecked
        {
            BinarySpans.ReadUInt32LittleEndian(block, x);

            uint al = _h0, bl = _h1, cl = _h2, dl = _h3, el = _h4;
            uint ar = _h0, br = _h1, cr = _h2, dr = _h3, er = _h4;

            // Round 0
            L0(ref al, bl, ref cl, dl, el, x[0], 11);
            R0(ref ar, br, ref cr, dr, er, x[5], 8);
            L0(ref el, al, ref bl, cl, dl, x[1], 14);
            R0(ref er, ar, ref br, cr, dr, x[14], 9);
            L0(ref dl, el, ref al, bl, cl, x[2], 15);
            R0(ref dr, er, ref ar, br, cr, x[7], 9);
            L0(ref cl, dl, ref el, al, bl, x[3], 12);
            R0(ref cr, dr, ref er, ar, br, x[0], 11);
            L0(ref bl, cl, ref dl, el, al, x[4], 5);
            R0(ref br, cr, ref dr, er, ar, x[9], 13);
            L0(ref al, bl, ref cl, dl, el, x[5], 8);
            R0(ref ar, br, ref cr, dr, er, x[2], 15);
            L0(ref el, al, ref bl, cl, dl, x[6], 7);
            R0(ref er, ar, ref br, cr, dr, x[11], 15);
            L0(ref dl, el, ref al, bl, cl, x[7], 9);
            R0(ref dr, er, ref ar, br, cr, x[4], 5);
            L0(ref cl, dl, ref el, al, bl, x[8], 11);
            R0(ref cr, dr, ref er, ar, br, x[13], 7);
            L0(ref bl, cl, ref dl, el, al, x[9], 13);
            R0(ref br, cr, ref dr, er, ar, x[6], 7);
            L0(ref al, bl, ref cl, dl, el, x[10], 14);
            R0(ref ar, br, ref cr, dr, er, x[15], 8);
            L0(ref el, al, ref bl, cl, dl, x[11], 15);
            R0(ref er, ar, ref br, cr, dr, x[8], 11);
            L0(ref dl, el, ref al, bl, cl, x[12], 6);
            R0(ref dr, er, ref ar, br, cr, x[1], 14);
            L0(ref cl, dl, ref el, al, bl, x[13], 7);
            R0(ref cr, dr, ref er, ar, br, x[10], 14);
            L0(ref bl, cl, ref dl, el, al, x[14], 9);
            R0(ref br, cr, ref dr, er, ar, x[3], 12);
            L0(ref al, bl, ref cl, dl, el, x[15], 8);
            R0(ref ar, br, ref cr, dr, er, x[12], 6);
            // Round 1
            L1(ref el, al, ref bl, cl, dl, x[7], 7);
            R1(ref er, ar, ref br, cr, dr, x[6], 9);
            L1(ref dl, el, ref al, bl, cl, x[4], 6);
            R1(ref dr, er, ref ar, br, cr, x[11], 13);
            L1(ref cl, dl, ref el, al, bl, x[13], 8);
            R1(ref cr, dr, ref er, ar, br, x[3], 15);
            L1(ref bl, cl, ref dl, el, al, x[1], 13);
            R1(ref br, cr, ref dr, er, ar, x[7], 7);
            L1(ref al, bl, ref cl, dl, el, x[10], 11);
            R1(ref ar, br, ref cr, dr, er, x[0], 12);
            L1(ref el, al, ref bl, cl, dl, x[6], 9);
            R1(ref er, ar, ref br, cr, dr, x[13], 8);
            L1(ref dl, el, ref al, bl, cl, x[15], 7);
            R1(ref dr, er, ref ar, br, cr, x[5], 9);
            L1(ref cl, dl, ref el, al, bl, x[3], 15);
            R1(ref cr, dr, ref er, ar, br, x[10], 11);
            L1(ref bl, cl, ref dl, el, al, x[12], 7);
            R1(ref br, cr, ref dr, er, ar, x[14], 7);
            L1(ref al, bl, ref cl, dl, el, x[0], 12);
            R1(ref ar, br, ref cr, dr, er, x[15], 7);
            L1(ref el, al, ref bl, cl, dl, x[9], 15);
            R1(ref er, ar, ref br, cr, dr, x[8], 12);
            L1(ref dl, el, ref al, bl, cl, x[5], 9);
            R1(ref dr, er, ref ar, br, cr, x[12], 7);
            L1(ref cl, dl, ref el, al, bl, x[2], 11);
            R1(ref cr, dr, ref er, ar, br, x[4], 6);
            L1(ref bl, cl, ref dl, el, al, x[14], 7);
            R1(ref br, cr, ref dr, er, ar, x[9], 15);
            L1(ref al, bl, ref cl, dl, el, x[11], 13);
            R1(ref ar, br, ref cr, dr, er, x[1], 13);
            L1(ref el, al, ref bl, cl, dl, x[8], 12);
            R1(ref er, ar, ref br, cr, dr, x[2], 11);
            // Round 2
            L2(ref dl, el, ref al, bl, cl, x[3], 11);
            R2(ref dr, er, ref ar, br, cr, x[15], 9);
            L2(ref cl, dl, ref el, al, bl, x[10], 13);
            R2(ref cr, dr, ref er, ar, br, x[5], 7);
            L2(ref bl, cl, ref dl, el, al, x[14], 6);
            R2(ref br, cr, ref dr, er, ar, x[1], 15);
            L2(ref al, bl, ref cl, dl, el, x[4], 7);
            R2(ref ar, br, ref cr, dr, er, x[3], 11);
            L2(ref el, al, ref bl, cl, dl, x[9], 14);
            R2(ref er, ar, ref br, cr, dr, x[7], 8);
            L2(ref dl, el, ref al, bl, cl, x[15], 9);
            R2(ref dr, er, ref ar, br, cr, x[14], 6);
            L2(ref cl, dl, ref el, al, bl, x[8], 13);
            R2(ref cr, dr, ref er, ar, br, x[6], 6);
            L2(ref bl, cl, ref dl, el, al, x[1], 15);
            R2(ref br, cr, ref dr, er, ar, x[9], 14);
            L2(ref al, bl, ref cl, dl, el, x[2], 14);
            R2(ref ar, br, ref cr, dr, er, x[11], 12);
            L2(ref el, al, ref bl, cl, dl, x[7], 8);
            R2(ref er, ar, ref br, cr, dr, x[8], 13);
            L2(ref dl, el, ref al, bl, cl, x[0], 13);
            R2(ref dr, er, ref ar, br, cr, x[12], 5);
            L2(ref cl, dl, ref el, al, bl, x[6], 6);
            R2(ref cr, dr, ref er, ar, br, x[2], 14);
            L2(ref bl, cl, ref dl, el, al, x[13], 5);
            R2(ref br, cr, ref dr, er, ar, x[10], 13);
            L2(ref al, bl, ref cl, dl, el, x[11], 12);
            R2(ref ar, br, ref cr, dr, er, x[0], 13);
            L2(ref el, al, ref bl, cl, dl, x[5], 7);
            R2(ref er, ar, ref br, cr, dr, x[4], 7);
            L2(ref dl, el, ref al, bl, cl, x[12], 5);
            R2(ref dr, er, ref ar, br, cr, x[13], 5);
            // Round 3
            L3(ref cl, dl, ref el, al, bl, x[1], 11);
            R3(ref cr, dr, ref er, ar, br, x[8], 15);
            L3(ref bl, cl, ref dl, el, al, x[9], 12);
            R3(ref br, cr, ref dr, er, ar, x[6], 5);
            L3(ref al, bl, ref cl, dl, el, x[11], 14);
            R3(ref ar, br, ref cr, dr, er, x[4], 8);
            L3(ref el, al, ref bl, cl, dl, x[10], 15);
            R3(ref er, ar, ref br, cr, dr, x[1], 11);
            L3(ref dl, el, ref al, bl, cl, x[0], 14);
            R3(ref dr, er, ref ar, br, cr, x[3], 14);
            L3(ref cl, dl, ref el, al, bl, x[8], 15);
            R3(ref cr, dr, ref er, ar, br, x[11], 14);
            L3(ref bl, cl, ref dl, el, al, x[12], 9);
            R3(ref br, cr, ref dr, er, ar, x[15], 6);
            L3(ref al, bl, ref cl, dl, el, x[4], 8);
            R3(ref ar, br, ref cr, dr, er, x[0], 14);
            L3(ref el, al, ref bl, cl, dl, x[13], 9);
            R3(ref er, ar, ref br, cr, dr, x[5], 6);
            L3(ref dl, el, ref al, bl, cl, x[3], 14);
            R3(ref dr, er, ref ar, br, cr, x[12], 9);
            L3(ref cl, dl, ref el, al, bl, x[7], 5);
            R3(ref cr, dr, ref er, ar, br, x[2], 12);
            L3(ref bl, cl, ref dl, el, al, x[15], 6);
            R3(ref br, cr, ref dr, er, ar, x[13], 9);
            L3(ref al, bl, ref cl, dl, el, x[14], 8);
            R3(ref ar, br, ref cr, dr, er, x[9], 12);
            L3(ref el, al, ref bl, cl, dl, x[5], 6);
            R3(ref er, ar, ref br, cr, dr, x[7], 5);
            L3(ref dl, el, ref al, bl, cl, x[6], 5);
            R3(ref dr, er, ref ar, br, cr, x[10], 15);
            L3(ref cl, dl, ref el, al, bl, x[2], 12);
            R3(ref cr, dr, ref er, ar, br, x[14], 8);
            // Round 4
            L4(ref bl, cl, ref dl, el, al, x[4], 9);
            R4(ref br, cr, ref dr, er, ar, x[12], 8);
            L4(ref al, bl, ref cl, dl, el, x[0], 15);
            R4(ref ar, br, ref cr, dr, er, x[15], 5);
            L4(ref el, al, ref bl, cl, dl, x[5], 5);
            R4(ref er, ar, ref br, cr, dr, x[10], 12);
            L4(ref dl, el, ref al, bl, cl, x[9], 11);
            R4(ref dr, er, ref ar, br, cr, x[4], 9);
            L4(ref cl, dl, ref el, al, bl, x[7], 6);
            R4(ref cr, dr, ref er, ar, br, x[1], 12);
            L4(ref bl, cl, ref dl, el, al, x[12], 8);
            R4(ref br, cr, ref dr, er, ar, x[5], 5);
            L4(ref al, bl, ref cl, dl, el, x[2], 13);
            R4(ref ar, br, ref cr, dr, er, x[8], 14);
            L4(ref el, al, ref bl, cl, dl, x[10], 12);
            R4(ref er, ar, ref br, cr, dr, x[7], 6);
            L4(ref dl, el, ref al, bl, cl, x[14], 5);
            R4(ref dr, er, ref ar, br, cr, x[6], 8);
            L4(ref cl, dl, ref el, al, bl, x[1], 12);
            R4(ref cr, dr, ref er, ar, br, x[2], 13);
            L4(ref bl, cl, ref dl, el, al, x[3], 13);
            R4(ref br, cr, ref dr, er, ar, x[13], 6);
            L4(ref al, bl, ref cl, dl, el, x[8], 14);
            R4(ref ar, br, ref cr, dr, er, x[14], 5);
            L4(ref el, al, ref bl, cl, dl, x[11], 11);
            R4(ref er, ar, ref br, cr, dr, x[0], 15);
            L4(ref dl, el, ref al, bl, cl, x[6], 8);
            R4(ref dr, er, ref ar, br, cr, x[3], 13);
            L4(ref cl, dl, ref el, al, bl, x[15], 5);
            R4(ref cr, dr, ref er, ar, br, x[9], 11);
            L4(ref bl, cl, ref dl, el, al, x[13], 6);
            R4(ref br, cr, ref dr, er, ar, x[11], 11);

            uint t = _h1 + cl + dr;
            _h1 = _h2 + dl + er;
            _h2 = _h3 + el + ar;
            _h3 = _h4 + al + br;
            _h4 = _h0 + bl + cr;
            _h0 = t;
        }
    }
}

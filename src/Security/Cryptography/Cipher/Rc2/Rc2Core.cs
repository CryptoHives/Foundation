// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Cipher;

using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;

/// <summary>
/// RC2 decryption in CBC mode (RFC 2268), only to read files that older software encrypted.
/// </summary>
/// <remarks>
/// RC2 is obsolete and there is no encryption on purpose. Every table lookup reads the whole table, so that the
/// memory accesses do not depend on the key or the data.
/// </remarks>
internal static class Rc2Core
{
    /// <summary>Block size in bytes.</summary>
    public const int BlockSizeBytes = 8;

    private const int MaxKeySizeBytes = 128;
    private const int RoundKeyCount = 64;

    // RFC 2268 section 2, PITABLE.
    private static ReadOnlySpan<byte> PiTable =>
    [
        0xD9, 0x78, 0xF9, 0xC4, 0x19, 0xDD, 0xB5, 0xED, 0x28, 0xE9, 0xFD, 0x79, 0x4A, 0xA0, 0xD8, 0x9D,
        0xC6, 0x7E, 0x37, 0x83, 0x2B, 0x76, 0x53, 0x8E, 0x62, 0x4C, 0x64, 0x88, 0x44, 0x8B, 0xFB, 0xA2,
        0x17, 0x9A, 0x59, 0xF5, 0x87, 0xB3, 0x4F, 0x13, 0x61, 0x45, 0x6D, 0x8D, 0x09, 0x81, 0x7D, 0x32,
        0xBD, 0x8F, 0x40, 0xEB, 0x86, 0xB7, 0x7B, 0x0B, 0xF0, 0x95, 0x21, 0x22, 0x5C, 0x6B, 0x4E, 0x82,
        0x54, 0xD6, 0x65, 0x93, 0xCE, 0x60, 0xB2, 0x1C, 0x73, 0x56, 0xC0, 0x14, 0xA7, 0x8C, 0xF1, 0xDC,
        0x12, 0x75, 0xCA, 0x1F, 0x3B, 0xBE, 0xE4, 0xD1, 0x42, 0x3D, 0xD4, 0x30, 0xA3, 0x3C, 0xB6, 0x26,
        0x6F, 0xBF, 0x0E, 0xDA, 0x46, 0x69, 0x07, 0x57, 0x27, 0xF2, 0x1D, 0x9B, 0xBC, 0x94, 0x43, 0x03,
        0xF8, 0x11, 0xC7, 0xF6, 0x90, 0xEF, 0x3E, 0xE7, 0x06, 0xC3, 0xD5, 0x2F, 0xC8, 0x66, 0x1E, 0xD7,
        0x08, 0xE8, 0xEA, 0xDE, 0x80, 0x52, 0xEE, 0xF7, 0x84, 0xAA, 0x72, 0xAC, 0x35, 0x4D, 0x6A, 0x2A,
        0x96, 0x1A, 0xD2, 0x71, 0x5A, 0x15, 0x49, 0x74, 0x4B, 0x9F, 0xD0, 0x5E, 0x04, 0x18, 0xA4, 0xEC,
        0xC2, 0xE0, 0x41, 0x6E, 0x0F, 0x51, 0xCB, 0xCC, 0x24, 0x91, 0xAF, 0x50, 0xA1, 0xF4, 0x70, 0x39,
        0x99, 0x7C, 0x3A, 0x85, 0x23, 0xB8, 0xB4, 0x7A, 0xFC, 0x02, 0x36, 0x5B, 0x25, 0x55, 0x97, 0x31,
        0x2D, 0x5D, 0xFA, 0x98, 0xE3, 0x8A, 0x92, 0xAE, 0x05, 0xDF, 0x29, 0x10, 0x67, 0x6C, 0xBA, 0xC9,
        0xD3, 0x00, 0xE6, 0xCF, 0xE1, 0x9E, 0xA8, 0x2C, 0x63, 0x16, 0x01, 0x3F, 0x58, 0xE2, 0x89, 0xA9,
        0x0D, 0x38, 0x34, 0x1B, 0xAB, 0x33, 0xFF, 0xB0, 0xBB, 0x48, 0x0C, 0x5F, 0xB9, 0xB1, 0xCD, 0x2E,
        0xC5, 0xF3, 0xDB, 0x47, 0xE5, 0xA5, 0x9C, 0x77, 0x0A, 0xA6, 0x20, 0x68, 0xFE, 0x7F, 0xC1, 0xAD,
    ];

    /// <summary>
    /// Decrypts whole blocks without removing the padding.
    /// </summary>
    /// <param name="key">The key of 1 to 128 bytes.</param>
    /// <param name="effectiveKeyBits">The effective key length of 1 to 1024 bits.</param>
    /// <param name="iv">The initialization vector of 8 bytes.</param>
    /// <param name="source">The ciphertext, a multiple of 8 bytes long.</param>
    /// <param name="destination">Receives the plaintext and is as long as the ciphertext. May be the same memory, but must not overlap it otherwise.</param>
    /// <exception cref="ArgumentException">A length is invalid.</exception>
    public static void DecryptCbc(
        ReadOnlySpan<byte> key,
        int effectiveKeyBits,
        ReadOnlySpan<byte> iv,
        ReadOnlySpan<byte> source,
        Span<byte> destination)
    {
        if (key.Length is < 1 or > MaxKeySizeBytes) throw new ArgumentException("The key length is invalid.", nameof(key));
        if (effectiveKeyBits is < 1 or > MaxKeySizeBytes * 8) throw new ArgumentOutOfRangeException(nameof(effectiveKeyBits));
        if (iv.Length != BlockSizeBytes) throw new ArgumentException("The initialization vector must be 8 bytes.", nameof(iv));
        if (source.Length % BlockSizeBytes != 0) throw new ArgumentException("The ciphertext has a partial block.", nameof(source));
        if (destination.Length != source.Length) throw new ArgumentException("The lengths differ.", nameof(destination));

        Span<ushort> roundKeys = stackalloc ushort[RoundKeyCount];
        ExpandKey(key, effectiveKeyBits, roundKeys);

        ulong previous = BinaryPrimitives.ReadUInt64LittleEndian(iv);
        for (int offset = 0; offset < source.Length; offset += BlockSizeBytes)
        {
            ulong block = BinaryPrimitives.ReadUInt64LittleEndian(source.Slice(offset));
            BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(offset), DecryptBlock(block, roundKeys) ^ previous);
            previous = block;
        }

        CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(roundKeys));
    }

    private static void ExpandKey(ReadOnlySpan<byte> key, int effectiveKeyBits, Span<ushort> roundKeys)
    {
        Span<byte> expanded = stackalloc byte[MaxKeySizeBytes];
        key.CopyTo(expanded);

        for (int i = key.Length; i < MaxKeySizeBytes; i++)
        {
            expanded[i] = Substitute((byte)(expanded[i - 1] + expanded[i - key.Length]));
        }

        int effectiveBytes = (effectiveKeyBits + 7) / 8;
        int mask = 0xFF >> ((8 * effectiveBytes) - effectiveKeyBits);
        int first = MaxKeySizeBytes - effectiveBytes;
        expanded[first] = Substitute(expanded[first] & mask);

        for (int i = first - 1; i >= 0; i--)
        {
            expanded[i] = Substitute(expanded[i + 1] ^ expanded[i + effectiveBytes]);
        }

        for (int i = 0; i < roundKeys.Length; i++)
        {
            roundKeys[i] = BinaryPrimitives.ReadUInt16LittleEndian(expanded.Slice(2 * i));
        }

        CryptographicOperations.ZeroMemory(expanded);
    }

    private static ulong DecryptBlock(ulong block, ReadOnlySpan<ushort> roundKeys)
    {
        ushort r0 = (ushort)block;
        ushort r1 = (ushort)(block >> 16);
        ushort r2 = (ushort)(block >> 32);
        ushort r3 = (ushort)(block >> 48);

        for (int round = 15; round >= 0; round--)
        {
            int j = 4 * round;
            r3 = ReverseMix(r3, 5, roundKeys[j + 3], r2, r1, r0);
            r2 = ReverseMix(r2, 3, roundKeys[j + 2], r1, r0, r3);
            r1 = ReverseMix(r1, 2, roundKeys[j + 1], r0, r3, r2);
            r0 = ReverseMix(r0, 1, roundKeys[j], r3, r2, r1);

            // A mashing round follows the first 5 and the next 6 mixing rounds.
            if (round is 11 or 5)
            {
                r3 -= SelectRoundKey(roundKeys, r2 & 63);
                r2 -= SelectRoundKey(roundKeys, r1 & 63);
                r1 -= SelectRoundKey(roundKeys, r0 & 63);
                r0 -= SelectRoundKey(roundKeys, r3 & 63);
            }
        }

        return r0 | ((ulong)r1 << 16) | ((ulong)r2 << 32) | ((ulong)r3 << 48);
    }

    /// <summary>
    /// Reads an entry of the table without a memory access that depends on the index.
    /// </summary>
    private static byte Substitute(int index)
    {
        ReadOnlySpan<byte> table = PiTable;
        int result = 0;
        for (int i = 0; i < table.Length; i++)
        {
            result |= table[i] & (((i ^ index) - 1) >> 31);
        }

        return (byte)result;
    }

    /// <summary>
    /// Reads a round key without a memory access that depends on the index.
    /// </summary>
    private static ushort SelectRoundKey(ReadOnlySpan<ushort> roundKeys, int index)
    {
        int result = 0;
        for (int i = 0; i < roundKeys.Length; i++)
        {
            result |= roundKeys[i] & (((i ^ index) - 1) >> 31);
        }

        return (ushort)result;
    }

    private static ushort ReverseMix(ushort value, int rotation, ushort roundKey, ushort previous1, ushort previous2, ushort previous3)
    {
        int rotated = (value >> rotation) | (value << (16 - rotation));
        return (ushort)((ushort)rotated - roundKey - (previous1 & previous2) - (~previous1 & previous3));
    }
}

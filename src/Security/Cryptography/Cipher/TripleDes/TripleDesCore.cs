// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Cipher;

using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

/// <summary>
/// TripleDES decryption in CBC mode (NIST SP 800-67), only to read files that older software encrypted.
/// </summary>
/// <remarks>
/// TripleDES is obsolete and there is no encryption on purpose. Every table lookup reads the whole table, so that the
/// memory accesses do not depend on the key or the data.
/// </remarks>
internal static class TripleDesCore
{
    /// <summary>Block size in bytes.</summary>
    public const int BlockSizeBytes = 8;

    private const int DesKeySizeBytes = 8;
    private const int DesRounds = 16;

    // The result of each selection function after the round permutation, by its 6 input bits.
    private static readonly uint[] _roundTable = CreateRoundTable();

    // The tables are printed as in the standard, where bit 1 is the most significant bit.
    private static ReadOnlySpan<byte> InitialPermutation =>
    [
        58, 50, 42, 34, 26, 18, 10, 2,
        60, 52, 44, 36, 28, 20, 12, 4,
        62, 54, 46, 38, 30, 22, 14, 6,
        64, 56, 48, 40, 32, 24, 16, 8,
        57, 49, 41, 33, 25, 17, 9, 1,
        59, 51, 43, 35, 27, 19, 11, 3,
        61, 53, 45, 37, 29, 21, 13, 5,
        63, 55, 47, 39, 31, 23, 15, 7,
    ];

    private static ReadOnlySpan<byte> FinalPermutation =>
    [
        40, 8, 48, 16, 56, 24, 64, 32,
        39, 7, 47, 15, 55, 23, 63, 31,
        38, 6, 46, 14, 54, 22, 62, 30,
        37, 5, 45, 13, 53, 21, 61, 29,
        36, 4, 44, 12, 52, 20, 60, 28,
        35, 3, 43, 11, 51, 19, 59, 27,
        34, 2, 42, 10, 50, 18, 58, 26,
        33, 1, 41, 9, 49, 17, 57, 25,
    ];

    private static ReadOnlySpan<byte> RoundPermutation =>
    [
        16, 7, 20, 21,
        29, 12, 28, 17,
        1, 15, 23, 26,
        5, 18, 31, 10,
        2, 8, 24, 14,
        32, 27, 3, 9,
        19, 13, 30, 6,
        22, 11, 4, 25,
    ];

    private static ReadOnlySpan<byte> PermutedChoice1 =>
    [
        57, 49, 41, 33, 25, 17, 9,
        1, 58, 50, 42, 34, 26, 18,
        10, 2, 59, 51, 43, 35, 27,
        19, 11, 3, 60, 52, 44, 36,
        63, 55, 47, 39, 31, 23, 15,
        7, 62, 54, 46, 38, 30, 22,
        14, 6, 61, 53, 45, 37, 29,
        21, 13, 5, 28, 20, 12, 4,
    ];

    private static ReadOnlySpan<byte> PermutedChoice2 =>
    [
        14, 17, 11, 24, 1, 5,
        3, 28, 15, 6, 21, 10,
        23, 19, 12, 4, 26, 8,
        16, 7, 27, 20, 13, 2,
        41, 52, 31, 37, 47, 55,
        30, 40, 51, 45, 33, 48,
        44, 49, 39, 56, 34, 53,
        46, 42, 50, 36, 29, 32,
    ];

    private static ReadOnlySpan<byte> KeyShifts => [1, 1, 2, 2, 2, 2, 2, 2, 1, 2, 2, 2, 2, 2, 2, 1];

    private static ReadOnlySpan<byte> SelectionFunctions =>
    [
        // S1
        14, 4, 13, 1, 2, 15, 11, 8, 3, 10, 6, 12, 5, 9, 0, 7,
        0, 15, 7, 4, 14, 2, 13, 1, 10, 6, 12, 11, 9, 5, 3, 8,
        4, 1, 14, 8, 13, 6, 2, 11, 15, 12, 9, 7, 3, 10, 5, 0,
        15, 12, 8, 2, 4, 9, 1, 7, 5, 11, 3, 14, 10, 0, 6, 13,
        // S2
        15, 1, 8, 14, 6, 11, 3, 4, 9, 7, 2, 13, 12, 0, 5, 10,
        3, 13, 4, 7, 15, 2, 8, 14, 12, 0, 1, 10, 6, 9, 11, 5,
        0, 14, 7, 11, 10, 4, 13, 1, 5, 8, 12, 6, 9, 3, 2, 15,
        13, 8, 10, 1, 3, 15, 4, 2, 11, 6, 7, 12, 0, 5, 14, 9,
        // S3
        10, 0, 9, 14, 6, 3, 15, 5, 1, 13, 12, 7, 11, 4, 2, 8,
        13, 7, 0, 9, 3, 4, 6, 10, 2, 8, 5, 14, 12, 11, 15, 1,
        13, 6, 4, 9, 8, 15, 3, 0, 11, 1, 2, 12, 5, 10, 14, 7,
        1, 10, 13, 0, 6, 9, 8, 7, 4, 15, 14, 3, 11, 5, 2, 12,
        // S4
        7, 13, 14, 3, 0, 6, 9, 10, 1, 2, 8, 5, 11, 12, 4, 15,
        13, 8, 11, 5, 6, 15, 0, 3, 4, 7, 2, 12, 1, 10, 14, 9,
        10, 6, 9, 0, 12, 11, 7, 13, 15, 1, 3, 14, 5, 2, 8, 4,
        3, 15, 0, 6, 10, 1, 13, 8, 9, 4, 5, 11, 12, 7, 2, 14,
        // S5
        2, 12, 4, 1, 7, 10, 11, 6, 8, 5, 3, 15, 13, 0, 14, 9,
        14, 11, 2, 12, 4, 7, 13, 1, 5, 0, 15, 10, 3, 9, 8, 6,
        4, 2, 1, 11, 10, 13, 7, 8, 15, 9, 12, 5, 6, 3, 0, 14,
        11, 8, 12, 7, 1, 14, 2, 13, 6, 15, 0, 9, 10, 4, 5, 3,
        // S6
        12, 1, 10, 15, 9, 2, 6, 8, 0, 13, 3, 4, 14, 7, 5, 11,
        10, 15, 4, 2, 7, 12, 9, 5, 6, 1, 13, 14, 0, 11, 3, 8,
        9, 14, 15, 5, 2, 8, 12, 3, 7, 0, 4, 10, 1, 13, 11, 6,
        4, 3, 2, 12, 9, 5, 15, 10, 11, 14, 1, 7, 6, 0, 8, 13,
        // S7
        4, 11, 2, 14, 15, 0, 8, 13, 3, 12, 9, 7, 5, 10, 6, 1,
        13, 0, 11, 7, 4, 9, 1, 10, 14, 3, 5, 12, 2, 15, 8, 6,
        1, 4, 11, 13, 12, 3, 7, 14, 10, 15, 6, 8, 0, 5, 9, 2,
        6, 11, 13, 8, 1, 4, 10, 7, 9, 5, 0, 15, 14, 2, 3, 12,
        // S8
        13, 2, 8, 4, 6, 15, 11, 1, 10, 9, 3, 14, 5, 0, 12, 7,
        1, 15, 13, 8, 10, 3, 7, 4, 12, 5, 6, 11, 0, 14, 9, 2,
        7, 11, 4, 1, 9, 12, 14, 2, 0, 6, 10, 13, 15, 3, 5, 8,
        2, 1, 14, 7, 4, 10, 8, 13, 15, 12, 9, 0, 3, 5, 6, 11,
    ];

    /// <summary>
    /// Decrypts whole blocks without removing the padding.
    /// </summary>
    /// <param name="key">The two or three DES keys, 16 or 24 bytes. The parity bits are ignored.</param>
    /// <param name="iv">The initialization vector of 8 bytes.</param>
    /// <param name="source">The ciphertext, a multiple of 8 bytes long.</param>
    /// <param name="destination">Receives the plaintext and is as long as the ciphertext. May be the same memory, but must not overlap it otherwise.</param>
    /// <exception cref="ArgumentException">A length is invalid.</exception>
    public static void DecryptCbc(
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> iv,
        ReadOnlySpan<byte> source,
        Span<byte> destination)
    {
        if (key.Length is not (2 * DesKeySizeBytes or 3 * DesKeySizeBytes)) throw new ArgumentException("The key length is invalid.", nameof(key));
        if (iv.Length != BlockSizeBytes) throw new ArgumentException("The initialization vector must be 8 bytes.", nameof(iv));
        if (source.Length % BlockSizeBytes != 0) throw new ArgumentException("The ciphertext has a partial block.", nameof(source));
        if (destination.Length != source.Length) throw new ArgumentException("The lengths differ.", nameof(destination));

        // Decrypt with the third key, encrypt with the second, decrypt with the first. With two keys the first is also the third.
        Span<ulong> roundKeys = stackalloc ulong[3 * DesRounds];
        ExpandKey(key.Slice(key.Length == 3 * DesKeySizeBytes ? 2 * DesKeySizeBytes : 0), roundKeys.Slice(0, DesRounds));
        ExpandKey(key.Slice(DesKeySizeBytes), roundKeys.Slice(DesRounds, DesRounds));
        ExpandKey(key, roundKeys.Slice(2 * DesRounds));
        roundKeys.Slice(0, DesRounds).Reverse();
        roundKeys.Slice(2 * DesRounds).Reverse();

        ulong previous = BinaryPrimitives.ReadUInt64BigEndian(iv);
        for (int offset = 0; offset < source.Length; offset += BlockSizeBytes)
        {
            ulong block = BinaryPrimitives.ReadUInt64BigEndian(source.Slice(offset));
            BinaryPrimitives.WriteUInt64BigEndian(destination.Slice(offset), ProcessBlock(block, roundKeys) ^ previous);
            previous = block;
        }

        CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(roundKeys));
    }

    private static void ExpandKey(ReadOnlySpan<byte> key, Span<ulong> roundKeys)
    {
        const uint mask = (1u << 28) - 1;
        ulong selected = Permute(BinaryPrimitives.ReadUInt64BigEndian(key), 64, PermutedChoice1);
        uint c = (uint)(selected >> 28);
        uint d = (uint)selected & mask;

        for (int i = 0; i < roundKeys.Length; i++)
        {
            int shift = KeyShifts[i];
            c = ((c << shift) | (c >> (28 - shift))) & mask;
            d = ((d << shift) | (d >> (28 - shift))) & mask;
            roundKeys[i] = Permute(((ulong)c << 28) | d, 56, PermutedChoice2);
        }
    }

    private static ulong ProcessBlock(ulong block, ReadOnlySpan<ulong> roundKeys)
    {
        block = Permute(block, 64, InitialPermutation);
        uint left = (uint)(block >> 32);
        uint right = (uint)block;

        // Between two DES operations the final and the initial permutation cancel each other, so only the swap remains.
        for (int des = 0; des < roundKeys.Length; des += DesRounds)
        {
            for (int i = 0; i < DesRounds; i++)
            {
                (left, right) = (right, left ^ Round(right, roundKeys[des + i]));
            }

            (left, right) = (right, left);
        }

        return Permute(((ulong)left << 32) | right, 64, FinalPermutation);
    }

    private static uint Round(uint value, ulong roundKey)
    {
        uint result = 0;
        for (int i = 0; i < 8; i++)
        {
            // The rotation gives the 6 bits that the E table selects for this function.
            int input = (int)(BitOperations.RotateLeft(value, (4 * i) + 5) ^ (uint)(roundKey >> (42 - (6 * i)))) & 0x3F;
            ReadOnlySpan<uint> function = _roundTable.AsSpan(64 * i, 64);
            for (int j = 0; j < function.Length; j++)
            {
                result ^= function[j] & (uint)(((j ^ input) - 1) >> 31);
            }
        }

        return result;
    }

    private static uint[] CreateRoundTable()
    {
        uint[] table = new uint[8 * 64];
        for (int i = 0; i < table.Length; i++)
        {
            // The first and the last input bit select the row, the others the column.
            int function = i >> 6;
            int row = ((i >> 4) & 2) | (i & 1);
            int column = (i >> 1) & 0xF;
            uint value = SelectionFunctions[(64 * function) + (16 * row) + column];
            table[i] = (uint)Permute(value << (28 - (4 * function)), 32, RoundPermutation);
        }

        return table;
    }

    private static ulong Permute(ulong value, int inputBits, ReadOnlySpan<byte> positions)
    {
        ulong result = 0;
        foreach (byte position in positions)
        {
            result = (result << 1) | ((value >> (inputBits - position)) & 1);
        }

        return result;
    }
}

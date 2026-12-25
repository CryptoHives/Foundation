// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;

using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;

/// <summary>
/// Provides multi-precision unsigned integer arithmetic on <see cref="Span{T}"/> of <see cref="ulong"/> limbs.
/// </summary>
/// <remarks>
/// <para>
/// The code is written to avoid branches and memory accesses that depend on secrets. The JIT gives no
/// guarantee of constant time.
/// </para>
/// <para>
/// Numbers are stored in little-endian limb order: limb[0] contains the least significant 64 bits.
/// </para>
/// </remarks>
internal static class BigUInt
{
    // ========================================================================
    // Widening Multiply (64×64 → 128-bit)
    // ========================================================================

    /// <summary>
    /// Computes the full 128-bit product of two 64-bit unsigned integers.
    /// </summary>
    /// <param name="a">First operand.</param>
    /// <param name="b">Second operand.</param>
    /// <param name="low">The low 64 bits of the product.</param>
    /// <returns>The high 64 bits of the product.</returns>
#if NET8_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ulong Mul128(ulong a, ulong b, out ulong low)
    {
        return Math.BigMul(a, b, out low);
#else
    internal static ulong Mul128(ulong a, ulong b, out ulong low)
    {
        // Split each 64-bit operand into two 32-bit halves and use
        // four 32×32→64 multiplies to compute the full 128-bit product.
        ulong aLo = (uint)a;
        ulong aHi = a >> 32;
        ulong bLo = (uint)b;
        ulong bHi = b >> 32;

        ulong ll = aLo * bLo;
        ulong lh = aLo * bHi;
        ulong hl = aHi * bLo;
        ulong hh = aHi * bHi;

        ulong mid = lh + (ll >> 32);
        ulong carry = (uint)mid;
        carry += (uint)hl;

        low = (carry << 32) | (uint)ll;
        ulong high = hh + (mid >> 32) + (hl >> 32) + (carry >> 32);
        return high;
#endif
    }

    // ========================================================================
    // Addition
    // ========================================================================

    /// <summary>
    /// Computes <paramref name="a"/> + <paramref name="b"/>, storing the result in <paramref name="result"/>.
    /// </summary>
    /// <param name="a">First operand (little-endian limbs).</param>
    /// <param name="b">Second operand (same length as <paramref name="a"/>).</param>
    /// <param name="result">Destination (same length as <paramref name="a"/>). May alias <paramref name="a"/> or <paramref name="b"/>.</param>
    /// <returns>The carry out (0 or 1).</returns>
    public static ulong Add(ReadOnlySpan<ulong> a, ReadOnlySpan<ulong> b, Span<ulong> result)
    {
        int n = result.Length;
        ulong carry = 0;
        for (int i = 0; i < n; i++)
        {
            ulong sum = a[i] + carry;
            carry = sum < carry ? 1UL : 0UL;
            ulong sum2 = sum + b[i];
            carry += sum2 < sum ? 1UL : 0UL;
            result[i] = sum2;
        }

        return carry;
    }

    /// <summary>
    /// Computes <paramref name="a"/> + <paramref name="word"/>, storing the result in <paramref name="result"/>.
    /// </summary>
    /// <param name="a">Operand (little-endian limbs).</param>
    /// <param name="word">Single-limb value to add.</param>
    /// <param name="result">Destination (same length as <paramref name="a"/>). May alias <paramref name="a"/>.</param>
    /// <returns>The carry out (0 or 1).</returns>
    public static ulong AddWord(ReadOnlySpan<ulong> a, ulong word, Span<ulong> result)
    {
        int n = result.Length;
        ulong carry = word;
        for (int i = 0; i < n; i++)
        {
            ulong sum = a[i] + carry;
            carry = sum < carry ? 1UL : 0UL;
            result[i] = sum;
        }

        return carry;
    }

    // ========================================================================
    // Subtraction
    // ========================================================================

    /// <summary>
    /// Computes <paramref name="a"/> - <paramref name="b"/>, storing the result in <paramref name="result"/>.
    /// </summary>
    /// <param name="a">Minuend (little-endian limbs).</param>
    /// <param name="b">Subtrahend (same length as <paramref name="a"/>).</param>
    /// <param name="result">Destination (same length as <paramref name="a"/>). May alias <paramref name="a"/> or <paramref name="b"/>.</param>
    /// <returns>The borrow out (0 if a &gt;= b, 1 if a &lt; b).</returns>
    public static ulong Sub(ReadOnlySpan<ulong> a, ReadOnlySpan<ulong> b, Span<ulong> result)
    {
        int n = result.Length;
        ulong borrow = 0;
        for (int i = 0; i < n; i++)
        {
            ulong diff = a[i] - borrow;
            borrow = diff > a[i] ? 1UL : 0UL;
            ulong diff2 = diff - b[i];
            borrow += diff2 > diff ? 1UL : 0UL;
            result[i] = diff2;
        }

        return borrow;
    }

    /// <summary>
    /// Computes <paramref name="a"/> - <paramref name="word"/>, storing the result in <paramref name="result"/>.
    /// </summary>
    /// <param name="a">Minuend (little-endian limbs).</param>
    /// <param name="word">Single-limb value to subtract.</param>
    /// <param name="result">Destination (same length as <paramref name="a"/>). May alias <paramref name="a"/>.</param>
    /// <returns>The borrow out (0 or 1).</returns>
    public static ulong SubWord(ReadOnlySpan<ulong> a, ulong word, Span<ulong> result)
    {
        int n = result.Length;
        ulong borrow = word;
        for (int i = 0; i < n; i++)
        {
            ulong diff = a[i] - borrow;
            borrow = diff > a[i] ? 1UL : 0UL;
            result[i] = diff;
        }

        return borrow;
    }

    // ========================================================================
    // Comparison
    // ========================================================================

    /// <summary>
    /// Compares two multi-precision integers.
    /// </summary>
    /// <param name="a">First operand (little-endian limbs).</param>
    /// <param name="b">Second operand (same length as <paramref name="a"/>).</param>
    /// <returns>
    /// 1 if <paramref name="a"/> &gt; <paramref name="b"/>,
    /// -1 if <paramref name="a"/> &lt; <paramref name="b"/>,
    /// 0 if equal.
    /// </returns>
    /// <remarks>
    /// Uses bitmask accumulation to avoid data-dependent branches.
    /// </remarks>
    public static int Compare(ReadOnlySpan<ulong> a, ReadOnlySpan<ulong> b)
    {
        int n = a.Length;

        // gt and lt are bitmasks: all-ones if any higher limb proved the relationship
        ulong gt = 0;
        ulong lt = 0;
        for (int i = n - 1; i >= 0; i--)
        {
            // eq mask: all-ones if no relationship determined yet
            ulong eq = ~(gt | lt);
            // this limb's comparison (only matters if all higher limbs were equal)
            gt |= ConstantTimeGt(a[i], b[i]) & eq;
            lt |= ConstantTimeGt(b[i], a[i]) & eq;
        }

        // Convert to -1/0/+1 using arithmetic on the LSBs
        return (int)(gt & 1) - (int)(lt & 1);
    }

    /// <summary>
    /// Checks whether two multi-precision integers are equal, reading every limb.
    /// </summary>
    /// <param name="a">First operand.</param>
    /// <param name="b">Second operand (same length).</param>
    /// <returns><see langword="true"/> if all limbs are equal.</returns>
    public static bool ConstantTimeEqual(ReadOnlySpan<ulong> a, ReadOnlySpan<ulong> b)
    {
        ulong diff = 0;
        for (int i = 0; i < a.Length; i++)
        {
            diff |= a[i] ^ b[i];
        }

        return diff == 0;
    }

    /// <summary>
    /// Returns whether the value is zero, reading every limb.
    /// </summary>
    /// <param name="a">The value to check.</param>
    /// <returns><see langword="true"/> if all limbs are zero.</returns>
    public static bool IsZero(ReadOnlySpan<ulong> a)
    {
        ulong acc = 0;
        for (int i = 0; i < a.Length; i++)
        {
            acc |= a[i];
        }

        return acc == 0;
    }

    /// <summary>
    /// Returns 1 if the value is zero, 0 otherwise, for use as a condition in <see cref="ConditionalCopy"/>.
    /// </summary>
    /// <param name="a">The value to check.</param>
    /// <returns>1 if all limbs are zero; otherwise 0.</returns>
    public static ulong IsZeroBit(ReadOnlySpan<ulong> a)
    {
        ulong acc = 0;
        for (int i = 0; i < a.Length; i++)
        {
            acc |= a[i];
        }

        return ((acc | (0UL - acc)) >> 63) ^ 1;
    }

    // ========================================================================
    // Reduction
    // ========================================================================

    /// <summary>
    /// Computes <paramref name="value"/> mod <paramref name="modulus"/>.
    /// </summary>
    /// <param name="value">The value to reduce (little-endian limbs, any length).</param>
    /// <param name="modulus">The modulus (little-endian limbs, not zero).</param>
    /// <param name="result">Destination (same length as <paramref name="modulus"/>). Must not alias the inputs.</param>
    /// <remarks>
    /// The sequence of operations depends only on the lengths, not on the values.
    /// </remarks>
    public static void ModReduce(ReadOnlySpan<ulong> value, ReadOnlySpan<ulong> modulus, Span<ulong> result)
    {
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[modulus.Length]);
        Span<ulong> difference = secrets.Take(modulus.Length);
        result.Clear();

        for (int i = value.Length * 64 - 1; i >= 0; i--)
        {
            ulong overflow = ShiftLeft(result, 1, result);
            result[0] |= (value[i / 64] >> (i % 64)) & 1;

            ulong borrow = Sub(result, modulus, difference);
            ConditionalCopy(overflow | (1 - borrow), result, difference);
        }
    }

    // ========================================================================
    // Shifts
    // ========================================================================

    /// <summary>
    /// Shifts <paramref name="a"/> left by <paramref name="bits"/> positions, storing the result in <paramref name="result"/>.
    /// </summary>
    /// <param name="a">Operand (little-endian limbs).</param>
    /// <param name="bits">Number of bits to shift (0 to 63).</param>
    /// <param name="result">Destination (same length as <paramref name="a"/>). May alias <paramref name="a"/>.</param>
    /// <returns>The bits shifted out from the most significant limb.</returns>
    public static ulong ShiftLeft(ReadOnlySpan<ulong> a, int bits, Span<ulong> result)
    {
        if (bits == 0)
        {
            a.CopyTo(result);
            return 0;
        }

        int n = a.Length;
        int rShift = 64 - bits;
        ulong carry = 0;
        for (int i = 0; i < n; i++)
        {
            ulong cur = a[i];
            result[i] = (cur << bits) | carry;
            carry = cur >> rShift;
        }

        return carry;
    }

    /// <summary>
    /// Shifts <paramref name="a"/> right by <paramref name="bits"/> positions, storing the result in <paramref name="result"/>.
    /// </summary>
    /// <param name="a">Operand (little-endian limbs).</param>
    /// <param name="bits">Number of bits to shift (0 to 63).</param>
    /// <param name="result">Destination (same length as <paramref name="a"/>). May alias <paramref name="a"/>.</param>
    /// <returns>The bits shifted out from the least significant limb.</returns>
    public static ulong ShiftRight(ReadOnlySpan<ulong> a, int bits, Span<ulong> result)
    {
        if (bits == 0)
        {
            a.CopyTo(result);
            return 0;
        }

        int n = a.Length;
        int lShift = 64 - bits;
        ulong carry = 0;
        for (int i = n - 1; i >= 0; i--)
        {
            ulong cur = a[i];
            result[i] = (cur >> bits) | carry;
            carry = cur << lShift;
        }

        return carry;
    }

    /// <summary>
    /// Shifts <paramref name="a"/> left by whole limbs (multiples of 64 bits).
    /// </summary>
    /// <param name="a">Operand (little-endian limbs).</param>
    /// <param name="limbCount">Number of limbs to shift.</param>
    /// <param name="result">Destination (same length as <paramref name="a"/>). Must not alias <paramref name="a"/>.</param>
    public static void ShiftLeftLimbs(ReadOnlySpan<ulong> a, int limbCount, Span<ulong> result)
    {
        result.Clear();
        int n = a.Length;
        if (limbCount >= n) return;
        a[..(n - limbCount)].CopyTo(result[limbCount..]);
    }

    // ========================================================================
    // Multiplication
    // ========================================================================

    /// <summary>
    /// Computes the full product <paramref name="a"/> × <paramref name="b"/>.
    /// </summary>
    /// <param name="a">First operand (little-endian limbs, length n).</param>
    /// <param name="b">Second operand (little-endian limbs, length m).</param>
    /// <param name="result">Destination (length n + m). Must be zeroed before call. Must not alias <paramref name="a"/> or <paramref name="b"/>.</param>
    /// <remarks>
    /// Uses schoolbook (grade-school) O(n·m) multiplication.
    /// For RSA-sized operands, this is sufficient; Karatsuba can be added later for large key sizes.
    /// </remarks>
    public static void Mul(ReadOnlySpan<ulong> a, ReadOnlySpan<ulong> b, Span<ulong> result)
    {
        int n = a.Length;
        int m = b.Length;

        for (int i = 0; i < n; i++)
        {
            ulong carry = 0;
            ulong ai = a[i];
            for (int j = 0; j < m; j++)
            {
                ulong hi = Mul128(ai, b[j], out ulong lo);

                // Add lo to result[i+j]
                ulong sum = result[i + j] + lo;
                ulong c1 = sum < lo ? 1UL : 0UL;

                // Add carry
                ulong sum2 = sum + carry;
                ulong c2 = sum2 < sum ? 1UL : 0UL;

                result[i + j] = sum2;
                carry = hi + c1 + c2;
            }

            result[i + m] = carry;
        }
    }

    /// <summary>
    /// Computes <paramref name="a"/> × <paramref name="word"/>, storing the result in <paramref name="result"/>.
    /// </summary>
    /// <param name="a">Operand (little-endian limbs, length n).</param>
    /// <param name="word">Single-limb multiplier.</param>
    /// <param name="result">Destination (length n + 1 or n if overflow is ignored). Must not alias <paramref name="a"/>.</param>
    /// <returns>The carry out (the extra limb).</returns>
    public static ulong MulWord(ReadOnlySpan<ulong> a, ulong word, Span<ulong> result)
    {
        int n = a.Length;
        ulong carry = 0;
        for (int i = 0; i < n; i++)
        {
            ulong hi = Mul128(a[i], word, out ulong lo);
            ulong sum = lo + carry;
            carry = hi + (sum < lo ? 1UL : 0UL);
            result[i] = sum;
        }

        return carry;
    }

    /// <summary>
    /// Computes <paramref name="a"/>², storing the result in <paramref name="result"/>.
    /// </summary>
    /// <param name="a">Operand (little-endian limbs, length n).</param>
    /// <param name="result">Destination (length 2n). Must be zeroed before call. Must not alias <paramref name="a"/>.</param>
    /// <remarks>
    /// Optimized squaring uses the symmetry a[i]×a[j] = a[j]×a[i], computing
    /// off-diagonal products once and doubling, then adding diagonal products.
    /// This needs fewer multiplications than <see cref="Mul"/>.
    /// </remarks>
    public static void Square(ReadOnlySpan<ulong> a, Span<ulong> result)
    {
        int n = a.Length;

        // Step 1: Compute off-diagonal products (i < j) and add once
        for (int i = 0; i < n; i++)
        {
            ulong carry = 0;
            ulong ai = a[i];
            for (int j = i + 1; j < n; j++)
            {
                ulong hi = Mul128(ai, a[j], out ulong lo);

                ulong sum = result[i + j] + lo;
                ulong c1 = sum < lo ? 1UL : 0UL;
                ulong sum2 = sum + carry;
                ulong c2 = sum2 < sum ? 1UL : 0UL;

                result[i + j] = sum2;
                carry = hi + c1 + c2;
            }

            result[i + n] += carry;
        }

        // Step 2: Double the off-diagonal sum (shift left by 1 bit)
        ulong shiftCarry = ShiftLeft(result, 1, result);
        _ = shiftCarry; // top bit should be zero for properly-sized result

        // Step 3: Add diagonal products a[i]×a[i]
        ulong diagCarry = 0;
        for (int i = 0; i < n; i++)
        {
            ulong hi = Mul128(a[i], a[i], out ulong lo);

            ulong sum = result[2 * i] + lo;
            ulong c1 = sum < lo ? 1UL : 0UL;
            ulong sum2 = sum + diagCarry;
            ulong c2 = sum2 < sum ? 1UL : 0UL;

            result[2 * i] = sum2;

            ulong sum3 = result[2 * i + 1] + hi;
            ulong c3 = sum3 < hi ? 1UL : 0UL;
            ulong sum4 = sum3 + c1 + c2;
            ulong c4 = sum4 < sum3 ? 1UL : 0UL;

            result[2 * i + 1] = sum4;
            diagCarry = c3 + c4;
        }
    }

    // ========================================================================
    // Conditional Operations
    // ========================================================================

    /// <summary>
    /// Conditionally copies <paramref name="src"/> into <paramref name="dst"/> based on <paramref name="condition"/>.
    /// </summary>
    /// <param name="condition">If 1, copies; if 0, does nothing. Must be 0 or 1.</param>
    /// <param name="dst">Destination buffer.</param>
    /// <param name="src">Source buffer (same length as <paramref name="dst"/>).</param>
    /// <remarks>
    /// Executes the same operations regardless of <paramref name="condition"/>.
    /// </remarks>
    public static void ConditionalCopy(ulong condition, Span<ulong> dst, ReadOnlySpan<ulong> src)
    {
        ulong mask = 0UL - condition; // 0 → 0x0, 1 → 0xFFFF...
        for (int i = 0; i < dst.Length; i++)
        {
            dst[i] = dst[i] ^ (mask & (dst[i] ^ src[i]));
        }
    }

    /// <summary>
    /// Conditionally swaps <paramref name="a"/> and <paramref name="b"/> based on <paramref name="condition"/>.
    /// </summary>
    /// <param name="condition">If 1, swaps; if 0, does nothing. Must be 0 or 1.</param>
    /// <param name="a">First buffer.</param>
    /// <param name="b">Second buffer (same length as <paramref name="a"/>).</param>
    public static void ConditionalSwap(ulong condition, Span<ulong> a, Span<ulong> b)
    {
        ulong mask = 0UL - condition;
        for (int i = 0; i < a.Length; i++)
        {
            ulong diff = mask & (a[i] ^ b[i]);
            a[i] ^= diff;
            b[i] ^= diff;
        }
    }

    // ========================================================================
    // Utility
    // ========================================================================

    /// <summary>
    /// Returns the number of significant bits in the multi-precision integer.
    /// </summary>
    /// <param name="a">The value (little-endian limbs).</param>
    /// <returns>The bit length, or 0 if the value is zero.</returns>
    public static int BitLength(ReadOnlySpan<ulong> a)
    {
        for (int i = a.Length - 1; i >= 0; i--)
        {
            if (a[i] != 0)
            {
                return i * 64 + (64 - LeadingZeroCount(a[i]));
            }
        }

        return 0;
    }

    /// <summary>
    /// Sets a multi-precision integer from a single <see cref="ulong"/> word.
    /// </summary>
    /// <param name="result">Destination buffer. All limbs beyond the first are zeroed.</param>
    /// <param name="value">The value to set.</param>
    public static void SetWord(Span<ulong> result, ulong value)
    {
        result.Clear();
        if (result.Length > 0)
        {
            result[0] = value;
        }
    }

    /// <summary>
    /// Copies a big-endian byte array into a little-endian limb span.
    /// </summary>
    /// <param name="bigEndianBytes">Source bytes in big-endian order (MSB first); leading zero bytes are allowed.</param>
    /// <param name="result">Destination limb span (little-endian); limbs above the value are set to zero.</param>
    /// <exception cref="ArgumentException">The value does not fit in <paramref name="result"/>.</exception>
    public static void FromBigEndianBytes(ReadOnlySpan<byte> bigEndianBytes, Span<ulong> result)
    {
        int excessLength = bigEndianBytes.Length - (result.Length * sizeof(UInt64));
        if (excessLength > 0)
        {
            byte excess = 0;
            foreach (byte value in bigEndianBytes.Slice(0, excessLength))
            {
                excess |= value;
            }

            if (excess != 0) throw new ArgumentException("The value does not fit in the destination.", nameof(result));
            bigEndianBytes = bigEndianBytes.Slice(excessLength);
        }

        int limb = 0;
        int remaining = bigEndianBytes.Length;
        while (remaining >= sizeof(UInt64))
        {
            remaining -= sizeof(UInt64);
            result[limb++] = BinaryPrimitives.ReadUInt64BigEndian(bigEndianBytes.Slice(remaining));
        }

        if (remaining > 0)
        {
            result[limb++] = BinaryLoad.ReadUInt64BigEndianPadded(bigEndianBytes.Slice(0, remaining)) >> ((sizeof(UInt64) - remaining) * 8);
        }

        result.Slice(limb).Clear();
    }

    /// <summary>
    /// Exports a little-endian limb span to a big-endian byte array.
    /// </summary>
    /// <param name="a">Source limbs (little-endian).</param>
    /// <param name="bigEndianBytes">Destination bytes in big-endian order. Length determines output size (left-padded with zeros).</param>
    /// <exception cref="ArgumentException">The value does not fit in <paramref name="bigEndianBytes"/>.</exception>
    public static void ToBigEndianBytes(ReadOnlySpan<ulong> a, Span<byte> bigEndianBytes)
    {
        int fullLimbs = bigEndianBytes.Length / 8;
        int topLength = bigEndianBytes.Length % 8;
        int writtenLimbs = topLength == 0 ? fullLimbs : fullLimbs + 1;

        ulong excess = 0;
        for (int i = writtenLimbs; i < a.Length; i++)
        {
            excess |= a[i];
        }

        ulong topLimb = topLength != 0 && fullLimbs < a.Length ? a[fullLimbs] : 0;
        if (topLength != 0) excess |= topLimb >> (topLength * 8);
        if (excess != 0) throw new ArgumentException("The value does not fit in the destination.", nameof(bigEndianBytes));

        int limb = 0;
        int remaining = bigEndianBytes.Length;
        while (remaining >= sizeof(UInt64) && limb < a.Length)
        {
            remaining -= sizeof(UInt64);
            BinaryPrimitives.WriteUInt64BigEndian(bigEndianBytes.Slice(remaining), a[limb++]);
        }

        if (limb < a.Length)
        {
            BinaryStore.WriteUInt64BigEndianTruncated(topLimb << ((sizeof(UInt64) - remaining) * 8), bigEndianBytes.Slice(0, remaining));
        }
        else
        {
            bigEndianBytes.Slice(0, remaining).Clear();
        }
    }

    /// <summary>
    /// Copies little-endian bytes into a limb span.
    /// </summary>
    /// <param name="littleEndianBytes">Source bytes in little-endian order (LSB first).</param>
    /// <param name="result">Destination limb span (little-endian); limbs above the value are set to zero.</param>
    /// <exception cref="ArgumentException"><paramref name="littleEndianBytes"/> is longer than <paramref name="result"/>.</exception>
    public static void FromLittleEndianBytes(ReadOnlySpan<byte> littleEndianBytes, Span<ulong> result)
    {
        if (littleEndianBytes.Length > result.Length * sizeof(UInt64)) throw new ArgumentException("The value does not fit in the destination.", nameof(result));

        int offset = 0;
        int limb = 0;
        int remaining = littleEndianBytes.Length;
        while (remaining >= sizeof(UInt64))
        {
            result[limb++] = BinaryPrimitives.ReadUInt64LittleEndian(littleEndianBytes.Slice(offset, sizeof(UInt64)));
            offset += sizeof(UInt64);
            remaining -= sizeof(UInt64);
        }

        if (remaining > 0)
        {
            result[limb++] = BinaryLoad.ReadUInt64LittleEndianPadded(littleEndianBytes[offset..]);
        }

        result.Slice(limb).Clear();
    }

    /// <summary>
    /// Exports a limb span to little-endian bytes.
    /// </summary>
    /// <param name="a">Source limbs (little-endian).</param>
    /// <param name="littleEndianBytes">Destination bytes in little-endian order, padded with zeros; a value that does not fit is truncated.</param>
    public static void ToLittleEndianBytes(ReadOnlySpan<ulong> a, Span<byte> littleEndianBytes)
    {
        int offset = 0;
        int limb = 0;
        int remaining = Math.Min(littleEndianBytes.Length, a.Length * sizeof(ulong));
        while (remaining >= sizeof(UInt64))
        {
            BinaryPrimitives.WriteUInt64LittleEndian(littleEndianBytes.Slice(offset), a[limb++]);
            offset += sizeof(UInt64);
            remaining -= sizeof(UInt64);
        }

        if (remaining > 0)
        {
            BinaryStore.WriteUInt64LittleEndianTruncated(a[limb], littleEndianBytes.Slice(offset));
        }
        else
        {
            littleEndianBytes.Slice(offset).Clear();
        }
    }

    // ========================================================================
    // Internal Helpers
    // ========================================================================

    /// <summary>
    /// Returns 1 if <paramref name="a"/> &gt; <paramref name="b"/>, 0 otherwise, without a branch.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong ConstantTimeGt(ulong a, ulong b)
    {
        // Detect borrow in (b - a): borrow occurs iff a > b.
        ulong diff = b - a;
        ulong borrow = ((~b & a) | (~(b ^ a) & diff)) >> 63;
        return borrow;
    }

    /// <summary>
    /// Counts leading zero bits in a 64-bit value.
    /// </summary>
#if NET8_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int LeadingZeroCount(ulong value)
    {
        return System.Numerics.BitOperations.LeadingZeroCount(value);
#else
    private static int LeadingZeroCount(ulong value)
    {
        if (value == 0) return 64;
        int n = 0;
        if (value <= 0x00000000FFFFFFFFUL) { n += 32; value <<= 32; }
        if (value <= 0x0000FFFFFFFFFFFFUL) { n += 16; value <<= 16; }
        if (value <= 0x00FFFFFFFFFFFFFFUL) { n += 8; value <<= 8; }
        if (value <= 0x0FFFFFFFFFFFFFFFUL) { n += 4; value <<= 4; }
        if (value <= 0x3FFFFFFFFFFFFFFFUL) { n += 2; value <<= 2; }
        if (value <= 0x7FFFFFFFFFFFFFFFUL) { n += 1; }
        return n;
#endif
    }
}

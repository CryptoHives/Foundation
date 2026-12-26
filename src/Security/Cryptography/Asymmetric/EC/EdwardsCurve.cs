// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using System;

/// <summary>
/// The curves of Ed25519 and Ed448 (RFC 8032): a·x² + y² = 1 + d·x²·y² with a = −1 or a = 1.
/// </summary>
/// <remarks>
/// <para>
/// A point is one span with the extended coordinates X, Y, Z and T in Montgomery form, where x = X/Z, y = Y/Z and T = X·Y/Z.
/// The addition is complete on both curves, so it needs no special cases.
/// </para>
/// <para>
/// Methods with secret input are written to avoid branches and memory accesses that depend on it. The JIT gives no
/// guarantee of constant time.
/// </para>
/// </remarks>
internal sealed class EdwardsCurve
{
    private const int TemporaryCount = 8;

    private readonly MontgomeryContext _field;
    private readonly MontgomeryContext _order;
    private readonly bool _aIsMinusOne;
    private readonly int _n;
    private readonly ulong[] _one;
    private readonly ulong[] _d;
    private readonly ulong[] _inverseExponent;
    private readonly ulong[] _rootExponent;
    private readonly ulong[]? _rootOfMinusOne;
    private readonly ulong[] _basePoint;

    private EdwardsCurve(int encodedSize, bool aIsMinusOne, ulong[] p, ulong[] d, ulong[] order, ulong[] basePointY)
    {
        EncodedSize = encodedSize;
        _aIsMinusOne = aIsMinusOne;
        _field = new MontgomeryContext(p);
        _order = new MontgomeryContext(order);
        _n = p.Length;

        _one = new ulong[_n];
        BigUInt.SetWord(_one, 1);
        _field.ToMontgomery(_one, _one);
        _d = new ulong[_n];
        _field.ToMontgomery(d, _d);
        _inverseExponent = new ulong[_n];
        BigUInt.SubWord(p, 2, _inverseExponent);

        // A square root is u^((p + 1) / 4) if p mod 4 = 3, and u^((p + 3) / 8) up to a factor √−1 if p mod 8 = 5.
        bool hasRootOfMinusOne = (p[0] & 3) == 1;
        _rootExponent = new ulong[_n];
        BigUInt.AddWord(p, hasRootOfMinusOne ? 3UL : 1UL, _rootExponent);
        BigUInt.ShiftRight(_rootExponent, hasRootOfMinusOne ? 3 : 2, _rootExponent);
        if (hasRootOfMinusOne)
        {
            var two = new ulong[_n];
            var exponent = new ulong[_n];
            BigUInt.SetWord(two, 2);
            BigUInt.ShiftRight(p, 2, exponent);
            _rootOfMinusOne = new ulong[_n];
            _field.ModExp(two, exponent, _rootOfMinusOne);
            _field.ToMontgomery(_rootOfMinusOne, _rootOfMinusOne);
        }

        // The x-coordinate of both base points is even.
        byte[] encoded = new byte[encodedSize];
        BigUInt.ToLittleEndianBytes(basePointY, encoded.AsSpan(0, _n * sizeof(ulong)));
        _basePoint = new ulong[PointLimbs];
        if (!TryDecode(encoded, _basePoint)) throw new InvalidOperationException("The base point is not on the curve.");
    }

    /// <summary>
    /// Gets the curve of Ed25519, with p = 2²⁵⁵ − 19 and a = −1.
    /// </summary>
    public static EdwardsCurve Ed25519 { get; } = new(32, aIsMinusOne: true,
        p: [0xFFFFFFFFFFFFFFEDUL, 0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 0x7FFFFFFFFFFFFFFFUL],
        d: [0x75EB4DCA135978A3UL, 0x00700A4D4141D8ABUL, 0x8CC740797779E898UL, 0x52036CEE2B6FFE73UL],
        order: [0x5812631A5CF5D3EDUL, 0x14DEF9DEA2F79CD6UL, 0x0000000000000000UL, 0x1000000000000000UL],
        basePointY: [0x6666666666666658UL, 0x6666666666666666UL, 0x6666666666666666UL, 0x6666666666666666UL]);

    /// <summary>
    /// Gets the curve of Ed448, with p = 2⁴⁴⁸ − 2²²⁴ − 1 and a = 1.
    /// </summary>
    public static EdwardsCurve Ed448 { get; } = new(57, aIsMinusOne: false,
        p: [
            0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFEFFFFFFFFUL,
            0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL],
        d: [
            0xFFFFFFFFFFFF6756UL, 0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFEFFFFFFFFUL,
            0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL],
        order: [
            0x2378C292AB5844F3UL, 0x216CC2728DC58F55UL, 0xC44EDB49AED63690UL, 0xFFFFFFFF7CCA23E9UL,
            0xFFFFFFFFFFFFFFFFUL, 0xFFFFFFFFFFFFFFFFUL, 0x3FFFFFFFFFFFFFFFUL],
        basePointY: [
            0x9808795BF230FA14UL, 0xFDBD132C4ED7C8ADUL, 0x3AD3FF1CE67C39C4UL, 0x87789C1E05A0C2D7UL,
            0x4BEA73736CA39840UL, 0x8876203756C9C762UL, 0x693F46716EB6BC24UL]);

    /// <summary>
    /// Gets the size in bytes of an encoded point, and of an encoded scalar.
    /// </summary>
    public int EncodedSize { get; }

    /// <summary>
    /// Gets the number of limbs of a scalar.
    /// </summary>
    public int ScalarLimbs => _n;

    /// <summary>
    /// Gets the number of limbs of a point.
    /// </summary>
    public int PointLimbs => 4 * _n;

    /// <summary>
    /// Computes k·B for the base point B.
    /// </summary>
    /// <param name="k">The scalar, which may be secret and may exceed the order.</param>
    /// <param name="encoded">Receives the encoded point.</param>
    public void MultiplyBase(ReadOnlySpan<ulong> k, Span<byte> encoded)
    {
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[(8 + TemporaryCount) * _n]);
        Span<ulong> result = secrets.Take(PointLimbs);
        Span<ulong> sum = secrets.Take(PointLimbs);
        Span<ulong> temporary = secrets.Take(TemporaryCount * _n);

        // Processes every bit of the limbs. Stopping at the highest set bit would reveal the length of the nonce
        // through the execution time, which is enough to recover the private key.
        SetIdentity(result);
        for (int i = _n * 64 - 1; i >= 0; i--)
        {
            Double(result, result, temporary);
            Add(result, _basePoint, sum, temporary);
            BigUInt.ConditionalCopy((k[i / 64] >> (i % 64)) & 1, result, sum);
        }

        Encode(result, encoded);
    }

    /// <summary>
    /// Computes s·B − k·P for the base point B. The execution time depends on the values, so they must be public.
    /// </summary>
    /// <param name="s">The scalar of the base point.</param>
    /// <param name="k">The scalar of <paramref name="point"/>.</param>
    /// <param name="point">The point P.</param>
    /// <param name="encoded">Receives the encoded point.</param>
    public void MultiplyBaseAndSubtractPublic(
        ReadOnlySpan<ulong> s, ReadOnlySpan<ulong> k, ReadOnlySpan<ulong> point, Span<byte> encoded)
    {
        Span<ulong> temporary = stackalloc ulong[TemporaryCount * _n];
        Span<ulong> zero = stackalloc ulong[_n];
        zero.Clear();

        Span<ulong> negated = stackalloc ulong[PointLimbs];
        point.CopyTo(negated);
        _field.ModSub(zero, X(point), X(negated));
        _field.ModSub(zero, T(point), T(negated));

        Span<ulong> both = stackalloc ulong[PointLimbs];
        Add(_basePoint, negated, both, temporary);

        Span<ulong> result = stackalloc ulong[PointLimbs];
        SetIdentity(result);
        for (int i = Math.Max(BigUInt.BitLength(s), BigUInt.BitLength(k)) - 1; i >= 0; i--)
        {
            Double(result, result, temporary);

            bool addBase = ((s[i / 64] >> (i % 64)) & 1) != 0;
            bool addPoint = ((k[i / 64] >> (i % 64)) & 1) != 0;
            if (addBase && addPoint) Add(result, both, result, temporary);
            else if (addBase) Add(result, _basePoint, result, temporary);
            else if (addPoint) Add(result, negated, result, temporary);
        }

        Encode(result, encoded);
    }

    /// <summary>
    /// Decodes a public point (RFC 8032 sections 5.1.3 and 5.2.3).
    /// </summary>
    /// <param name="encoded">The encoded point, of <see cref="EncodedSize"/> bytes.</param>
    /// <param name="point">Receives the point.</param>
    /// <returns><see langword="false"/> if the encoding is not canonical or the point is not on the curve.</returns>
    public bool TryDecode(ReadOnlySpan<byte> encoded, Span<ulong> point)
    {
        Span<byte> yBytes = stackalloc byte[EncodedSize];
        encoded.CopyTo(yBytes);
        ulong sign = (ulong)yBytes[^1] >> 7;
        yBytes[^1] &= 0x7F;

        Span<ulong> normal = stackalloc ulong[_n];
        int limbBytes = _n * sizeof(ulong);
        if (EncodedSize > limbBytes && yBytes[limbBytes] != 0) return false;
        BigUInt.FromLittleEndianBytes(yBytes[..limbBytes], normal);
        if (BigUInt.Compare(normal, _field.Modulus) >= 0) return false;

        Span<ulong> x = X(point);
        Span<ulong> y = Y(point);
        _field.ToMontgomery(normal, y);
        _one.CopyTo(Z(point));

        // x² = (y² − 1) / (d·y² − a). The divisor is never zero, as d is not a square.
        Span<ulong> square = stackalloc ulong[_n];
        Span<ulong> divisor = stackalloc ulong[_n];
        _field.MontSquare(y, square);
        _field.MontMul(square, _d, divisor);
        if (_aIsMinusOne) _field.ModAdd(divisor, _one, divisor);
        else _field.ModSub(divisor, _one, divisor);
        _field.ModSub(square, _one, square);
        Invert(divisor, divisor);
        _field.MontMul(square, divisor, square);

        _field.FromMontgomery(square, normal);
        _field.ModExp(normal, _rootExponent, x);
        _field.ToMontgomery(x, x);

        Span<ulong> check = stackalloc ulong[_n];
        _field.MontSquare(x, check);
        if (!BigUInt.ConstantTimeEqual(check, square))
        {
            if (_rootOfMinusOne is null) return false;

            _field.MontMul(x, _rootOfMinusOne, x);
            _field.MontSquare(x, check);
            if (!BigUInt.ConstantTimeEqual(check, square)) return false;
        }

        _field.FromMontgomery(x, normal);
        if (BigUInt.IsZero(normal) && sign != 0) return false;
        if ((normal[0] & 1) != sign)
        {
            check.Clear();
            _field.ModSub(check, x, x);
        }

        _field.MontMul(x, y, T(point));
        return true;
    }

    /// <summary>
    /// Decodes a public scalar.
    /// </summary>
    /// <param name="encoded">The scalar (little-endian), of <see cref="EncodedSize"/> bytes.</param>
    /// <param name="scalar">Receives the scalar.</param>
    /// <returns><see langword="false"/> if the scalar is not less than the order.</returns>
    public bool TryDecodeScalar(ReadOnlySpan<byte> encoded, Span<ulong> scalar)
    {
        int limbBytes = _n * sizeof(ulong);
        if (EncodedSize > limbBytes && encoded[limbBytes] != 0) return false;

        BigUInt.FromLittleEndianBytes(encoded[..limbBytes], scalar);
        return BigUInt.Compare(scalar, _order.Modulus) < 0;
    }

    /// <summary>
    /// Reduces a hash modulo the order.
    /// </summary>
    /// <param name="hash">The hash (little-endian), which may be secret.</param>
    /// <param name="scalar">Receives the scalar.</param>
    public void ReduceScalar(ReadOnlySpan<byte> hash, Span<ulong> scalar)
    {
        int limbs = (hash.Length + sizeof(ulong) - 1) / sizeof(ulong);
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[limbs]);
        Span<ulong> wide = secrets.Take(limbs);
        BigUInt.FromLittleEndianBytes(hash, wide);
        BigUInt.ModReduce(wide, _order.Modulus, scalar);
    }

    /// <summary>
    /// Computes r + k·s modulo the order.
    /// </summary>
    /// <param name="r">The secret nonce, less than the order.</param>
    /// <param name="k">The factor, less than the order.</param>
    /// <param name="s">The secret scalar, which may exceed the order.</param>
    /// <param name="encoded">Receives the result (little-endian), of <see cref="EncodedSize"/> bytes.</param>
    public void MultiplyAddScalar(ReadOnlySpan<ulong> r, ReadOnlySpan<ulong> k, ReadOnlySpan<ulong> s, Span<byte> encoded)
    {
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[2 * _n]);
        Span<ulong> product = secrets.Take(_n);
        Span<ulong> sum = secrets.Take(_n);

        // The product of k and s·R is k·s; the conversion also reduces s.
        _order.ToMontgomery(s, product);
        _order.MontMul(k, product, product);
        _order.ModAdd(product, r, sum);

        encoded.Clear();
        BigUInt.ToLittleEndianBytes(sum, encoded[..(_n * sizeof(ulong))]);
    }

    private Span<ulong> X(Span<ulong> point) => point.Slice(0, _n);

    private Span<ulong> Y(Span<ulong> point) => point.Slice(_n, _n);

    private Span<ulong> Z(Span<ulong> point) => point.Slice(2 * _n, _n);

    private Span<ulong> T(Span<ulong> point) => point.Slice(3 * _n, _n);

    private ReadOnlySpan<ulong> X(ReadOnlySpan<ulong> point) => point.Slice(0, _n);

    private ReadOnlySpan<ulong> Y(ReadOnlySpan<ulong> point) => point.Slice(_n, _n);

    private ReadOnlySpan<ulong> Z(ReadOnlySpan<ulong> point) => point.Slice(2 * _n, _n);

    private ReadOnlySpan<ulong> T(ReadOnlySpan<ulong> point) => point.Slice(3 * _n, _n);

    private void SetIdentity(Span<ulong> point)
    {
        point.Clear();
        _one.CopyTo(Y(point));
        _one.CopyTo(Z(point));
    }

    /// <summary>
    /// Computes p + q with the formulas add-2008-hwcd. The result may be one of the operands.
    /// </summary>
    private void Add(ReadOnlySpan<ulong> p, ReadOnlySpan<ulong> q, Span<ulong> result, Span<ulong> temporary)
    {
        Span<ulong> a = temporary.Slice(0, _n);
        Span<ulong> b = temporary.Slice(_n, _n);
        Span<ulong> c = temporary.Slice(2 * _n, _n);
        Span<ulong> d = temporary.Slice(3 * _n, _n);
        Span<ulong> e = temporary.Slice(4 * _n, _n);
        Span<ulong> f = temporary.Slice(5 * _n, _n);
        Span<ulong> g = temporary.Slice(6 * _n, _n);
        Span<ulong> h = temporary.Slice(7 * _n, _n);

        _field.MontMul(X(p), X(q), a);
        _field.MontMul(Y(p), Y(q), b);
        _field.MontMul(T(p), T(q), c);
        _field.MontMul(c, _d, c);
        _field.MontMul(Z(p), Z(q), d);

        // E = (X1 + Y1)·(X2 + Y2) − A − B, F = D − C, G = D + C, H = B − a·A
        _field.ModAdd(X(p), Y(p), f);
        _field.ModAdd(X(q), Y(q), g);
        _field.MontMul(f, g, e);
        _field.ModSub(e, a, e);
        _field.ModSub(e, b, e);
        _field.ModSub(d, c, f);
        _field.ModAdd(d, c, g);
        if (_aIsMinusOne) _field.ModAdd(b, a, h);
        else _field.ModSub(b, a, h);

        SetProducts(e, f, g, h, result);
    }

    /// <summary>
    /// Computes 2·p with the formulas dbl-2008-hwcd. The result may be the operand.
    /// </summary>
    private void Double(ReadOnlySpan<ulong> p, Span<ulong> result, Span<ulong> temporary)
    {
        Span<ulong> a = temporary.Slice(0, _n);
        Span<ulong> b = temporary.Slice(_n, _n);
        Span<ulong> c = temporary.Slice(2 * _n, _n);
        Span<ulong> e = temporary.Slice(3 * _n, _n);
        Span<ulong> f = temporary.Slice(4 * _n, _n);
        Span<ulong> g = temporary.Slice(5 * _n, _n);
        Span<ulong> h = temporary.Slice(6 * _n, _n);

        _field.MontSquare(X(p), a);
        _field.MontSquare(Y(p), b);
        _field.MontSquare(Z(p), c);
        _field.ModAdd(c, c, c);

        // E = (X1 + Y1)² − A − B, G = a·A + B, F = G − C, H = a·A − B
        _field.ModAdd(X(p), Y(p), e);
        _field.MontSquare(e, e);
        _field.ModSub(e, a, e);
        _field.ModSub(e, b, e);
        if (_aIsMinusOne)
        {
            // F and H have the opposite sign, which negates all four coordinates and so gives the same point.
            _field.ModSub(b, a, g);
            _field.ModSub(c, g, f);
            _field.ModAdd(a, b, h);
        }
        else
        {
            _field.ModAdd(a, b, g);
            _field.ModSub(g, c, f);
            _field.ModSub(a, b, h);
        }

        SetProducts(e, f, g, h, result);
    }

    private void SetProducts(
        ReadOnlySpan<ulong> e, ReadOnlySpan<ulong> f, ReadOnlySpan<ulong> g, ReadOnlySpan<ulong> h, Span<ulong> result)
    {
        _field.MontMul(e, f, X(result));
        _field.MontMul(g, h, Y(result));
        _field.MontMul(f, g, Z(result));
        _field.MontMul(e, h, T(result));
    }

    private void Encode(ReadOnlySpan<ulong> point, Span<byte> encoded)
    {
        // Z would reveal parts of a secret scalar.
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[2 * _n]);
        Span<ulong> inverse = secrets.Take(_n);
        Span<ulong> value = secrets.Take(_n);
        Invert(Z(point), inverse);

        _field.MontMul(Y(point), inverse, value);
        _field.FromMontgomery(value, value);
        encoded.Clear();
        BigUInt.ToLittleEndianBytes(value, encoded[..(_n * sizeof(ulong))]);

        _field.MontMul(X(point), inverse, value);
        _field.FromMontgomery(value, value);
        encoded[EncodedSize - 1] |= (byte)((value[0] & 1) << 7);
    }

    private void Invert(ReadOnlySpan<ulong> value, Span<ulong> result)
    {
        _field.FromMontgomery(value, result);
        _field.ModExp(result, _inverseExponent, result);
        _field.ToMontgomery(result, result);
    }
}

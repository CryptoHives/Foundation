// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using System;
using System.Security.Cryptography;

/// <summary>
/// Provides ECDSA signature generation and verification using RFC 6979 deterministic k.
/// </summary>
internal static class ECDsaCore
{
    /// <summary>
    /// Signs a hash using ECDSA with deterministic k (RFC 6979).
    /// </summary>
    /// <param name="hash">The hash to sign.</param>
    /// <param name="privateKey">The private key d (big-endian).</param>
    /// <param name="curve">The elliptic curve.</param>
    /// <param name="hashAlgorithm">The hash algorithm used to produce <paramref name="hash"/>.</param>
    /// <returns>The signature (r, s) as big-endian byte arrays.</returns>
    public static (byte[] r, byte[] s) Sign(
        ReadOnlySpan<byte> hash,
        ReadOnlySpan<byte> privateKey,
        WeierstrassCurve curve,
        HashAlgorithmName hashAlgorithm)
    {
        var ec = new ECMath(curve);
        int n = curve.LimbCount;
        int fs = curve.FieldSize;
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[9 * n]);

        Span<ulong> order = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(curve.N, order);

        Span<ulong> d = secrets.Take(n);
        BigUInt.FromBigEndianBytes(privateKey, d);

        byte[] truncHash = BitsToOctets(hash, curve);

        Span<ulong> z = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(truncHash, z);

        // Generate deterministic k using RFC 6979
        Span<ulong> k = secrets.Take(n);
        Rfc6979K(d, truncHash, curve, hashAlgorithm, k);

        // Compute R = k·G
        byte[] rxBytes = new byte[fs];
        byte[] ryBytes = new byte[fs];
        ec.ScalarMulBase(k, rxBytes, ryBytes);

        // r = Rx mod n
        Span<ulong> rxLimbs = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(rxBytes, rxLimbs);

        // Reduce r mod n if needed
        Span<ulong> r = stackalloc ulong[n];
        rxLimbs.CopyTo(r);
        Span<ulong> temp = stackalloc ulong[n];
        ulong borrow = BigUInt.Sub(r, order, temp);
        BigUInt.ConditionalCopy(1 - borrow, r, temp);

        // s = k⁻¹ · (z + r·d) mod n
        var nCtx = new MontgomeryContext(order);

        Span<ulong> rd = secrets.Take(n);
        Span<ulong> rMont = stackalloc ulong[n];
        Span<ulong> dMont = secrets.Take(n);
        Span<ulong> rdMont = secrets.Take(n);

        nCtx.ToMontgomery(r, rMont);
        nCtx.ToMontgomery(d, dMont);
        nCtx.MontMul(rMont, dMont, rdMont);
        nCtx.FromMontgomery(rdMont, rd);

        // z + r·d mod n
        Span<ulong> zrd = secrets.Take(n);
        nCtx.ModAdd(z, rd, zrd);

        // k⁻¹ mod n via Fermat: k^(n-2) mod n
        Span<ulong> nMinus2 = stackalloc ulong[n];
        BigUInt.SubWord(order, 2, nMinus2);

        Span<ulong> kInv = secrets.Take(n);
        nCtx.ModExp(k, nMinus2, kInv);

        // s = k⁻¹ · (z + r·d) mod n
        Span<ulong> s = stackalloc ulong[n];
        Span<ulong> kInvMont = secrets.Take(n);
        Span<ulong> zrdMont = secrets.Take(n);
        Span<ulong> sMont = stackalloc ulong[n];

        nCtx.ToMontgomery(kInv, kInvMont);
        nCtx.ToMontgomery(zrd, zrdMont);
        nCtx.MontMul(kInvMont, zrdMont, sMont);
        nCtx.FromMontgomery(sMont, s);

        byte[] rResult = new byte[fs];
        byte[] sResult = new byte[fs];
        BigUInt.ToBigEndianBytes(r, rResult);
        BigUInt.ToBigEndianBytes(s, sResult);

        return (rResult, sResult);
    }

    /// <summary>
    /// Verifies an ECDSA signature.
    /// </summary>
    /// <param name="hash">The hash that was signed.</param>
    /// <param name="r">The r component of the signature (big-endian).</param>
    /// <param name="s">The s component of the signature (big-endian).</param>
    /// <param name="publicKeyX">The public key X coordinate (big-endian).</param>
    /// <param name="publicKeyY">The public key Y coordinate (big-endian).</param>
    /// <param name="curve">The elliptic curve.</param>
    /// <returns><c>true</c> if the signature is valid.</returns>
    public static bool Verify(
        ReadOnlySpan<byte> hash,
        ReadOnlySpan<byte> r,
        ReadOnlySpan<byte> s,
        ReadOnlySpan<byte> publicKeyX,
        ReadOnlySpan<byte> publicKeyY,
        WeierstrassCurve curve)
    {
        var ec = new ECMath(curve);
        int n = curve.LimbCount;
        int fs = curve.FieldSize;

        // Longer values would lose their high bytes in the conversion.
        if (r.Length != fs || s.Length != fs || publicKeyX.Length != fs || publicKeyY.Length != fs) return false;

        Span<ulong> order = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(curve.N, order);

        Span<ulong> rLimbs = stackalloc ulong[n];
        Span<ulong> sLimbs = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(r, rLimbs);
        BigUInt.FromBigEndianBytes(s, sLimbs);

        // Check 1 <= r, s < n
        if (BigUInt.IsZero(rLimbs) || BigUInt.Compare(rLimbs, order) >= 0) return false;
        if (BigUInt.IsZero(sLimbs) || BigUInt.Compare(sLimbs, order) >= 0) return false;

        var nCtx = new MontgomeryContext(order);

        byte[] truncHash = BitsToOctets(hash, curve);
        Span<ulong> z = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(truncHash, z);

        // w = s⁻¹ mod n
        Span<ulong> nMinus2 = stackalloc ulong[n];
        BigUInt.SubWord(order, 2, nMinus2);
        Span<ulong> w = stackalloc ulong[n];
        nCtx.ModExp(sLimbs, nMinus2, w);

        // u1 = z·w mod n
        Span<ulong> u1 = stackalloc ulong[n];
        Span<ulong> wMont = stackalloc ulong[n];
        Span<ulong> zMont = stackalloc ulong[n];
        Span<ulong> u1Mont = stackalloc ulong[n];
        nCtx.ToMontgomery(w, wMont);
        nCtx.ToMontgomery(z, zMont);
        nCtx.MontMul(zMont, wMont, u1Mont);
        nCtx.FromMontgomery(u1Mont, u1);

        // u2 = r·w mod n
        Span<ulong> u2 = stackalloc ulong[n];
        Span<ulong> rMont = stackalloc ulong[n];
        Span<ulong> u2Mont = stackalloc ulong[n];
        nCtx.ToMontgomery(rLimbs, rMont);
        nCtx.MontMul(rMont, wMont, u2Mont);
        nCtx.FromMontgomery(u2Mont, u2);

        // P = u1·G + u2·Q (Shamir's trick simplified: compute separately)
        // u1·G
        Span<ulong> gxMont = stackalloc ulong[n];
        Span<ulong> gyMont = stackalloc ulong[n];
        Span<ulong> gx = stackalloc ulong[n];
        Span<ulong> gy = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(curve.Gx, gx);
        BigUInt.FromBigEndianBytes(curve.Gy, gy);
        ec.Field.ToMontgomery(gx, gxMont);
        ec.Field.ToMontgomery(gy, gyMont);

        Span<ulong> p1x = stackalloc ulong[n];
        Span<ulong> p1y = stackalloc ulong[n];
        ec.ScalarMul(u1, gxMont, gyMont, p1x, p1y);

        // u2·Q
        Span<ulong> qxMont = stackalloc ulong[n];
        Span<ulong> qyMont = stackalloc ulong[n];
        Span<ulong> qxLimbs = stackalloc ulong[n];
        Span<ulong> qyLimbs = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(publicKeyX, qxLimbs);
        BigUInt.FromBigEndianBytes(publicKeyY, qyLimbs);
        ec.Field.ToMontgomery(qxLimbs, qxMont);
        ec.Field.ToMontgomery(qyLimbs, qyMont);

        Span<ulong> p2x = stackalloc ulong[n];
        Span<ulong> p2y = stackalloc ulong[n];
        ec.ScalarMul(u2, qxMont, qyMont, p2x, p2y);

        // Add the two points (both in Montgomery affine form)
        // Convert to Jacobian for addition
        Span<ulong> oneMont = stackalloc ulong[n];
        Span<ulong> oneVal = stackalloc ulong[n];
        oneVal.Clear();
        oneVal[0] = 1;
        ec.Field.ToMontgomery(oneVal, oneMont);

        Span<ulong> sumX = stackalloc ulong[n];
        Span<ulong> sumY = stackalloc ulong[n];
        Span<ulong> sumZ = stackalloc ulong[n];
        Span<ulong> temporary = stackalloc ulong[ECMath.TemporaryCount * n];
        if (BigUInt.IsZero(u1))
        {
            // u1·G is the point at infinity, which has no affine form.
            p2x.CopyTo(sumX);
            p2y.CopyTo(sumY);
            oneMont.CopyTo(sumZ);
        }
        else if (BigUInt.Compare(p1x, p2x) == 0 && BigUInt.Compare(p1y, p2y) == 0)
        {
            ec.PointDouble(p1x, p1y, oneMont, sumX, sumY, sumZ, temporary);
        }
        else
        {
            ec.PointAddMixed(p1x, p1y, oneMont, p2x, p2y, sumX, sumY, sumZ, temporary);
        }

        // Convert result to affine
        Span<ulong> affX = stackalloc ulong[n];
        Span<ulong> affY = stackalloc ulong[n];

        // Get affine X by converting from Montgomery Jacobian
        Span<ulong> zNorm = stackalloc ulong[n];
        ec.Field.FromMontgomery(sumZ, zNorm);
        if (BigUInt.IsZero(zNorm)) return false; // point at infinity

        Span<ulong> pLimbs = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(curve.P, pLimbs);
        Span<ulong> pMinus2 = stackalloc ulong[n];
        BigUInt.SubWord(pLimbs, 2, pMinus2);

        Span<ulong> zInv = stackalloc ulong[n];
        ec.Field.ModExp(zNorm, pMinus2, zInv);
        Span<ulong> zInvMont = stackalloc ulong[n];
        ec.Field.ToMontgomery(zInv, zInvMont);
        Span<ulong> zInv2 = stackalloc ulong[n];
        ec.Field.MontSquare(zInvMont, zInv2);

        ec.Field.MontMul(sumX, zInv2, affX);
        ec.Field.FromMontgomery(affX, affX);

        // v = affX mod n
        Span<ulong> v = stackalloc ulong[n];
        affX.CopyTo(v);
        Span<ulong> vTemp = stackalloc ulong[n];
        ulong borrow = BigUInt.Sub(v, order, vTemp);
        BigUInt.ConditionalCopy(1 - borrow, v, vTemp);

        return BigUInt.ConstantTimeEqual(v, rLimbs);
    }

    // ========================================================================
    // RFC 6979 Deterministic K
    // ========================================================================

    /// <summary>
    /// Generates a deterministic nonce k per RFC 6979 §3.2.
    /// </summary>
    private static void Rfc6979K(
        ReadOnlySpan<ulong> privateKey,
        ReadOnlySpan<byte> hash,
        WeierstrassCurve curve,
        HashAlgorithmName hashAlgorithm,
        Span<ulong> k)
    {
        int qLen = curve.FieldSize;
        int hLen = CryptoHelper.GetHashLength(hashAlgorithm);
        int tLen = (qLen + hLen - 1) / hLen * hLen;

        Span<ulong> order = stackalloc ulong[curve.LimbCount];
        BigUInt.FromBigEndianBytes(curve.N, order);
        int orderBits = BigUInt.BitLength(order);

        byte[] key = new byte[hLen];
        using var keySecret = new SecretBuffer<byte>(key);

        // V || separator || int2octets(x) || bits2octets(h1)
        int payloadLength = hLen + 1 + qLen + hash.Length;
        using var secrets = new SecretBuffer<byte>(stackalloc byte[payloadLength + tLen]);
        Span<byte> payload = secrets.Take(payloadLength);
        Span<byte> t = secrets.Take(tLen);
        Span<byte> v = payload[..hLen];

        // Steps b to g
        v.Fill(0x01);
        BigUInt.ToBigEndianBytes(privateKey, payload.Slice(hLen + 1, qLen));
        hash.CopyTo(payload[(hLen + 1 + qLen)..]);
        for (byte separator = 0; separator < 2; separator++)
        {
            payload[hLen] = separator;
            CryptoHelper.HmacCompute(hashAlgorithm, key, payload, key);
            CryptoHelper.HmacCompute(hashAlgorithm, key, v, v);
        }

        // Step h
        payload[hLen] = 0x00;
        while (true)
        {
            for (int offset = 0; offset < tLen; offset += hLen)
            {
                CryptoHelper.HmacCompute(hashAlgorithm, key, v, v);
                v.CopyTo(t[offset..]);
            }

            BitsToInteger(t, orderBits, k);
            if (!BigUInt.IsZero(k) && BigUInt.Compare(k, order) < 0) return;

            CryptoHelper.HmacCompute(hashAlgorithm, key, payload[..(hLen + 1)], key);
            CryptoHelper.HmacCompute(hashAlgorithm, key, v, v);
        }
    }

    // ========================================================================
    // Helpers
    // ========================================================================

    /// <summary>
    /// Takes the leftmost <paramref name="orderBits"/> bits as an integer (bits2int, RFC 6979 §2.3.2).
    /// </summary>
    private static void BitsToInteger(ReadOnlySpan<byte> bits, int orderBits, Span<ulong> result)
    {
        int length = Math.Min(bits.Length, (orderBits + 7) / 8);
        BigUInt.FromBigEndianBytes(bits[..length], result);
        BigUInt.ShiftRight(result, Math.Max(0, length * 8 - orderBits), result);
    }

    /// <summary>
    /// Converts a hash to an integer modulo the group order (bits2octets, RFC 6979 §2.3.4).
    /// </summary>
    private static byte[] BitsToOctets(ReadOnlySpan<byte> hash, WeierstrassCurve curve)
    {
        int n = curve.LimbCount;
        Span<ulong> order = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(curve.N, order);

        Span<ulong> value = stackalloc ulong[n];
        BitsToInteger(hash, BigUInt.BitLength(order), value);

        Span<ulong> reduced = stackalloc ulong[n];
        ulong borrow = BigUInt.Sub(value, order, reduced);
        BigUInt.ConditionalCopy(1 - borrow, value, reduced);

        byte[] result = new byte[curve.FieldSize];
        BigUInt.ToBigEndianBytes(value, result);
        return result;
    }
}

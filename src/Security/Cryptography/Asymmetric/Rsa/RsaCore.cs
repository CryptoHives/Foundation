// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric.Rsa;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using CryptoHives.Foundation.Security.Cryptography.Rng;
using System;
using System.Numerics;
using CryptographicException = System.Security.Cryptography.CryptographicException;

/// <summary>
/// Provides low-level RSA operations: raw modular exponentiation with CRT optimization and blinding.
/// </summary>
/// <remarks>
/// <para>
/// This class implements the "textbook" RSA primitive I2OSP/OS2IP and the raw RSAEP/RSADP
/// operations from RFC 8017 §5.1. Padding schemes (PKCS#1, OAEP, PSS) are built on top.
/// </para>
/// <para>
/// Private-key operations use the Chinese Remainder Theorem (CRT) and RSA blinding. They are written
/// to avoid branches and memory accesses that depend on secrets, which the JIT does not guarantee.
/// </para>
/// </remarks>
internal static class RsaCore
{
    /// <summary>
    /// Performs RSA public-key operation: result = message^e mod n.
    /// </summary>
    /// <param name="message">The message as big-endian bytes (must be less than n).</param>
    /// <param name="key">The RSA key parameters (public exponent and modulus required).</param>
    /// <returns>The result as a big-endian byte array of length equal to the modulus.</returns>
    /// <exception cref="ArgumentException">Thrown if the message is not less than the modulus.</exception>
    public static byte[] PublicOp(ReadOnlySpan<byte> message, RsaKeyParameters key)
    {
        byte[] output = new byte[key.Modulus.Length];
        PublicOp(message, key, output);
        return output;
    }

    /// <summary>
    /// Performs RSA public-key operation into a buffer: result = message^e mod n.
    /// </summary>
    /// <param name="message">The message as big-endian bytes (must be less than n).</param>
    /// <param name="key">The RSA key parameters (public exponent and modulus required).</param>
    /// <param name="destination">Receives the result; exactly the length of the modulus.</param>
    /// <exception cref="ArgumentException">Thrown if the message is not less than the modulus.</exception>
    public static void PublicOp(ReadOnlySpan<byte> message, RsaKeyParameters key, Span<byte> destination)
    {
        int nLen = key.Modulus.Length;
        if (destination.Length != nLen) throw new ArgumentException("The destination must have the length of the modulus.", nameof(destination));
        int limbCount = (nLen + 7) / 8;

        Span<ulong> n = stackalloc ulong[limbCount];
        Span<ulong> m = stackalloc ulong[limbCount];
        Span<ulong> e = stackalloc ulong[(key.PublicExponent.Length + 7) / 8];
        Span<ulong> result = stackalloc ulong[limbCount];

        BigUInt.FromBigEndianBytes(key.Modulus, n);
        LoadValue(message, nLen, m);
        BigUInt.FromBigEndianBytes(key.PublicExponent, e);

        // Verify message < modulus
        if (BigUInt.Compare(m, n) >= 0)
            throw new ArgumentException("Message representative out of range.", nameof(message));

        var ctx = new MontgomeryContext(n);
        ctx.ModExp(m, e, result);
        BigUInt.ToBigEndianBytes(result, destination);
    }

    /// <summary>
    /// Performs RSA private-key operation with CRT and blinding: result = ciphertext^d mod n.
    /// </summary>
    /// <param name="ciphertext">The ciphertext as big-endian bytes (must be less than n).</param>
    /// <param name="key">The RSA key parameters (full private key with CRT parameters required).</param>
    /// <returns>The result as a big-endian byte array of length equal to the modulus.</returns>
    /// <exception cref="ArgumentException">Thrown if the key does not contain private components.</exception>
    /// <exception cref="ArgumentException">Thrown if the ciphertext is not less than the modulus.</exception>
    /// <exception cref="CryptographicException">Thrown if the result does not match the public key, after a
    /// calculation fault or because the key parameters are inconsistent.</exception>
    public static byte[] PrivateOp(ReadOnlySpan<byte> ciphertext, RsaKeyParameters key)
    {
        if (!key.HasPrivateKey)
            throw new ArgumentException("Private key components required.", nameof(key));

        int nLen = key.Modulus.Length;
        int nLimbs = (nLen + 7) / 8;
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[11 * nLimbs]);

        Span<ulong> n = stackalloc ulong[nLimbs];
        Span<ulong> c = stackalloc ulong[nLimbs];
        Span<ulong> e = stackalloc ulong[(key.PublicExponent.Length + 7) / 8];

        BigUInt.FromBigEndianBytes(key.Modulus, n);
        LoadValue(ciphertext, nLen, c);
        BigUInt.FromBigEndianBytes(key.PublicExponent, e);

        if (BigUInt.Compare(c, n) >= 0)
            throw new ArgumentException("Ciphertext representative out of range.", nameof(ciphertext));

        // Apply RSA blinding: c' = c · r^e mod n
        Span<ulong> r = secrets.Take(nLimbs);
        Span<ulong> rInv = secrets.Take(nLimbs);
        var nCtx = new MontgomeryContext(n);
        GenerateBlindingFactor(nCtx, r, rInv);

        // c' = c · r^e mod n (blinded input)
        Span<ulong> reBlind = secrets.Take(nLimbs);
        nCtx.ModExp(r, e, reBlind);

        Span<ulong> cBlind = secrets.Take(nLimbs);
        Span<ulong> cMont = stackalloc ulong[nLimbs];
        Span<ulong> reMont = secrets.Take(nLimbs);
        Span<ulong> cbMont = secrets.Take(nLimbs);

        nCtx.ToMontgomery(c, cMont);
        nCtx.ToMontgomery(reBlind, reMont);
        nCtx.MontMul(cMont, reMont, cbMont);
        nCtx.FromMontgomery(cbMont, cBlind);

        // CRT computation on blinded input
        Span<ulong> mBlind = secrets.Take(nLimbs);
        CrtPrivateOp(cBlind, key, nLimbs, mBlind);

        // Unblind: m = m' · r^(-1) mod n
        Span<ulong> result = secrets.Take(nLimbs);
        Span<ulong> mMont = secrets.Take(nLimbs);
        Span<ulong> rInvMont = secrets.Take(nLimbs);
        Span<ulong> resMont = secrets.Take(nLimbs);

        nCtx.ToMontgomery(mBlind, mMont);
        nCtx.ToMontgomery(rInv, rInvMont);
        nCtx.MontMul(mMont, rInvMont, resMont);
        nCtx.FromMontgomery(resMont, result);

        // A result that is wrong modulo only one prime reveals the factors of n.
        Span<ulong> check = stackalloc ulong[nLimbs];
        nCtx.ModExp(result, e, check);
        if (!BigUInt.ConstantTimeEqual(check, c))
            throw new CryptographicException("The RSA private-key operation failed.");

        byte[] output = new byte[nLen];
        BigUInt.ToBigEndianBytes(result, output);
        return output;
    }

    /// <summary>
    /// Performs RSA private-key operation using CRT without blinding. For internal use by <see cref="PrivateOp"/>.
    /// </summary>
    private static void CrtPrivateOp(
        ReadOnlySpan<ulong> c,
        RsaKeyParameters key,
        int nLimbs,
        Span<ulong> result)
    {
        int pLen = key.P!.Length;
        int qLen = key.Q!.Length;
        int pLimbs = (pLen + 7) / 8;
        int qLimbs = (qLen + 7) / 8;
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[(12 * pLimbs) + (5 * qLimbs) + nLimbs]);

        Span<ulong> p = secrets.Take(pLimbs);
        Span<ulong> q = secrets.Take(qLimbs);
        Span<ulong> dp = secrets.Take(pLimbs);
        Span<ulong> dq = secrets.Take(qLimbs);
        Span<ulong> qInv = secrets.Take(pLimbs);

        BigUInt.FromBigEndianBytes(key.P, p);
        BigUInt.FromBigEndianBytes(key.Q, q);
        LoadValue(key.Dp!, pLen, dp);
        LoadValue(key.Dq!, qLen, dq);
        LoadValue(key.QInv!, pLen, qInv);

        // m1 = c^dp mod p
        Span<ulong> cModP = secrets.Take(pLimbs);
        BigUInt.ModReduce(c, p, cModP);

        Span<ulong> m2 = secrets.Take(qLimbs);
        Span<ulong> hq = secrets.Take(pLimbs + qLimbs);
        var pCtx = new MontgomeryContext(p);
        var qCtx = new MontgomeryContext(q);
        try
        {
            Span<ulong> m1 = secrets.Take(pLimbs);
            pCtx.ModExp(cModP, dp, pLen * 8, m1);

            // m2 = c^dq mod q
            Span<ulong> cModQ = secrets.Take(qLimbs);
            BigUInt.ModReduce(c, q, cModQ);
            qCtx.ModExp(cModQ, dq, qLen * 8, m2);

            // h = qInv · (m1 - m2) mod p
            Span<ulong> m2InP = secrets.Take(pLimbs);
            BigUInt.ModReduce(m2, p, m2InP);

            Span<ulong> diff = secrets.Take(pLimbs);
            pCtx.ModSub(m1, m2InP, diff);

            // h = qInv * diff mod p (using Montgomery)
            Span<ulong> h = secrets.Take(pLimbs);
            Span<ulong> diffMont = secrets.Take(pLimbs);
            Span<ulong> qInvMont = secrets.Take(pLimbs);
            Span<ulong> hMont = secrets.Take(pLimbs);

            pCtx.ToMontgomery(diff, diffMont);
            pCtx.ToMontgomery(qInv, qInvMont);
            pCtx.MontMul(diffMont, qInvMont, hMont);
            pCtx.FromMontgomery(hMont, h);

            BigUInt.Mul(h, q, hq);
        }
        finally
        {
            pCtx.Erase();
            qCtx.Erase();
        }

        // m = m2 + h · q
        // Extend m2 to nLimbs
        Span<ulong> m2Wide = secrets.Take(nLimbs);
        m2Wide.Clear();
        m2[..qLimbs].CopyTo(m2Wide);

        // Extend hq to nLimbs and add
        result.Clear();
        int hqCopy = Math.Min(hq.Length, nLimbs);
        hq[..hqCopy].CopyTo(result);
        BigUInt.Add(result, m2Wide, result);
    }

    /// <summary>
    /// Generates a random blinding factor r and its modular inverse r⁻¹ mod n.
    /// </summary>
    private static void GenerateBlindingFactor(MontgomeryContext nCtx, Span<ulong> r, Span<ulong> rInv)
    {
        int nLimbs = nCtx.LimbCount;
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[2 * nLimbs]);
        Span<ulong> mask = secrets.Take(nLimbs);
        Span<ulong> maskMont = secrets.Take(nLimbs);
        Span<ulong> product = stackalloc ulong[nLimbs];
        Span<ulong> inverse = stackalloc ulong[nLimbs];

        RandomNonZero(nCtx.Modulus, r);
        RandomNonZero(nCtx.Modulus, mask);

        // The inverse is variable-time, so it only sees r · mask, which is independent of r.
        nCtx.ToMontgomery(mask, maskMont);
        nCtx.MontMul(r, maskMont, product);
        ModInverse(product, nCtx.Modulus, inverse);
        nCtx.MontMul(inverse, maskMont, rInv);
    }

    /// <summary>
    /// Generates a uniformly distributed random value in [1, n-1].
    /// </summary>
    private static void RandomNonZero(ReadOnlySpan<ulong> n, Span<ulong> result)
    {
        int excessBits = (n.Length * 64) - BigUInt.BitLength(n);
        using var secrets = new SecretBuffer<byte>(stackalloc byte[n.Length * 8]);
        Span<byte> bytes = secrets.Take(n.Length * 8);

        do
        {
            RandomNumberGenerator.Fill(bytes);
            BigUInt.FromBigEndianBytes(bytes, result);
            result[^1] &= ulong.MaxValue >> excessBits;
        }
        while (BigUInt.Compare(result, n) >= 0 || BigUInt.IsZero(result));
    }

    /// <summary>
    /// Computes the modular inverse a⁻¹ mod m using the extended Euclidean algorithm.
    /// </summary>
    /// <remarks>
    /// The run time depends on the values. Do not pass a secret.
    /// </remarks>
    private static void ModInverse(ReadOnlySpan<ulong> a, ReadOnlySpan<ulong> m, Span<ulong> result)
    {
        BigInteger modulus = ToBigInteger(m);
        BigInteger r0 = modulus;
        BigInteger r1 = ToBigInteger(a);
        BigInteger t0 = BigInteger.Zero;
        BigInteger t1 = BigInteger.One;

        while (!r1.IsZero)
        {
            BigInteger quotient = BigInteger.DivRem(r0, r1, out BigInteger remainder);
            (r0, r1) = (r1, remainder);
            (t0, t1) = (t1, t0 - (quotient * t1));
        }

        if (!r0.IsOne)
            throw new CryptographicException("The modular inverse does not exist.");

        if (t0.Sign < 0) t0 += modulus;

        for (int i = 0; i < result.Length; i++)
        {
            result[i] = (ulong)(t0 & ulong.MaxValue);
            t0 >>= 64;
        }
    }

    private static BigInteger ToBigInteger(ReadOnlySpan<ulong> limbs)
    {
        BigInteger result = BigInteger.Zero;
        for (int i = limbs.Length - 1; i >= 0; i--)
        {
            result = (result << 64) | limbs[i];
        }

        return result;
    }

    /// <summary>
    /// Reads a big-endian value of at most <paramref name="maxLength"/> bytes.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown if <paramref name="data"/> is longer than <paramref name="maxLength"/>.</exception>
    private static void LoadValue(ReadOnlySpan<byte> data, int maxLength, Span<ulong> result)
    {
        if (data.Length > maxLength) throw new ArgumentException("The value is too long.", nameof(data));

        BigUInt.FromBigEndianBytes(data, result);
    }
}

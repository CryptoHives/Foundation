// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using CryptoHives.Foundation.Security.Cryptography.Rng;
using System;
using CryptographicException = System.Security.Cryptography.CryptographicException;

/// <summary>
/// Provides elliptic curve point arithmetic in Jacobian coordinates over short Weierstrass curves.
/// </summary>
/// <remarks>
/// <para>
/// Jacobian coordinates represent the affine point (x, y) as (X, Y, Z) where
/// x = X/Z² and y = Y/Z³. The point at infinity is (1, 1, 0).
/// </para>
/// <para>
/// Using Jacobian coordinates avoids expensive modular inversions during
/// point addition and doubling, deferring a single inversion to the final
/// conversion back to affine coordinates.
/// </para>
/// <para>
/// The code is written to avoid branches and memory accesses that depend on secrets. The JIT gives no
/// guarantee of constant time.
/// </para>
/// </remarks>
internal sealed class ECMath
{
    /// <summary>
    /// The number of field elements that <see cref="PointDouble"/> and <see cref="PointAddMixed"/> need as scratch memory.
    /// </summary>
    public const int TemporaryCount = 6;

    private readonly MontgomeryContext _field;
    private readonly WeierstrassCurve _curve;
    private readonly int _n;
    private readonly int _orderBits;
    private readonly ulong[] _aMont;  // curve coefficient 'a' in Montgomery form
    private readonly bool _aIsMinusThree; // optimization flag for NIST curves

    /// <summary>
    /// Initializes EC math for the given curve.
    /// </summary>
    /// <param name="curve">The Weierstrass curve parameters.</param>
    public ECMath(WeierstrassCurve curve)
    {
        _curve = curve;
        _n = curve.LimbCount;

        Span<ulong> order = stackalloc ulong[_n];
        BigUInt.FromBigEndianBytes(curve.N, order);
        _orderBits = BigUInt.BitLength(order);

        Span<ulong> p = stackalloc ulong[_n];
        BigUInt.FromBigEndianBytes(curve.P, p);
        _field = new MontgomeryContext(p);

        // Convert 'a' to Montgomery form
        _aMont = new ulong[_n];
        Span<ulong> a = stackalloc ulong[_n];
        BigUInt.FromBigEndianBytes(curve.A, a);
        _field.ToMontgomery(a, _aMont);

        // Check if a ≡ -3 (mod p) by testing a + 3 == p
        Span<ulong> aPlus3 = stackalloc ulong[_n];
        BigUInt.AddWord(a, 3, aPlus3);
        _aIsMinusThree = BigUInt.ConstantTimeEqual(aPlus3, p);
    }

    /// <summary>
    /// Gets the field Montgomery context.
    /// </summary>
    public MontgomeryContext Field => _field;

    /// <summary>
    /// Gets the curve definition.
    /// </summary>
    public WeierstrassCurve Curve => _curve;

    /// <summary>
    /// Gets the number of limbs for field elements.
    /// </summary>
    public int LimbCount => _n;

    // ========================================================================
    // Point Doubling (Jacobian)
    // ========================================================================

    /// <summary>
    /// Computes point doubling: R = 2·P in Jacobian coordinates.
    /// </summary>
    /// <param name="px">P.X in Montgomery form.</param>
    /// <param name="py">P.Y in Montgomery form.</param>
    /// <param name="pz">P.Z in Montgomery form.</param>
    /// <param name="rx">R.X in Montgomery form (output).</param>
    /// <param name="ry">R.Y in Montgomery form (output).</param>
    /// <param name="rz">R.Z in Montgomery form (output).</param>
    /// <param name="temporary">Scratch memory of <see cref="TemporaryCount"/> values, which the caller erases if the points are secret.</param>
    /// <remarks>
    /// Uses the "dbl-2001-b" formula from https://hyperelliptic.org/EFD/g1p/auto-shortw-jacobian.html
    /// Cost: 1M + 5S + 1*a + 7add + 2*2 + 1*3 + 1*8
    /// </remarks>
    public void PointDouble(
        ReadOnlySpan<ulong> px, ReadOnlySpan<ulong> py, ReadOnlySpan<ulong> pz,
        Span<ulong> rx, Span<ulong> ry, Span<ulong> rz, Span<ulong> temporary)
    {
        int n = _n;
        Span<ulong> t0 = temporary.Slice(0, n);     // delta = Z1²
        Span<ulong> t1 = temporary.Slice(n, n);     // gamma = Y1²
        Span<ulong> t2 = temporary.Slice(2 * n, n); // beta = X1·gamma
        Span<ulong> t3 = temporary.Slice(3 * n, n); // alpha
        Span<ulong> t4 = temporary.Slice(4 * n, n); // temp
        Span<ulong> t5 = temporary.Slice(5 * n, n); // temp2

        // delta = Z1²
        _field.MontSquare(pz, t0);

        // gamma = Y1²
        _field.MontSquare(py, t1);

        // beta = X1 · gamma
        _field.MontMul(px, t1, t2);

        // alpha = 3·X1² + a·Z1⁴
        if (_aIsMinusThree)
        {
            // Optimized: alpha = 3·(X1 - delta)·(X1 + delta) when a = -3
            _field.ModSub(px, t0, t3);       // X1 - delta
            _field.ModAdd(px, t0, t4);       // X1 + delta
            _field.MontMul(t3, t4, t5);      // (X1-delta)(X1+delta)
            _field.ModAdd(t5, t5, t3);       // 2 * t5
            _field.ModAdd(t3, t5, t3);       // 3 * t5 = alpha
        }
        else
        {
            // General: alpha = 3·X1² + a·Z1⁴
            _field.MontSquare(px, t5);        // X1²
            _field.ModAdd(t5, t5, t3);       // 2·X1²
            _field.ModAdd(t3, t5, t3);       // 3·X1²
            _field.MontSquare(t0, t4);       // Z1⁴
            _field.MontMul(_aMont, t4, t5);  // a·Z1⁴
            _field.ModAdd(t3, t5, t3);       // alpha = 3·X1² + a·Z1⁴
        }

        // X3 = alpha² - 8·beta
        _field.MontSquare(t3, rx);        // alpha²
        _field.ModAdd(t2, t2, t4);       // 2·beta
        _field.ModAdd(t4, t4, t4);       // 4·beta
        _field.ModAdd(t4, t4, t5);       // 8·beta
        _field.ModSub(rx, t5, rx);       // X3 = alpha² - 8·beta

        // Z3 = (Y1 + Z1)² - gamma - delta
        _field.ModAdd(py, pz, rz);       // Y1 + Z1
        _field.MontSquare(rz, rz);       // (Y1+Z1)²
        _field.ModSub(rz, t1, rz);       // - gamma
        _field.ModSub(rz, t0, rz);       // - delta = Z3

        // Y3 = alpha·(4·beta - X3) - 8·gamma²
        _field.ModAdd(t2, t2, t4);       // 2·beta
        _field.ModAdd(t4, t4, t4);       // 4·beta
        _field.ModSub(t4, rx, t4);       // 4·beta - X3
        _field.MontMul(t3, t4, ry);      // alpha·(4·beta - X3)
        _field.MontSquare(t1, t4);       // gamma²
        _field.ModAdd(t4, t4, t4);       // 2·gamma²
        _field.ModAdd(t4, t4, t4);       // 4·gamma²
        _field.ModAdd(t4, t4, t4);       // 8·gamma²
        _field.ModSub(ry, t4, ry);       // Y3
    }

    // ========================================================================
    // Point Addition (Jacobian, mixed)
    // ========================================================================

    /// <summary>
    /// Computes point addition: R = P + Q where Q is in affine (Z=1).
    /// </summary>
    /// <param name="px">P.X in Montgomery form.</param>
    /// <param name="py">P.Y in Montgomery form.</param>
    /// <param name="pz">P.Z in Montgomery form.</param>
    /// <param name="qx">Q.X in Montgomery form (affine).</param>
    /// <param name="qy">Q.Y in Montgomery form (affine).</param>
    /// <param name="rx">R.X in Montgomery form (output).</param>
    /// <param name="ry">R.Y in Montgomery form (output).</param>
    /// <param name="rz">R.Z in Montgomery form (output).</param>
    /// <param name="temporary">Scratch memory of <see cref="TemporaryCount"/> values, which the caller erases if the points are secret.</param>
    /// <remarks>
    /// Mixed addition (Q.Z = 1) is faster than general addition.
    /// Uses "madd-2008-g" formula. Does not handle P = Q or P = -Q (use PointDouble for that case).
    /// </remarks>
    public void PointAddMixed(
        ReadOnlySpan<ulong> px, ReadOnlySpan<ulong> py, ReadOnlySpan<ulong> pz,
        ReadOnlySpan<ulong> qx, ReadOnlySpan<ulong> qy,
        Span<ulong> rx, Span<ulong> ry, Span<ulong> rz, Span<ulong> temporary)
    {
        int n = _n;
        Span<ulong> t0 = temporary.Slice(0, n);
        Span<ulong> t1 = temporary.Slice(n, n);
        Span<ulong> t2 = temporary.Slice(2 * n, n);
        Span<ulong> t3 = temporary.Slice(3 * n, n);
        Span<ulong> t4 = temporary.Slice(4 * n, n);
        Span<ulong> t5 = temporary.Slice(5 * n, n);

        // Z1² and Z1³
        _field.MontSquare(pz, t0);       // Z1²
        _field.MontMul(t0, pz, t1);      // Z1³

        // U2 = X2·Z1²
        _field.MontMul(qx, t0, t2);      // U2

        // S2 = Y2·Z1³
        _field.MontMul(qy, t1, t3);      // S2

        // H = U2 - X1
        _field.ModSub(t2, px, t4);       // H = U2 - X1(=U1)

        // R = S2 - Y1
        _field.ModSub(t3, py, t5);       // R = S2 - Y1(=S1)

        // H² and H³
        _field.MontSquare(t4, t0);       // H²
        _field.MontMul(t0, t4, t1);      // H³

        // U1·H²
        _field.MontMul(px, t0, t2);      // U1·H²

        // X3 = R² - H³ - 2·U1·H²
        _field.MontSquare(t5, rx);       // R²
        _field.ModSub(rx, t1, rx);       // R² - H³
        _field.ModAdd(t2, t2, t3);       // 2·U1·H²
        _field.ModSub(rx, t3, rx);       // X3

        // Y3 = R·(U1·H² - X3) - S1·H³
        _field.ModSub(t2, rx, t3);       // U1·H² - X3
        _field.MontMul(t5, t3, ry);      // R·(U1·H² - X3)
        _field.MontMul(py, t1, t3);      // S1·H³
        _field.ModSub(ry, t3, ry);       // Y3

        // Z3 = Z1·H
        _field.MontMul(pz, t4, rz);      // Z3
    }

    // ========================================================================
    // Scalar Multiplication (constant-time double-and-add)
    // ========================================================================

    /// <summary>
    /// Computes scalar multiplication: R = k·P using constant-time double-and-add-always.
    /// </summary>
    /// <param name="k">The scalar (little-endian limbs), not longer than the group order in bits.</param>
    /// <param name="px">P.X in Montgomery form (affine).</param>
    /// <param name="py">P.Y in Montgomery form (affine).</param>
    /// <param name="rx">R.X in Montgomery form (output, affine).</param>
    /// <param name="ry">R.Y in Montgomery form (output, affine).</param>
    /// <exception cref="ArgumentException">The scalar is longer than the group order.</exception>
    /// <remarks>
    /// The number of iterations is the bit length of the group order. Using the bit length of the scalar would
    /// reveal it through the execution time, which for an ECDSA nonce is enough to recover the private key.
    /// </remarks>
    public void ScalarMul(
        ReadOnlySpan<ulong> k,
        ReadOnlySpan<ulong> px, ReadOnlySpan<ulong> py,
        Span<ulong> rx, Span<ulong> ry)
    {
        int excessShift = _orderBits % 64;
        if (excessShift != 0 && k[_orderBits / 64] >> excessShift != 0) throw new ArgumentException("The scalar is too long.", nameof(k));

        int n = _n;
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[(6 + TemporaryCount) * n]);

        // Start with point at infinity in Jacobian: (1, 1, 0)
        Span<ulong> accX = secrets.Take(n);
        Span<ulong> accY = secrets.Take(n);
        Span<ulong> accZ = secrets.Take(n);
        SetInfinity(accX, accY, accZ);

        // P in Jacobian form: (px, py, R_mont) where R_mont = 1 in Montgomery form
        Span<ulong> pzMont = stackalloc ulong[n];
        Span<ulong> oneNorm = stackalloc ulong[n];
        oneNorm.Clear();
        oneNorm[0] = 1;
        _field.ToMontgomery(oneNorm, pzMont);

        // Temp for addition/double results
        Span<ulong> tmpX = secrets.Take(n);
        Span<ulong> tmpY = secrets.Take(n);
        Span<ulong> tmpZ = secrets.Take(n);
        Span<ulong> temporary = secrets.Take(TemporaryCount * n);

        for (int i = _orderBits - 1; i >= 0; i--)
        {
            // Always double
            PointDouble(accX, accY, accZ, tmpX, tmpY, tmpZ, temporary);
            tmpX.CopyTo(accX);
            tmpY.CopyTo(accY);
            tmpZ.CopyTo(accZ);

            // Check if acc is at infinity (Z = 0) before addition
            ulong accIsInf = BigUInt.IsZeroBit(accZ);

            // Always compute mixed addition (result may be garbage if accZ = 0)
            PointAddMixed(accX, accY, accZ, px, py, tmpX, tmpY, tmpZ, temporary);

            // If acc was infinity, override addition result with P in Jacobian
            BigUInt.ConditionalCopy(accIsInf, tmpX, px);
            BigUInt.ConditionalCopy(accIsInf, tmpY, py);
            BigUInt.ConditionalCopy(accIsInf, tmpZ, pzMont);

            // Conditionally use addition result based on the current bit of k
            int limbIdx = i / 64;
            int bitIdx = i % 64;
            ulong bit = (k[limbIdx] >> bitIdx) & 1;

            BigUInt.ConditionalCopy(bit, accX, tmpX);
            BigUInt.ConditionalCopy(bit, accY, tmpY);
            BigUInt.ConditionalCopy(bit, accZ, tmpZ);
        }

        // Convert from Jacobian to affine: x = X·Z⁻², y = Y·Z⁻³
        ToAffine(accX, accY, accZ, rx, ry);
    }

    /// <summary>
    /// Computes the base point scalar multiplication: R = k·G.
    /// </summary>
    /// <param name="k">The scalar (little-endian limbs).</param>
    /// <param name="rx">R.X in normal form (output, affine big-endian bytes).</param>
    /// <param name="ry">R.Y in normal form (output, affine big-endian bytes).</param>
    public void ScalarMulBase(ReadOnlySpan<ulong> k, Span<byte> rx, Span<byte> ry)
    {
        int n = _n;
        int fieldSize = _curve.FieldSize;

        Span<ulong> gx = stackalloc ulong[n];
        Span<ulong> gy = stackalloc ulong[n];
        Span<ulong> gxMont = stackalloc ulong[n];
        Span<ulong> gyMont = stackalloc ulong[n];

        BigUInt.FromBigEndianBytes(_curve.Gx, gx);
        BigUInt.FromBigEndianBytes(_curve.Gy, gy);
        _field.ToMontgomery(gx, gxMont);
        _field.ToMontgomery(gy, gyMont);

        Span<ulong> outX = stackalloc ulong[n];
        Span<ulong> outY = stackalloc ulong[n];
        ScalarMul(k, gxMont, gyMont, outX, outY);

        // Convert from Montgomery to normal form
        Span<ulong> normX = stackalloc ulong[n];
        Span<ulong> normY = stackalloc ulong[n];
        _field.FromMontgomery(outX, normX);
        _field.FromMontgomery(outY, normY);

        BigUInt.ToBigEndianBytes(normX, rx[..fieldSize]);
        BigUInt.ToBigEndianBytes(normY, ry[..fieldSize]);
    }

    // ========================================================================
    // Keys
    // ========================================================================

    /// <summary>
    /// Generates a key pair by rejection sampling (FIPS 186-5 Appendix A.2.2).
    /// </summary>
    /// <param name="curve">The elliptic curve.</param>
    /// <returns>The private key d in [1, n-1] and the public key Q = d·G, each padded to the field size.</returns>
    public static (byte[] d, byte[] x, byte[] y) GenerateKeyPair(WeierstrassCurve curve)
    {
        var ec = new ECMath(curve);
        int n = curve.LimbCount;
        int excessBits = (curve.FieldSize * 8) - ec._orderBits;

        Span<ulong> order = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(curve.N, order);

        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[n]);
        Span<ulong> scalar = secrets.Take(n);
        byte[] d = new byte[curve.FieldSize];
        do
        {
            RandomNumberGenerator.Fill(d);
            d[0] &= (byte)(0xFF >> excessBits);
            BigUInt.FromBigEndianBytes(d, scalar);
        }
        while (BigUInt.IsZero(scalar) || BigUInt.Compare(scalar, order) >= 0);

        byte[] x = new byte[curve.FieldSize];
        byte[] y = new byte[curve.FieldSize];
        ec.ScalarMulBase(scalar, x, y);
        return (d, x, y);
    }

    /// <summary>
    /// Computes the public key Q = d·G.
    /// </summary>
    /// <param name="curve">The elliptic curve.</param>
    /// <param name="privateKey">The private key d (big-endian), padded to the field size.</param>
    /// <param name="publicKeyX">Receives the X coordinate, padded to the field size.</param>
    /// <param name="publicKeyY">Receives the Y coordinate, padded to the field size.</param>
    /// <returns><c>false</c> if the private key is not in [1, n-1].</returns>
    public static bool TryDerivePublicKey(
        WeierstrassCurve curve, ReadOnlySpan<byte> privateKey, Span<byte> publicKeyX, Span<byte> publicKeyY)
    {
        int n = curve.LimbCount;
        Span<ulong> order = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(curve.N, order);

        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[n]);
        Span<ulong> scalar = secrets.Take(n);
        BigUInt.FromBigEndianBytes(privateKey, scalar);
        if (BigUInt.IsZero(scalar) || BigUInt.Compare(scalar, order) >= 0) return false;

        new ECMath(curve).ScalarMulBase(scalar, publicKeyX, publicKeyY);
        return true;
    }

    /// <summary>
    /// Checks a key and copies it, with values of the field size.
    /// </summary>
    /// <param name="curve">The elliptic curve.</param>
    /// <param name="privateKey">The private key d (big-endian), or <c>null</c> for a public key.</param>
    /// <param name="publicKeyX">The X coordinate (big-endian).</param>
    /// <param name="publicKeyY">The Y coordinate (big-endian).</param>
    /// <returns>The key. The public key is computed if both coordinates are <c>null</c>.</returns>
    /// <exception cref="CryptographicException">
    /// The private key is out of range, the public key is not on the curve, or they do not belong together.
    /// </exception>
    public static (byte[]? d, byte[] x, byte[] y) ImportKey(
        WeierstrassCurve curve, byte[]? privateKey, byte[]? publicKeyX, byte[]? publicKeyY)
    {
        int fieldSize = curve.FieldSize;
        byte[] x = new byte[fieldSize];
        byte[] y = new byte[fieldSize];

        if (privateKey is not null)
        {
            if (privateKey.Length > fieldSize || !TryDerivePublicKey(curve, privateKey, x, y))
                throw new CryptographicException("The private key is out of range.");
            if (publicKeyX is null && publicKeyY is null) return (PadLeft(privateKey, fieldSize), x, y);
        }

        if (publicKeyX is null || publicKeyY is null || publicKeyX.Length > fieldSize || publicKeyY.Length > fieldSize
            || !new ECMath(curve).IsOnCurve(publicKeyX, publicKeyY))
        {
            throw new CryptographicException("The public key is not a point on the curve.");
        }

        byte[] paddedX = PadLeft(publicKeyX, fieldSize);
        byte[] paddedY = PadLeft(publicKeyY, fieldSize);
        if (privateKey is null) return (null, paddedX, paddedY);

        if (!x.AsSpan().SequenceEqual(paddedX) || !y.AsSpan().SequenceEqual(paddedY))
            throw new CryptographicException("The private key does not belong to the public key.");
        return (PadLeft(privateKey, fieldSize), x, y);
    }

    /// <summary>
    /// Derives the ECDH shared secret, the X coordinate of d·Q.
    /// </summary>
    /// <param name="curve">The elliptic curve.</param>
    /// <param name="privateKey">The private key d (big-endian).</param>
    /// <param name="publicKeyX">The X coordinate of the other party's public key (big-endian).</param>
    /// <param name="publicKeyY">The Y coordinate of the other party's public key (big-endian).</param>
    /// <returns>The shared secret, padded to the field size.</returns>
    /// <exception cref="CryptographicException">The public key is not a point on the curve.</exception>
    public static byte[] DeriveSharedSecret(
        WeierstrassCurve curve, ReadOnlySpan<byte> privateKey, ReadOnlySpan<byte> publicKeyX, ReadOnlySpan<byte> publicKeyY)
    {
        var ec = new ECMath(curve);
        int n = curve.LimbCount;
        int fieldSize = curve.FieldSize;

        if (publicKeyX.Length > fieldSize || publicKeyY.Length > fieldSize || !ec.IsOnCurve(publicKeyX, publicKeyY))
            throw new CryptographicException("Other party's public key is not on the curve.");

        Span<ulong> qx = stackalloc ulong[n];
        Span<ulong> qy = stackalloc ulong[n];
        Span<ulong> qxMont = stackalloc ulong[n];
        Span<ulong> qyMont = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(publicKeyX, qx);
        BigUInt.FromBigEndianBytes(publicKeyY, qy);
        ec._field.ToMontgomery(qx, qxMont);
        ec._field.ToMontgomery(qy, qyMont);

        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[4 * n]);
        Span<ulong> d = secrets.Take(n);
        Span<ulong> sxMont = secrets.Take(n);
        Span<ulong> syMont = secrets.Take(n);
        Span<ulong> sx = secrets.Take(n);

        BigUInt.FromBigEndianBytes(privateKey, d);
        ec.ScalarMul(d, qxMont, qyMont, sxMont, syMont);
        ec._field.FromMontgomery(sxMont, sx);

        byte[] secret = new byte[fieldSize];
        BigUInt.ToBigEndianBytes(sx, secret);
        return secret;
    }

    // ========================================================================
    // Point Validation
    // ========================================================================

    /// <summary>
    /// Validates that an affine point (x, y) lies on the curve.
    /// </summary>
    /// <param name="x">X coordinate (big-endian bytes).</param>
    /// <param name="y">Y coordinate (big-endian bytes).</param>
    /// <returns><c>true</c> if the point is on the curve.</returns>
    public bool IsOnCurve(ReadOnlySpan<byte> x, ReadOnlySpan<byte> y)
    {
        int n = _n;

        Span<ulong> xLimbs = stackalloc ulong[n];
        Span<ulong> yLimbs = stackalloc ulong[n];
        Span<ulong> pLimbs = stackalloc ulong[n];

        BigUInt.FromBigEndianBytes(x, xLimbs);
        BigUInt.FromBigEndianBytes(y, yLimbs);
        BigUInt.FromBigEndianBytes(_curve.P, pLimbs);

        // Check x < p and y < p
        if (BigUInt.Compare(xLimbs, pLimbs) >= 0) return false;
        if (BigUInt.Compare(yLimbs, pLimbs) >= 0) return false;

        // Convert to Montgomery form
        Span<ulong> xM = stackalloc ulong[n];
        Span<ulong> yM = stackalloc ulong[n];
        _field.ToMontgomery(xLimbs, xM);
        _field.ToMontgomery(yLimbs, yM);

        // Compute y² mod p
        Span<ulong> y2 = stackalloc ulong[n];
        _field.MontSquare(yM, y2);

        // Compute x³ + ax + b mod p
        Span<ulong> x2 = stackalloc ulong[n];
        Span<ulong> x3 = stackalloc ulong[n];
        Span<ulong> ax = stackalloc ulong[n];
        Span<ulong> rhs = stackalloc ulong[n];
        Span<ulong> bM = stackalloc ulong[n];

        _field.MontSquare(xM, x2);        // x²
        _field.MontMul(x2, xM, x3);       // x³
        _field.MontMul(_aMont, xM, ax);    // a·x

        Span<ulong> bLimbs = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(_curve.B, bLimbs);
        _field.ToMontgomery(bLimbs, bM);

        _field.ModAdd(x3, ax, rhs);       // x³ + a·x
        _field.ModAdd(rhs, bM, rhs);      // x³ + a·x + b

        // y² == x³ + ax + b ?
        Span<ulong> y2Normal = stackalloc ulong[n];
        Span<ulong> rhsNormal = stackalloc ulong[n];
        _field.FromMontgomery(y2, y2Normal);
        _field.FromMontgomery(rhs, rhsNormal);

        return BigUInt.ConstantTimeEqual(y2Normal, rhsNormal);
    }

    // ========================================================================
    // Private Helpers
    // ========================================================================

    private static byte[] PadLeft(byte[] value, int length)
    {
        byte[] padded = new byte[length];
        value.CopyTo(padded, length - value.Length);
        return padded;
    }

    /// <summary>
    /// Sets a Jacobian point to infinity (1, 1, 0) in Montgomery form.
    /// </summary>
    private void SetInfinity(Span<ulong> x, Span<ulong> y, Span<ulong> z)
    {
        int n = _n;
        Span<ulong> one = stackalloc ulong[n];
        one.Clear();
        one[0] = 1;
        _field.ToMontgomery(one, x);
        _field.ToMontgomery(one, y);
        z.Clear(); // Z = 0 for point at infinity
    }

    /// <summary>
    /// Converts Jacobian (X, Y, Z) to affine (x, y) in Montgomery form.
    /// x = X·Z⁻², y = Y·Z⁻³
    /// </summary>
    private void ToAffine(
        ReadOnlySpan<ulong> jx, ReadOnlySpan<ulong> jy, ReadOnlySpan<ulong> jz,
        Span<ulong> ax, Span<ulong> ay)
    {
        int n = _n;
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[5 * n]);

        // Compute Z⁻¹ mod p using Fermat's little theorem: Z^(p-2) mod p
        Span<ulong> pLimbs = stackalloc ulong[n];
        BigUInt.FromBigEndianBytes(_curve.P, pLimbs);

        Span<ulong> pMinus2 = stackalloc ulong[n];
        BigUInt.SubWord(pLimbs, 2, pMinus2);

        // Z is in Montgomery form; convert to normal for modexp
        Span<ulong> zNormal = secrets.Take(n);
        _field.FromMontgomery(jz, zNormal);

        Span<ulong> zInv = secrets.Take(n);
        _field.ModExp(zNormal, pMinus2, zInv);

        // Convert Z⁻¹ to Montgomery form
        Span<ulong> zInvMont = secrets.Take(n);
        _field.ToMontgomery(zInv, zInvMont);

        // Z⁻²
        Span<ulong> zInv2 = secrets.Take(n);
        _field.MontSquare(zInvMont, zInv2);

        // Z⁻³
        Span<ulong> zInv3 = secrets.Take(n);
        _field.MontMul(zInv2, zInvMont, zInv3);

        // x = X · Z⁻²
        _field.MontMul(jx, zInv2, ax);

        // y = Y · Z⁻³
        _field.MontMul(jy, zInv3, ay);
    }
}

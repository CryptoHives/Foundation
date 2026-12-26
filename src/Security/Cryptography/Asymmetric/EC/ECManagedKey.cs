// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462 && !NETSTANDARD2_0
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using System.Security.Cryptography;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;

/// <summary>
/// Holds the key of <see cref="ECDsa"/> and <see cref="ECDiffieHellman"/>, which cannot share a base class.
/// </summary>
internal sealed class ECManagedKey : IDisposable
{
    private ECCurve _namedCurve;
    private ECParameters? _parameters;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance that generates its key on first use.
    /// </summary>
    /// <param name="curve">The curve of the key.</param>
    /// <exception cref="CryptographicException">The curve is not supported.</exception>
    public ECManagedKey(ECCurve curve)
    {
        Curve = ResolveCurve(curve);
        _namedCurve = curve;
    }

    /// <summary>
    /// Gets the key sizes that select a NIST curve, as with the in-box types.
    /// </summary>
    public static KeySizes[] LegalKeySizes => [new KeySizes(256, 384, 128), new KeySizes(521, 521, 0)];

    /// <summary>
    /// Gets the curve of the key.
    /// </summary>
    public WeierstrassCurve Curve { get; private set; }

    /// <summary>
    /// Gets the public key, with coordinates of the field size.
    /// </summary>
    public ECPoint PublicKey => GetParameters().Q;

    /// <summary>
    /// Gets the private key. The array belongs to this instance.
    /// </summary>
    /// <exception cref="CryptographicException">Only a public key was imported.</exception>
    public byte[] PrivateKey => GetParameters().D ?? throw new CryptographicException("The key has no private part.");

    /// <summary>
    /// Discards the key and selects the NIST curve of a key size.
    /// </summary>
    /// <param name="keySize">One of <see cref="LegalKeySizes"/>.</param>
    public void Reset(int keySize)
    {
        ThrowIfDisposed();
        ECCurve curve = keySize switch {
            256 => ECCurve.NamedCurves.nistP256,
            384 => ECCurve.NamedCurves.nistP384,
            _ => ECCurve.NamedCurves.nistP521
        };
        Replace(curve, ResolveCurve(curve), null);
    }

    /// <summary>
    /// Generates a new key.
    /// </summary>
    /// <param name="curve">The curve of the key.</param>
    public void Generate(ECCurve curve)
    {
        ThrowIfDisposed();
        WeierstrassCurve resolved = ResolveCurve(curve);
        var (d, x, y) = ECMath.GenerateKeyPair(resolved);
        Replace(curve, resolved, new ECParameters { Curve = curve, Q = new ECPoint { X = x, Y = y }, D = d });
    }

    /// <summary>
    /// Imports a copy of a key. The public key is computed if only the private key is given.
    /// </summary>
    /// <param name="parameters">The key.</param>
    /// <exception cref="CryptographicException">The curve is not supported, or the key is not valid.</exception>
    public void Import(ECParameters parameters)
    {
        ThrowIfDisposed();
        WeierstrassCurve curve = ResolveCurve(parameters.Curve);
        int fieldSize = curve.FieldSize;
        if (parameters.D?.Length > fieldSize) throw new CryptographicException("The private key is too long.");

        ECPoint q;
        if (parameters.Q.X is null && parameters.Q.Y is null && parameters.D is not null)
        {
            q = new ECPoint { X = new byte[fieldSize], Y = new byte[fieldSize] };
            if (!ECMath.TryDerivePublicKey(curve, parameters.D, q.X, q.Y))
                throw new CryptographicException("The private key is out of range.");
        }
        else
        {
            q = ValidatePoint(curve, parameters.Q);
        }

        byte[]? d = parameters.D is null ? null : PadLeft(parameters.D, fieldSize);
        Replace(parameters.Curve, curve, new ECParameters { Curve = parameters.Curve, Q = q, D = d });
    }

    /// <summary>
    /// Exports a copy of the key.
    /// </summary>
    /// <param name="includePrivateKey">Whether to include the private key.</param>
    /// <returns>The key.</returns>
    /// <exception cref="CryptographicException">The private key is requested, but there is none.</exception>
    public ECParameters Export(bool includePrivateKey)
    {
        ECParameters key = GetParameters();
        return new ECParameters {
            Curve = key.Curve,
            Q = new ECPoint { X = (byte[])key.Q.X!.Clone(), Y = (byte[])key.Q.Y!.Clone() },
            D = includePrivateKey ? (byte[])PrivateKey.Clone() : null
        };
    }

    /// <summary>
    /// Resolves a named curve.
    /// </summary>
    /// <param name="curve">The curve.</param>
    /// <returns>The curve parameters.</returns>
    /// <exception cref="CryptographicException">The curve is not supported.</exception>
    public static WeierstrassCurve ResolveCurve(ECCurve curve)
    {
        string? oid = curve.Oid?.Value;
        return ECDsaCipher.ResolveCurve(string.IsNullOrEmpty(oid) ? curve.Oid?.FriendlyName ?? string.Empty : oid!);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        ErasePrivateKey();
        _disposed = true;
    }

    private static ECPoint ValidatePoint(WeierstrassCurve curve, ECPoint point)
    {
        int fieldSize = curve.FieldSize;
        if (point.X is null || point.Y is null || point.X.Length > fieldSize || point.Y.Length > fieldSize
            || !new ECMath(curve).IsOnCurve(point.X, point.Y))
        {
            throw new CryptographicException("The public key is not a point on the curve.");
        }

        return new ECPoint { X = PadLeft(point.X, fieldSize), Y = PadLeft(point.Y, fieldSize) };
    }

    private static byte[] PadLeft(byte[] value, int length)
    {
        byte[] padded = new byte[length];
        value.CopyTo(padded, length - value.Length);
        return padded;
    }

    private ECParameters GetParameters()
    {
        ThrowIfDisposed();
        if (_parameters is null) Generate(_namedCurve);
        return _parameters!.Value;
    }

    private void Replace(ECCurve namedCurve, WeierstrassCurve curve, ECParameters? parameters)
    {
        ErasePrivateKey();
        _namedCurve = namedCurve;
        Curve = curve;
        _parameters = parameters;
    }

    private void ErasePrivateKey()
    {
        if (_parameters?.D is byte[] d) CryptographicOperations.ZeroMemory(d);
        _parameters = null;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ECManagedKey));
    }
}
#endif

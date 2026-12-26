// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using System.Security.Cryptography;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;

/// <summary>
/// Holds the key of <see cref="ECDsa"/> and <c>ECDiffieHellman</c>, which cannot share a base class.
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
        var (d, x, y) = ECMath.ImportKey(curve, parameters.D, parameters.Q.X, parameters.Q.Y);
        Replace(parameters.Curve, curve, new ECParameters { Curve = parameters.Curve, Q = new ECPoint { X = x, Y = y }, D = d });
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

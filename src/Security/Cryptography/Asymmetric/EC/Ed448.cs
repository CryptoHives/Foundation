// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.Rng;
using System;
using OS = System.Security.Cryptography;

/// <summary>
/// An Ed448 key for signatures (RFC 8032), with or without its private part.
/// </summary>
/// <remarks>
/// The members are those of <see cref="Ed25519"/>, with an optional context for signatures. Ed448ph is not supported.
/// </remarks>
public sealed partial class Ed448 : IDisposable
{
    /// <summary>
    /// The size of a signature in bytes.
    /// </summary>
    public const int SignatureSizeInBytes = 114;

    /// <summary>
    /// The size of the private key in bytes.
    /// </summary>
    public const int PrivateKeySizeInBytes = 57;

    /// <summary>
    /// The size of the public key in bytes.
    /// </summary>
    public const int PublicKeySizeInBytes = 57;

    private readonly byte[]? _privateKey;
    private readonly byte[] _publicKey;
    private bool _disposed;

    private Ed448(byte[]? privateKey, byte[] publicKey)
    {
        _privateKey = privateKey;
        _publicKey = publicKey;
    }

    /// <summary>
    /// Gets a value indicating whether Ed448 is supported, which is always <see langword="true"/>.
    /// </summary>
    public static bool IsSupported => true;

    /// <summary>
    /// Gets a value indicating whether the private key is present.
    /// </summary>
    public bool HasPrivateKey => _privateKey is not null;

    /// <summary>
    /// Generates a new key.
    /// </summary>
    /// <returns>The key with its private part.</returns>
    public static Ed448 GenerateKey()
    {
        byte[] privateKey = new byte[PrivateKeySizeInBytes];
        RandomNumberGenerator.Fill(privateKey);
        return FromPrivateKey(privateKey);
    }

    /// <summary>
    /// Imports a private key and computes its public key.
    /// </summary>
    /// <param name="source">The 57 bytes of the private key, which are copied.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    public static Ed448 ImportPrivateKey(ReadOnlySpan<byte> source)
    {
        if (source.Length != PrivateKeySizeInBytes)
            throw new ArgumentException($"An Ed448 private key has {PrivateKeySizeInBytes} bytes.", nameof(source));

        return FromPrivateKey(source.ToArray());
    }

    /// <summary>
    /// Imports a private key and computes its public key.
    /// </summary>
    /// <param name="source">The 57 bytes of the private key, which are copied.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    public static Ed448 ImportPrivateKey(byte[] source)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return ImportPrivateKey(new ReadOnlySpan<byte>(source));
    }

    /// <summary>
    /// Imports a public key.
    /// </summary>
    /// <param name="source">The 57 bytes of the public key, which are copied.</param>
    /// <returns>The key without a private part.</returns>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    /// <exception cref="OS.CryptographicException">The public key is not a point on the curve.</exception>
    public static Ed448 ImportPublicKey(ReadOnlySpan<byte> source)
    {
        if (source.Length != PublicKeySizeInBytes)
            throw new ArgumentException($"An Ed448 public key has {PublicKeySizeInBytes} bytes.", nameof(source));

        Span<ulong> point = stackalloc ulong[EdwardsCurve.Ed448.PointLimbs];
        if (!EdwardsCurve.Ed448.TryDecode(source, point)) throw new OS.CryptographicException("The public key is not a point on the curve.");

        return new Ed448(null, source.ToArray());
    }

    /// <summary>
    /// Imports a public key.
    /// </summary>
    /// <param name="source">The 57 bytes of the public key, which are copied.</param>
    /// <returns>The key without a private part.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    /// <exception cref="OS.CryptographicException">The public key is not a point on the curve.</exception>
    public static Ed448 ImportPublicKey(byte[] source)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return ImportPublicKey(new ReadOnlySpan<byte>(source));
    }

    /// <summary>
    /// Exports the private key.
    /// </summary>
    /// <returns>The private key, which the caller must erase.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public byte[] ExportPrivateKey() => GetPrivateKey().ToArray();

    /// <summary>
    /// Exports the private key into a buffer, which the caller must erase.
    /// </summary>
    /// <param name="destination">A buffer of exactly <see cref="PrivateKeySizeInBytes"/> bytes.</param>
    /// <exception cref="ArgumentException"><paramref name="destination"/> has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public void ExportPrivateKey(Span<byte> destination)
    {
        CheckDestination(destination, PrivateKeySizeInBytes);
        GetPrivateKey().CopyTo(destination);
    }

    /// <summary>
    /// Exports the public key.
    /// </summary>
    /// <returns>The public key.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public byte[] ExportPublicKey() => GetPublicKey().ToArray();

    /// <summary>
    /// Exports the public key into a buffer.
    /// </summary>
    /// <param name="destination">A buffer of exactly <see cref="PublicKeySizeInBytes"/> bytes.</param>
    /// <exception cref="ArgumentException"><paramref name="destination"/> has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public void ExportPublicKey(Span<byte> destination)
    {
        CheckDestination(destination, PublicKeySizeInBytes);
        GetPublicKey().CopyTo(destination);
    }

    /// <summary>
    /// Signs data.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="context">The optional context of at most 255 bytes, or <see langword="null"/>.</param>
    /// <returns>The signature.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="context"/> is longer than 255 bytes.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public byte[] SignData(byte[] data, byte[]? context = null)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));

        byte[] signature = new byte[SignatureSizeInBytes];
        SignData(new ReadOnlySpan<byte>(data), signature.AsSpan(), new ReadOnlySpan<byte>(context));
        return signature;
    }

    /// <summary>
    /// Signs data into a buffer.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="destination">A buffer of exactly <see cref="SignatureSizeInBytes"/> bytes.</param>
    /// <param name="context">The optional context of at most 255 bytes, which the verifier must use too.</param>
    /// <exception cref="ArgumentException">An argument has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public void SignData(ReadOnlySpan<byte> data, Span<byte> destination, ReadOnlySpan<byte> context = default)
    {
        CheckDestination(destination, SignatureSizeInBytes);
        CheckContext(context);
        EdDsaCore.Sign(EdwardsCurve.Ed448, GetPrivateKey(), GetPublicKey(), context, data, destination);
    }

    /// <summary>
    /// Verifies a signature.
    /// </summary>
    /// <param name="data">The data that was signed.</param>
    /// <param name="signature">The signature.</param>
    /// <param name="context">The context that was used for the signature, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the signature is valid, <see langword="false"/> also if it has the wrong length.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> or <paramref name="signature"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="context"/> is longer than 255 bytes.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public bool VerifyData(byte[] data, byte[] signature, byte[]? context = null)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (signature is null) throw new ArgumentNullException(nameof(signature));
        return VerifyData(new ReadOnlySpan<byte>(data), new ReadOnlySpan<byte>(signature), new ReadOnlySpan<byte>(context));
    }

    /// <summary>
    /// Verifies a signature.
    /// </summary>
    /// <param name="data">The data that was signed.</param>
    /// <param name="signature">The signature.</param>
    /// <param name="context">The context that was used for the signature.</param>
    /// <returns><see langword="true"/> if the signature is valid, <see langword="false"/> also if it has the wrong length.</returns>
    /// <exception cref="ArgumentException"><paramref name="context"/> is longer than 255 bytes.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> context = default)
    {
        CheckContext(context);
        return EdDsaCore.Verify(EdwardsCurve.Ed448, GetPublicKey(), context, data, signature);
    }

    /// <summary>
    /// Erases the private key.
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
        if (_privateKey is not null) CryptographicOperations.ZeroMemory(_privateKey);
    }

    private static Ed448 FromPrivateKey(byte[] privateKey)
    {
        byte[] publicKey = new byte[PublicKeySizeInBytes];
        EdDsaCore.DerivePublicKey(EdwardsCurve.Ed448, privateKey, publicKey);
        return new Ed448(privateKey, publicKey);
    }

    private static void CheckDestination(Span<byte> destination, int size)
    {
        if (destination.Length != size) throw new ArgumentException($"The destination must have {size} bytes.", nameof(destination));
    }

    private static void CheckContext(ReadOnlySpan<byte> context)
    {
        if (context.Length > EdDsaCore.MaxContextSize)
            throw new ArgumentException($"The context can have at most {EdDsaCore.MaxContextSize} bytes.", nameof(context));
    }

    private ReadOnlySpan<byte> GetPrivateKey()
    {
        ThrowIfDisposed();
        if (_privateKey is null) throw new OS.CryptographicException("The key has no private part.");
        return _privateKey;
    }

    private ReadOnlySpan<byte> GetPublicKey()
    {
        ThrowIfDisposed();
        return _publicKey;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(typeof(Ed448).FullName);
    }
}

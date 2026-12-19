// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC;

using CryptoHives.Foundation.Security.Cryptography.Rng;
using System;
using OS = System.Security.Cryptography;

/// <summary>
/// An X25519 key for Diffie-Hellman key agreement (RFC 7748), with or without its private part.
/// </summary>
/// <remarks>
/// The members are those of <c>System.Security.Cryptography.X25519DiffieHellman</c> in .NET 11, except that encrypted exports
/// take <see cref="PbeOptions"/> and no member uses a <see cref="string"/> for a secret.
/// </remarks>
public sealed partial class X25519DiffieHellman : IDisposable
{
    /// <summary>
    /// The size of the shared secret in bytes.
    /// </summary>
    public const int SecretAgreementSizeInBytes = X25519.KeySize;

    /// <summary>
    /// The size of the private key in bytes.
    /// </summary>
    public const int PrivateKeySizeInBytes = X25519.KeySize;

    /// <summary>
    /// The size of the public key in bytes.
    /// </summary>
    public const int PublicKeySizeInBytes = X25519.KeySize;

    private readonly byte[]? _privateKey;
    private readonly byte[] _publicKey;
    private bool _disposed;

    private X25519DiffieHellman(byte[]? privateKey, byte[] publicKey)
    {
        _privateKey = privateKey;
        _publicKey = publicKey;
    }

    /// <summary>
    /// Gets a value indicating whether X25519 is supported, which is always <see langword="true"/>.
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
    public static X25519DiffieHellman GenerateKey()
    {
        byte[] privateKey = new byte[PrivateKeySizeInBytes];
        RandomNumberGenerator.Fill(privateKey);
        return FromPrivateKey(privateKey);
    }

    /// <summary>
    /// Imports a private key and computes its public key.
    /// </summary>
    /// <param name="source">The 32 bytes of the private key, which are copied.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    public static X25519DiffieHellman ImportPrivateKey(ReadOnlySpan<byte> source)
    {
        if (source.Length != PrivateKeySizeInBytes)
            throw new ArgumentException($"An X25519 private key has {PrivateKeySizeInBytes} bytes.", nameof(source));

        return FromPrivateKey(source.ToArray());
    }

    /// <summary>
    /// Imports a private key and computes its public key.
    /// </summary>
    /// <param name="source">The 32 bytes of the private key, which are copied.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    public static X25519DiffieHellman ImportPrivateKey(byte[] source)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return ImportPrivateKey(new ReadOnlySpan<byte>(source));
    }

    /// <summary>
    /// Imports a public key.
    /// </summary>
    /// <param name="source">The 32 bytes of the public key, which are copied.</param>
    /// <returns>The key without a private part.</returns>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    public static X25519DiffieHellman ImportPublicKey(ReadOnlySpan<byte> source)
    {
        if (source.Length != PublicKeySizeInBytes)
            throw new ArgumentException($"An X25519 public key has {PublicKeySizeInBytes} bytes.", nameof(source));

        return new X25519DiffieHellman(null, source.ToArray());
    }

    /// <summary>
    /// Imports a public key.
    /// </summary>
    /// <param name="source">The 32 bytes of the public key, which are copied.</param>
    /// <returns>The key without a private part.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    public static X25519DiffieHellman ImportPublicKey(byte[] source)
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
    /// Derives the shared secret with the key of the other party.
    /// </summary>
    /// <param name="otherParty">The key of the other party, of which only the public part is used.</param>
    /// <returns>The shared secret, which the caller must erase. Use it only as input of a key derivation function.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="otherParty"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">One of the keys has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">This key has no private part, or the shared secret is zero because the
    /// public key is not valid.</exception>
    public byte[] DeriveRawSecretAgreement(X25519DiffieHellman otherParty)
    {
        if (otherParty is null) throw new ArgumentNullException(nameof(otherParty));

        byte[] secret = new byte[SecretAgreementSizeInBytes];
        DeriveRawSecretAgreement(otherParty.GetPublicKey(), secret);
        return secret;
    }

    /// <summary>
    /// Derives the shared secret with the key of the other party into a buffer, which the caller must erase.
    /// </summary>
    /// <param name="otherParty">The key of the other party, of which only the public part is used.</param>
    /// <param name="destination">A buffer of exactly <see cref="SecretAgreementSizeInBytes"/> bytes. Use the secret only as
    /// input of a key derivation function.</param>
    /// <exception cref="ArgumentNullException"><paramref name="otherParty"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="destination"/> has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">One of the keys has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">This key has no private part, or the shared secret is zero because the
    /// public key is not valid.</exception>
    public void DeriveRawSecretAgreement(X25519DiffieHellman otherParty, Span<byte> destination)
    {
        if (otherParty is null) throw new ArgumentNullException(nameof(otherParty));
        DeriveRawSecretAgreement(otherParty.GetPublicKey(), destination);
    }

    /// <summary>
    /// Derives the shared secret with the public key of the other party.
    /// </summary>
    /// <param name="otherPartyPublicKey">The 32 bytes of the public key.</param>
    /// <returns>The shared secret, which the caller must erase. Use it only as input of a key derivation function.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="otherPartyPublicKey"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="otherPartyPublicKey"/> has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">This key has no private part, or the shared secret is zero because the
    /// public key is not valid.</exception>
    public byte[] DeriveRawSecretAgreement(byte[] otherPartyPublicKey)
    {
        if (otherPartyPublicKey is null) throw new ArgumentNullException(nameof(otherPartyPublicKey));

        byte[] secret = new byte[SecretAgreementSizeInBytes];
        DeriveRawSecretAgreement(new ReadOnlySpan<byte>(otherPartyPublicKey), secret);
        return secret;
    }

    /// <summary>
    /// Derives the shared secret with the public key of the other party into a buffer, which the caller must erase.
    /// </summary>
    /// <param name="otherPartyPublicKey">The 32 bytes of the public key.</param>
    /// <param name="destination">A buffer of exactly <see cref="SecretAgreementSizeInBytes"/> bytes. Use the secret only as
    /// input of a key derivation function.</param>
    /// <exception cref="ArgumentException">An argument has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">This key has no private part, or the shared secret is zero because the
    /// public key is not valid.</exception>
    public void DeriveRawSecretAgreement(ReadOnlySpan<byte> otherPartyPublicKey, Span<byte> destination)
    {
        if (otherPartyPublicKey.Length != PublicKeySizeInBytes)
            throw new ArgumentException($"An X25519 public key has {PublicKeySizeInBytes} bytes.", nameof(otherPartyPublicKey));
        CheckDestination(destination, SecretAgreementSizeInBytes);

        X25519.ScalarMult(GetPrivateKey(), otherPartyPublicKey, destination);
        if (CryptographicOperations.FixedTimeEquals(destination, 0))
            throw new OS.CryptographicException("The public key of the other party is not valid.");
    }

    /// <summary>
    /// Erases the private key.
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
        if (_privateKey is not null) CryptographicOperations.ZeroMemory(_privateKey);
    }

    private static X25519DiffieHellman FromPrivateKey(byte[] privateKey)
    {
        byte[] publicKey = new byte[PublicKeySizeInBytes];
        X25519.ScalarMultBase(privateKey, publicKey);
        return new X25519DiffieHellman(privateKey, publicKey);
    }

    private static void CheckDestination(Span<byte> destination, int size)
    {
        if (destination.Length != size) throw new ArgumentException($"The destination must have {size} bytes.", nameof(destination));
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
        if (_disposed) throw new ObjectDisposedException(typeof(X25519DiffieHellman).FullName);
    }
}

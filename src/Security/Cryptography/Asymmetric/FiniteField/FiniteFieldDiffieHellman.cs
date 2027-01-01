// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.Rng;
using System;
using OS = System.Security.Cryptography;

/// <summary>
/// A key for finite-field Diffie-Hellman key agreement with a named group (RFC 7919), with or without its private part.
/// </summary>
/// <remarks>
/// Use a new key for each key agreement. All values are big-endian and padded with zeros to their full size. .NET has no such
/// type; the members resemble those of <see cref="X25519DiffieHellman"/>, which is the better choice for a new protocol.
/// </remarks>
public sealed class FiniteFieldDiffieHellman : IDisposable
{
    private readonly byte[]? _privateKey;
    private readonly byte[] _publicKey;
    private bool _disposed;

    private FiniteFieldDiffieHellman(FiniteFieldGroup group, byte[]? privateKey, byte[] publicKey)
    {
        Group = group;
        _privateKey = privateKey;
        _publicKey = publicKey;
    }

    /// <summary>
    /// Gets the group of the key, which also has the sizes of the keys and of the shared secret.
    /// </summary>
    public FiniteFieldGroup Group { get; }

    /// <summary>
    /// Gets a value indicating whether the private key is present.
    /// </summary>
    public bool HasPrivateKey => _privateKey is not null;

    /// <summary>
    /// Generates a new key.
    /// </summary>
    /// <param name="group">The group, which both parties must use.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="group"/> is <see langword="null"/>.</exception>
    public static FiniteFieldDiffieHellman GenerateKey(FiniteFieldGroup group)
    {
        if (group is null) throw new ArgumentNullException(nameof(group));

        byte[] privateKey = new byte[group.PrivateKeySizeInBytes];
        RandomNumberGenerator.Fill(privateKey);
        group.FormatPrivateKey(privateKey);
        return FromPrivateKey(group, privateKey);
    }

    /// <summary>
    /// Imports a private key and computes its public key.
    /// </summary>
    /// <param name="group">The group of the key.</param>
    /// <param name="source">The big-endian private key, which is copied.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="group"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    /// <exception cref="OS.CryptographicException">The private key is zero, or has more bits than the group allows.</exception>
    public static FiniteFieldDiffieHellman ImportPrivateKey(FiniteFieldGroup group, ReadOnlySpan<byte> source)
    {
        if (group is null) throw new ArgumentNullException(nameof(group));
        if (source.Length != group.PrivateKeySizeInBytes)
            throw new ArgumentException($"A private key of {group.Name} has {group.PrivateKeySizeInBytes} bytes.", nameof(source));
        if (!group.IsValidPrivateKey(source)) throw new OS.CryptographicException("The private key is not valid.");

        return FromPrivateKey(group, source.ToArray());
    }

    /// <summary>
    /// Imports a private key and computes its public key.
    /// </summary>
    /// <param name="group">The group of the key.</param>
    /// <param name="source">The big-endian private key, which is copied.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    /// <exception cref="OS.CryptographicException">The private key is zero, or has more bits than the group allows.</exception>
    public static FiniteFieldDiffieHellman ImportPrivateKey(FiniteFieldGroup group, byte[] source)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return ImportPrivateKey(group, new ReadOnlySpan<byte>(source));
    }

    /// <summary>
    /// Imports a public key.
    /// </summary>
    /// <param name="group">The group of the key.</param>
    /// <param name="source">The big-endian public key, which is copied.</param>
    /// <returns>The key without a private part.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="group"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    /// <exception cref="OS.CryptographicException">The public key is not between 1 and p - 1.</exception>
    public static FiniteFieldDiffieHellman ImportPublicKey(FiniteFieldGroup group, ReadOnlySpan<byte> source)
    {
        if (group is null) throw new ArgumentNullException(nameof(group));
        CheckPublicKey(group, source, nameof(source));

        return new FiniteFieldDiffieHellman(group, null, source.ToArray());
    }

    /// <summary>
    /// Imports a public key.
    /// </summary>
    /// <param name="group">The group of the key.</param>
    /// <param name="source">The big-endian public key, which is copied.</param>
    /// <returns>The key without a private part.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> has the wrong length.</exception>
    /// <exception cref="OS.CryptographicException">The public key is not between 1 and p - 1.</exception>
    public static FiniteFieldDiffieHellman ImportPublicKey(FiniteFieldGroup group, byte[] source)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return ImportPublicKey(group, new ReadOnlySpan<byte>(source));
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
    /// <param name="destination">A buffer of exactly <see cref="FiniteFieldGroup.PrivateKeySizeInBytes"/> bytes.</param>
    /// <exception cref="ArgumentException"><paramref name="destination"/> has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public void ExportPrivateKey(Span<byte> destination)
    {
        CheckDestination(destination, Group.PrivateKeySizeInBytes);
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
    /// <param name="destination">A buffer of exactly <see cref="FiniteFieldGroup.PublicKeySizeInBytes"/> bytes.</param>
    /// <exception cref="ArgumentException"><paramref name="destination"/> has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public void ExportPublicKey(Span<byte> destination)
    {
        CheckDestination(destination, Group.PublicKeySizeInBytes);
        GetPublicKey().CopyTo(destination);
    }

    /// <summary>
    /// Derives the shared secret with the key of the other party.
    /// </summary>
    /// <param name="otherParty">The key of the other party, of which only the public part is used.</param>
    /// <returns>The shared secret, which the caller must erase. Use it only as input of a key derivation function.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="otherParty"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="otherParty"/> has another group.</exception>
    /// <exception cref="ObjectDisposedException">One of the keys has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">This key has no private part.</exception>
    public byte[] DeriveRawSecretAgreement(FiniteFieldDiffieHellman otherParty)
    {
        byte[] secret = new byte[Group.SecretAgreementSizeInBytes];
        DeriveRawSecretAgreement(otherParty, secret);
        return secret;
    }

    /// <summary>
    /// Derives the shared secret with the key of the other party into a buffer, which the caller must erase.
    /// </summary>
    /// <param name="otherParty">The key of the other party, of which only the public part is used.</param>
    /// <param name="destination">A buffer of exactly <see cref="FiniteFieldGroup.SecretAgreementSizeInBytes"/> bytes. Use the
    /// secret only as input of a key derivation function.</param>
    /// <exception cref="ArgumentNullException"><paramref name="otherParty"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="otherParty"/> has another group, or <paramref name="destination"/>
    /// has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">One of the keys has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">This key has no private part.</exception>
    public void DeriveRawSecretAgreement(FiniteFieldDiffieHellman otherParty, Span<byte> destination)
    {
        if (otherParty is null) throw new ArgumentNullException(nameof(otherParty));
        if (otherParty.Group != Group) throw new ArgumentException("The keys have different groups.", nameof(otherParty));

        DeriveRawSecretAgreement(otherParty.GetPublicKey(), destination);
    }

    /// <summary>
    /// Derives the shared secret with the public key of the other party.
    /// </summary>
    /// <param name="otherPartyPublicKey">The big-endian public key.</param>
    /// <returns>The shared secret, which the caller must erase. Use it only as input of a key derivation function.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="otherPartyPublicKey"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="otherPartyPublicKey"/> has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">This key has no private part, or the public key is not between 1 and
    /// p - 1.</exception>
    public byte[] DeriveRawSecretAgreement(byte[] otherPartyPublicKey)
    {
        if (otherPartyPublicKey is null) throw new ArgumentNullException(nameof(otherPartyPublicKey));

        byte[] secret = new byte[Group.SecretAgreementSizeInBytes];
        DeriveRawSecretAgreement(new ReadOnlySpan<byte>(otherPartyPublicKey), secret);
        return secret;
    }

    /// <summary>
    /// Derives the shared secret with the public key of the other party into a buffer, which the caller must erase.
    /// </summary>
    /// <param name="otherPartyPublicKey">The big-endian public key.</param>
    /// <param name="destination">A buffer of exactly <see cref="FiniteFieldGroup.SecretAgreementSizeInBytes"/> bytes. Use the
    /// secret only as input of a key derivation function.</param>
    /// <exception cref="ArgumentException">An argument has the wrong length.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">This key has no private part, or the public key is not between 1 and
    /// p - 1.</exception>
    public void DeriveRawSecretAgreement(ReadOnlySpan<byte> otherPartyPublicKey, Span<byte> destination)
    {
        CheckPublicKey(Group, otherPartyPublicKey, nameof(otherPartyPublicKey));
        CheckDestination(destination, Group.SecretAgreementSizeInBytes);

        Group.ComputeSecret(GetPrivateKey(), otherPartyPublicKey, destination);
    }

    /// <summary>
    /// Erases the private key.
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
        if (_privateKey is not null) CryptographicOperations.ZeroMemory(_privateKey);
    }

    private static FiniteFieldDiffieHellman FromPrivateKey(FiniteFieldGroup group, byte[] privateKey)
    {
        byte[] publicKey = new byte[group.PublicKeySizeInBytes];
        group.ComputePublicKey(privateKey, publicKey);
        return new FiniteFieldDiffieHellman(group, privateKey, publicKey);
    }

    private static void CheckPublicKey(FiniteFieldGroup group, ReadOnlySpan<byte> publicKey, string parameterName)
    {
        if (publicKey.Length != group.PublicKeySizeInBytes)
            throw new ArgumentException($"A public key of {group.Name} has {group.PublicKeySizeInBytes} bytes.", parameterName);
        if (!group.IsValidPublicKey(publicKey)) throw new OS.CryptographicException("The public key is not valid.");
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
        if (_disposed) throw new ObjectDisposedException(typeof(FiniteFieldDiffieHellman).FullName);
    }
}

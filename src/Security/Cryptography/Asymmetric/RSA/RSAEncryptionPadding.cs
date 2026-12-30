// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using Bcl = System.Security.Cryptography;

/// <summary>
/// The padding of RSA encryption. Converts from and to the in-box type of the same name.
/// </summary>
public sealed class RSAEncryptionPadding : IEquatable<RSAEncryptionPadding>
{
    private readonly Bcl.RSAEncryptionPadding _padding;

    private RSAEncryptionPadding(Bcl.RSAEncryptionPadding padding) => _padding = padding;

    /// <summary>
    /// Gets the padding of PKCS#1 v1.5.
    /// </summary>
    public static RSAEncryptionPadding Pkcs1 { get; } = new(Bcl.RSAEncryptionPadding.Pkcs1);

    /// <summary>
    /// Gets the OAEP padding with SHA-1.
    /// </summary>
    public static RSAEncryptionPadding OaepSHA1 { get; } = new(Bcl.RSAEncryptionPadding.OaepSHA1);

    /// <summary>
    /// Gets the OAEP padding with SHA-256.
    /// </summary>
    public static RSAEncryptionPadding OaepSHA256 { get; } = new(Bcl.RSAEncryptionPadding.OaepSHA256);

    /// <summary>
    /// Gets the OAEP padding with SHA-384.
    /// </summary>
    public static RSAEncryptionPadding OaepSHA384 { get; } = new(Bcl.RSAEncryptionPadding.OaepSHA384);

    /// <summary>
    /// Gets the OAEP padding with SHA-512.
    /// </summary>
    public static RSAEncryptionPadding OaepSHA512 { get; } = new(Bcl.RSAEncryptionPadding.OaepSHA512);

    /// <summary>
    /// Gets the OAEP padding with SHA3-256.
    /// </summary>
    public static RSAEncryptionPadding OaepSHA3_256 { get; } = CreateOaep(HashAlgorithmName.SHA3_256);

    /// <summary>
    /// Gets the OAEP padding with SHA3-384.
    /// </summary>
    public static RSAEncryptionPadding OaepSHA3_384 { get; } = CreateOaep(HashAlgorithmName.SHA3_384);

    /// <summary>
    /// Gets the OAEP padding with SHA3-512.
    /// </summary>
    public static RSAEncryptionPadding OaepSHA3_512 { get; } = CreateOaep(HashAlgorithmName.SHA3_512);

    /// <summary>
    /// Gets the hash algorithm of the OAEP padding.
    /// </summary>
    public HashAlgorithmName OaepHashAlgorithm => _padding.OaepHashAlgorithm;

    /// <summary>
    /// Creates an OAEP padding.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm.</param>
    /// <returns>The padding.</returns>
    public static RSAEncryptionPadding CreateOaep(HashAlgorithmName hashAlgorithm) => Bcl.RSAEncryptionPadding.CreateOaep(hashAlgorithm);

    /// <summary>
    /// Gets the padding mode.
    /// </summary>
    public Bcl.RSAEncryptionPaddingMode Mode => _padding.Mode;

    /// <summary>
    /// Converts to the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator Bcl.RSAEncryptionPadding(RSAEncryptionPadding value) => value is null ? null! : value._padding;

    /// <summary>
    /// Converts from the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator RSAEncryptionPadding(Bcl.RSAEncryptionPadding value) => value is null ? null! : new(value);

    /// <summary>
    /// Compares two paddings.
    /// </summary>
    /// <param name="left">The first padding.</param>
    /// <param name="right">The second padding.</param>
    /// <returns><c>true</c> if the paddings are equal.</returns>
    public static bool operator ==(RSAEncryptionPadding? left, RSAEncryptionPadding? right) => left is null ? right is null : left.Equals(right);

    /// <summary>
    /// Compares two paddings.
    /// </summary>
    /// <param name="left">The first padding.</param>
    /// <param name="right">The second padding.</param>
    /// <returns><c>true</c> if the paddings are different.</returns>
    public static bool operator !=(RSAEncryptionPadding? left, RSAEncryptionPadding? right) => !(left == right);

    /// <inheritdoc/>
    public bool Equals(RSAEncryptionPadding? other) => other is not null && _padding.Equals(other._padding);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as RSAEncryptionPadding);

    /// <inheritdoc/>
    public override int GetHashCode() => _padding.GetHashCode();

    /// <inheritdoc/>
    public override string ToString() => _padding.ToString();
}

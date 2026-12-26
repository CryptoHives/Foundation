// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using Bcl = System.Security.Cryptography;

/// <summary>
/// The name of a hash algorithm. Converts from and to the in-box type of the same name.
/// </summary>
public readonly struct HashAlgorithmName : IEquatable<HashAlgorithmName>
{
    /// <summary>
    /// Initializes a new <see cref="HashAlgorithmName"/>.
    /// </summary>
    /// <param name="name">The name, for example "SHA256".</param>
    public HashAlgorithmName(string? name) => Name = name;

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string? Name { get; }

    /// <summary>
    /// Gets the name of MD5.
    /// </summary>
    public static HashAlgorithmName MD5 => new("MD5");

    /// <summary>
    /// Gets the name of SHA1.
    /// </summary>
    public static HashAlgorithmName SHA1 => new("SHA1");

    /// <summary>
    /// Gets the name of SHA256.
    /// </summary>
    public static HashAlgorithmName SHA256 => new("SHA256");

    /// <summary>
    /// Gets the name of SHA384.
    /// </summary>
    public static HashAlgorithmName SHA384 => new("SHA384");

    /// <summary>
    /// Gets the name of SHA512.
    /// </summary>
    public static HashAlgorithmName SHA512 => new("SHA512");

    /// <summary>
    /// Gets the name of SHA3-256.
    /// </summary>
    public static HashAlgorithmName SHA3_256 => new("SHA3-256");

    /// <summary>
    /// Gets the name of SHA3-384.
    /// </summary>
    public static HashAlgorithmName SHA3_384 => new("SHA3-384");

    /// <summary>
    /// Gets the name of SHA3-512.
    /// </summary>
    public static HashAlgorithmName SHA3_512 => new("SHA3-512");

    /// <summary>
    /// Converts to the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator Bcl.HashAlgorithmName(HashAlgorithmName value) => new(value.Name);

    /// <summary>
    /// Converts from the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator HashAlgorithmName(Bcl.HashAlgorithmName value) => new(value.Name);

    /// <summary>
    /// Compares two names, case-sensitive.
    /// </summary>
    /// <param name="left">The first name.</param>
    /// <param name="right">The second name.</param>
    /// <returns><c>true</c> if the names are equal.</returns>
    public static bool operator ==(HashAlgorithmName left, HashAlgorithmName right) => left.Equals(right);

    /// <summary>
    /// Compares two names, case-sensitive.
    /// </summary>
    /// <param name="left">The first name.</param>
    /// <param name="right">The second name.</param>
    /// <returns><c>true</c> if the names are different.</returns>
    public static bool operator !=(HashAlgorithmName left, HashAlgorithmName right) => !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(HashAlgorithmName other) => string.Equals(Name, other.Name, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is HashAlgorithmName other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Name is null ? 0 : StringComparer.Ordinal.GetHashCode(Name);

    /// <inheritdoc/>
    public override string ToString() => Name ?? string.Empty;
}

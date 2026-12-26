// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using Bcl = System.Security.Cryptography;

/// <summary>
/// The padding of an RSA signature. Converts from and to the in-box type of the same name.
/// </summary>
public sealed class RSASignaturePadding : IEquatable<RSASignaturePadding>
{
    private readonly Bcl.RSASignaturePadding _padding;

    private RSASignaturePadding(Bcl.RSASignaturePadding padding) => _padding = padding;

    /// <summary>
    /// Gets the padding of PKCS#1 v1.5.
    /// </summary>
    public static RSASignaturePadding Pkcs1 { get; } = new(Bcl.RSASignaturePadding.Pkcs1);

    /// <summary>
    /// Gets the PSS padding, with a salt of the hash length.
    /// </summary>
    public static RSASignaturePadding Pss { get; } = new(Bcl.RSASignaturePadding.Pss);

    /// <summary>
    /// Gets the padding mode.
    /// </summary>
    public Bcl.RSASignaturePaddingMode Mode => _padding.Mode;

    /// <summary>
    /// Converts to the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator Bcl.RSASignaturePadding(RSASignaturePadding value) => value is null ? null! : value._padding;

    /// <summary>
    /// Converts from the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator RSASignaturePadding(Bcl.RSASignaturePadding value) => value is null ? null! : new(value);

    /// <summary>
    /// Compares two paddings.
    /// </summary>
    /// <param name="left">The first padding.</param>
    /// <param name="right">The second padding.</param>
    /// <returns><c>true</c> if the paddings are equal.</returns>
    public static bool operator ==(RSASignaturePadding? left, RSASignaturePadding? right) => left is null ? right is null : left.Equals(right);

    /// <summary>
    /// Compares two paddings.
    /// </summary>
    /// <param name="left">The first padding.</param>
    /// <param name="right">The second padding.</param>
    /// <returns><c>true</c> if the paddings are different.</returns>
    public static bool operator !=(RSASignaturePadding? left, RSASignaturePadding? right) => !(left == right);

    /// <inheritdoc/>
    public bool Equals(RSASignaturePadding? other) => other is not null && _padding.Equals(other._padding);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as RSASignaturePadding);

    /// <inheritdoc/>
    public override int GetHashCode() => _padding.GetHashCode();

    /// <inheritdoc/>
    public override string ToString() => _padding.ToString();
}

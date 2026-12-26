// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462 && !NETSTANDARD2_0
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using Bcl = System.Security.Cryptography;

/// <summary>
/// The coordinates of a point on an elliptic curve. Converts from and to the in-box type of the same name.
/// </summary>
/// <remarks>
/// The conversions share the arrays and do not copy them.
/// </remarks>
public struct ECPoint
{
    /// <summary>
    /// The X coordinate (big-endian).
    /// </summary>
    public byte[]? X;

    /// <summary>
    /// The Y coordinate (big-endian).
    /// </summary>
    public byte[]? Y;

    /// <summary>
    /// Converts to the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator Bcl.ECPoint(ECPoint value) => new() { X = value.X, Y = value.Y };

    /// <summary>
    /// Converts from the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator ECPoint(Bcl.ECPoint value) => new() { X = value.X, Y = value.Y };
}
#endif

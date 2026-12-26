// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462 && !NETSTANDARD2_0
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using Bcl = System.Security.Cryptography;

/// <summary>
/// The key of an elliptic curve algorithm. Converts from and to the in-box type of the same name.
/// </summary>
/// <remarks>
/// The conversions share the arrays and do not copy them, so that there is one private key to erase.
/// </remarks>
public struct ECParameters
{
    /// <summary>
    /// The curve.
    /// </summary>
    public ECCurve Curve;

    /// <summary>
    /// The public key.
    /// </summary>
    public ECPoint Q;

    /// <summary>
    /// The private key (big-endian), or <c>null</c> for a public key.
    /// </summary>
    public byte[]? D;

    /// <summary>
    /// Converts to the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator Bcl.ECParameters(ECParameters value) => new() { Curve = value.Curve, Q = value.Q, D = value.D };

    /// <summary>
    /// Converts from the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator ECParameters(Bcl.ECParameters value) => new() { Curve = value.Curve, Q = value.Q, D = value.D };

    /// <summary>
    /// Checks that the required values are present and have consistent lengths.
    /// </summary>
    /// <exception cref="Bcl.CryptographicException">The values are not consistent.</exception>
    public readonly void Validate() => ((Bcl.ECParameters)this).Validate();
}
#endif

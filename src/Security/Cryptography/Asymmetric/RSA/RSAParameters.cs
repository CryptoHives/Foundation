// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using Bcl = System.Security.Cryptography;

/// <summary>
/// The key of the RSA algorithm, with big-endian values. Converts from and to the in-box type of the same name.
/// </summary>
/// <remarks>
/// The conversions share the arrays and do not copy them, so that there is one private key to erase.
/// </remarks>
public struct RSAParameters
{
    /// <summary>
    /// The modulus n.
    /// </summary>
    public byte[]? Modulus;

    /// <summary>
    /// The public exponent e.
    /// </summary>
    public byte[]? Exponent;

    /// <summary>
    /// The private exponent d, or <c>null</c> for a public key.
    /// </summary>
    public byte[]? D;

    /// <summary>
    /// The first prime p.
    /// </summary>
    public byte[]? P;

    /// <summary>
    /// The second prime q.
    /// </summary>
    public byte[]? Q;

    /// <summary>
    /// The value d mod (p - 1).
    /// </summary>
    public byte[]? DP;

    /// <summary>
    /// The value d mod (q - 1).
    /// </summary>
    public byte[]? DQ;

    /// <summary>
    /// The inverse of q mod p.
    /// </summary>
    public byte[]? InverseQ;

    /// <summary>
    /// Converts to the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator Bcl.RSAParameters(RSAParameters value) => new() {
        Modulus = value.Modulus,
        Exponent = value.Exponent,
        D = value.D,
        P = value.P,
        Q = value.Q,
        DP = value.DP,
        DQ = value.DQ,
        InverseQ = value.InverseQ,
    };

    /// <summary>
    /// Converts from the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator RSAParameters(Bcl.RSAParameters value) => new() {
        Modulus = value.Modulus,
        Exponent = value.Exponent,
        D = value.D,
        P = value.P,
        Q = value.Q,
        DP = value.DP,
        DQ = value.DQ,
        InverseQ = value.InverseQ,
    };
}

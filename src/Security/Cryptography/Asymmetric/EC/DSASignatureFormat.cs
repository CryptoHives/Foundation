// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if NET8_0_OR_GREATER
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using Bcl = System.Security.Cryptography;

/// <summary>
/// The encoding of a signature. Converts from and to the in-box enumeration of the same name.
/// </summary>
public readonly struct DSASignatureFormat
{
    private readonly Bcl.DSASignatureFormat _format;

    private DSASignatureFormat(Bcl.DSASignatureFormat format) => _format = format;

    /// <summary>
    /// Gets the format <c>r || s</c> with values of fixed size.
    /// </summary>
    public static DSASignatureFormat IeeeP1363FixedFieldConcatenation => Bcl.DSASignatureFormat.IeeeP1363FixedFieldConcatenation;

    /// <summary>
    /// Gets the DER encoding of <c>SEQUENCE { r INTEGER, s INTEGER }</c>.
    /// </summary>
    public static DSASignatureFormat Rfc3279DerSequence => Bcl.DSASignatureFormat.Rfc3279DerSequence;

    /// <summary>
    /// Converts to the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator Bcl.DSASignatureFormat(DSASignatureFormat value) => value._format;

    /// <summary>
    /// Converts from the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator DSASignatureFormat(Bcl.DSASignatureFormat value) => new(value);
}
#endif

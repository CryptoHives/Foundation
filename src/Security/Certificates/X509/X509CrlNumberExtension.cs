// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Numerics;
using System.Security.Cryptography;

/// <summary>
/// Holds the number of a CRL, which increases with each one (RFC 5280 §5.2.3).
/// </summary>
public sealed class X509CrlNumberExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.20";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="number">The number.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="number"/> is negative or has more than 20 bytes.</exception>
    public X509CrlNumberExtension(BigInteger number) : this(Create(_oid, critical: false, writer => writer.WriteCrlNumber(number, nameof(number))))
    {
    }

    private X509CrlNumberExtension(X509Extension source) : base(source) => Number = Read(static reader => reader.ReadCrlNumber());

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509CrlNumberExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509CrlNumberExtension(e));

    /// <summary>
    /// Gets the number.
    /// </summary>
    public BigInteger Number { get => Checked(field); }
}

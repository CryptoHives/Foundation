// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Numerics;
using System.Security.Cryptography;

/// <summary>
/// Marks a delta CRL, which only has the changes since another CRL (RFC 5280 §5.2.4). It is critical.
/// </summary>
public sealed class X509DeltaCrlIndicatorExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.27";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="baseCrlNumber">The number of the CRL to which the changes apply.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="baseCrlNumber"/> is negative or has more than 20 bytes.</exception>
    public X509DeltaCrlIndicatorExtension(BigInteger baseCrlNumber) : this(Create(_oid, critical: true, writer => writer.WriteCrlNumber(baseCrlNumber, nameof(baseCrlNumber))))
    {
    }

    private X509DeltaCrlIndicatorExtension(X509Extension source) : base(source) => BaseCrlNumber = Read(static reader => reader.ReadCrlNumber());

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509DeltaCrlIndicatorExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509DeltaCrlIndicatorExtension(e));

    /// <summary>
    /// Gets the number of the CRL to which the changes apply.
    /// </summary>
    public BigInteger BaseCrlNumber { get => Checked(field); }
}

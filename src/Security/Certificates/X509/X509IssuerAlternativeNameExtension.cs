// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// Holds further names of the issuer of a certificate or CRL (RFC 5280 §4.2.1.7).
/// </summary>
public sealed class X509IssuerAlternativeNameExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.18";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="names">The names.</param>
    /// <exception cref="ArgumentNullException"><paramref name="names"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="names"/> is empty.</exception>
    public X509IssuerAlternativeNameExtension(IEnumerable<X509GeneralName> names)
        : this(Create(_oid, critical: false, writer => writer.WriteGeneralNames(names, nameof(names))))
    {
    }

    private X509IssuerAlternativeNameExtension(X509Extension source) : base(source) =>
        Names = Read(static reader => reader.ReadGeneralNames());

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509IssuerAlternativeNameExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509IssuerAlternativeNameExtension(e));

    /// <summary>
    /// Gets the names.
    /// </summary>
    public IReadOnlyList<X509GeneralName> Names { get => Checked(field); }
}

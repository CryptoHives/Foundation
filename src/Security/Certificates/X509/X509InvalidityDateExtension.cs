// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Security.Cryptography;

/// <summary>
/// Tells since when a revoked certificate should not be trusted (RFC 5280 §5.3.2).
/// </summary>
public sealed class X509InvalidityDateExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.24";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="invalidityDate">The time at which the key was or may have been compromised. Fractions of a second are removed.</param>
    public X509InvalidityDateExtension(DateTimeOffset invalidityDate)
        : this(Create(_oid, critical: false, writer => writer.WriteGeneralizedTime(invalidityDate, omitFractionalSeconds: true)))
    {
    }

    private X509InvalidityDateExtension(X509Extension source) : base(source) => InvalidityDate = Read(static reader => reader.ReadGeneralizedTime());

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509InvalidityDateExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509InvalidityDateExtension(e));

    /// <summary>
    /// Gets the time at which the key was or may have been compromised.
    /// </summary>
    public DateTimeOffset InvalidityDate { get => Checked(field); }
}

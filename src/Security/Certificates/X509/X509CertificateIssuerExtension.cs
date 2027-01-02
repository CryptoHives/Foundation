// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// Names the issuer of a certificate in an indirect CRL (RFC 5280 §5.3.3). It is critical, and also applies to the entries
/// that follow until the next one has it.
/// </summary>
public sealed class X509CertificateIssuerExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.29";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="names">The names of the issuer, which include the one in the certificate.</param>
    /// <exception cref="ArgumentNullException"><paramref name="names"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="names"/> is empty.</exception>
    public X509CertificateIssuerExtension(IEnumerable<X509GeneralName> names)
        : this(Create(_oid, critical: true, writer => writer.WriteGeneralNames(names, nameof(names))))
    {
    }

    private X509CertificateIssuerExtension(X509Extension source) : base(source) =>
        Names = Read(static reader => reader.ReadGeneralNames());

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509CertificateIssuerExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509CertificateIssuerExtension(e));

    /// <summary>
    /// Gets the names of the issuer, which include the one in the certificate.
    /// </summary>
    public IReadOnlyList<X509GeneralName> Names { get => Checked(field); }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Security.Cryptography;

/// <summary>
/// Marks a precertificate (RFC 6962 §3.1). It is critical, so that no verifier accepts the certificate.
/// </summary>
public sealed class X509PrecertificatePoisonExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.4.1.11129.2.4.3";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    public X509PrecertificatePoisonExtension() : this(Create(_oid, critical: true, static writer => writer.WriteNull()))
    {
    }

    private X509PrecertificatePoisonExtension(X509Extension source) : base(source) => Read(static reader => {
        reader.ReadNull();
        return true;
    });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509PrecertificatePoisonExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509PrecertificatePoisonExtension(e));
}

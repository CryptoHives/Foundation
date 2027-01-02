// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Security.Cryptography;

/// <summary>
/// Tells that an OCSP responder also answers <c>revoked</c> for certificates that were never issued (RFC 6960 §4.4.8).
/// </summary>
public sealed class OcspExtendedRevokedExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.48.1.9";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    public OcspExtendedRevokedExtension() : this(Create(_oid, critical: false, static writer => writer.WriteNull()))
    {
    }

    private OcspExtendedRevokedExtension(X509Extension source) : base(source) => Read(static reader => {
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
    public static OcspExtendedRevokedExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new OcspExtendedRevokedExtension(e));
}

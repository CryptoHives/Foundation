// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Security.Cryptography;

/// <summary>
/// Tells that the issuer does not provide revocation information for a certificate (RFC 9608). It is only for end entities.
/// </summary>
public sealed class X509NoRevocationAvailableExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.56";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    public X509NoRevocationAvailableExtension() : this(Create(_oid, critical: false, static writer => writer.WriteNull()))
    {
    }

    private X509NoRevocationAvailableExtension(X509Extension source) : base(source) => Read(static reader => {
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
    public static X509NoRevocationAvailableExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509NoRevocationAvailableExtension(e));
}

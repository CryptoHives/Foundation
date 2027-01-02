// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// Lists policies of the issuer that equal policies of the subject (RFC 5280 §4.2.1.5). It is critical and only for CAs.
/// </summary>
public sealed class X509PolicyMappingsExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.33";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="mappings">The pairs of equal policies.</param>
    /// <exception cref="ArgumentNullException"><paramref name="mappings"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="mappings"/> is empty.</exception>
    public X509PolicyMappingsExtension(IEnumerable<X509PolicyMapping> mappings)
        : this(Create(_oid, critical: true, writer => writer.WriteList(mappings, nameof(mappings), static (w, mapping) => mapping.WriteTo(w))))
    {
    }

    private X509PolicyMappingsExtension(X509Extension source) : base(source) =>
        Mappings = Read(static reader => reader.ReadList(X509PolicyMapping.Read));

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509PolicyMappingsExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509PolicyMappingsExtension(e));

    /// <summary>
    /// Gets the pairs of equal policies.
    /// </summary>
    public IReadOnlyList<X509PolicyMapping> Mappings { get => Checked(field); }
}

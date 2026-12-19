// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// Tells where to find services of the subject of a certificate (RFC 5280 §4.2.2.2).
/// </summary>
public sealed class X509SubjectInformationAccessExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.1.11";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="descriptions">The services and their addresses.</param>
    /// <exception cref="ArgumentNullException"><paramref name="descriptions"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="descriptions"/> is empty.</exception>
    public X509SubjectInformationAccessExtension(IEnumerable<X509AccessDescription> descriptions)
        : this(Create(_oid, critical: false, writer =>
            writer.WriteList(descriptions, nameof(descriptions), static (w, description) => description.WriteTo(w))))
    {
    }

    private X509SubjectInformationAccessExtension(X509Extension source) : base(source) =>
        Descriptions = Read(static reader => reader.ReadList(X509AccessDescription.Read));

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509SubjectInformationAccessExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509SubjectInformationAccessExtension(e));

    /// <summary>
    /// Gets the services and their addresses.
    /// </summary>
    public IReadOnlyList<X509AccessDescription> Descriptions { get => Checked(field); }
}

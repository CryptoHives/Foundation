// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Limits the names in certificates below a CA (RFC 5280 §4.2.1.10). It is critical and only for CAs.
/// </summary>
public sealed class X509NameConstraintsExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.30";

    private static readonly Asn1Tag _permittedTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _excludedTag = X509DerEncoding.ContextTag(1, isConstructed: true);
    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="permitted">The allowed names, or <c>null</c> for all. Kinds of names without an entry are not limited.</param>
    /// <param name="excluded">The names that are not allowed even if they are permitted, or <c>null</c> for none.</param>
    /// <exception cref="ArgumentNullException">An element of a list is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Both lists are <c>null</c>, or a list is empty.</exception>
    public X509NameConstraintsExtension(IEnumerable<X509NameConstraint>? permitted, IEnumerable<X509NameConstraint>? excluded = null)
        : this(Create(_oid, critical: true, writer => Write(writer, permitted, excluded)))
    {
    }

    private X509NameConstraintsExtension(X509Extension source) : base(source) =>
        (Permitted, Excluded) = ReadSequence(static reader => {
            IReadOnlyList<X509NameConstraint> permitted = reader.IsNext(_permittedTag) ? reader.ReadList(X509NameConstraint.Read, _permittedTag) : [];
            IReadOnlyList<X509NameConstraint> excluded = reader.IsNext(_excludedTag) ? reader.ReadList(X509NameConstraint.Read, _excludedTag) : [];
            return permitted.Count == 0 && excluded.Count == 0
                ? throw new AsnContentException("The name constraints are empty.")
                : (permitted, excluded);
        });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509NameConstraintsExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509NameConstraintsExtension(e));

    /// <summary>
    /// Gets the allowed names. Kinds of names without an entry are not limited.
    /// </summary>
    public IReadOnlyList<X509NameConstraint> Permitted { get => Checked(field); }

    /// <summary>
    /// Gets the names that are not allowed, even if they are permitted.
    /// </summary>
    public IReadOnlyList<X509NameConstraint> Excluded { get => Checked(field); }

    private static void Write(AsnWriter writer, IEnumerable<X509NameConstraint>? permitted, IEnumerable<X509NameConstraint>? excluded)
    {
        if (permitted is null && excluded is null) throw new ArgumentException("The name constraints are empty.");

        using (writer.PushSequence())
        {
            if (permitted is not null) writer.WriteList(permitted, nameof(permitted), static (w, name) => name.WriteTo(w), _permittedTag);
            if (excluded is not null) writer.WriteList(excluded, nameof(excluded), static (w, name) => name.WriteTo(w), _excludedTag);
        }
    }
}

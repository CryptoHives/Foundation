// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// Lists the kinds of OCSP responses that a client understands (RFC 6960 §4.4.3).
/// </summary>
public sealed class OcspAcceptableResponsesExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.48.1.4";

    /// <summary>OID of the basic response, which all clients and responders support.</summary>
    public const string OidBasicResponse = "1.3.6.1.5.5.7.48.1.1";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="responseTypes">The dotted-decimal OIDs of the kinds of responses.</param>
    /// <exception cref="ArgumentNullException"><paramref name="responseTypes"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="responseTypes"/> is empty or has an invalid OID.</exception>
    public OcspAcceptableResponsesExtension(IEnumerable<string> responseTypes)
        : this(Create(_oid, critical: false, writer =>
            writer.WriteList(responseTypes, nameof(responseTypes), static (w, oid) => w.WriteOid(oid))))
    {
    }

    private OcspAcceptableResponsesExtension(X509Extension source) : base(source) =>
        ResponseTypes = Read(static reader => reader.ReadList(static r => ObjectIdentifier.Read(r).ToString()));

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static OcspAcceptableResponsesExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new OcspAcceptableResponsesExtension(e));

    /// <summary>
    /// Gets the dotted-decimal OIDs of the kinds of responses.
    /// </summary>
    public IReadOnlyList<string> ResponseTypes { get => Checked(field); }
}

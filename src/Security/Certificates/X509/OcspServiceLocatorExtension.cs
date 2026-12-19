// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Tells an OCSP responder where to forward a request (RFC 6960 §4.4.6).
/// </summary>
public sealed class OcspServiceLocatorExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.48.1.7";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="issuer">The issuer of the certificate.</param>
    /// <param name="locations">The descriptions from the authority information access extension of the certificate.</param>
    /// <exception cref="ArgumentNullException">A parameter or one of the descriptions is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="locations"/> is empty.</exception>
    public OcspServiceLocatorExtension(X509Name issuer, IEnumerable<X509AccessDescription> locations)
        : this(Create(_oid, critical: false, writer => Write(writer, issuer, locations)))
    {
    }

    private OcspServiceLocatorExtension(X509Extension source) : base(source) =>
        (Issuer, Locations) = ReadSequence(static reader => {
            X509Name issuer = X509Name.ParseDer(reader);
            return (issuer, reader.HasData ? reader.ReadList(X509AccessDescription.Read) : []);
        });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static OcspServiceLocatorExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new OcspServiceLocatorExtension(e));

    /// <summary>
    /// Gets the issuer of the certificate.
    /// </summary>
    public X509Name Issuer { get => Checked(field); }

    /// <summary>
    /// Gets the descriptions from the authority information access extension of the certificate.
    /// </summary>
    public IReadOnlyList<X509AccessDescription> Locations { get => Checked(field); }

    private static void Write(AsnWriter writer, X509Name issuer, IEnumerable<X509AccessDescription> locations)
    {
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));

        using (writer.PushSequence())
        {
            issuer.WriteTo(writer);
            writer.WriteList(locations, nameof(locations), static (w, description) => description.WriteTo(w));
        }
    }
}

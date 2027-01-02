// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;

/// <summary>
/// Tells where to find the certificate and the OCSP service of an issuer (RFC 5280 §4.2.2.1).
/// </summary>
public sealed class X509AuthorityInformationAccessExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.1.1";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="descriptions">The services and their addresses.</param>
    /// <exception cref="ArgumentNullException"><paramref name="descriptions"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="descriptions"/> is empty.</exception>
    public X509AuthorityInformationAccessExtension(IEnumerable<X509AccessDescription> descriptions)
        : this(Create(_oid, critical: false, writer =>
            writer.WriteList(descriptions, nameof(descriptions), static (w, description) => description.WriteTo(w))))
    {
    }

    /// <summary>
    /// Creates the extension from addresses.
    /// </summary>
    /// <param name="ocspUris">The absolute URIs of the OCSP service.</param>
    /// <param name="caIssuersUris">The absolute URIs of the certificate of the issuer.</param>
    /// <param name="critical">Whether the extension is critical, which RFC 5280 does not allow.</param>
    /// <exception cref="ArgumentException">There is no URI, or one is <c>null</c> or invalid.</exception>
    public X509AuthorityInformationAccessExtension(IEnumerable<string>? ocspUris, IEnumerable<string>? caIssuersUris, bool critical = false)
        : this(Create(_oid, critical, writer => Write(writer, ocspUris, caIssuersUris)))
    {
    }

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rawData"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509AuthorityInformationAccessExtension(byte[] rawData, bool critical = false) : this(FromRawData(_oid, rawData, critical))
    {
    }

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509AuthorityInformationAccessExtension(ReadOnlySpan<byte> rawData, bool critical = false) : this(FromRawData(_oid, rawData, critical))
    {
    }

    private X509AuthorityInformationAccessExtension(X509Extension source) : base(source) =>
        Descriptions = Read(static reader => reader.ReadList(X509AccessDescription.Read));

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509AuthorityInformationAccessExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509AuthorityInformationAccessExtension(e));

    /// <summary>
    /// Gets the services and their addresses.
    /// </summary>
    public IReadOnlyList<X509AccessDescription> Descriptions { get => Checked(field); }

    /// <summary>
    /// Returns the URIs of the OCSP service.
    /// </summary>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public IEnumerable<string> EnumerateOcspUris() => EnumerateUris(X509AccessDescription.OidOcsp);

    /// <summary>
    /// Returns the URIs of the certificate of the issuer.
    /// </summary>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public IEnumerable<string> EnumerateCAIssuersUris() => EnumerateUris(X509AccessDescription.OidCaIssuers);

    /// <summary>
    /// Returns the URIs of a service.
    /// </summary>
    /// <param name="accessMethodOid">The dotted-decimal OID of the service.</param>
    /// <exception cref="ArgumentNullException"><paramref name="accessMethodOid"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public IEnumerable<string> EnumerateUris(string accessMethodOid)
    {
        if (accessMethodOid is null) throw new ArgumentNullException(nameof(accessMethodOid));

        return Descriptions
            .Where(description => description.Method == accessMethodOid && description.Location.Type == X509GeneralNameType.Uri)
            .Select(static description => description.Location.Text!);
    }

    /// <summary>
    /// Returns the URIs of a service.
    /// </summary>
    /// <param name="accessMethodOid">The OID of the service.</param>
    /// <exception cref="ArgumentNullException"><paramref name="accessMethodOid"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="accessMethodOid"/> has no value.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public IEnumerable<string> EnumerateUris(Oid accessMethodOid)
    {
        if (accessMethodOid is null) throw new ArgumentNullException(nameof(accessMethodOid));
        return EnumerateUris(accessMethodOid.Value ?? throw new ArgumentException("The OID has no value.", nameof(accessMethodOid)));
    }

    private static void Write(AsnWriter writer, IEnumerable<string>? ocspUris, IEnumerable<string>? caIssuersUris)
    {
        var descriptions = new List<X509AccessDescription>();
        foreach (string uri in ocspUris ?? []) descriptions.Add(new(X509AccessDescription.OidOcsp, X509GeneralName.FromUri(uri)));
        foreach (string uri in caIssuersUris ?? []) descriptions.Add(new(X509AccessDescription.OidCaIssuers, X509GeneralName.FromUri(uri)));
        if (descriptions.Count == 0) throw new ArgumentException("There is no URI.");

        writer.WriteList(descriptions, nameof(descriptions), static (w, description) => description.WriteTo(w));
    }
}

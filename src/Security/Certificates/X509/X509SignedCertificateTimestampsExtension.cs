// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Holds promises of certificate transparency logs to publish a certificate (RFC 6962 §3.3).
/// </summary>
public sealed class X509SignedCertificateTimestampsExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.4.1.11129.2.4.2";

    /// <summary>The OID of the extension in an OCSP response.</summary>
    public const string OcspExtensionOid = "1.3.6.1.4.1.11129.2.4.5";

    private static readonly ObjectIdentifier _ocspOid = ObjectIdentifier.FromString(OcspExtensionOid);
    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="timestampList">The <c>SignedCertificateTimestampList</c> in its TLS encoding.</param>
    /// <param name="forOcsp">Whether the extension is for an OCSP response instead of a certificate.</param>
    /// <exception cref="ArgumentException">The list is empty or malformed.</exception>
    public X509SignedCertificateTimestampsExtension(ReadOnlySpan<byte> timestampList, bool forOcsp = false)
        : this(Encode(timestampList, forOcsp ? _ocspOid : _oid))
    {
    }

    private X509SignedCertificateTimestampsExtension(X509Extension source) : base(source) =>
        (EncodedTimestampList, Timestamps) = Read(static reader => {
            ReadOnlyMemory<byte> list = reader.ReadOctets();
            return (list, X509SignedCertificateTimestamp.ReadList(list));
        });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509SignedCertificateTimestampsExtension Decode(X509Extension extension) =>
        DecodeAs(
            extension,
            extension is not null && extension.HasOid(_ocspOid.Content) ? _ocspOid : _oid,
            static e => new X509SignedCertificateTimestampsExtension(e));

    /// <summary>
    /// Gets the <c>SignedCertificateTimestampList</c> in its TLS encoding.
    /// </summary>
    public ReadOnlyMemory<byte> EncodedTimestampList { get => Checked(field); }

    /// <summary>
    /// Gets the timestamps.
    /// </summary>
    public IReadOnlyList<X509SignedCertificateTimestamp> Timestamps { get => Checked(field); }

    private static X509Extension Encode(ReadOnlySpan<byte> timestampList, ObjectIdentifier oid)
    {
        byte[] list = timestampList.ToArray();
        try
        {
            X509SignedCertificateTimestamp.ReadList(list);
        }
        catch (AsnContentException e)
        {
            throw new ArgumentException("The list of timestamps is malformed.", nameof(timestampList), e);
        }

        return Create(oid, critical: false, writer => writer.WriteOctetString(list));
    }
}

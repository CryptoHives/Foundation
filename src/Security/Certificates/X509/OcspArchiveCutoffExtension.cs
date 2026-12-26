// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Security.Cryptography;

/// <summary>
/// Tells for how long an OCSP responder keeps the status of expired certificates (RFC 6960 §4.4.4).
/// </summary>
public sealed class OcspArchiveCutoffExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.48.1.6";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="archiveCutoff">The earliest expiry time of certificates with a known status. Fractions of a second are removed.</param>
    public OcspArchiveCutoffExtension(DateTimeOffset archiveCutoff)
        : this(Create(_oid, critical: false, writer => writer.WriteGeneralizedTime(archiveCutoff, omitFractionalSeconds: true)))
    {
    }

    private OcspArchiveCutoffExtension(X509Extension source) : base(source) => ArchiveCutoff = Read(static reader => reader.ReadGeneralizedTime());

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static OcspArchiveCutoffExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new OcspArchiveCutoffExtension(e));

    /// <summary>
    /// Gets the earliest expiry time of certificates with a known status.
    /// </summary>
    public DateTimeOffset ArchiveCutoff { get => Checked(field); }
}

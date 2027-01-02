// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// A revoked certificate in a CRL.
/// </summary>
public sealed class X509CrlEntry
{
    private readonly ReadOnlyMemory<byte> _encodedExtensions;
    private X509ExtensionCollection? _extensions;

    /// <summary>
    /// Creates an entry for a certificate of the issuer of the CRL.
    /// </summary>
    /// <param name="serialNumber">The positive serial number as a big-endian two's complement integer of at most 20 bytes.</param>
    /// <param name="revocationDate">The time of the revocation.</param>
    /// <param name="extensions">The extensions, such as <see cref="X509CrlReasonExtension"/>. A
    /// <see cref="X509CertificateIssuerExtension"/> names another issuer of the certificate.</param>
    /// <exception cref="ArgumentException"><paramref name="serialNumber"/> is zero, negative or too long, the date is before the year
    /// 1950, or an extension is malformed, occurs twice or is not for entries.</exception>
    public X509CrlEntry(ReadOnlySpan<byte> serialNumber, DateTimeOffset revocationDate, IEnumerable<X509Extension>? extensions = null)
        : this(CertificateContent.CheckSerialNumber(serialNumber, nameof(serialNumber)), revocationDate, extensions, [])
    {
    }

    /// <summary>
    /// Creates an entry for a certificate.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="revocationDate">The time of the revocation.</param>
    /// <param name="extensions">The extensions, such as <see cref="X509CrlReasonExtension"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The date is before the year 1950, or an extension is malformed, occurs twice or is not for
    /// entries.</exception>
    public X509CrlEntry(X509Certificate certificate, DateTimeOffset revocationDate, IEnumerable<X509Extension>? extensions = null)
        : this(
            (certificate ?? throw new ArgumentNullException(nameof(certificate))).SerialNumber,
            revocationDate,
            extensions,
            [X509GeneralName.FromDirectoryName(certificate.Issuer)])
    {
    }

    private X509CrlEntry(
        ReadOnlyMemory<byte> serialNumber,
        DateTimeOffset revocationDate,
        IEnumerable<X509Extension>? extensions,
        IReadOnlyList<X509GeneralName> certificateIssuer)
    {
        CertificateValidity.CheckYear(revocationDate, nameof(revocationDate));
        SerialNumber = serialNumber;
        RevocationDate = revocationDate;
        _extensions = CrlExtensionRules.CheckEntryArgument(extensions, nameof(extensions));
        Reason = _extensions.Get<X509CrlReasonExtension>()?.Reason ?? X509RevocationReason.Unspecified;
        CertificateIssuer = _extensions.Get<X509CertificateIssuerExtension>()?.Names ?? certificateIssuer;
    }

    private X509CrlEntry(
        ReadOnlyMemory<byte> serialNumber,
        DateTimeOffset revocationDate,
        ReadOnlyMemory<byte> encodedExtensions,
        X509RevocationReason reason,
        IReadOnlyList<X509GeneralName> certificateIssuer)
    {
        SerialNumber = serialNumber;
        RevocationDate = revocationDate;
        _encodedExtensions = encodedExtensions;
        Reason = reason;
        CertificateIssuer = certificateIssuer;
    }

    /// <summary>
    /// Gets the serial number as a big-endian two's complement integer.
    /// </summary>
    public ReadOnlyMemory<byte> SerialNumber { get; }

    /// <summary>
    /// Gets the time of the revocation.
    /// </summary>
    public DateTimeOffset RevocationDate { get; }

    /// <summary>
    /// Gets the extensions as they are encoded in the entry.
    /// </summary>
    public X509ExtensionCollection Extensions =>
        _extensions ??= _encodedExtensions.IsEmpty
            ? X509ExtensionCollection.Empty
            : new AsnReader(_encodedExtensions, AsnEncodingRules.DER).ReadExtensions();

    /// <summary>
    /// Gets the reason.
    /// </summary>
    public X509RevocationReason Reason { get; }

    /// <summary>
    /// Gets the time from which the certificate should not be trusted, if it is known. It can be before the revocation.
    /// </summary>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public DateTimeOffset? InvalidityDate => Extensions.Get<X509InvalidityDateExtension>()?.InvalidityDate;

    /// <summary>
    /// Gets the names of the CA that issued the certificate, also if an earlier entry of the CRL states them. They are empty for a
    /// new entry without a stated issuer, which then is the issuer of the CRL.
    /// </summary>
    public IReadOnlyList<X509GeneralName> CertificateIssuer { get; }

    /// <summary>
    /// Reads an entry.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="certificateIssuer">The issuer of the certificate of the previous entry. It is updated.</param>
    /// <param name="hasUnknownCriticalExtension">Set to <c>true</c> if the entry has an unknown critical extension.</param>
    /// <exception cref="AsnContentException">The entry is malformed.</exception>
    /// <exception cref="CryptographicException">An extension is malformed.</exception>
    internal static X509CrlEntry Read(
        AsnReader reader, ref IReadOnlyList<X509GeneralName> certificateIssuer, ref bool hasUnknownCriticalExtension)
    {
        AsnReader entry = reader.ReadSequence();
        ReadOnlyMemory<byte> serialNumber = entry.ReadIntegerBytes();
        DateTimeOffset revocationDate = entry.ReadTime();
        ReadOnlyMemory<byte> encodedExtensions = default;
        var reason = X509RevocationReason.Unspecified;
        if (entry.HasData)
        {
            encodedExtensions = entry.PeekEncodedValue();
            X509ExtensionCollection extensions = entry.ReadExtensions();
            reason = extensions.Get<X509CrlReasonExtension>()?.Reason ?? reason;
            certificateIssuer = extensions.Get<X509CertificateIssuerExtension>()?.Names ?? certificateIssuer;
            foreach (X509Extension extension in extensions)
            {
                hasUnknownCriticalExtension |= extension.Critical && !CrlExtensionRules.IsProcessedInEntry(extension);
            }
        }

        entry.ThrowIfNotEmpty();
        return new X509CrlEntry(serialNumber, revocationDate, encodedExtensions, reason, certificateIssuer);
    }

    /// <summary>
    /// Writes the entry.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="newIssuer">The issuer of the certificate, if it differs from the one of the previous entry.</param>
    internal void WriteTo(AsnWriter writer, IReadOnlyList<X509GeneralName>? newIssuer)
    {
        var extensions = new List<X509Extension>();
        foreach (X509Extension extension in Extensions)
        {
            // RFC 5280 section 5.3.1 asks to omit an unspecified reason.
            if (extension is not X509CertificateIssuerExtension and not X509CrlReasonExtension { Reason: X509RevocationReason.Unspecified })
                extensions.Add(extension);
        }

        if (newIssuer is not null) extensions.Add(new X509CertificateIssuerExtension(newIssuer));

        using (writer.PushSequence())
        {
            writer.WriteInteger(SerialNumber.Span);
            writer.WriteTime(RevocationDate);
            if (extensions.Count > 0) writer.WriteList(extensions, nameof(extensions), static (w, extension) => extension.WriteTo(w));
        }
    }
}

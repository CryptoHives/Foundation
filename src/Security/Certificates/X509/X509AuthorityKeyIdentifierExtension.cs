// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Identifies the key that signed a certificate or CRL (RFC 5280 §4.2.1.1).
/// </summary>
public sealed class X509AuthorityKeyIdentifierExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.35";

    private static readonly Asn1Tag _keyIdentifierTag = X509DerEncoding.ContextTag(0);
    private static readonly Asn1Tag _issuerTag = X509DerEncoding.ContextTag(1, isConstructed: true);
    private static readonly Asn1Tag _serialNumberTag = X509DerEncoding.ContextTag(2);
    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rawData"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509AuthorityKeyIdentifierExtension(byte[] rawData, bool critical = false) : this(FromRawData(_oid, rawData, critical))
    {
    }

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509AuthorityKeyIdentifierExtension(ReadOnlySpan<byte> rawData, bool critical = false) : this(FromRawData(_oid, rawData, critical))
    {
    }

    private X509AuthorityKeyIdentifierExtension(X509Extension source) : base(source) =>
        (KeyIdentifier, CertificateIssuer, RawIssuer, SerialNumber) = ReadSequence(
            static reader => {
                ReadOnlyMemory<byte>? keyIdentifier = reader.IsNext(_keyIdentifierTag) ? reader.ReadOctets(_keyIdentifierTag) : default(ReadOnlyMemory<byte>?);
                ReadOnlyMemory<byte>? rawIssuer = reader.IsNext(_issuerTag) ? reader.PeekEncodedValue() : default(ReadOnlyMemory<byte>?);
                IReadOnlyList<X509GeneralName> issuer = reader.IsNext(_issuerTag) ? reader.ReadGeneralNames(_issuerTag) : [];
                ReadOnlyMemory<byte>? serialNumber = reader.IsNext(_serialNumberTag) ? reader.ReadIntegerBytes(_serialNumberTag) : default(ReadOnlyMemory<byte>?);
                if (issuer.Count == 0 != serialNumber is null)
                    throw new AsnContentException("The issuer and serial number must be used together.");

                return (keyIdentifier, issuer, rawIssuer, serialNumber);
            });

    /// <summary>
    /// Creates the extension with the key identifier of the issuer.
    /// </summary>
    /// <param name="subjectKeyIdentifier">The extension in the certificate of the issuer.</param>
    /// <returns>The extension, which is not critical.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="subjectKeyIdentifier"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException"><paramref name="subjectKeyIdentifier"/> is malformed.</exception>
    public static X509AuthorityKeyIdentifierExtension CreateFromSubjectKeyIdentifier(X509SubjectKeyIdentifierExtension subjectKeyIdentifier) =>
        CreateFromSubjectKeyIdentifier(
            (subjectKeyIdentifier ?? throw new ArgumentNullException(nameof(subjectKeyIdentifier))).SubjectKeyIdentifierBytes.Span);

    /// <summary>
    /// Creates the extension with the key identifier of the issuer.
    /// </summary>
    /// <param name="subjectKeyIdentifier">The subject key identifier of the issuer.</param>
    /// <returns>The extension, which is not critical.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="subjectKeyIdentifier"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="subjectKeyIdentifier"/> is empty.</exception>
    public static X509AuthorityKeyIdentifierExtension CreateFromSubjectKeyIdentifier(byte[] subjectKeyIdentifier) =>
        CreateFromSubjectKeyIdentifier((ReadOnlySpan<byte>)(subjectKeyIdentifier ?? throw new ArgumentNullException(nameof(subjectKeyIdentifier))));

    /// <summary>
    /// Creates the extension with the key identifier of the issuer.
    /// </summary>
    /// <param name="subjectKeyIdentifier">The subject key identifier of the issuer.</param>
    /// <returns>The extension, which is not critical.</returns>
    /// <exception cref="ArgumentException"><paramref name="subjectKeyIdentifier"/> is empty.</exception>
    public static X509AuthorityKeyIdentifierExtension CreateFromSubjectKeyIdentifier(ReadOnlySpan<byte> subjectKeyIdentifier)
    {
        if (subjectKeyIdentifier.IsEmpty) throw new ArgumentException("The key identifier is empty.", nameof(subjectKeyIdentifier));
        return new(Encode(subjectKeyIdentifier.ToArray(), null, null));
    }

    /// <summary>
    /// Creates the extension with the issuer and serial number of the certificate of the issuer.
    /// </summary>
    /// <param name="issuerName">The issuer name in the certificate of the issuer.</param>
    /// <param name="serialNumber">The serial number of the certificate of the issuer, as the content of a DER integer.</param>
    /// <returns>The extension, which is not critical.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="serialNumber"/> is not a valid integer.</exception>
    public static X509AuthorityKeyIdentifierExtension CreateFromIssuerNameAndSerialNumber(X509Name issuerName, byte[] serialNumber) =>
        CreateFromIssuerNameAndSerialNumber(
            issuerName, (ReadOnlySpan<byte>)(serialNumber ?? throw new ArgumentNullException(nameof(serialNumber))));

    /// <summary>
    /// Creates the extension with the issuer and serial number of the certificate of the issuer.
    /// </summary>
    /// <param name="issuerName">The issuer name in the certificate of the issuer.</param>
    /// <param name="serialNumber">The serial number of the certificate of the issuer, as the content of a DER integer.</param>
    /// <returns>The extension, which is not critical.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="issuerName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="serialNumber"/> is not a valid integer.</exception>
    public static X509AuthorityKeyIdentifierExtension CreateFromIssuerNameAndSerialNumber(X509Name issuerName, ReadOnlySpan<byte> serialNumber)
    {
        if (issuerName is null) throw new ArgumentNullException(nameof(issuerName));
        return new(Encode(null, issuerName, serialNumber.ToArray()));
    }

    /// <summary>
    /// Creates the extension with all fields.
    /// </summary>
    /// <param name="keyIdentifier">The subject key identifier of the issuer.</param>
    /// <param name="issuerName">The issuer name in the certificate of the issuer.</param>
    /// <param name="serialNumber">The serial number of the certificate of the issuer, as the content of a DER integer.</param>
    /// <returns>The extension, which is not critical.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="keyIdentifier"/> is empty, or <paramref name="serialNumber"/> is not a valid integer.</exception>
    public static X509AuthorityKeyIdentifierExtension Create(byte[] keyIdentifier, X509Name issuerName, byte[] serialNumber) =>
        Create(
            (ReadOnlySpan<byte>)(keyIdentifier ?? throw new ArgumentNullException(nameof(keyIdentifier))),
            issuerName,
            (ReadOnlySpan<byte>)(serialNumber ?? throw new ArgumentNullException(nameof(serialNumber))));

    /// <summary>
    /// Creates the extension with all fields.
    /// </summary>
    /// <param name="keyIdentifier">The subject key identifier of the issuer.</param>
    /// <param name="issuerName">The issuer name in the certificate of the issuer.</param>
    /// <param name="serialNumber">The serial number of the certificate of the issuer, as the content of a DER integer.</param>
    /// <returns>The extension, which is not critical.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="issuerName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="keyIdentifier"/> is empty, or <paramref name="serialNumber"/> is not a valid integer.</exception>
    public static X509AuthorityKeyIdentifierExtension Create(ReadOnlySpan<byte> keyIdentifier, X509Name issuerName, ReadOnlySpan<byte> serialNumber)
    {
        if (keyIdentifier.IsEmpty) throw new ArgumentException("The key identifier is empty.", nameof(keyIdentifier));
        if (issuerName is null) throw new ArgumentNullException(nameof(issuerName));
        return new(Encode(keyIdentifier.ToArray(), issuerName, serialNumber.ToArray()));
    }

    /// <summary>
    /// Creates the extension from the certificate of the issuer.
    /// </summary>
    /// <param name="certificate">The certificate of the issuer.</param>
    /// <param name="includeKeyIdentifier">Whether to include the key identifier.</param>
    /// <param name="includeIssuerAndSerial">Whether to include the issuer and serial number of the certificate.</param>
    /// <returns>The extension, which is not critical.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The key identifier is included, but the certificate has no valid one.</exception>
    public static X509AuthorityKeyIdentifierExtension CreateFromCertificate(X509Certificate certificate, bool includeKeyIdentifier, bool includeIssuerAndSerial)
    {
        if (certificate is null) throw new ArgumentNullException(nameof(certificate));

        byte[]? keyIdentifier = null;
        if (includeKeyIdentifier)
        {
            X509SubjectKeyIdentifierExtension extension = certificate.Extensions.Get<X509SubjectKeyIdentifierExtension>()
                ?? throw new CryptographicException("The certificate has no subject key identifier.");
            keyIdentifier = extension.SubjectKeyIdentifierBytes.ToArray();
        }

        return new(Encode(
            keyIdentifier,
            includeIssuerAndSerial ? certificate.Issuer : null,
            includeIssuerAndSerial ? certificate.SerialNumber.ToArray() : null));
    }

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509AuthorityKeyIdentifierExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509AuthorityKeyIdentifierExtension(e));

    /// <summary>
    /// Gets the key identifier, or <c>null</c> if it is absent.
    /// </summary>
    public ReadOnlyMemory<byte>? KeyIdentifier { get => Checked(field); }

    /// <summary>
    /// Gets the names of the issuer of the certificate that holds the key. Empty if they are absent.
    /// </summary>
    public IReadOnlyList<X509GeneralName> CertificateIssuer { get => Checked(field); }

    /// <summary>
    /// Gets the serial number of the certificate that holds the key as a big-endian two's complement integer, or
    /// <c>null</c> if it is absent.
    /// </summary>
    public ReadOnlyMemory<byte>? SerialNumber { get => Checked(field); }

    /// <summary>
    /// Gets the name of the issuer of the certificate that holds the key, or <c>null</c> if <see cref="CertificateIssuer"/> is
    /// not a single directory name.
    /// </summary>
    public X509Name? NamedIssuer => CertificateIssuer.Count == 1 ? CertificateIssuer[0].DirectoryName : null;

    /// <summary>
    /// Gets the DER encoding of the field with the names in <see cref="CertificateIssuer"/>, or <c>null</c> if it is absent.
    /// </summary>
    public ReadOnlyMemory<byte>? RawIssuer { get => Checked(field); }

    private static X509Extension Encode(byte[]? keyIdentifier, X509Name? issuerName, byte[]? serialNumber) =>
        Create(_oid, critical: false, writer => {
            using (writer.PushSequence())
            {
                if (keyIdentifier is not null) writer.WriteOctetString(keyIdentifier, _keyIdentifierTag);
                if (issuerName is not null)
                    writer.WriteGeneralNames([X509GeneralName.FromDirectoryName(issuerName)], nameof(issuerName), _issuerTag);
                if (serialNumber is not null) WriteSerialNumber(writer, serialNumber);
            }
        });

    private static void WriteSerialNumber(AsnWriter writer, byte[] serialNumber)
    {
        if (serialNumber.Length == 0) throw new ArgumentException("The serial number is empty.", nameof(serialNumber));
        writer.WriteInteger(serialNumber, _serialNumberTag);
    }
}

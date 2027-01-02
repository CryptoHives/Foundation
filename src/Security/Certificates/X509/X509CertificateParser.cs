// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Provides static methods for parsing X.509 certificates from DER and PEM formats.
/// </summary>
/// <remarks>
/// The parser reads the ASN.1 DER structure per RFC 5280 §4.1 and produces
/// an immutable <see cref="X509Certificate"/> instance retaining raw TBS bytes
/// for subsequent signature verification.
/// </remarks>
public static class X509CertificateParser
{
    private static readonly Asn1Tag _versionTag = new(TagClass.ContextSpecific, 0, isConstructed: true);
    private static readonly Asn1Tag _issuerUniqueIdTag = new(TagClass.ContextSpecific, 1);
    private static readonly Asn1Tag _subjectUniqueIdTag = new(TagClass.ContextSpecific, 2);
    private static readonly Asn1Tag _extensionsTag = new(TagClass.ContextSpecific, 3, isConstructed: true);

    /// <summary>
    /// Parses an X.509 certificate from DER-encoded bytes.
    /// </summary>
    /// <param name="der">The complete DER-encoded certificate.</param>
    /// <returns>The parsed <see cref="X509Certificate"/>.</returns>
    /// <exception cref="CryptographicException">The data is not a valid X.509 certificate.</exception>
    public static X509Certificate ParseDer(ReadOnlySpan<byte> der)
    {
        try
        {
            return Parse(der.ToArray());
        }
        catch (AsnContentException e)
        {
            throw new CryptographicException("The certificate is malformed.", e);
        }
    }

    /// <summary>
    /// Parses an X.509 certificate from a PEM-encoded string.
    /// </summary>
    /// <param name="pem">The PEM-encoded certificate string.</param>
    /// <returns>The parsed <see cref="X509Certificate"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pem"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The PEM data is not a valid certificate.</exception>
    public static X509Certificate ParsePem(string pem)
    {
        if (pem is null) throw new ArgumentNullException(nameof(pem));

        return ParsePem(pem.AsSpan());
    }

    /// <summary>
    /// Parses an X.509 certificate from a PEM-encoded character span.
    /// </summary>
    /// <param name="pem">The PEM-encoded certificate characters.</param>
    /// <returns>The parsed <see cref="X509Certificate"/>.</returns>
    /// <exception cref="CryptographicException">The PEM data is not a valid certificate.</exception>
    public static X509Certificate ParsePem(ReadOnlySpan<char> pem) => ParseDer(PemHelper.Decode(pem, "CERTIFICATE"));

    /// <summary>
    /// Parses a certificate that refers to the given memory.
    /// </summary>
    /// <param name="rawDer">The encoded certificate, which must not change afterwards.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static X509Certificate Parse(ReadOnlyMemory<byte> rawDer)
    {
        var reader = new AsnReader(rawDer, AsnEncodingRules.DER);
        AsnReader certificate = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        SignedData signedData = SignedData.Read(certificate);
        certificate.ThrowIfNotEmpty();

        AsnReader tbs = new AsnReader(signedData.Content, AsnEncodingRules.DER).ReadSequence();

        int version = 1;
        if (tbs.IsNext(_versionTag))
        {
            AsnReader versionReader = tbs.ReadSequence(_versionTag);
            version = versionReader.ReadVersion(maximum: 2);
            versionReader.ThrowIfNotEmpty();
        }

        ReadOnlyMemory<byte> serialNumber = tbs.ReadIntegerBytes();
        signedData.CheckInnerAlgorithm(tbs);
        X509Name issuer = X509Name.ParseDer(tbs);

        AsnReader validity = tbs.ReadSequence();
        DateTimeOffset notBefore = validity.ReadTime();
        DateTimeOffset notAfter = validity.ReadTime();
        validity.ThrowIfNotEmpty();

        X509Name subject = X509Name.ParseDer(tbs);

        ReadOnlyMemory<byte> publicKey = tbs.PeekEncodedValue();
        AsnReader publicKeyReader = tbs.ReadSequence();
        ObjectIdentifier publicKeyAlgorithm = publicKeyReader.ReadAlgorithmIdentifier(out _);
        publicKeyReader.ReadBitStringBytes();
        publicKeyReader.ThrowIfNotEmpty();

        if (tbs.IsNext(_issuerUniqueIdTag)) tbs.ReadBitString(out _, _issuerUniqueIdTag);
        if (tbs.IsNext(_subjectUniqueIdTag)) tbs.ReadBitString(out _, _subjectUniqueIdTag);

        X509ExtensionCollection extensions = X509ExtensionCollection.Empty;
        if (tbs.IsNext(_extensionsTag))
        {
            AsnReader extensionsReader = tbs.ReadSequence(_extensionsTag);
            extensions = extensionsReader.ReadExtensions();
            extensionsReader.ThrowIfNotEmpty();
        }

        tbs.ThrowIfNotEmpty();

        return new X509Certificate(
            version, serialNumber, issuer, notBefore, notAfter, subject, publicKey, publicKeyAlgorithm, extensions, signedData, rawDer);
    }
}

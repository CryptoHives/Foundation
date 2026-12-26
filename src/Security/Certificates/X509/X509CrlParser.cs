// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Provides static methods for parsing X.509 CRLs from DER and PEM formats.
/// </summary>
/// <remarks>
/// The parser reads the ASN.1 DER structure per RFC 5280 §5.1 and produces
/// an immutable <see cref="X509Crl"/> instance retaining raw TBS bytes
/// for subsequent signature verification.
/// </remarks>
public static class X509CrlParser
{
    private static readonly Asn1Tag _extensionsTag = new(TagClass.ContextSpecific, 0, isConstructed: true);

    /// <summary>
    /// Parses an X.509 CRL from DER-encoded bytes.
    /// </summary>
    /// <param name="der">The complete DER-encoded CRL.</param>
    /// <returns>The parsed <see cref="X509Crl"/>.</returns>
    /// <exception cref="CryptographicException">The data is not a valid X.509 CRL.</exception>
    public static X509Crl ParseDer(ReadOnlySpan<byte> der)
    {
        try
        {
            return Parse(der.ToArray());
        }
        catch (AsnContentException e)
        {
            throw new CryptographicException("The CRL is malformed.", e);
        }
    }

    /// <summary>
    /// Parses an X.509 CRL from a PEM-encoded string.
    /// </summary>
    /// <param name="pem">The PEM-encoded CRL string.</param>
    /// <returns>The parsed <see cref="X509Crl"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pem"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The PEM data is not a valid CRL.</exception>
    public static X509Crl ParsePem(string pem)
    {
        if (pem is null) throw new ArgumentNullException(nameof(pem));

        return ParseDer(PemHelper.Decode(pem.AsSpan(), "X509 CRL"));
    }

    /// <summary>
    /// Parses an X.509 CRL without copying it.
    /// </summary>
    /// <param name="rawDer">The complete DER-encoded CRL, which must not change afterwards.</param>
    /// <exception cref="AsnContentException">The CRL is malformed.</exception>
    /// <exception cref="CryptographicException">An extension is malformed.</exception>
    internal static X509Crl Parse(ReadOnlyMemory<byte> rawDer)
    {
        var reader = new AsnReader(rawDer, AsnEncodingRules.DER);
        AsnReader crl = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        SignedData signedData = SignedData.Read(crl);
        crl.ThrowIfNotEmpty();

        AsnReader tbs = new AsnReader(signedData.Content, AsnEncodingRules.DER).ReadSequence();
        int version = tbs.IsNext(Asn1Tag.Integer) ? tbs.ReadVersion(maximum: 1) : 1;
        signedData.CheckInnerAlgorithm(tbs);
        X509Name issuer = X509Name.ParseDer(tbs);
        DateTimeOffset thisUpdate = tbs.ReadTime();

        DateTimeOffset? nextUpdate = null;
        if (tbs.IsNext(Asn1Tag.UtcTime) || tbs.IsNext(Asn1Tag.GeneralizedTime)) nextUpdate = tbs.ReadTime();

        var revokedCertificates = new List<X509CrlEntry>();
        IReadOnlyList<X509GeneralName> crlIssuer = [X509GeneralName.FromDirectoryName(issuer)];
        IReadOnlyList<X509GeneralName> certificateIssuer = crlIssuer;
        bool hasOtherIssuers = false;
        bool hasUnknownCriticalExtension = false;
        if (tbs.IsNext(Asn1Tag.Sequence))
        {
            AsnReader entries = tbs.ReadSequence();
            while (entries.HasData)
            {
                revokedCertificates.Add(X509CrlEntry.Read(entries, ref certificateIssuer, ref hasUnknownCriticalExtension));
                hasOtherIssuers |= !ReferenceEquals(certificateIssuer, crlIssuer);
            }
        }

        X509ExtensionCollection extensions = X509ExtensionCollection.Empty;
        if (tbs.IsNext(_extensionsTag))
        {
            AsnReader extensionsReader = tbs.ReadSequence(_extensionsTag);
            extensions = extensionsReader.ReadExtensions();
            extensionsReader.ThrowIfNotEmpty();
        }

        tbs.ThrowIfNotEmpty();
        if (hasOtherIssuers && extensions.Get<X509IssuingDistributionPointExtension>() is not { IsIndirect: true })
            throw new AsnContentException("The CRL has certificates of other issuers but is not indirect.");

        return new X509Crl(
            version,
            issuer,
            thisUpdate,
            nextUpdate,
            revokedCertificates.AsReadOnly(),
            hasUnknownCriticalExtension,
            extensions,
            signedData,
            rawDer);
    }
}

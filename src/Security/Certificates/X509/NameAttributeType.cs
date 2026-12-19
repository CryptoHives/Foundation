// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;

/// <summary>
/// A name attribute type that has a short name in strings.
/// </summary>
internal sealed class NameAttributeType
{
    private static readonly NameAttributeType[] _all =
    [
        new("CN", X509Name.OidCN, KnownOids.CommonName),
        new("O", X509Name.OidO, KnownOids.Organization),
        new("OU", X509Name.OidOU, KnownOids.OrganizationalUnit),
        new("C", X509Name.OidC, KnownOids.Country, UniversalTagNumber.PrintableString),
        new("ST", X509Name.OidST, KnownOids.StateOrProvince),
        new("L", X509Name.OidL, KnownOids.Locality),
        new("STREET", X509Name.OidStreet, KnownOids.Street),
        new("DC", X509Name.OidDC, KnownOids.DomainComponent, UniversalTagNumber.IA5String),
        new("UID", X509Name.OidUid, KnownOids.UserId),
        new("E", X509Name.OidE, KnownOids.EmailAddress, UniversalTagNumber.IA5String),
        new("SERIALNUMBER", X509Name.OidSerialNumber, KnownOids.SerialNumber, UniversalTagNumber.PrintableString),
        new("SN", X509Name.OidSurname, KnownOids.Surname),
        new("businessCategory", X509Name.OidBusinessCategory, KnownOids.BusinessCategory),
        new("givenName", X509Name.OidGivenName, KnownOids.GivenName),
        new("pseudonym", X509Name.OidPseudonym, KnownOids.Pseudonym),
        new("organizationIdentifier", X509Name.OidOrganizationIdentifier, KnownOids.OrganizationIdentifier),
        new("jurisdictionL", X509Name.OidJurisdictionLocality, KnownOids.JurisdictionLocality),
        new("jurisdictionST", X509Name.OidJurisdictionStateOrProvince, KnownOids.JurisdictionStateOrProvince),
        new("jurisdictionC", X509Name.OidJurisdictionCountry, KnownOids.JurisdictionCountry, UniversalTagNumber.PrintableString),
    ];

    private readonly byte[] _content;

    private NameAttributeType(
        string name, string oid, ReadOnlySpan<byte> content, UniversalTagNumber stringType = UniversalTagNumber.UTF8String)
    {
        Name = name;
        Oid = oid;
        StringType = stringType;
        _content = content.ToArray();
    }

    /// <summary>Gets the short name.</summary>
    public string Name { get; }

    /// <summary>Gets the dotted-decimal object identifier.</summary>
    public string Oid { get; }

    /// <summary>Gets the string type that new values are encoded with.</summary>
    public UniversalTagNumber StringType { get; }

    /// <summary>
    /// Finds a type by the DER content bytes of its object identifier.
    /// </summary>
    /// <param name="content">The content bytes.</param>
    /// <returns>The type, or <c>null</c> if it is not known.</returns>
    public static NameAttributeType? Find(ReadOnlySpan<byte> content)
    {
        foreach (NameAttributeType type in _all)
        {
            if (content.SequenceEqual(type._content)) return type;
        }

        return null;
    }

    /// <summary>
    /// Finds a type by its short name, ignoring case.
    /// </summary>
    /// <param name="name">The short name.</param>
    /// <returns>The type, or <c>null</c> if it is not known.</returns>
    public static NameAttributeType? Find(string name)
    {
        foreach (NameAttributeType type in _all)
        {
            if (string.Equals(name, type.Name, StringComparison.OrdinalIgnoreCase)) return type;
        }

        return null;
    }

    /// <summary>
    /// Encodes a new attribute value with the string type of its attribute type.
    /// </summary>
    /// <param name="oid">The attribute type.</param>
    /// <param name="value">The value.</param>
    /// <returns>The DER encoding.</returns>
    /// <exception cref="ArgumentException">The value has characters that the string type does not allow.</exception>
    public static byte[] EncodeValue(ObjectIdentifier oid, string value)
    {
        NameAttributeType? type = Find(oid.Content);
        UniversalTagNumber stringType = type?.StringType ?? UniversalTagNumber.UTF8String;
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        try
        {
            writer.WriteCharacterString(stringType, value);
        }
        catch (ArgumentException e)
        {
            throw new ArgumentException(
                $"The value of '{type?.Name ?? oid.ToString()}' has characters that {stringType} does not allow.", nameof(value), e);
        }

        return writer.Encode();
    }
}

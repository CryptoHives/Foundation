// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// An immutable X.500 distinguished name (RFC 5280 §4.1.2.4) that keeps its DER encoding.
/// </summary>
/// <remarks>
/// Names are equal if their types and values are. Values are compared without regard to case, string type and
/// the amount of white space. Unlike RFC 4518, the comparison does not normalize Unicode.
/// </remarks>
public sealed class X509Name : IEquatable<X509Name>
{
    /// <summary>OID for Common Name (CN).</summary>
    public const string OidCN = "2.5.4.3";

    /// <summary>OID for Organization (O).</summary>
    public const string OidO = "2.5.4.10";

    /// <summary>OID for Organizational Unit (OU).</summary>
    public const string OidOU = "2.5.4.11";

    /// <summary>OID for Country (C).</summary>
    public const string OidC = "2.5.4.6";

    /// <summary>OID for State or Province (ST).</summary>
    public const string OidST = "2.5.4.8";

    /// <summary>OID for Locality (L).</summary>
    public const string OidL = "2.5.4.7";

    /// <summary>OID for Street Address (STREET).</summary>
    public const string OidStreet = "2.5.4.9";

    /// <summary>OID for Domain Component (DC).</summary>
    public const string OidDC = "0.9.2342.19200300.100.1.25";

    /// <summary>OID for User ID (UID).</summary>
    public const string OidUid = "0.9.2342.19200300.100.1.1";

    /// <summary>OID for Email Address (E).</summary>
    public const string OidE = "1.2.840.113549.1.9.1";

    /// <summary>OID for Serial Number.</summary>
    public const string OidSerialNumber = "2.5.4.5";

    /// <summary>OID for the surname (SN).</summary>
    public const string OidSurname = "2.5.4.4";

    /// <summary>OID for the kind of organization, for extended validation (businessCategory).</summary>
    public const string OidBusinessCategory = "2.5.4.15";

    /// <summary>OID for the given name (givenName).</summary>
    public const string OidGivenName = "2.5.4.42";

    /// <summary>OID for a pseudonym (pseudonym).</summary>
    public const string OidPseudonym = "2.5.4.65";

    /// <summary>OID for the registration number of an organization (organizationIdentifier).</summary>
    public const string OidOrganizationIdentifier = "2.5.4.97";

    /// <summary>OID for the locality in which an organization is registered, for extended validation (jurisdictionL).</summary>
    public const string OidJurisdictionLocality = "1.3.6.1.4.1.311.60.2.1.1";

    /// <summary>OID for the state or province in which an organization is registered, for extended validation (jurisdictionST).</summary>
    public const string OidJurisdictionStateOrProvince = "1.3.6.1.4.1.311.60.2.1.2";

    /// <summary>OID for the country in which an organization is registered, for extended validation (jurisdictionC).</summary>
    public const string OidJurisdictionCountry = "1.3.6.1.4.1.311.60.2.1.3";

    private X509Name(IReadOnlyList<IReadOnlyList<X509NameAttribute>> relativeNames, ReadOnlyMemory<byte> encoded)
    {
        RelativeNames = relativeNames;
        Encoded = encoded;
    }

    /// <summary>
    /// Gets the empty name.
    /// </summary>
    public static X509Name Empty { get; } = new([], new byte[] { 0x30, 0x00 });

    /// <summary>
    /// Gets the relative distinguished names in the order of the DER encoding, which is the reverse of the string
    /// form. Most have one attribute.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<X509NameAttribute>> RelativeNames { get; }

    /// <summary>
    /// Gets the DER encoding. For a parsed name these are the original bytes.
    /// </summary>
    public ReadOnlyMemory<byte> Encoded { get; }

    /// <summary>
    /// Parses a name from its DER encoding.
    /// </summary>
    /// <param name="data">The DER-encoded <c>Name</c>.</param>
    /// <returns>The name.</returns>
    /// <exception cref="CryptographicException">The data is not a valid name.</exception>
    public static X509Name ParseDer(ReadOnlySpan<byte> data)
    {
        try
        {
            var reader = new AsnReader(data.ToArray(), AsnEncodingRules.DER);
            X509Name name = ParseDer(reader);
            reader.ThrowIfNotEmpty();
            return name;
        }
        catch (AsnContentException e)
        {
            throw new CryptographicException("The name is malformed.", e);
        }
    }

    /// <summary>
    /// Reads a name, which refers to the memory of the reader.
    /// </summary>
    /// <param name="reader">The reader positioned at the name.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static X509Name ParseDer(AsnReader reader)
    {
        ReadOnlyMemory<byte> encoded = reader.PeekEncodedValue();
        AsnReader sequence = reader.ReadSequence();
        var relativeNames = new List<IReadOnlyList<X509NameAttribute>>();
        while (sequence.HasData)
        {
            AsnReader set = sequence.ReadSetOf();
            var attributes = new List<X509NameAttribute>(1);
            do
            {
                attributes.Add(X509NameAttribute.Read(set));
            }
            while (set.HasData);

            relativeNames.Add(attributes.AsReadOnly());
        }

        return new X509Name(relativeNames.AsReadOnly(), encoded);
    }

    /// <summary>
    /// Creates a name from its string form (RFC 4514).
    /// </summary>
    /// <param name="dn">The name, for example <c>CN=example.com,O=Example Inc,C=US</c>. Quoted values and spaces around
    /// separators are accepted too.</param>
    /// <returns>The name.</returns>
    /// <remarks>
    /// Use <see cref="FromAttributes"/> for values that are not trusted or not escaped.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dn"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The string is malformed, or a value has characters that its type does not
    /// allow.</exception>
    public static X509Name FromString(string dn)
    {
        if (dn is null) throw new ArgumentNullException(nameof(dn));

        return Create(X509NameString.Parse(dn));
    }

    /// <summary>
    /// Creates a name with one attribute in each relative name.
    /// </summary>
    /// <param name="attributes">The attribute types as dotted-decimal object identifiers and their values, in the order
    /// of the DER encoding, which usually starts with the country.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attributes"/> or one of its values is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">A type is not an object identifier, or a value has characters that its type does
    /// not allow.</exception>
    public static X509Name FromAttributes(params (string Oid, string Value)[] attributes)
    {
        if (attributes is null) throw new ArgumentNullException(nameof(attributes));

        var names = new List<List<(ObjectIdentifier, byte[])>>(attributes.Length);
        foreach ((string oid, string value) in attributes)
        {
            if (oid is null || value is null) throw new ArgumentNullException(nameof(attributes));

            ObjectIdentifier type = ObjectIdentifier.FromString(oid);
            names.Add([(type, NameAttributeType.EncodeValue(type, value))]);
        }

        return Create(names);
    }

    /// <summary>
    /// Writes the original encoding of the name.
    /// </summary>
    /// <param name="writer">The writer.</param>
    internal void WriteTo(AsnWriter writer) => writer.WriteEncodedValue(Encoded.Span);

    /// <summary>
    /// Returns the string form of the name (RFC 4514).
    /// </summary>
    /// <returns>A string such as <c>CN=example.com,O=Example Inc,C=US</c>.</returns>
    public override string ToString() => X509NameString.Format(RelativeNames);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as X509Name);

    /// <inheritdoc />
    public bool Equals(X509Name? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other) || Encoded.Span.SequenceEqual(other.Encoded.Span)) return true;
        return RelativeNames.Count == other.RelativeNames.Count && StartsWith(other);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (IReadOnlyList<X509NameAttribute> attributes in RelativeNames)
        {
            int setHash = 0;
            foreach (X509NameAttribute attribute in attributes) setHash ^= attribute.GetMatchHashCode();
            hash.Add(setHash);
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Checks whether the first relative names are those of another name.
    /// </summary>
    /// <param name="start">The other name.</param>
    internal bool StartsWith(X509Name start)
    {
        if (RelativeNames.Count < start.RelativeNames.Count) return false;

        for (int i = 0; i < start.RelativeNames.Count; i++)
        {
            if (!AreEqual(RelativeNames[i], start.RelativeNames[i])) return false;
        }

        return true;
    }

    /// <summary>
    /// Creates a name with one more relative name.
    /// </summary>
    /// <param name="relativeName">The attributes of the relative name.</param>
    internal X509Name Append(IReadOnlyList<X509NameAttribute> relativeName)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            foreach (IReadOnlyList<X509NameAttribute> attributes in (IEnumerable<IReadOnlyList<X509NameAttribute>>)[.. RelativeNames, relativeName])
            {
                using (writer.PushSetOf())
                {
                    foreach (X509NameAttribute attribute in attributes) attribute.WriteTo(writer);
                }
            }
        }

        return ParseDer(new AsnReader(writer.Encode(), AsnEncodingRules.DER));
    }

    // The order in a SET OF depends on the string types, so it does not tell whether two sets are equal.
    private static bool AreEqual(IReadOnlyList<X509NameAttribute> x, IReadOnlyList<X509NameAttribute> y)
    {
        if (x.Count != y.Count) return false;
        if (x.Count == 1) return X509NameAttribute.Compare(x[0], y[0]) == 0;

        var sortedX = new List<X509NameAttribute>(x);
        var sortedY = new List<X509NameAttribute>(y);
        sortedX.Sort(X509NameAttribute.Compare);
        sortedY.Sort(X509NameAttribute.Compare);
        for (int i = 0; i < sortedX.Count; i++)
        {
            if (X509NameAttribute.Compare(sortedX[i], sortedY[i]) != 0) return false;
        }

        return true;
    }

    private static X509Name Create(List<List<(ObjectIdentifier Type, byte[] Value)>> names)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            foreach (List<(ObjectIdentifier Type, byte[] Value)> attributes in names)
            {
                using (writer.PushSetOf())
                {
                    foreach ((ObjectIdentifier type, byte[] value) in attributes)
                    {
                        using (writer.PushSequence())
                        {
                            type.WriteTo(writer);
                            writer.WriteEncodedValue(value);
                        }
                    }
                }
            }
        }

        try
        {
            return ParseDer(new AsnReader(writer.Encode(), AsnEncodingRules.DER));
        }
        catch (AsnContentException e)
        {
            throw new ArgumentException("The name has an invalid value.", nameof(names), e);
        }
    }
}

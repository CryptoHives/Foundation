// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;
using System.Net;
using System.Security.Cryptography;

/// <summary>
/// An immutable <c>GeneralName</c> (RFC 5280 §4.2.1.6), used for names inside extensions.
/// </summary>
public sealed class X509GeneralName : IEquatable<X509GeneralName>
{
    /// <summary>OID of the other name that holds a user principal name.</summary>
    public const string OidUserPrincipalName = "1.3.6.1.4.1.311.20.2.3";

    private static readonly Asn1Tag _explicitValueTag = new(TagClass.ContextSpecific, 0, isConstructed: true);

    private readonly ObjectIdentifier _oid;

    private X509GeneralName(
        X509GeneralNameType type,
        ReadOnlyMemory<byte> encoded,
        string? text = null,
        IPAddress? address = null,
        X509Name? directoryName = null,
        ObjectIdentifier oid = default,
        ReadOnlyMemory<byte> otherNameValue = default)
    {
        Type = type;
        Encoded = encoded;
        Text = text;
        IPAddress = address;
        DirectoryName = directoryName;
        OtherNameValue = otherNameValue;
        _oid = oid;
    }

    /// <summary>
    /// Gets the kind of name.
    /// </summary>
    public X509GeneralNameType Type { get; }

    /// <summary>
    /// Gets the DER encoding with its context-specific tag. For a decoded name these are the original bytes.
    /// </summary>
    public ReadOnlyMemory<byte> Encoded { get; }

    /// <summary>
    /// Gets the e-mail address, DNS name, URI or user principal name, or <c>null</c> for any other name.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    /// Gets the IP address, or <c>null</c> for any other name.
    /// </summary>
    public IPAddress? IPAddress { get; }

    /// <summary>
    /// Gets the distinguished name, or <c>null</c> for any other name.
    /// </summary>
    public X509Name? DirectoryName { get; }

    /// <summary>
    /// Gets the registered ID or the type of an other name as a dotted-decimal object identifier, or <c>null</c> for any
    /// other name.
    /// </summary>
    public string? Oid => Type is X509GeneralNameType.OtherName or X509GeneralNameType.RegisteredId ? _oid.ToString() : null;

    /// <summary>
    /// Gets the DER encoding of the value of an other name. Empty for any other name.
    /// </summary>
    public ReadOnlyMemory<byte> OtherNameValue { get; }

    /// <summary>
    /// Creates a DNS name.
    /// </summary>
    /// <param name="name">The name, with international labels in their A-label form.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The name is empty or has characters that are not allowed.</exception>
    public static X509GeneralName FromDnsName(string name) => FromText(X509GeneralNameType.DnsName, name);

    /// <summary>
    /// Creates an e-mail address.
    /// </summary>
    /// <param name="address">The address, with an international host name in its A-label form.</param>
    /// <exception cref="ArgumentNullException"><paramref name="address"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The address is empty or has characters that are not allowed.</exception>
    public static X509GeneralName FromEmail(string address) => FromText(X509GeneralNameType.Email, address);

    /// <summary>
    /// Creates a URI.
    /// </summary>
    /// <param name="uri">The absolute URI, with an international host name in its A-label form.</param>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The URI has no scheme or has characters that are not allowed.</exception>
    public static X509GeneralName FromUri(string uri)
    {
        X509GeneralName name = FromText(X509GeneralNameType.Uri, uri);
        if (!HasScheme(uri)) throw new ArgumentException("The URI must be absolute.", nameof(uri));
        return name;
    }

    /// <summary>
    /// Creates an IP address.
    /// </summary>
    /// <param name="address">The IPv4 or IPv6 address. The scope of an IPv6 address is not kept.</param>
    /// <exception cref="ArgumentNullException"><paramref name="address"/> is <c>null</c>.</exception>
    public static X509GeneralName FromIPAddress(IPAddress address)
    {
        if (address is null) throw new ArgumentNullException(nameof(address));

        return Create(writer => writer.WriteOctetString(address.GetAddressBytes(), GetTag(X509GeneralNameType.IPAddress)));
    }

    /// <summary>
    /// Creates a name from a distinguished name.
    /// </summary>
    /// <param name="name">The distinguished name, which keeps its encoding.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    public static X509GeneralName FromDirectoryName(X509Name name)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));

        return Create(writer => {
            using (writer.PushSequence(GetTag(X509GeneralNameType.DirectoryName, isConstructed: true)))
            {
                name.WriteTo(writer);
            }
        });
    }

    /// <summary>
    /// Creates a registered ID.
    /// </summary>
    /// <param name="oid">The dotted-decimal object identifier.</param>
    /// <exception cref="ArgumentNullException"><paramref name="oid"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oid"/> is not an object identifier.</exception>
    public static X509GeneralName FromRegisteredId(string oid)
    {
        if (oid is null) throw new ArgumentNullException(nameof(oid));

        return Create(writer => writer.WriteObjectIdentifier(oid, GetTag(X509GeneralNameType.RegisteredId)));
    }

    /// <summary>
    /// Creates an other name.
    /// </summary>
    /// <param name="oid">The type of the name as a dotted-decimal object identifier.</param>
    /// <param name="encodedValue">The DER encoding of the value.</param>
    /// <exception cref="ArgumentNullException"><paramref name="oid"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oid"/> is not an object identifier, or
    /// <paramref name="encodedValue"/> is not a single DER value.</exception>
    public static X509GeneralName FromOtherName(string oid, ReadOnlySpan<byte> encodedValue)
    {
        if (oid is null) throw new ArgumentNullException(nameof(oid));

        byte[] value = encodedValue.ToArray();
        return Create(writer => {
            using (writer.PushSequence(GetTag(X509GeneralNameType.OtherName, isConstructed: true)))
            {
                writer.WriteObjectIdentifier(oid);
                using (writer.PushSequence(_explicitValueTag))
                {
                    writer.WriteEncodedValue(value);
                }
            }
        });
    }

    /// <summary>
    /// Creates a user principal name, which is an other name.
    /// </summary>
    /// <param name="name">The user principal name.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The name is empty or not valid Unicode.</exception>
    public static X509GeneralName FromUserPrincipalName(string name)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        if (name.Length == 0) throw new ArgumentException("The name is empty.", nameof(name));

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        writer.WriteCharacterString(UniversalTagNumber.UTF8String, name);
        return FromOtherName(OidUserPrincipalName, writer.Encode());
    }

    /// <summary>
    /// Decodes a name.
    /// </summary>
    /// <param name="source">The DER-encoded <c>GeneralName</c>.</param>
    /// <returns>The name.</returns>
    /// <exception cref="CryptographicException">The data is not a valid name.</exception>
    public static X509GeneralName Decode(ReadOnlySpan<byte> source)
    {
        try
        {
            var reader = new AsnReader(source.ToArray(), AsnEncodingRules.DER);
            X509GeneralName name = Read(reader);
            reader.ThrowIfNotEmpty();
            return name;
        }
        catch (AsnContentException e)
        {
            throw new CryptographicException("The general name is malformed.", e);
        }
    }

    /// <summary>
    /// Reads a name, which refers to the memory of the reader.
    /// </summary>
    /// <param name="reader">The reader positioned at the name.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static X509GeneralName Read(AsnReader reader)
    {
        Asn1Tag tag = reader.PeekTag();
        var type = (X509GeneralNameType)tag.TagValue;
        if (tag.TagClass != TagClass.ContextSpecific || type > X509GeneralNameType.RegisteredId)
            throw new AsnContentException("The kind of general name is unknown.");

        ReadOnlyMemory<byte> encoded = reader.PeekEncodedValue();
        switch (type)
        {
            case X509GeneralNameType.Email:
            case X509GeneralNameType.DnsName:
            case X509GeneralNameType.Uri:
                return new X509GeneralName(type, encoded, text: reader.ReadCharacterString(UniversalTagNumber.IA5String, tag));

            case X509GeneralNameType.IPAddress:
                byte[] address = reader.ReadOctetString(tag);
                if (address.Length is not (4 or 16)) throw new AsnContentException("The length of the IP address is invalid.");
                return new X509GeneralName(type, encoded, address: new IPAddress(address));

            case X509GeneralNameType.DirectoryName:
                AsnReader nameReader = reader.ReadSequence(tag);
                X509Name name = X509Name.ParseDer(nameReader);
                nameReader.ThrowIfNotEmpty();
                return new X509GeneralName(type, encoded, directoryName: name);

            case X509GeneralNameType.RegisteredId:
                return new X509GeneralName(type, encoded, oid: ObjectIdentifier.Read(reader, tag));

            case X509GeneralNameType.OtherName:
                return ReadOtherName(reader.ReadSequence(tag), encoded);

            default:
                AsnReader content = reader.ReadSequence(tag);
                while (content.HasData) content.ReadEncodedValue();
                return new X509GeneralName(type, encoded);
        }
    }

    /// <summary>
    /// Writes the original encoding of the name.
    /// </summary>
    /// <param name="writer">The writer.</param>
    internal void WriteTo(AsnWriter writer) => writer.WriteEncodedValue(Encoded.Span);

    /// <summary>
    /// Returns the name with a prefix for its kind.
    /// </summary>
    /// <returns>A string such as <c>DnsName:example.com</c>.</returns>
    public override string ToString() => $"{Type}:{Text ?? IPAddress?.ToString() ?? DirectoryName?.ToString() ?? Oid}";

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as X509GeneralName);

    /// <summary>
    /// Compares two names.
    /// </summary>
    /// <param name="other">The other name.</param>
    /// <returns><c>true</c> if the names are equal. DNS names are compared without regard to case, distinguished names as
    /// <see cref="X509Name"/> does, and all others by their encoding.</returns>
    public bool Equals(X509GeneralName? other)
    {
        if (other is null || Type != other.Type) return false;

        return Type switch {
            X509GeneralNameType.DnsName => string.Equals(Text, other.Text, StringComparison.OrdinalIgnoreCase),
            X509GeneralNameType.DirectoryName => DirectoryName!.Equals(other.DirectoryName),
            _ => Encoded.Span.SequenceEqual(other.Encoded.Span)
        };
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        switch (Type)
        {
            case X509GeneralNameType.DnsName:
                return StringComparer.OrdinalIgnoreCase.GetHashCode(Text!);

            case X509GeneralNameType.DirectoryName:
                return DirectoryName!.GetHashCode();

            default:
                var hash = new HashCode();
                foreach (byte b in Encoded.Span) hash.Add(b);
                return hash.ToHashCode();
        }
    }

    private static X509GeneralName ReadOtherName(AsnReader reader, ReadOnlyMemory<byte> encoded)
    {
        ObjectIdentifier oid = ObjectIdentifier.Read(reader);
        AsnReader valueReader = reader.ReadSequence(_explicitValueTag);
        reader.ThrowIfNotEmpty();

        ReadOnlyMemory<byte> value = valueReader.PeekEncodedValue();
        string? text = null;
        if (oid.Content.SequenceEqual(KnownOids.UserPrincipalName)) text = valueReader.ReadCharacterString(UniversalTagNumber.UTF8String);
        else valueReader.ReadEncodedValue();

        valueReader.ThrowIfNotEmpty();
        return new X509GeneralName(X509GeneralNameType.OtherName, encoded, text, oid: oid, otherNameValue: value);
    }

    /// <summary>
    /// Creates a name that is an ASCII string.
    /// </summary>
    /// <param name="type">The kind of name.</param>
    /// <param name="text">The string.</param>
    /// <param name="allowEmpty">Whether the string can be empty, as in a name constraint.</param>
    internal static X509GeneralName FromText(X509GeneralNameType type, string text, bool allowEmpty = false)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        if (text.Length == 0 && !allowEmpty) throw new ArgumentException("The name is empty.", nameof(text));

        foreach (char c in text)
        {
            if (c > 0x7F)
                throw new ArgumentException("The name has non-ASCII characters. Pass an international host name in its A-label form ('xn--...').", nameof(text));
            if (c <= ' ' || c == 0x7F) throw new ArgumentException("The name has a space or control character.", nameof(text));
        }

        return Create(writer => writer.WriteCharacterString(UniversalTagNumber.IA5String, text, GetTag(type)));
    }

    private static bool HasScheme(string uri)
    {
        int length = uri.IndexOf(':');
        for (int i = 0; i < length; i++)
        {
            bool isLetter = uri[i] is >= 'a' and <= 'z' or >= 'A' and <= 'Z';
            if (!isLetter && (i == 0 || uri[i] is not (>= '0' and <= '9' or '+' or '-' or '.'))) return false;
        }

        return length > 0;
    }

    private static X509GeneralName Create(Action<AsnWriter> write)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        write(writer);
        try
        {
            return Read(new AsnReader(writer.Encode(), AsnEncodingRules.DER));
        }
        catch (AsnContentException e)
        {
            throw new ArgumentException("The name has an invalid value.", e);
        }
    }

    private static Asn1Tag GetTag(X509GeneralNameType type, bool isConstructed = false) =>
        new(TagClass.ContextSpecific, (int)type, isConstructed);
}

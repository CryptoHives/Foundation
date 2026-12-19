// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;
using System.Text;

/// <summary>
/// An attribute type and value in an <see cref="X509Name"/>.
/// </summary>
public sealed class X509NameAttribute
{
    private readonly ObjectIdentifier _type;
    private string? _oid;
    private string? _matchValue;

    private X509NameAttribute(ObjectIdentifier type, string? value, ReadOnlyMemory<byte> encodedValue)
    {
        _type = type;
        Value = value;
        EncodedValue = encodedValue;
    }

    /// <summary>
    /// Gets the attribute type as a dotted-decimal object identifier.
    /// </summary>
    public string Oid => _oid ??= KnownType?.Oid ?? _type.ToString();

    /// <summary>
    /// Gets the value, or <c>null</c> if it is not a character string.
    /// </summary>
    public string? Value { get; }

    /// <summary>
    /// Gets the DER encoding of the value.
    /// </summary>
    public ReadOnlyMemory<byte> EncodedValue { get; }

    internal NameAttributeType? KnownType => NameAttributeType.Find(_type.Content);

    private string? MatchValue => _matchValue ??= Value is null ? null : Normalize(Value);

    /// <summary>
    /// Reads an <c>AttributeTypeAndValue</c>, which refers to the memory of the reader.
    /// </summary>
    /// <param name="reader">The reader positioned at the structure.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static X509NameAttribute Read(AsnReader reader)
    {
        AsnReader sequence = reader.ReadSequence();
        ObjectIdentifier type = ObjectIdentifier.Read(sequence);
        ReadOnlyMemory<byte> encodedValue = sequence.PeekEncodedValue();
        string? value = ReadString(sequence);
        sequence.ThrowIfNotEmpty();
        return new X509NameAttribute(type, value, encodedValue);
    }

    /// <summary>
    /// Writes the attribute as it was read.
    /// </summary>
    /// <param name="writer">The writer.</param>
    internal void WriteTo(AsnWriter writer)
    {
        using (writer.PushSequence())
        {
            _type.WriteTo(writer);
            writer.WriteEncodedValue(EncodedValue.Span);
        }
    }

    /// <summary>
    /// Compares type and value for a stable order in which equal attributes are adjacent.
    /// </summary>
    /// <param name="x">The first attribute.</param>
    /// <param name="y">The second attribute.</param>
    internal static int Compare(X509NameAttribute x, X509NameAttribute y)
    {
        int result = x._type.Content.SequenceCompareTo(y._type.Content);
        if (result != 0) return result;

        return x.MatchValue is null && y.MatchValue is null
            ? x.EncodedValue.Span.SequenceCompareTo(y.EncodedValue.Span)
            : string.CompareOrdinal(x.MatchValue, y.MatchValue);
    }

    /// <summary>
    /// Returns a hash code that is the same for all attributes that compare as equal.
    /// </summary>
    internal int GetMatchHashCode()
    {
        var hash = new HashCode();
        foreach (byte b in _type.Content) hash.Add(b);
        if (MatchValue is not null) hash.Add(MatchValue, StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    private static string? ReadString(AsnReader reader)
    {
        Asn1Tag tag = reader.PeekTag();
        if (tag.TagClass == TagClass.Universal)
        {
            var type = (UniversalTagNumber)tag.TagValue;
            if (type is UniversalTagNumber.UTF8String or UniversalTagNumber.PrintableString or UniversalTagNumber.IA5String
                or UniversalTagNumber.T61String or UniversalTagNumber.BMPString or UniversalTagNumber.NumericString
                or UniversalTagNumber.VisibleString)
            {
                return reader.ReadCharacterString(type);
            }
        }

        reader.ReadEncodedValue();
        return null;
    }

    private static string Normalize(string value)
    {
        var result = new StringBuilder(value.Length);
        bool isSpacePending = false;
        foreach (char c in value)
        {
            if (char.IsWhiteSpace(c))
            {
                isSpacePending = result.Length > 0;
                continue;
            }

            if (isSpacePending) result.Append(' ');
            isSpacePending = false;
            result.Append(c);
        }

        return result.ToString().ToUpperInvariant();
    }
}

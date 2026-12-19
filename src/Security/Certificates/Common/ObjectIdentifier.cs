// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;

/// <summary>
/// An object identifier in its DER encoding, which is compared and stored without creating a string.
/// </summary>
internal readonly struct ObjectIdentifier : IEquatable<ObjectIdentifier>
{
    // Shorter encodings always fit the limits of AsnDecoder.
    private const int MaxUncheckedLength = 16;

    private readonly ReadOnlyMemory<byte> _encoded;
    private readonly ReadOnlyMemory<byte> _content;
    private readonly Asn1Tag _tag;

    private ObjectIdentifier(ReadOnlyMemory<byte> encoded, ReadOnlyMemory<byte> content, Asn1Tag tag)
    {
        _encoded = encoded;
        _content = content;
        _tag = tag;
    }

    /// <summary>
    /// Gets the DER content bytes, which <see cref="KnownOids"/> lists.
    /// </summary>
    public ReadOnlySpan<byte> Content => _content.Span;

    /// <summary>
    /// Encodes a dotted-decimal object identifier.
    /// </summary>
    /// <param name="oid">The dotted-decimal form.</param>
    /// <exception cref="ArgumentException"><paramref name="oid"/> is not a valid object identifier.</exception>
    public static ObjectIdentifier FromString(string oid)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        writer.WriteObjectIdentifier(oid);
        try
        {
            return Read(new AsnReader(writer.Encode(), AsnEncodingRules.DER));
        }
        catch (AsnContentException e)
        {
            throw new ArgumentException("The object identifier is not supported.", nameof(oid), e);
        }
    }

    /// <summary>
    /// Reads an object identifier, which refers to the memory of the reader.
    /// </summary>
    /// <param name="reader">The reader positioned at the object identifier.</param>
    /// <param name="expectedTag">The tag, if it is not the universal one.</param>
    /// <exception cref="AsnContentException">The data is not a valid object identifier.</exception>
    public static ObjectIdentifier Read(AsnReader reader, Asn1Tag? expectedTag = null)
    {
        Asn1Tag tag = expectedTag ?? Asn1Tag.ObjectIdentifier;
        if (tag.IsConstructed || reader.PeekTag() != tag) throw new AsnContentException("An object identifier was expected.");

        ReadOnlyMemory<byte> content = reader.PeekContentBytes();
        ReadOnlyMemory<byte> encoded = reader.ReadEncodedValue();
        Validate(content.Span);

        var result = new ObjectIdentifier(encoded, content, tag);
        if (content.Length > MaxUncheckedLength) _ = result.ToString();
        return result;
    }

    /// <summary>
    /// Writes the object identifier with the tag it was read with.
    /// </summary>
    /// <param name="writer">The writer.</param>
    public void WriteTo(AsnWriter writer) => writer.WriteEncodedValue(_encoded.Span);

    /// <summary>
    /// Returns the dotted-decimal form.
    /// </summary>
    public override string ToString() => AsnDecoder.ReadObjectIdentifier(_encoded.Span, AsnEncodingRules.DER, out _, _tag);

    /// <inheritdoc />
    public bool Equals(ObjectIdentifier other) => Content.SequenceEqual(other.Content);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ObjectIdentifier other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (byte b in Content) hash.Add(b);
        return hash.ToHashCode();
    }

    private static void Validate(ReadOnlySpan<byte> content)
    {
        bool isStart = true;
        foreach (byte b in content)
        {
            // A leading 0x80 is a redundant zero digit.
            if (isStart && b == 0x80) throw new AsnContentException("The object identifier is malformed.");
            isStart = (b & 0x80) == 0;
        }

        if (content.IsEmpty || !isStart) throw new AsnContentException("The object identifier is malformed.");
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;

/// <summary>
/// Further information about a policy (RFC 5280 §4.2.1.4).
/// </summary>
public sealed class X509PolicyQualifier
{
    /// <summary>OID of a qualifier with the URI of a certification practice statement.</summary>
    public const string OidCps = "1.3.6.1.5.5.7.2.1";

    /// <summary>OID of a qualifier with a notice to show to a user.</summary>
    public const string OidUserNotice = "1.3.6.1.5.5.7.2.2";

    private const int MaxNoticeLength = 200;

    private X509PolicyQualifier(string oid, ReadOnlyMemory<byte> encodedValue, string? cpsUri = null, string? noticeText = null)
    {
        Oid = oid;
        EncodedValue = encodedValue;
        CpsUri = cpsUri;
        NoticeText = noticeText;
    }

    /// <summary>
    /// Gets the dotted-decimal OID of the kind of qualifier.
    /// </summary>
    public string Oid { get; }

    /// <summary>
    /// Gets the DER encoding of the value.
    /// </summary>
    public ReadOnlyMemory<byte> EncodedValue { get; }

    /// <summary>
    /// Gets the URI of a certification practice statement, or <c>null</c> for any other qualifier.
    /// </summary>
    public string? CpsUri { get; }

    /// <summary>
    /// Gets the text of a user notice, or <c>null</c> if it has none or for any other qualifier.
    /// </summary>
    public string? NoticeText { get; }

    /// <summary>
    /// Creates a qualifier with the URI of a certification practice statement.
    /// </summary>
    /// <param name="uri">The absolute URI.</param>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The URI has no scheme or has characters that are not allowed.</exception>
    public static X509PolicyQualifier FromCpsUri(string uri)
    {
        _ = X509GeneralName.FromUri(uri);
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        writer.WriteCharacterString(UniversalTagNumber.IA5String, uri);
        return new X509PolicyQualifier(OidCps, writer.Encode(), cpsUri: uri);
    }

    /// <summary>
    /// Creates a qualifier with a notice to show to a user.
    /// </summary>
    /// <param name="text">The text, with at most 200 characters.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The text is empty, too long or not valid Unicode.</exception>
    public static X509PolicyQualifier FromUserNotice(string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        if (text.Length is 0 or > MaxNoticeLength) throw new ArgumentException("The text must have 1 to 200 characters.", nameof(text));

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            writer.WriteCharacterString(UniversalTagNumber.UTF8String, text);
        }

        return new X509PolicyQualifier(OidUserNotice, writer.Encode(), noticeText: text);
    }

    internal static X509PolicyQualifier Read(AsnReader reader)
    {
        AsnReader sequence = reader.ReadSequence();
        string oid = ObjectIdentifier.Read(sequence).ToString();
        ReadOnlyMemory<byte> value = sequence.PeekEncodedValue();
        string? cpsUri = null;
        string? noticeText = null;
        if (oid == OidCps) cpsUri = sequence.ReadCharacterString(UniversalTagNumber.IA5String);
        else if (oid == OidUserNotice) noticeText = ReadUserNotice(sequence.ReadSequence());
        else sequence.ReadEncodedValue();

        sequence.ThrowIfNotEmpty();
        return new X509PolicyQualifier(oid, value, cpsUri, noticeText);
    }

    internal void WriteTo(AsnWriter writer)
    {
        using (writer.PushSequence())
        {
            writer.WriteOid(Oid);
            writer.WriteEncodedValue(EncodedValue.Span);
        }
    }

    private static string? ReadUserNotice(AsnReader notice)
    {
        if (notice.IsNext(Asn1Tag.Sequence))
        {
            AsnReader reference = notice.ReadSequence();
            ReadDisplayText(reference);
            AsnReader numbers = reference.ReadSequence();
            while (numbers.HasData) numbers.ReadIntegerBytes();
            reference.ThrowIfNotEmpty();
        }

        string? text = notice.HasData ? ReadDisplayText(notice) : null;
        notice.ThrowIfNotEmpty();
        return text;
    }

    private static string ReadDisplayText(AsnReader reader)
    {
        Asn1Tag tag = reader.PeekTag();
        var type = (UniversalTagNumber)tag.TagValue;
        if (tag.TagClass != TagClass.Universal || type is not (
            UniversalTagNumber.UTF8String or UniversalTagNumber.IA5String or UniversalTagNumber.VisibleString or UniversalTagNumber.BMPString))
        {
            throw new AsnContentException("The kind of text is unknown.");
        }

        return reader.ReadCharacterString(type);
    }
}

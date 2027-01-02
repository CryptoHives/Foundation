// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Text;

/// <summary>
/// Converts names from and to the string form of RFC 4514.
/// </summary>
internal static class X509NameString
{
    private const string HexDigits = "0123456789abcdef";

    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Parses a name and returns its relative names in the order of the DER encoding.
    /// </summary>
    /// <param name="text">The name.</param>
    /// <exception cref="ArgumentException">The name is malformed.</exception>
    public static List<List<(ObjectIdentifier Type, byte[] Value)>> Parse(string text)
    {
        var names = new List<List<(ObjectIdentifier, byte[])>>();
        int position = SkipSpaces(text, 0);
        if (position == text.Length) return names;

        var current = new List<(ObjectIdentifier, byte[])>();
        while (true)
        {
            ObjectIdentifier type = ParseType(text, ref position);
            current.Add((type, ParseValue(text, ref position, type)));

            bool isEnd = position == text.Length;
            if (isEnd || text[position] == ',')
            {
                names.Add(current);
                current = [];
            }

            if (isEnd) break;
            position++;
        }

        names.Reverse();
        return names;
    }

    /// <summary>
    /// Formats a name.
    /// </summary>
    /// <param name="names">The relative names in the order of the DER encoding.</param>
    public static string Format(IReadOnlyList<IReadOnlyList<X509NameAttribute>> names)
    {
        var result = new StringBuilder();
        for (int i = names.Count - 1; i >= 0; i--)
        {
            if (result.Length > 0) result.Append(',');
            for (int j = 0; j < names[i].Count; j++)
            {
                if (j > 0) result.Append('+');

                X509NameAttribute attribute = names[i][j];
                NameAttributeType? type = attribute.KnownType;
                result.Append(type?.Name ?? attribute.Oid).Append('=');

                // RFC 4514 section 2.4 requires the hexadecimal form for a dotted-decimal type.
                if (type is null || attribute.Value is null)
                {
                    AppendHex(result.Append('#'), attribute.EncodedValue.Span);
                }
                else
                {
                    AppendEscaped(result, attribute.Value);
                }
            }
        }

        return result.ToString();
    }

    private static ObjectIdentifier ParseType(string text, ref int position)
    {
        int end = text.IndexOf('=', position);
        if (end < 0) throw Malformed(position, "an attribute type and '=' are expected");

        string name = text.Substring(position, end - position).Trim(' ');
        if (NameAttributeType.Find(name) is { } known) name = known.Oid;
        else if (name.Length == 0 || name[0] is < '0' or > '9') throw Malformed(position, $"unknown attribute type '{name}'");

        try
        {
            position = end + 1;
            return ObjectIdentifier.FromString(name);
        }
        catch (ArgumentException e)
        {
            throw new ArgumentException($"'{name}' is not a valid object identifier.", nameof(text), e);
        }
    }

    private static byte[] ParseValue(string text, ref int position, ObjectIdentifier type)
    {
        position = SkipSpaces(text, position);
        if (position < text.Length && text[position] == '#') return ParseHexValue(text, ref position);

        bool isQuoted = position < text.Length && text[position] == '"';
        if (isQuoted) position++;

        string value = ParseText(text, ref position, isQuoted);
        if (isQuoted)
        {
            position = SkipSpaces(text, position + 1);
            if (position < text.Length && text[position] is not (',' or '+')) throw Malformed(position, "a separator is expected");
        }

        return NameAttributeType.EncodeValue(type, value);
    }

    // Stops at the closing quote, or at the separator or end that follows an unquoted value.
    private static string ParseText(string text, ref int position, bool isQuoted)
    {
        var value = new StringBuilder();
        var escapedBytes = new List<byte>();
        int lengthWithoutTrailingSpaces = 0;
        for (; position < text.Length; position++)
        {
            char c = text[position];
            if (isQuoted ? c == '"' : c is ',' or '+') break;

            if (c == '\\')
            {
                int start = position++;
                int high = position < text.Length ? HexValue(text[position]) : -1;
                if (high >= 0)
                {
                    int low = ++position < text.Length ? HexValue(text[position]) : -1;
                    if (low < 0) throw Malformed(start, "invalid escape");
                    escapedBytes.Add((byte)((high << 4) | low));
                    continue;
                }

                if (position == text.Length || " \"#+,;<=>\\".IndexOf(text[position]) < 0) throw Malformed(start, "invalid escape");
                FlushEscapedBytes(value, escapedBytes, start);
                value.Append(text[position]);
                lengthWithoutTrailingSpaces = value.Length;
                continue;
            }

            if (!isQuoted && c is '"' or ';' or '<' or '>' or '\0') throw Malformed(position, $"'{c}' must be escaped");

            if (FlushEscapedBytes(value, escapedBytes, position)) lengthWithoutTrailingSpaces = value.Length;
            value.Append(c);
            if (isQuoted || c != ' ') lengthWithoutTrailingSpaces = value.Length;
        }

        if (isQuoted && position == text.Length) throw Malformed(position, "the closing quote is missing");
        if (FlushEscapedBytes(value, escapedBytes, position)) lengthWithoutTrailingSpaces = value.Length;
        return value.ToString(0, lengthWithoutTrailingSpaces);
    }

    private static bool FlushEscapedBytes(StringBuilder value, List<byte> escapedBytes, int position)
    {
        if (escapedBytes.Count == 0) return false;

        try
        {
            value.Append(_utf8.GetString(escapedBytes.ToArray()));
        }
        catch (DecoderFallbackException)
        {
            throw Malformed(position, "the escaped bytes are not UTF-8");
        }

        escapedBytes.Clear();
        return true;
    }

    private static byte[] ParseHexValue(string text, ref int position)
    {
        int start = position++;
        var bytes = new List<byte>();
        while (position < text.Length && HexValue(text[position]) is >= 0 and var high)
        {
            int low = ++position < text.Length ? HexValue(text[position]) : -1;
            if (low < 0) throw Malformed(start, "invalid hexadecimal value");
            bytes.Add((byte)((high << 4) | low));
            position++;
        }

        position = SkipSpaces(text, position);
        if (position < text.Length && text[position] is not (',' or '+')) throw Malformed(start, "invalid hexadecimal value");

        byte[] value = bytes.ToArray();
        try
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            reader.ReadEncodedValue();
            reader.ThrowIfNotEmpty();
            return value;
        }
        catch (AsnContentException e)
        {
            throw new ArgumentException($"The hexadecimal value at position {start} is not a DER value.", nameof(text), e);
        }
    }

    private static void AppendEscaped(StringBuilder result, string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool isEdgeSpace = c == ' ' && (i == 0 || i == value.Length - 1);
            if (c is < ' ' or '\x7F')
            {
                AppendHex(result.Append('\\'), [(byte)c]);
                continue;
            }

            if (isEdgeSpace || (c == '#' && i == 0) || c is '"' or '+' or ',' or ';' or '<' or '>' or '\\') result.Append('\\');
            result.Append(c);
        }
    }

    private static void AppendHex(StringBuilder result, ReadOnlySpan<byte> value)
    {
        foreach (byte b in value)
        {
            result.Append(HexDigits[b >> 4]).Append(HexDigits[b & 15]);
        }
    }

    private static int HexValue(char c) => c switch {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        >= 'A' and <= 'F' => c - 'A' + 10,
        _ => -1
    };

    private static int SkipSpaces(string text, int position)
    {
        while (position < text.Length && text[position] == ' ') position++;
        return position;
    }

    private static ArgumentException Malformed(int position, string reason) =>
        new($"The name is malformed at position {position}: {reason}.", "text");
}

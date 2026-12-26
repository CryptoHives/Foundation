// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;

/// <summary>
/// Compares host names and IP addresses with the names in a certificate (RFC 9525 §6).
/// </summary>
internal static class HostName
{
    private const int MaxLength = 253;
    private const int MaxLabelLength = 63;

    /// <summary>
    /// Checks whether one of the names is the host.
    /// </summary>
    /// <param name="names">The alternative names of the certificate.</param>
    /// <param name="hostname">The DNS name or IP address.</param>
    /// <param name="allowWildcards">Whether a wildcard in a certificate matches.</param>
    /// <exception cref="ArgumentException"><paramref name="hostname"/> is neither a DNS name nor an IP address.</exception>
    public static bool IsMatch(IReadOnlyList<X509GeneralName> names, string hostname, bool allowWildcards)
    {
        (string? dnsName, IPAddress? address) = Parse(hostname);
        foreach (X509GeneralName name in names)
        {
            bool isMatch = address is null
                ? name.Type == X509GeneralNameType.DnsName && IsMatch(name.Text!, dnsName!, allowWildcards)
                : name.Type == X509GeneralNameType.IPAddress && name.IPAddress!.GetAddressBytes().AsSpan().SequenceEqual(address.GetAddressBytes());
            if (isMatch) return true;
        }

        return false;
    }

    /// <summary>
    /// Checks that an argument is a DNS name or an IP address.
    /// </summary>
    /// <param name="hostname">The argument.</param>
    /// <exception cref="ArgumentNullException"><paramref name="hostname"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="hostname"/> is neither a DNS name nor an IP address.</exception>
    public static void CheckArgument(string hostname) => Parse(hostname);

    /// <summary>
    /// Checks whether a string is a DNS name in its ASCII form, without a dot at the end.
    /// </summary>
    /// <param name="name">The string.</param>
    /// <returns><c>true</c> if it is. An IPv4 address is not a DNS name.</returns>
    public static bool IsDnsName(ReadOnlySpan<char> name)
    {
        if (name.Length is 0 or > MaxLength) return false;

        int labelLength = 0;
        bool isNumber = true;
        foreach (char c in name)
        {
            if (c == '.')
            {
                if (labelLength == 0) return false;
                labelLength = 0;
                isNumber = true;
                continue;
            }

            // The underscore is not allowed in host names, but is used.
            bool isDigit = c is >= '0' and <= '9';
            if (!isDigit && c is not (>= 'a' and <= 'z' or >= 'A' and <= 'Z' or '-' or '_')) return false;
            if (++labelLength > MaxLabelLength) return false;
            isNumber &= isDigit;
        }

        return labelLength > 0 && !isNumber;
    }

    /// <summary>
    /// Checks whether a DNS name has the labels of another one and at least one more on the left.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="parent">The name that may be above it.</param>
    public static bool IsBelow(ReadOnlySpan<char> name, ReadOnlySpan<char> parent) =>
        name.Length > parent.Length + 1
            && name[name.Length - parent.Length - 1] == '.'
            && AreEqual(name.Slice(name.Length - parent.Length), parent);

    /// <summary>
    /// Compares two DNS names without regard to case.
    /// </summary>
    /// <param name="x">The first name.</param>
    /// <param name="y">The second name.</param>
    public static bool AreEqual(ReadOnlySpan<char> x, ReadOnlySpan<char> y) => x.Equals(y, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the part of a DNS name after a wildcard, which must be the whole first label.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="parent">The name without the wildcard.</param>
    /// <returns><c>true</c> if the name starts with a wildcard.</returns>
    public static bool TryRemoveWildcard(ReadOnlySpan<char> name, out ReadOnlySpan<char> parent)
    {
        bool hasWildcard = name.Length > 2 && name[0] == '*' && name[1] == '.';
        parent = hasWildcard ? name.Slice(2) : name;
        return hasWildcard;
    }

    private static bool IsMatch(string presented, string dnsName, bool allowWildcards)
    {
        bool hasWildcard = TryRemoveWildcard(presented.AsSpan(), out ReadOnlySpan<char> expected);
        if (!IsDnsName(expected) || (hasWildcard && !allowWildcards)) return false;

        ReadOnlySpan<char> name = dnsName.AsSpan();
        return AreEqual(hasWildcard ? name.Slice(name.IndexOf('.') + 1) : name, expected) && (!hasWildcard || name.Length > expected.Length);
    }

    private static (string? DnsName, IPAddress? Address) Parse(string hostname)
    {
        if (hostname is null) throw new ArgumentNullException(nameof(hostname));

        if (TryParseAddress(hostname, out IPAddress? address)) return (null, address);

        string name = hostname;
        foreach (char c in hostname)
        {
            if (c <= 0x7F) continue;

            name = new IdnMapping().GetAscii(hostname.ToLowerInvariant());
            break;
        }

        if (name.Length > 0 && name[^1] == '.') name = name.Substring(0, name.Length - 1);
        return IsDnsName(name.AsSpan()) ? (name, null) : throw new ArgumentException("The value is not a DNS name or an IP address.", nameof(hostname));
    }

    // IPAddress also accepts short, octal and hexadecimal IPv4 addresses, which other software reads in another way.
    private static bool TryParseAddress(string hostname, out IPAddress? address)
    {
        address = null;
        if (hostname.IndexOf(':') >= 0)
        {
            bool hasBrackets = hostname[0] == '[' && hostname[^1] == ']';
            return IPAddress.TryParse(hasBrackets ? hostname.Substring(1, hostname.Length - 2) : hostname, out address);
        }

        string[] parts = hostname.Split('.');
        if (parts.Length != 4) return false;

        byte[] bytes = new byte[4];
        for (int i = 0; i < bytes.Length; i++)
        {
            if (!byte.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out bytes[i])) return false;
            if (parts[i].Length > 1 && parts[i][0] == '0') return false;
        }

        address = new IPAddress(bytes);
        return true;
    }
}

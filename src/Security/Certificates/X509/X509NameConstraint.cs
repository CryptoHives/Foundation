// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;
using System.Net;

/// <summary>
/// A set of names in a <see cref="X509NameConstraintsExtension"/> (RFC 5280 §4.2.1.10).
/// </summary>
public sealed class X509NameConstraint
{
    private static readonly Asn1Tag _ipAddressTag = X509DerEncoding.ContextTag((int)X509GeneralNameType.IPAddress);

    private X509NameConstraint(X509GeneralName name)
    {
        Type = name.Type;
        Encoded = name.Encoded;
        Text = name.Text;
        DirectoryName = name.DirectoryName;
    }

    private X509NameConstraint(ReadOnlyMemory<byte> encoded, ReadOnlySpan<byte> addressAndMask)
    {
        int length = addressAndMask.Length / 2;
        Type = X509GeneralNameType.IPAddress;
        Encoded = encoded;
        NetworkAddress = new IPAddress(addressAndMask.Slice(0, length).ToArray());
        NetworkMask = new IPAddress(addressAndMask.Slice(length).ToArray());
    }

    /// <summary>
    /// Gets the kind of name. Kinds without a property below are available only in their encoded form.
    /// </summary>
    public X509GeneralNameType Type { get; }

    /// <summary>
    /// Gets the DER encoding of the name with its context-specific tag.
    /// </summary>
    public ReadOnlyMemory<byte> Encoded { get; }

    /// <summary>
    /// Gets the DNS name, e-mail address or domain, or the host of a URI. <c>null</c> for any other kind.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    /// Gets the address of an IP network, or <c>null</c> for any other kind.
    /// </summary>
    public IPAddress? NetworkAddress { get; }

    /// <summary>
    /// Gets the mask of an IP network, or <c>null</c> for any other kind.
    /// </summary>
    public IPAddress? NetworkMask { get; }

    /// <summary>
    /// Gets the start of the distinguished names, or <c>null</c> for any other kind.
    /// </summary>
    public X509Name? DirectoryName { get; }

    /// <summary>
    /// Creates a constraint for a DNS name and all names below it.
    /// </summary>
    /// <param name="name">The name, or an empty string for all names.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The name has characters that are not allowed.</exception>
    public static X509NameConstraint FromDnsName(string name) => new(X509GeneralName.FromText(X509GeneralNameType.DnsName, name, allowEmpty: true));

    /// <summary>
    /// Creates a constraint for e-mail addresses.
    /// </summary>
    /// <param name="addressOrDomain">An address, a host for all addresses on it, or a domain that starts with a period for all
    /// hosts in it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="addressOrDomain"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The address has characters that are not allowed.</exception>
    public static X509NameConstraint FromEmail(string addressOrDomain) =>
        new(X509GeneralName.FromText(X509GeneralNameType.Email, addressOrDomain, allowEmpty: true));

    /// <summary>
    /// Creates a constraint for the hosts of URIs.
    /// </summary>
    /// <param name="hostOrDomain">A host, or a domain that starts with a period for all hosts in it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="hostOrDomain"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The value is not a host or domain.</exception>
    public static X509NameConstraint FromUriHost(string hostOrDomain)
    {
        var constraint = new X509NameConstraint(X509GeneralName.FromText(X509GeneralNameType.Uri, hostOrDomain, allowEmpty: true));
        if (hostOrDomain.IndexOfAny([':', '/']) >= 0) throw new ArgumentException("A host is expected, not a URI.", nameof(hostOrDomain));
        return constraint;
    }

    /// <summary>
    /// Creates a constraint for the addresses of an IP network.
    /// </summary>
    /// <param name="address">The first IPv4 or IPv6 address of the network.</param>
    /// <param name="prefixLength">The number of bits that all addresses have in common.</param>
    /// <exception cref="ArgumentNullException"><paramref name="address"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="prefixLength"/> is negative or longer than the address.</exception>
    /// <exception cref="ArgumentException"><paramref name="address"/> is not the first address of the network.</exception>
    public static X509NameConstraint FromIPNetwork(IPAddress address, int prefixLength)
    {
        if (address is null) throw new ArgumentNullException(nameof(address));

        byte[] bytes = address.GetAddressBytes();
        if (prefixLength < 0 || prefixLength > bytes.Length * 8) throw new ArgumentOutOfRangeException(nameof(prefixLength));

        byte[] value = new byte[bytes.Length * 2];
        bytes.CopyTo(value, 0);
        for (int i = 0; i < bytes.Length; i++)
        {
            int bits = Math.Max(0, Math.Min(8, prefixLength - i * 8));
            byte mask = (byte)(0xFF00 >> bits & 0xFF);
            if ((bytes[i] & ~mask) != 0) throw new ArgumentException("The address is not the first one of the network.", nameof(address));
            value[bytes.Length + i] = mask;
        }

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        writer.WriteOctetString(value, _ipAddressTag);
        return new X509NameConstraint(writer.Encode(), value);
    }

    /// <summary>
    /// Creates a constraint for all distinguished names that start with a name.
    /// </summary>
    /// <param name="name">The start of the names, in the order of the DER encoding.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    public static X509NameConstraint FromDirectoryName(X509Name name) => new(X509GeneralName.FromDirectoryName(name));

    /// <summary>
    /// Returns the constraint with a prefix for its kind.
    /// </summary>
    /// <returns>A string such as <c>DnsName:example.com</c>.</returns>
    public override string ToString() => $"{Type}:{Text ?? DirectoryName?.ToString() ?? (NetworkAddress is null ? null : $"{NetworkAddress}/{NetworkMask}")}";

    internal static X509NameConstraint Read(AsnReader reader)
    {
        AsnReader subtree = reader.ReadSequence();
        X509NameConstraint result;
        if (subtree.IsNext(_ipAddressTag))
        {
            ReadOnlyMemory<byte> encoded = subtree.PeekEncodedValue();
            ReadOnlyMemory<byte> value = subtree.ReadOctets(_ipAddressTag);
            if (value.Length is not (8 or 32)) throw new AsnContentException("The length of the IP network is invalid.");
            result = new X509NameConstraint(encoded, value.Span);
        }
        else
        {
            result = new X509NameConstraint(X509GeneralName.Read(subtree));
        }

        // The minimum and maximum distances are not used (RFC 5280 §4.2.1.10).
        subtree.ThrowIfNotEmpty();
        return result;
    }

    internal void WriteTo(AsnWriter writer)
    {
        using (writer.PushSequence())
        {
            writer.WriteEncodedValue(Encoded.Span);
        }
    }
}

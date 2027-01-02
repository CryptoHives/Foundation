// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Formats.Asn1;

/// <summary>
/// A promise of a certificate transparency log to publish a certificate (RFC 6962 §3.2).
/// </summary>
public sealed class X509SignedCertificateTimestamp
{
    private const int LogIdLength = 32;
    private const int HeaderLength = 1 + LogIdLength + sizeof(long);

    private X509SignedCertificateTimestamp(ReadOnlyMemory<byte> encoded)
    {
        Encoded = encoded;
        Version = encoded.Span[0];
        if (Version != 0) return;

        if (encoded.Length < HeaderLength) throw Malformed();
        LogId = encoded.Slice(1, LogIdLength);
        ulong milliseconds = BinaryPrimitives.ReadUInt64BigEndian(encoded.Span.Slice(1 + LogIdLength));
        if (milliseconds > (ulong)DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()) throw Malformed();
        Timestamp = DateTimeOffset.FromUnixTimeMilliseconds((long)milliseconds);

        ReadOnlyMemory<byte> rest = encoded.Slice(HeaderLength);
        Extensions = ReadVector(ref rest);
        if (rest.Length < 2) throw Malformed();
        HashAlgorithm = rest.Span[0];
        SignatureAlgorithm = rest.Span[1];
        rest = rest.Slice(2);
        Signature = ReadVector(ref rest);
        if (!rest.IsEmpty) throw Malformed();
    }

    /// <summary>
    /// Gets the version, which is 0 for RFC 6962. For others only <see cref="Encoded"/> has a value.
    /// </summary>
    public byte Version { get; }

    /// <summary>
    /// Gets the SHA-256 hash of the key of the log.
    /// </summary>
    public ReadOnlyMemory<byte> LogId { get; }

    /// <summary>
    /// Gets the time of the promise.
    /// </summary>
    public DateTimeOffset Timestamp { get; }

    /// <summary>
    /// Gets the extensions of the timestamp, which are not X.509 extensions.
    /// </summary>
    public ReadOnlyMemory<byte> Extensions { get; }

    /// <summary>
    /// Gets the number of the hash algorithm in TLS 1.2, such as 4 for SHA-256.
    /// </summary>
    public byte HashAlgorithm { get; }

    /// <summary>
    /// Gets the number of the signature algorithm in TLS 1.2, such as 1 for RSA and 3 for ECDSA.
    /// </summary>
    public byte SignatureAlgorithm { get; }

    /// <summary>
    /// Gets the signature of the log. This library does not verify it.
    /// </summary>
    public ReadOnlyMemory<byte> Signature { get; }

    /// <summary>
    /// Gets the TLS encoding of the timestamp.
    /// </summary>
    public ReadOnlyMemory<byte> Encoded { get; }

    /// <summary>
    /// Reads a <c>SignedCertificateTimestampList</c>.
    /// </summary>
    /// <param name="encoded">The TLS encoding.</param>
    /// <exception cref="AsnContentException">The list is empty or malformed.</exception>
    internal static IReadOnlyList<X509SignedCertificateTimestamp> ReadList(ReadOnlyMemory<byte> encoded)
    {
        ReadOnlyMemory<byte> list = ReadVector(ref encoded);
        if (!encoded.IsEmpty || list.IsEmpty) throw Malformed();

        var timestamps = new List<X509SignedCertificateTimestamp>();
        while (!list.IsEmpty)
        {
            ReadOnlyMemory<byte> item = ReadVector(ref list);
            if (item.IsEmpty) throw Malformed();
            timestamps.Add(new X509SignedCertificateTimestamp(item));
        }

        return timestamps.AsReadOnly();
    }

    private static ReadOnlyMemory<byte> ReadVector(ref ReadOnlyMemory<byte> source)
    {
        if (source.Length < sizeof(ushort)) throw Malformed();
        int length = BinaryPrimitives.ReadUInt16BigEndian(source.Span);
        source = source.Slice(sizeof(ushort));
        if (source.Length < length) throw Malformed();

        ReadOnlyMemory<byte> result = source.Slice(0, length);
        source = source.Slice(length);
        return result;
    }

    private static AsnContentException Malformed() => new("The signed certificate timestamp is malformed.");
}

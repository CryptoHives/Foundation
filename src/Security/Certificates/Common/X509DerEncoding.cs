// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates;

using CryptoHives.Foundation.Security.Certificates.X509;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;

/// <summary>
/// DER encoding helpers shared by the certificate, CRL and request builders.
/// </summary>
internal static class X509DerEncoding
{
    /// <summary>The longest content of a CRL number that RFC 5280 §5.2.3 allows.</summary>
    internal const int MaxCrlNumberBytes = 20;

    /// <summary>The encoding of NULL.</summary>
    internal static ReadOnlySpan<byte> Null => [0x05, 0x00];

    /// <summary>
    /// Encodes an <c>AlgorithmIdentifier</c>.
    /// </summary>
    /// <param name="oid">The DER content bytes of the OID.</param>
    /// <param name="parameters">The encoded parameters, or empty to omit them.</param>
    internal static byte[] EncodeAlgorithmIdentifier(ReadOnlySpan<byte> oid, ReadOnlySpan<byte> parameters)
    {
        byte[] encodedOid = new byte[2 + oid.Length];
        encodedOid[0] = (byte)UniversalTagNumber.ObjectIdentifier;
        encodedOid[1] = (byte)oid.Length;
        oid.CopyTo(encodedOid.AsSpan(2));

        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteEncodedValue(encodedOid);
            if (!parameters.IsEmpty) writer.WriteEncodedValue(parameters);
        }

        return writer.Encode();
    }

    /// <summary>
    /// Returns a context-specific tag.
    /// </summary>
    /// <param name="number">The tag number.</param>
    /// <param name="isConstructed">Whether the value holds other values.</param>
    internal static Asn1Tag ContextTag(int number, bool isConstructed = false) => new(TagClass.ContextSpecific, number, isConstructed);

    /// <summary>
    /// Writes a <c>SEQUENCE OF</c>.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="items">The elements.</param>
    /// <param name="name">The name of the caller's parameter for exceptions.</param>
    /// <param name="write">Writes one element.</param>
    /// <param name="tag">The tag, if it is not the universal one.</param>
    /// <exception cref="ArgumentNullException">The list or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The list is empty.</exception>
    internal static void WriteList<T>(this AsnWriter writer, IEnumerable<T> items, string name, Action<AsnWriter, T> write, Asn1Tag? tag = null)
    {
        if (items is null) throw new ArgumentNullException(name);

        bool isEmpty = true;
        using (writer.PushSequence(tag))
        {
            foreach (T item in items)
            {
                if (item is null) throw new ArgumentNullException(name);
                write(writer, item);
                isEmpty = false;
            }
        }

        if (isEmpty) throw new ArgumentException("The list is empty.", name);
    }

    /// <summary>
    /// Writes <c>GeneralNames</c>.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="names">The names.</param>
    /// <param name="name">The name of the caller's parameter for exceptions.</param>
    /// <param name="tag">The tag, if it is not the universal one.</param>
    /// <exception cref="ArgumentNullException">The list or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The list is empty.</exception>
    internal static void WriteGeneralNames(this AsnWriter writer, IEnumerable<X509GeneralName> names, string name, Asn1Tag? tag = null) =>
        writer.WriteList(names, name, static (w, n) => n.WriteTo(w), tag);

    /// <summary>
    /// Writes a dotted-decimal object identifier that <see cref="ObjectIdentifier.Read"/> accepts.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="oid">The object identifier.</param>
    /// <exception cref="ArgumentException">The object identifier is not valid.</exception>
    internal static void WriteOid(this AsnWriter writer, string oid) => ObjectIdentifier.FromString(oid).WriteTo(writer);

    /// <summary>
    /// Writes a CRL number (RFC 5280 §5.2.3).
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="number">The number.</param>
    /// <param name="name">The name of the caller's parameter for exceptions.</param>
    /// <exception cref="ArgumentOutOfRangeException">The number is negative or too long.</exception>
    internal static void WriteCrlNumber(this AsnWriter writer, BigInteger number, string name)
    {
        if (number.Sign < 0 || number.ToByteArray().Length > MaxCrlNumberBytes)
            throw new ArgumentOutOfRangeException(name, "A CRL number is not negative and has at most 20 bytes.");

        writer.WriteInteger(number);
    }

    /// <summary>
    /// Writes an X.509 time value as UTCTime (&lt;2050) or GeneralizedTime (&gt;=2050).
    /// </summary>
    /// <param name="writer">The ASN.1 writer.</param>
    /// <param name="dateTime">The time value to encode.</param>
    internal static void WriteTime(this AsnWriter writer, DateTimeOffset dateTime)
    {
        DateTimeOffset utcTime = dateTime.ToUniversalTime();
        if (utcTime.Year < 2050)
        {
            writer.WriteUtcTime(utcTime);
        }
        else
        {
            writer.WriteGeneralizedTime(utcTime, true);
        }
    }

    /// <summary>
    /// Writes an AlgorithmIdentifier sequence with optional NULL parameters for RSA algorithms.
    /// </summary>
    /// <param name="writer">The ASN.1 writer.</param>
    /// <param name="oid">The signature algorithm OID.</param>
    internal static void WriteAlgorithmIdentifier(this AsnWriter writer, string oid)
    {
        writer.PushSequence();
        writer.WriteObjectIdentifier(oid);

        if (IsRsaPkcs1SignatureOid(oid))
        {
            writer.WriteNull();
        }

        writer.PopSequence();
    }

    private static bool IsRsaPkcs1SignatureOid(string oid)
        => oid is SignatureAlgorithm.OidSha1WithRsa
        or SignatureAlgorithm.OidSha256WithRsa
        or SignatureAlgorithm.OidSha384WithRsa
        or SignatureAlgorithm.OidSha512WithRsa;

    /// <summary>
    /// Maps a hash algorithm name string to <see cref="HashAlgorithmName"/>.
    /// </summary>
    /// <param name="name">The hash algorithm name.</param>
    internal static HashAlgorithmName ToHashAlgorithmName(string name) => name.ToUpperInvariant() switch {
        "SHA1" => HashAlgorithmName.SHA1,
        "SHA256" => HashAlgorithmName.SHA256,
        "SHA384" => HashAlgorithmName.SHA384,
        "SHA512" => HashAlgorithmName.SHA512,
        _ => throw new ArgumentException($"Unsupported hash: {name}"),
    };

    /// <summary>
    /// Encodes an ECDSA signature as DER sequence of INTEGER r and INTEGER s.
    /// </summary>
    /// <param name="r">The signature r value.</param>
    /// <param name="s">The signature s value.</param>
    internal static byte[] EncodeEcdsaSignature(ReadOnlySpan<byte> r, ReadOnlySpan<byte> s)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.PushSequence();
        writer.WriteIntegerUnsigned(TrimLeadingZeros(r));
        writer.WriteIntegerUnsigned(TrimLeadingZeros(s));
        writer.PopSequence();
        return writer.Encode();
    }

    /// <summary>
    /// Returns a slice with redundant leading zero bytes removed, preserving one byte minimum.
    /// </summary>
    /// <param name="value">The integer bytes.</param>
    internal static ReadOnlySpan<byte> TrimLeadingZeros(ReadOnlySpan<byte> value)
    {
        int i = 0;
        while (i < value.Length - 1 && value[i] == 0)
        {
            i++;
        }

        return value.Slice(i);
    }
}

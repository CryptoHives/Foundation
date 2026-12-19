// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates;

using CryptoHives.Foundation.Security.Certificates.X509;
using System;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// DER encoding helpers shared by the certificate, CRL and request builders.
/// </summary>
internal static class X509DerEncoding
{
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

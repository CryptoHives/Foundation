// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates;

using CryptoHives.Foundation.Security.Certificates.X509;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Numerics;

/// <summary>
/// DER decoding helpers shared by the certificate, CRL and OCSP parsers. All results refer to the memory of the reader.
/// </summary>
internal static class X509DerDecoding
{
    /// <summary>
    /// Returns whether the next value has a given tag.
    /// </summary>
    /// <param name="reader">The reader, which may be at its end.</param>
    /// <param name="tag">The tag.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static bool IsNext(this AsnReader reader, Asn1Tag tag) => reader.HasData && reader.PeekTag() == tag;

    /// <summary>
    /// Reads an <c>AlgorithmIdentifier</c>.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="encoded">Receives the encoding of the whole structure.</param>
    /// <returns>The algorithm.</returns>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static ObjectIdentifier ReadAlgorithmIdentifier(this AsnReader reader, out ReadOnlyMemory<byte> encoded) =>
        reader.ReadAlgorithmIdentifier(out encoded, out _);

    /// <summary>
    /// Reads an <c>AlgorithmIdentifier</c> with its parameters.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="encoded">Receives the encoding of the whole structure.</param>
    /// <param name="parameters">Receives the encoded parameters, or is empty if they are absent.</param>
    /// <returns>The algorithm.</returns>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static ObjectIdentifier ReadAlgorithmIdentifier(
        this AsnReader reader, out ReadOnlyMemory<byte> encoded, out ReadOnlyMemory<byte> parameters)
    {
        encoded = reader.PeekEncodedValue();
        AsnReader sequence = reader.ReadSequence();
        ObjectIdentifier algorithm = ObjectIdentifier.Read(sequence);
        parameters = sequence.HasData ? sequence.ReadEncodedValue() : default;
        sequence.ThrowIfNotEmpty();
        return algorithm;
    }

    /// <summary>
    /// Reads a DER-encoded ECDSA signature.
    /// </summary>
    /// <param name="signature">The signature.</param>
    /// <param name="r">Receives r, padded to the length of the span.</param>
    /// <param name="s">Receives s, padded to the length of the span.</param>
    /// <returns><c>false</c> if the signature is malformed, or a value is negative or too long.</returns>
    internal static bool TryReadECDsaSignature(ReadOnlySpan<byte> signature, Span<byte> r, Span<byte> s)
    {
        try
        {
            var reader = new AsnReader(signature.ToArray(), AsnEncodingRules.DER);
            AsnReader sequence = reader.ReadSequence();
            reader.ThrowIfNotEmpty();
            ReadOnlySpan<byte> rValue = sequence.ReadUnsignedInteger().Span;
            ReadOnlySpan<byte> sValue = sequence.ReadUnsignedInteger().Span;
            sequence.ThrowIfNotEmpty();
            return TryCopyPadded(rValue, r) && TryCopyPadded(sValue, s);
        }
        catch (AsnContentException)
        {
            return false;
        }

        static bool TryCopyPadded(ReadOnlySpan<byte> value, Span<byte> destination)
        {
            int padding = destination.Length - value.Length;
            if (padding < 0) return false;

            destination.Slice(0, padding).Fill(0);
            value.CopyTo(destination.Slice(padding));
            return true;
        }
    }

    /// <summary>
    /// Reads a BIT STRING that holds whole bytes.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <exception cref="AsnContentException">The data is malformed or has unused bits.</exception>
    internal static ReadOnlyMemory<byte> ReadBitStringBytes(this AsnReader reader)
    {
        if (!reader.TryReadPrimitiveBitString(out int unusedBitCount, out ReadOnlyMemory<byte> value) || unusedBitCount != 0)
            throw new AsnContentException("The bit string is malformed.");

        return value;
    }

    /// <summary>
    /// Reads a version number.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="maximum">The highest encoded number that is known.</param>
    /// <returns>The version, which is one more than the encoded number.</returns>
    /// <exception cref="AsnContentException">The data is malformed or the version is not known.</exception>
    internal static int ReadVersion(this AsnReader reader, int maximum)
    {
        if (!reader.TryReadInt32(out int version) || version < 0 || version > maximum)
            throw new AsnContentException("The version is not supported.");

        return version + 1;
    }

    /// <summary>
    /// Reads an integer that must not be negative.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The big-endian value without a leading zero byte, unless the value is zero.</returns>
    /// <exception cref="AsnContentException">The data is malformed or the value is negative.</exception>
    internal static ReadOnlyMemory<byte> ReadUnsignedInteger(this AsnReader reader)
    {
        ReadOnlyMemory<byte> value = reader.ReadIntegerBytes();
        if ((value.Span[0] & 0x80) != 0) throw new AsnContentException("The integer must not be negative.");

        return value.Length > 1 && value.Span[0] == 0 ? value.Slice(1) : value;
    }

    /// <summary>
    /// Reads a <c>Time</c>, which is a UTCTime or a GeneralizedTime.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static DateTimeOffset ReadTime(this AsnReader reader) =>
        reader.IsNext(Asn1Tag.UtcTime) ? reader.ReadUtcTime() : reader.ReadGeneralizedTime();

    /// <summary>
    /// Reads a <c>SEQUENCE OF</c> that has at least one element.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="read">Reads one element.</param>
    /// <param name="tag">The tag, if it is not the universal one.</param>
    /// <exception cref="AsnContentException">The data is malformed or the list is empty.</exception>
    internal static IReadOnlyList<T> ReadList<T>(this AsnReader reader, Func<AsnReader, T> read, Asn1Tag? tag = null)
    {
        AsnReader sequence = reader.ReadSequence(tag);
        var items = new List<T>();
        do
        {
            items.Add(read(sequence));
        }
        while (sequence.HasData);

        return items.AsReadOnly();
    }

    /// <summary>
    /// Reads <c>GeneralNames</c>.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="tag">The tag, if it is not the universal one.</param>
    /// <exception cref="AsnContentException">The data is malformed or the list is empty.</exception>
    internal static IReadOnlyList<X509GeneralName> ReadGeneralNames(this AsnReader reader, Asn1Tag? tag = null) =>
        reader.ReadList(X509GeneralName.Read, tag);

    /// <summary>
    /// Reads an OCTET STRING without copying it.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="tag">The tag, if it is not the universal one.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static ReadOnlyMemory<byte> ReadOctets(this AsnReader reader, Asn1Tag? tag = null) =>
        reader.TryReadPrimitiveOctetString(out ReadOnlyMemory<byte> value, tag)
            ? value
            : throw new AsnContentException("The octet string is malformed.");

    /// <summary>
    /// Reads an integer from 0 to <see cref="int.MaxValue"/>.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="tag">The tag, if it is not the universal one.</param>
    /// <exception cref="AsnContentException">The data is malformed or the value is out of range.</exception>
    internal static int ReadNonNegativeInt32(this AsnReader reader, Asn1Tag? tag = null) =>
        reader.TryReadInt32(out int value, tag) && value >= 0
            ? value
            : throw new AsnContentException("The integer is out of range.");

    /// <summary>
    /// Reads a CRL number (RFC 5280 §5.2.3).
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <exception cref="AsnContentException">The data is malformed, or the number is negative or too long.</exception>
    internal static BigInteger ReadCrlNumber(this AsnReader reader)
    {
        if (reader.PeekContentBytes().Length > X509DerEncoding.MaxCrlNumberBytes) throw new AsnContentException("The CRL number is too long.");

        BigInteger number = reader.ReadInteger();
        return number.Sign >= 0 ? number : throw new AsnContentException("The CRL number is negative.");
    }

    /// <summary>
    /// Reads <c>Extensions</c>.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <exception cref="AsnContentException">The data is malformed or has the same extension twice.</exception>
    internal static X509ExtensionCollection ReadExtensions(this AsnReader reader)
    {
        AsnReader sequence = reader.ReadSequence();
        var extensions = new List<X509Extension>();
        var seen = new HashSet<ObjectIdentifier>();
        while (sequence.HasData)
        {
            AsnReader entry = sequence.ReadSequence();
            ObjectIdentifier oid = ObjectIdentifier.Read(entry);
            if (!seen.Add(oid)) throw new AsnContentException("An extension occurs twice.");

            bool isCritical = entry.IsNext(Asn1Tag.Boolean) && entry.ReadBoolean();
            if (!entry.TryReadPrimitiveOctetString(out ReadOnlyMemory<byte> value))
                throw new AsnContentException("The extension value is malformed.");

            entry.ThrowIfNotEmpty();
            extensions.Add(new X509Extension(oid, isCritical, value));
        }

        return new X509ExtensionCollection(extensions.AsReadOnly());
    }
}

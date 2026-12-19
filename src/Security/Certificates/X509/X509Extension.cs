// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// An extension of a certificate, CRL or OCSP message (RFC 5280 §4.2).
/// </summary>
/// <remarks>
/// The derived types of this library encode and decode the value of one extension. They set the criticality that the
/// RFCs ask for, and accept any when decoding. Instances are immutable, unlike those of .NET.
/// </remarks>
public class X509Extension
{
    private readonly bool _keepMalformed;
    private Exception? _error;
    private string? _oid;

    /// <summary>
    /// Creates an extension from its encoded value.
    /// </summary>
    /// <param name="oid">The dotted-decimal OID.</param>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether a verifier that does not know the extension must reject the certificate or CRL.</param>
    /// <exception cref="ArgumentNullException"><paramref name="oid"/> or <paramref name="rawData"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oid"/> is not an object identifier.</exception>
    public X509Extension(string oid, byte[] rawData, bool critical)
        : this(oid, (ReadOnlySpan<byte>)(rawData ?? throw new ArgumentNullException(nameof(rawData))), critical)
    {
    }

    /// <summary>
    /// Creates an extension from its encoded value.
    /// </summary>
    /// <param name="oid">The dotted-decimal OID.</param>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether a verifier that does not know the extension must reject the certificate or CRL.</param>
    /// <exception cref="ArgumentNullException"><paramref name="oid"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oid"/> is not an object identifier.</exception>
    public X509Extension(string oid, ReadOnlySpan<byte> rawData, bool critical)
        : this(ObjectIdentifier.FromString(oid ?? throw new ArgumentNullException(nameof(oid))), critical, rawData.ToArray())
    {
    }

    /// <summary>
    /// Creates an extension from its encoded value.
    /// </summary>
    /// <param name="oid">The OID.</param>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether a verifier that does not know the extension must reject the certificate or CRL.</param>
    /// <exception cref="ArgumentNullException"><paramref name="oid"/> or <paramref name="rawData"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oid"/> has no valid value.</exception>
    public X509Extension(Oid oid, byte[] rawData, bool critical) : this(GetValue(oid, nameof(oid)), rawData, critical)
    {
    }

    /// <summary>
    /// Creates an extension from its encoded value.
    /// </summary>
    /// <param name="oid">The OID.</param>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether a verifier that does not know the extension must reject the certificate or CRL.</param>
    /// <exception cref="ArgumentNullException"><paramref name="oid"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oid"/> has no valid value.</exception>
    public X509Extension(Oid oid, ReadOnlySpan<byte> rawData, bool critical) : this(GetValue(oid, nameof(oid)), rawData, critical)
    {
    }

    /// <summary>
    /// Creates an extension from an encoded value with an OID, such as an extension of .NET.
    /// </summary>
    /// <param name="encodedExtension">The OID and the DER encoding of the value.</param>
    /// <param name="critical">Whether a verifier that does not know the extension must reject the certificate or CRL.</param>
    /// <exception cref="ArgumentNullException"><paramref name="encodedExtension"/> or its OID is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The OID has no valid value.</exception>
    public X509Extension(AsnEncodedData encodedExtension, bool critical)
        : this(
            GetValue((encodedExtension ?? throw new ArgumentNullException(nameof(encodedExtension))).Oid, nameof(encodedExtension)),
            encodedExtension.RawData,
            critical)
    {
    }

    internal X509Extension(ObjectIdentifier oid, bool critical, ReadOnlyMemory<byte> rawData, bool keepMalformed = false)
    {
        _keepMalformed = keepMalformed;
        EncodedOid = oid;
        Critical = critical;
        RawDataMemory = rawData;
    }

    private protected X509Extension(X509Extension source)
        : this(source.EncodedOid, source.Critical, source.RawDataMemory, source._keepMalformed)
    {
    }

    /// <summary>
    /// Gets the OID.
    /// </summary>
    [Obsolete("This creates a new object on each read. Use OidValue instead.")]
    public Oid Oid => new(OidValue, null);

    /// <summary>
    /// Gets the dotted-decimal OID.
    /// </summary>
    public string OidValue => _oid ??= EncodedOid.ToString();

    /// <summary>
    /// Gets a value indicating whether a verifier that does not know the extension must reject the certificate or CRL.
    /// </summary>
    public bool Critical { get; }

    /// <summary>
    /// Gets a copy of the DER encoding of the value.
    /// </summary>
    [Obsolete("This copies the value on each read. Use RawDataMemory instead.")]
    public byte[] RawData => RawDataMemory.ToArray();

    /// <summary>
    /// Gets the DER encoding of the value.
    /// </summary>
    public ReadOnlyMemory<byte> RawDataMemory { get; }

    internal ObjectIdentifier EncodedOid { get; }

    internal bool HasOid(ReadOnlySpan<byte> content) => EncodedOid.Content.SequenceEqual(content);

    internal void WriteTo(AsnWriter writer)
    {
        using (writer.PushSequence())
        {
            EncodedOid.WriteTo(writer);
            if (Critical) writer.WriteBoolean(true);
            writer.WriteOctetString(RawDataMemory.Span);
        }
    }

    /// <summary>
    /// Returns a copy that can be decoded even if it is malformed. The properties of the decoded extension throw then.
    /// </summary>
    internal X509Extension KeepMalformed() => new(EncodedOid, Critical, RawDataMemory, keepMalformed: true);

    private protected static X509Extension Create(ObjectIdentifier oid, bool critical, Action<AsnWriter> write)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        write(writer);
        return new X509Extension(oid, critical, writer.Encode());
    }

    private protected static X509Extension FromRawData(ObjectIdentifier oid, byte[] rawData, bool critical) =>
        FromRawData(oid, (ReadOnlySpan<byte>)(rawData ?? throw new ArgumentNullException(nameof(rawData))), critical);

    private protected static X509Extension FromRawData(ObjectIdentifier oid, ReadOnlySpan<byte> rawData, bool critical) =>
        new(oid, critical, rawData.ToArray());

    private protected static X509Extension FromEncodedData(ObjectIdentifier oid, AsnEncodedData data, bool critical, string name)
    {
        if (data is null) throw new ArgumentNullException(name);
        if (data.Oid?.Value is string value && value != oid.ToString()) throw new ArgumentException($"The data has the OID {value}.", name);

        return FromRawData(oid, data.RawData, critical);
    }

    private protected static T DecodeAs<T>(X509Extension extension, ObjectIdentifier oid, Func<X509Extension, T> decode)
        where T : X509Extension
    {
        if (extension is null) throw new ArgumentNullException(nameof(extension));
        if (extension is T typed) return typed.Checked(typed);
        if (!extension.HasOid(oid.Content)) throw new ArgumentException($"The extension has the OID {extension.OidValue}.", nameof(extension));

        return decode(extension);
    }

    private protected T Checked<T>(T value) => _error is null ? value : throw CreateException(_error);

    private protected T Read<T>(Func<AsnReader, T> read)
    {
        try
        {
            var reader = new AsnReader(RawDataMemory, AsnEncodingRules.DER);
            T result = read(reader);
            reader.ThrowIfNotEmpty();
            return result;
        }
        catch (Exception e) when (e is AsnContentException or CryptographicException)
        {
            if (!_keepMalformed) throw CreateException(e);

            _error = e;
            return default!;
        }
    }

    private protected T ReadSequence<T>(Func<AsnReader, T> read) => Read(reader => {
        AsnReader sequence = reader.ReadSequence();
        T result = read(sequence);
        sequence.ThrowIfNotEmpty();
        return result;
    });

    private static string GetValue(Oid? oid, string name)
    {
        if (oid is null) throw new ArgumentNullException(name);
        return oid.Value ?? throw new ArgumentException("The OID has no value.", name);
    }

    private CryptographicException CreateException(Exception inner) => new($"The extension {OidValue} is malformed.", inner);
}

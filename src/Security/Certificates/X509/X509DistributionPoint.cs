// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;

/// <summary>
/// A place where a CRL can be found (RFC 5280 §4.2.1.13).
/// </summary>
public sealed class X509DistributionPoint
{
    private const CrlReasons AllReasons = (CrlReasons)((int)CrlReasons.AaCompromise * 2 - 1);

    private static readonly Asn1Tag _nameTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _fullNameTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _relativeNameTag = X509DerEncoding.ContextTag(1, isConstructed: true);
    private static readonly Asn1Tag _reasonsTag = X509DerEncoding.ContextTag(1);
    private static readonly Asn1Tag _crlIssuerTag = X509DerEncoding.ContextTag(2, isConstructed: true);

    private readonly ReadOnlyMemory<byte> _encoded;

    /// <summary>
    /// Creates a distribution point.
    /// </summary>
    /// <param name="fullName">The names of the place, which all lead to the same CRL, or <c>null</c> to find it with
    /// <paramref name="crlIssuer"/>.</param>
    /// <param name="reasons">The reasons that the CRL covers, or <c>null</c> for all.</param>
    /// <param name="crlIssuer">The issuer of the CRL, or <c>null</c> if it is the issuer of the certificate.</param>
    /// <exception cref="ArgumentNullException">An element of a list is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">There is neither a name nor a CRL issuer, a list is empty, or the reasons have no
    /// or an unknown flag.</exception>
    public X509DistributionPoint(
        IEnumerable<X509GeneralName>? fullName, CrlReasons? reasons = null, IEnumerable<X509GeneralName>? crlIssuer = null)
        : this(new AsnReader(Encode(fullName, reasons, crlIssuer), AsnEncodingRules.DER))
    {
    }

    private X509DistributionPoint(AsnReader reader)
    {
        _encoded = reader.PeekEncodedValue();
        AsnReader sequence = reader.ReadSequence();
        (FullName, RelativeName) = ReadName(sequence);
        Reasons = sequence.IsNext(_reasonsTag) ? sequence.ReadNamedBitListValue<CrlReasons>(_reasonsTag) : null;
        CrlIssuer = sequence.IsNext(_crlIssuerTag) ? sequence.ReadGeneralNames(_crlIssuerTag) : [];
        sequence.ThrowIfNotEmpty();

        if (FullName.Count == 0 && RelativeName.Count == 0 && CrlIssuer.Count == 0)
            throw new AsnContentException("The distribution point has no name.");
    }

    /// <summary>
    /// Gets the names of the place, which all lead to the same CRL. Empty if they are absent.
    /// </summary>
    public IReadOnlyList<X509GeneralName> FullName { get; }

    /// <summary>
    /// Gets the attributes to add to the name of the CRL issuer to find the CRL. Empty if they are absent.
    /// </summary>
    public IReadOnlyList<X509NameAttribute> RelativeName { get; }

    /// <summary>
    /// Gets the reasons that the CRL covers, or <c>null</c> for all.
    /// </summary>
    public CrlReasons? Reasons { get; }

    /// <summary>
    /// Gets the issuer of the CRL. Empty if it is the issuer of the certificate.
    /// </summary>
    public IReadOnlyList<X509GeneralName> CrlIssuer { get; }

    /// <summary>
    /// Creates a distribution point from a URI.
    /// </summary>
    /// <param name="uri">The absolute URI.</param>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The URI has no scheme or has characters that are not allowed.</exception>
    public static X509DistributionPoint FromUri(string uri) => new([X509GeneralName.FromUri(uri)]);

    internal static X509DistributionPoint Read(AsnReader reader) => new(reader);

    internal void WriteTo(AsnWriter writer) => writer.WriteEncodedValue(_encoded.Span);

    /// <summary>
    /// Reads an optional <c>DistributionPointName</c> with the tag 0.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    internal static (IReadOnlyList<X509GeneralName> FullName, IReadOnlyList<X509NameAttribute> RelativeName) ReadName(AsnReader reader)
    {
        if (!reader.IsNext(_nameTag)) return ([], []);

        AsnReader name = reader.ReadSequence(_nameTag);
        if (name.IsNext(_relativeNameTag))
        {
            AsnReader set = name.ReadSetOf(_relativeNameTag);
            name.ThrowIfNotEmpty();
            var attributes = new List<X509NameAttribute>(1);
            do
            {
                attributes.Add(X509NameAttribute.Read(set));
            }
            while (set.HasData);

            return ([], attributes.AsReadOnly());
        }

        IReadOnlyList<X509GeneralName> fullName = name.ReadGeneralNames(_fullNameTag);
        name.ThrowIfNotEmpty();
        return (fullName, []);
    }

    /// <summary>
    /// Writes a <c>DistributionPointName</c> with the tag 0.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="fullName">The names.</param>
    internal static void WriteName(AsnWriter writer, IEnumerable<X509GeneralName> fullName)
    {
        using (writer.PushSequence(_nameTag))
        {
            writer.WriteGeneralNames(fullName, nameof(fullName), _fullNameTag);
        }
    }

    /// <summary>
    /// Writes a set of reasons.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="reasons">The reasons.</param>
    /// <param name="name">The name of the caller's parameter for exceptions.</param>
    /// <param name="tag">The tag.</param>
    /// <exception cref="ArgumentException">The reasons have no or an unknown flag.</exception>
    internal static void WriteReasons(AsnWriter writer, CrlReasons reasons, string name, Asn1Tag tag)
    {
        if (reasons == CrlReasons.None || (reasons & ~AllReasons) != 0) throw new ArgumentException("The reasons have no or an unknown flag.", name);
        writer.WriteNamedBitList(reasons, tag);
    }

    private static byte[] Encode(IEnumerable<X509GeneralName>? fullName, CrlReasons? reasons, IEnumerable<X509GeneralName>? crlIssuer)
    {
        if (fullName is null && crlIssuer is null) throw new ArgumentException("The distribution point has no name.");

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            if (fullName is not null) WriteName(writer, fullName);
            if (reasons is not null) WriteReasons(writer, reasons.Value, nameof(reasons), _reasonsTag);
            if (crlIssuer is not null) writer.WriteGeneralNames(crlIssuer, nameof(crlIssuer), _crlIssuerTag);
        }

        return writer.Encode();
    }
}

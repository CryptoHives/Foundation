// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;

/// <summary>
/// Tells on which CRL a revoked certificate is listed (RFC 6960 §4.4.2).
/// </summary>
public sealed class OcspCrlReferencesExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.48.1.3";

    private static readonly Asn1Tag _uriTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _numberTag = X509DerEncoding.ContextTag(1, isConstructed: true);
    private static readonly Asn1Tag _timeTag = X509DerEncoding.ContextTag(2, isConstructed: true);
    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="uri">The URI of the CRL, or <c>null</c>.</param>
    /// <param name="number">The number of the CRL, or <c>null</c>.</param>
    /// <param name="time">The time at which the CRL was created, or <c>null</c>. Fractions of a second are removed.</param>
    /// <exception cref="ArgumentException">All parameters are <c>null</c>, or the URI has no scheme or has characters that are not
    /// allowed.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="number"/> is negative or has more than 20 bytes.</exception>
    public OcspCrlReferencesExtension(string? uri = null, BigInteger? number = null, DateTimeOffset? time = null)
        : this(Create(_oid, critical: false, writer => Write(writer, uri, number, time)))
    {
    }

    private OcspCrlReferencesExtension(X509Extension source) : base(source) =>
        (Uri, Number, Time) = ReadSequence(static reader => {
            string? uri = null;
            BigInteger? number = null;
            DateTimeOffset? time = null;
            if (reader.IsNext(_uriTag))
            {
                AsnReader field = reader.ReadSequence(_uriTag);
                uri = field.ReadCharacterString(UniversalTagNumber.IA5String);
                field.ThrowIfNotEmpty();
            }

            if (reader.IsNext(_numberTag))
            {
                AsnReader field = reader.ReadSequence(_numberTag);
                number = field.ReadCrlNumber();
                field.ThrowIfNotEmpty();
            }

            if (reader.IsNext(_timeTag))
            {
                AsnReader field = reader.ReadSequence(_timeTag);
                time = field.ReadGeneralizedTime();
                field.ThrowIfNotEmpty();
            }

            return (uri, number, time);
        });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static OcspCrlReferencesExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new OcspCrlReferencesExtension(e));

    /// <summary>
    /// Gets the URI of the CRL, or <c>null</c> if it is absent.
    /// </summary>
    public string? Uri { get => Checked(field); }

    /// <summary>
    /// Gets the number of the CRL, or <c>null</c> if it is absent.
    /// </summary>
    public BigInteger? Number { get => Checked(field); }

    /// <summary>
    /// Gets the time at which the CRL was created, or <c>null</c> if it is absent.
    /// </summary>
    public DateTimeOffset? Time { get => Checked(field); }

    private static void Write(AsnWriter writer, string? uri, BigInteger? number, DateTimeOffset? time)
    {
        if (uri is null && number is null && time is null) throw new ArgumentException("The reference to a CRL is empty.");
        if (uri is not null) _ = X509GeneralName.FromUri(uri);

        using (writer.PushSequence())
        {
            if (uri is not null)
            {
                using (writer.PushSequence(_uriTag)) writer.WriteCharacterString(UniversalTagNumber.IA5String, uri);
            }

            if (number is not null)
            {
                using (writer.PushSequence(_numberTag)) writer.WriteCrlNumber(number.Value, nameof(number));
            }

            if (time is not null)
            {
                using (writer.PushSequence(_timeTag)) writer.WriteGeneralizedTime(time.Value, omitFractionalSeconds: true);
            }
        }
    }
}

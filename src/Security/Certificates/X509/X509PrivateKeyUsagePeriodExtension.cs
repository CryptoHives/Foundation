// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Limits the time in which the private key of a certificate is used (RFC 3280 §4.2.1.4).
/// </summary>
public sealed class X509PrivateKeyUsagePeriodExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.16";

    private static readonly Asn1Tag _notBeforeTag = X509DerEncoding.ContextTag(0);
    private static readonly Asn1Tag _notAfterTag = X509DerEncoding.ContextTag(1);
    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="notBefore">The first time, or <c>null</c> for no limit. Fractions of a second are removed.</param>
    /// <param name="notAfter">The last time, or <c>null</c> for no limit. Fractions of a second are removed.</param>
    /// <exception cref="ArgumentException">Both times are <c>null</c>, or the first is after the last.</exception>
    public X509PrivateKeyUsagePeriodExtension(DateTimeOffset? notBefore, DateTimeOffset? notAfter)
        : this(Create(_oid, critical: false, writer => Write(writer, notBefore, notAfter)))
    {
    }

    private X509PrivateKeyUsagePeriodExtension(X509Extension source) : base(source) =>
        (NotBefore, NotAfter) = ReadSequence(static reader => {
            DateTimeOffset? notBefore = reader.IsNext(_notBeforeTag) ? reader.ReadGeneralizedTime(_notBeforeTag) : null;
            DateTimeOffset? notAfter = reader.IsNext(_notAfterTag) ? reader.ReadGeneralizedTime(_notAfterTag) : null;
            return notBefore is null && notAfter is null
                ? throw new AsnContentException("The period has no limit.")
                : (notBefore, notAfter);
        });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509PrivateKeyUsagePeriodExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509PrivateKeyUsagePeriodExtension(e));

    /// <summary>
    /// Gets the first time, or <c>null</c> if there is no limit.
    /// </summary>
    public DateTimeOffset? NotBefore { get => Checked(field); }

    /// <summary>
    /// Gets the last time, or <c>null</c> if there is no limit.
    /// </summary>
    public DateTimeOffset? NotAfter { get => Checked(field); }

    private static void Write(AsnWriter writer, DateTimeOffset? notBefore, DateTimeOffset? notAfter)
    {
        if (notBefore is null && notAfter is null) throw new ArgumentException("The period has no limit.");
        if (notBefore > notAfter) throw new ArgumentException("The period ends before it starts.", nameof(notAfter));

        using (writer.PushSequence())
        {
            if (notBefore is not null) writer.WriteGeneralizedTime(notBefore.Value, omitFractionalSeconds: true, _notBeforeTag);
            if (notAfter is not null) writer.WriteGeneralizedTime(notAfter.Value, omitFractionalSeconds: true, _notAfterTag);
        }
    }
}

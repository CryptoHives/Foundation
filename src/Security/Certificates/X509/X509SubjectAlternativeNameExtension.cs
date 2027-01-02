// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;

/// <summary>
/// Holds names of the subject, such as its DNS names (RFC 5280 §4.2.1.6).
/// </summary>
public sealed class X509SubjectAlternativeNameExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.17";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="names">The names.</param>
    /// <param name="critical">Whether the extension is critical. This is only for certificates with an empty subject.</param>
    /// <exception cref="ArgumentNullException"><paramref name="names"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="names"/> is empty.</exception>
    public X509SubjectAlternativeNameExtension(IEnumerable<X509GeneralName> names, bool critical = false)
        : this(Create(_oid, critical, writer => writer.WriteGeneralNames(names, nameof(names))))
    {
    }

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rawData"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509SubjectAlternativeNameExtension(byte[] rawData, bool critical = false) : this(FromRawData(_oid, rawData, critical))
    {
    }

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="rawData">The DER encoding of the value.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509SubjectAlternativeNameExtension(ReadOnlySpan<byte> rawData, bool critical = false) : this(FromRawData(_oid, rawData, critical))
    {
    }

    private X509SubjectAlternativeNameExtension(X509Extension source) : base(source) =>
        Names = Read(static reader => reader.ReadGeneralNames());

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509SubjectAlternativeNameExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509SubjectAlternativeNameExtension(e));

    /// <summary>
    /// Gets the names.
    /// </summary>
    public IReadOnlyList<X509GeneralName> Names { get => Checked(field); }

    /// <summary>
    /// Returns the DNS names in <see cref="Names"/>.
    /// </summary>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public IEnumerable<string> EnumerateDnsNames() =>
        Names.Where(static name => name.Type == X509GeneralNameType.DnsName).Select(static name => name.Text!);

    /// <summary>
    /// Returns the IP addresses in <see cref="Names"/>.
    /// </summary>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public IEnumerable<IPAddress> EnumerateIPAddresses() =>
        Names.Where(static name => name.Type == X509GeneralNameType.IPAddress).Select(static name => name.IPAddress!);
}

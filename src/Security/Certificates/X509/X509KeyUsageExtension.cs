// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Restricts what the key of a certificate is used for (RFC 5280 §4.2.1.3). It is critical.
/// </summary>
public sealed class X509KeyUsageExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.15";

    private const X509KeyUsageFlags All = (X509KeyUsageFlags)0xFF | X509KeyUsageFlags.DecipherOnly;

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="keyUsages">The allowed uses.</param>
    /// <param name="critical">Whether the extension is critical, as RFC 5280 recommends.</param>
    /// <exception cref="ArgumentException"><paramref name="keyUsages"/> has no or an unknown flag.</exception>
    public X509KeyUsageExtension(X509KeyUsageFlags keyUsages, bool critical = true)
        : this(Create(_oid, critical, writer => Write(writer, keyUsages)))
    {
    }

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="encodedKeyUsage">The DER encoding of the value. Its OID can be <c>null</c>.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="ArgumentNullException"><paramref name="encodedKeyUsage"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="encodedKeyUsage"/> has another OID.</exception>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509KeyUsageExtension(AsnEncodedData encodedKeyUsage, bool critical)
        : this(FromEncodedData(_oid, encodedKeyUsage, critical, nameof(encodedKeyUsage)))
    {
    }

    private X509KeyUsageExtension(X509Extension source) : base(source) =>
        KeyUsages = Read(static reader => (X509KeyUsageFlags)ReverseBits((uint)reader.ReadNamedBitListValue<NamedBits>()));

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509KeyUsageExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509KeyUsageExtension(e));

    /// <summary>
    /// Gets the allowed uses.
    /// </summary>
    public X509KeyUsageFlags KeyUsages { get => Checked(field); }

    private static void Write(AsnWriter writer, X509KeyUsageFlags keyUsages)
    {
        if (keyUsages == X509KeyUsageFlags.None || (keyUsages & ~All) != 0)
            throw new ArgumentException("The key usage has no or an unknown flag.", nameof(keyUsages));

        writer.WriteNamedBitList((NamedBits)ReverseBits((uint)keyUsages));
    }

    // Named bit 0 is the highest bit of the first encoded byte, which is also its value in the flags.
    private static uint ReverseBits(uint value)
    {
        value = ((value >> 1) & 0x55555555) | ((value & 0x55555555) << 1);
        value = ((value >> 2) & 0x33333333) | ((value & 0x33333333) << 2);
        return ((value >> 4) & 0x0F0F0F0F) | ((value & 0x0F0F0F0F) << 4);
    }

    [Flags]
    private enum NamedBits : uint
    {
        None = 0
    }
}

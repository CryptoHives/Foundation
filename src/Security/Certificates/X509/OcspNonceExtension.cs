// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;
using System.Security.Cryptography;
using RandomNumberGenerator = CryptoHives.Foundation.Security.Cryptography.Rng.RandomNumberGenerator;

/// <summary>
/// Binds an OCSP response to a request (RFC 9654).
/// </summary>
public sealed class OcspNonceExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.48.1.2";

    private const int DefaultLength = 32;
    private const int MaxLength = 128;

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension with 32 random bytes.
    /// </summary>
    public OcspNonceExtension() : this(CreateNonce())
    {
    }

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="nonce">The nonce. A response repeats the one of the request.</param>
    /// <exception cref="ArgumentException"><paramref name="nonce"/> does not have 1 to 128 bytes.</exception>
    public OcspNonceExtension(ReadOnlySpan<byte> nonce) : this(Encode(nonce))
    {
    }

    private OcspNonceExtension(X509Extension source) : base(source) => Nonce = Read(static reader => {
        ReadOnlyMemory<byte> nonce = reader.ReadOctets();
        return nonce.Length is 0 or > MaxLength ? throw new AsnContentException("The length of the nonce is invalid.") : nonce;
    });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static OcspNonceExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new OcspNonceExtension(e));

    /// <summary>
    /// Gets the nonce.
    /// </summary>
    public ReadOnlyMemory<byte> Nonce { get => Checked(field); }

    private static ReadOnlySpan<byte> CreateNonce()
    {
        byte[] nonce = new byte[DefaultLength];
        RandomNumberGenerator.Fill(nonce);
        return nonce;
    }

    private static X509Extension Encode(ReadOnlySpan<byte> nonce)
    {
        if (nonce.Length is 0 or > MaxLength) throw new ArgumentException("The nonce must have 1 to 128 bytes.", nameof(nonce));

        byte[] value = nonce.ToArray();
        return Create(_oid, critical: false, writer => writer.WriteOctetString(value));
    }
}

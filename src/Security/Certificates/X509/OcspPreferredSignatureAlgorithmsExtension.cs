// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Lists the algorithms with which an OCSP responder should sign its response (RFC 6960 §4.4.7).
/// </summary>
public sealed class OcspPreferredSignatureAlgorithmsExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.48.1.8";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="algorithms">The algorithms, with the most preferred one first.</param>
    /// <exception cref="ArgumentNullException"><paramref name="algorithms"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="algorithms"/> is empty.</exception>
    public OcspPreferredSignatureAlgorithmsExtension(IEnumerable<CertificateSignatureAlgorithm> algorithms)
        : this(Create(_oid, critical: false, writer => writer.WriteList(algorithms, nameof(algorithms), static (w, algorithm) => {
            using (w.PushSequence())
            {
                w.WriteEncodedValue(algorithm.EncodedAlgorithmIdentifier.Span);
            }
        })))
    {
    }

    private OcspPreferredSignatureAlgorithmsExtension(X509Extension source) : base(source) =>
        Algorithms = Read(static reader => reader.ReadList(static r => {
            AsnReader entry = r.ReadSequence();
            entry.ReadAlgorithmIdentifier(out ReadOnlyMemory<byte> algorithm);
            if (entry.HasData) entry.ReadSequence();
            entry.ThrowIfNotEmpty();
            return CertificateSignatureAlgorithm.Decode(algorithm.Span);
        }));

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static OcspPreferredSignatureAlgorithmsExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new OcspPreferredSignatureAlgorithmsExtension(e));

    /// <summary>
    /// Gets the algorithms, with the most preferred one first.
    /// </summary>
    public IReadOnlyList<CertificateSignatureAlgorithm> Algorithms { get => Checked(field); }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Lists TLS extensions that a server with this certificate supports (RFC 7633). With <see cref="StatusRequest"/> it is known as
/// "must staple".
/// </summary>
public sealed class X509TlsFeatureExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "1.3.6.1.5.5.7.1.24";

    /// <summary>Number of the TLS extension with which a client asks for an OCSP response.</summary>
    public const int StatusRequest = 5;

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="features">The numbers of the TLS extensions.</param>
    /// <exception cref="ArgumentNullException"><paramref name="features"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="features"/> is empty or has a number that is not from 0 to 65535.</exception>
    public X509TlsFeatureExtension(IEnumerable<int> features) : this(Create(_oid, critical: false, writer => Write(writer, features)))
    {
    }

    private X509TlsFeatureExtension(X509Extension source) : base(source) =>
        Features = Read(static reader => reader.ReadList(static r => {
            int feature = r.ReadNonNegativeInt32();
            return feature <= ushort.MaxValue ? feature : throw new AsnContentException("The number of the TLS extension is out of range.");
        }));

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509TlsFeatureExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509TlsFeatureExtension(e));

    /// <summary>
    /// Gets the numbers of the TLS extensions.
    /// </summary>
    public IReadOnlyList<int> Features { get => Checked(field); }

    private static void Write(AsnWriter writer, IEnumerable<int> features) =>
        writer.WriteList(features, nameof(features), static (w, feature) => {
            if (feature is < 0 or > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(features), "The number of a TLS extension is from 0 to 65535.");

            w.WriteInteger(feature);
        });
}

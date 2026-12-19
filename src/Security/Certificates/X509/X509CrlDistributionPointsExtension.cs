// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// Tells where to get the CRLs for a certificate (RFC 5280 §4.2.1.13).
/// </summary>
public sealed class X509CrlDistributionPointsExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.31";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="distributionPoints">The places of the CRLs.</param>
    /// <exception cref="ArgumentNullException"><paramref name="distributionPoints"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="distributionPoints"/> is empty.</exception>
    public X509CrlDistributionPointsExtension(IEnumerable<X509DistributionPoint> distributionPoints)
        : this(Create(_oid, critical: false, writer =>
            writer.WriteList(distributionPoints, nameof(distributionPoints), static (w, point) => point.WriteTo(w))))
    {
    }

    private X509CrlDistributionPointsExtension(X509Extension source) : base(source) =>
        DistributionPoints = Read(static reader => reader.ReadList(X509DistributionPoint.Read));

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509CrlDistributionPointsExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509CrlDistributionPointsExtension(e));

    /// <summary>
    /// Gets the places of the CRLs.
    /// </summary>
    public IReadOnlyList<X509DistributionPoint> DistributionPoints { get => Checked(field); }
}

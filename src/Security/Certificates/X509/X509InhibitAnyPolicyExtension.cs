// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Security.Cryptography;

/// <summary>
/// Ends the use of the policy that stands for any policy below a CA (RFC 5280 §4.2.1.14). It is critical and only for CAs.
/// </summary>
public sealed class X509InhibitAnyPolicyExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.54";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="skipCertificates">The number of certificates below the CA that can still use the policy.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="skipCertificates"/> is negative.</exception>
    public X509InhibitAnyPolicyExtension(int skipCertificates) : this(Create(_oid, critical: true, writer => {
        if (skipCertificates < 0) throw new ArgumentOutOfRangeException(nameof(skipCertificates));
        writer.WriteInteger(skipCertificates);
    }))
    {
    }

    private X509InhibitAnyPolicyExtension(X509Extension source) : base(source) => SkipCertificates = Read(static reader => reader.ReadNonNegativeInt32());

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509InhibitAnyPolicyExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509InhibitAnyPolicyExtension(e));

    /// <summary>
    /// Gets the number of certificates below the CA that can still use the policy.
    /// </summary>
    public int SkipCertificates { get => Checked(field); }
}

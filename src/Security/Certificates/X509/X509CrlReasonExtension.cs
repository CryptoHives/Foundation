// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Tells why a certificate was revoked (RFC 5280 §5.3.1).
/// </summary>
public sealed class X509CrlReasonExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.21";

    private const int UnusedReason = 7;

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="reason">The reason.</param>
    /// <exception cref="ArgumentException"><paramref name="reason"/> is unknown or <see cref="X509RevocationReason.Unspecified"/>, for which
    /// the extension is left out.</exception>
    public X509CrlReasonExtension(X509RevocationReason reason) : this(Create(_oid, critical: false, writer => {
        if (reason == X509RevocationReason.Unspecified || !IsKnown(reason))
            throw new ArgumentException("The reason is unknown or unspecified.", nameof(reason));

        writer.WriteEnumeratedValue(reason);
    }))
    {
    }

    private X509CrlReasonExtension(X509Extension source) : base(source) => Reason = Read(static reader => {
        X509RevocationReason reason = reader.ReadEnumeratedValue<X509RevocationReason>();
        return IsKnown(reason) ? reason : throw new AsnContentException("The reason is unknown.");
    });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509CrlReasonExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509CrlReasonExtension(e));

    /// <summary>
    /// Gets the reason.
    /// </summary>
    public X509RevocationReason Reason { get => Checked(field); }

    internal static bool IsKnown(X509RevocationReason reason) =>
        reason is >= X509RevocationReason.Unspecified and <= X509RevocationReason.WeakAlgorithmOrKey and not (X509RevocationReason)UnusedReason;
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Restricts the policies of certificates below a CA (RFC 5280 §4.2.1.11). It is critical and only for CAs.
/// </summary>
public sealed class X509PolicyConstraintsExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.36";

    private static readonly Asn1Tag _requireTag = X509DerEncoding.ContextTag(0);
    private static readonly Asn1Tag _inhibitTag = X509DerEncoding.ContextTag(1);
    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="requireExplicitPolicy">The number of certificates after which all need an acceptable policy, or
    /// <c>null</c>.</param>
    /// <param name="inhibitPolicyMapping">The number of certificates after which policies cannot be mapped, or <c>null</c>.</param>
    /// <exception cref="ArgumentException">Both numbers are <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A number is negative.</exception>
    public X509PolicyConstraintsExtension(int? requireExplicitPolicy, int? inhibitPolicyMapping)
        : this(Create(_oid, critical: true, writer => Write(writer, requireExplicitPolicy, inhibitPolicyMapping)))
    {
    }

    private X509PolicyConstraintsExtension(X509Extension source) : base(source) =>
        (RequireExplicitPolicy, InhibitPolicyMapping) = ReadSequence(static reader => {
            int? requireExplicitPolicy = reader.IsNext(_requireTag) ? reader.ReadNonNegativeInt32(_requireTag) : null;
            int? inhibitPolicyMapping = reader.IsNext(_inhibitTag) ? reader.ReadNonNegativeInt32(_inhibitTag) : null;
            return requireExplicitPolicy is null && inhibitPolicyMapping is null
                ? throw new AsnContentException("The policy constraints are empty.")
                : (requireExplicitPolicy, inhibitPolicyMapping);
        });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509PolicyConstraintsExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509PolicyConstraintsExtension(e));

    /// <summary>
    /// Gets the number of certificates after which all need an acceptable policy, or <c>null</c>.
    /// </summary>
    public int? RequireExplicitPolicy { get => Checked(field); }

    /// <summary>
    /// Gets the number of certificates after which policies cannot be mapped, or <c>null</c>.
    /// </summary>
    public int? InhibitPolicyMapping { get => Checked(field); }

    private static void Write(AsnWriter writer, int? requireExplicitPolicy, int? inhibitPolicyMapping)
    {
        if (requireExplicitPolicy is null && inhibitPolicyMapping is null) throw new ArgumentException("The policy constraints are empty.");
        if (requireExplicitPolicy < 0) throw new ArgumentOutOfRangeException(nameof(requireExplicitPolicy));
        if (inhibitPolicyMapping < 0) throw new ArgumentOutOfRangeException(nameof(inhibitPolicyMapping));

        using (writer.PushSequence())
        {
            if (requireExplicitPolicy is not null) writer.WriteInteger(requireExplicitPolicy.Value, _requireTag);
            if (inhibitPolicyMapping is not null) writer.WriteInteger(inhibitPolicyMapping.Value, _inhibitTag);
        }
    }
}

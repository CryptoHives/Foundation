// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Lists the policies under which a certificate was issued (RFC 5280 §4.2.1.4).
/// </summary>
public sealed class X509CertificatePoliciesExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.32";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="policies">The policies.</param>
    /// <param name="critical">Whether a verifier must know the extension.</param>
    /// <exception cref="ArgumentNullException"><paramref name="policies"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="policies"/> is empty or has a policy twice.</exception>
    public X509CertificatePoliciesExtension(IEnumerable<X509PolicyInformation> policies, bool critical = false)
        : this(Create(_oid, critical, writer => Write(writer, policies)))
    {
    }

    private X509CertificatePoliciesExtension(X509Extension source) : base(source) => Policies = Read(static reader => {
        IReadOnlyList<X509PolicyInformation> policies = reader.ReadList(X509PolicyInformation.Read);
        var seen = new HashSet<string>();
        foreach (X509PolicyInformation policy in policies)
        {
            if (!seen.Add(policy.Oid)) throw new AsnContentException("A policy occurs twice.");
        }

        return policies;
    });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509CertificatePoliciesExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509CertificatePoliciesExtension(e));

    /// <summary>
    /// Gets the policies.
    /// </summary>
    public IReadOnlyList<X509PolicyInformation> Policies { get => Checked(field); }

    private static void Write(AsnWriter writer, IEnumerable<X509PolicyInformation> policies)
    {
        var seen = new HashSet<string>();
        writer.WriteList(policies, nameof(policies), (w, policy) => {
            if (!seen.Add(policy.Oid)) throw new ArgumentException("A policy occurs twice.", nameof(policies));
            policy.WriteTo(w);
        });
    }
}

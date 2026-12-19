// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;

/// <summary>
/// A policy in a <see cref="X509CertificatePoliciesExtension"/>.
/// </summary>
public sealed class X509PolicyInformation
{
    /// <summary>OID of the policy that stands for any policy.</summary>
    public const string OidAnyPolicy = "2.5.29.32.0";

    /// <summary>
    /// Creates a policy.
    /// </summary>
    /// <param name="oid">The dotted-decimal OID of the policy.</param>
    /// <param name="qualifiers">Further information about the policy.</param>
    /// <exception cref="ArgumentNullException">A parameter or one of the qualifiers is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oid"/> is not an object identifier.</exception>
    public X509PolicyInformation(string oid, params X509PolicyQualifier[] qualifiers)
    {
        if (oid is null) throw new ArgumentNullException(nameof(oid));
        if (qualifiers is null || Array.IndexOf(qualifiers, null) >= 0) throw new ArgumentNullException(nameof(qualifiers));

        Oid = ObjectIdentifier.FromString(oid).ToString();
        Qualifiers = Array.AsReadOnly((X509PolicyQualifier[])qualifiers.Clone());
    }

    private X509PolicyInformation(string oid, IReadOnlyList<X509PolicyQualifier> qualifiers)
    {
        Oid = oid;
        Qualifiers = qualifiers;
    }

    /// <summary>
    /// Gets the dotted-decimal OID of the policy.
    /// </summary>
    public string Oid { get; }

    /// <summary>
    /// Gets further information about the policy.
    /// </summary>
    public IReadOnlyList<X509PolicyQualifier> Qualifiers { get; }

    internal static X509PolicyInformation Read(AsnReader reader)
    {
        AsnReader sequence = reader.ReadSequence();
        string oid = ObjectIdentifier.Read(sequence).ToString();
        IReadOnlyList<X509PolicyQualifier> qualifiers = sequence.HasData ? sequence.ReadList(X509PolicyQualifier.Read) : [];
        sequence.ThrowIfNotEmpty();
        return new X509PolicyInformation(oid, qualifiers);
    }

    internal void WriteTo(AsnWriter writer)
    {
        using (writer.PushSequence())
        {
            writer.WriteOid(Oid);
            if (Qualifiers.Count > 0) writer.WriteList(Qualifiers, nameof(Qualifiers), static (w, qualifier) => qualifier.WriteTo(w));
        }
    }
}

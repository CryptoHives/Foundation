// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;

/// <summary>
/// A policy of the issuer and one of the subject that the issuer regards as equal.
/// </summary>
public sealed class X509PolicyMapping
{
    /// <summary>
    /// Creates a mapping.
    /// </summary>
    /// <param name="issuerPolicy">The dotted-decimal OID of the issuer's policy.</param>
    /// <param name="subjectPolicy">The dotted-decimal OID of the subject's policy.</param>
    /// <exception cref="ArgumentNullException">A parameter is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">A parameter is not an object identifier or is
    /// <see cref="X509PolicyInformation.OidAnyPolicy"/>.</exception>
    public X509PolicyMapping(string issuerPolicy, string subjectPolicy)
    {
        if (issuerPolicy is null) throw new ArgumentNullException(nameof(issuerPolicy));
        if (subjectPolicy is null) throw new ArgumentNullException(nameof(subjectPolicy));

        IssuerPolicy = ObjectIdentifier.FromString(issuerPolicy).ToString();
        SubjectPolicy = ObjectIdentifier.FromString(subjectPolicy).ToString();
        if (HasAnyPolicy) throw new ArgumentException("The policy that stands for any policy cannot be mapped.");
    }

    private X509PolicyMapping(AsnReader reader)
    {
        IssuerPolicy = ObjectIdentifier.Read(reader).ToString();
        SubjectPolicy = ObjectIdentifier.Read(reader).ToString();
        reader.ThrowIfNotEmpty();
        if (HasAnyPolicy) throw new AsnContentException("The policy that stands for any policy cannot be mapped.");
    }

    /// <summary>
    /// Gets the dotted-decimal OID of the issuer's policy.
    /// </summary>
    public string IssuerPolicy { get; }

    /// <summary>
    /// Gets the dotted-decimal OID of the subject's policy.
    /// </summary>
    public string SubjectPolicy { get; }

    private bool HasAnyPolicy => IssuerPolicy == X509PolicyInformation.OidAnyPolicy || SubjectPolicy == X509PolicyInformation.OidAnyPolicy;

    internal static X509PolicyMapping Read(AsnReader reader) => new(reader.ReadSequence());

    internal void WriteTo(AsnWriter writer)
    {
        using (writer.PushSequence())
        {
            writer.WriteOid(IssuerPolicy);
            writer.WriteOid(SubjectPolicy);
        }
    }
}

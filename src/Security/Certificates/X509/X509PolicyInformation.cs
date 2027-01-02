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

    /// <summary>OID of the CA/Browser Forum for a TLS certificate with a validated domain.</summary>
    public const string OidDomainValidated = "2.23.140.1.2.1";

    /// <summary>OID of the CA/Browser Forum for a TLS certificate with a validated organization.</summary>
    public const string OidOrganizationValidated = "2.23.140.1.2.2";

    /// <summary>OID of the CA/Browser Forum for a TLS certificate with a validated person.</summary>
    public const string OidIndividualValidated = "2.23.140.1.2.3";

    /// <summary>OID of the CA/Browser Forum for a TLS certificate with extended validation.</summary>
    public const string OidExtendedValidation = "2.23.140.1.1";

    /// <summary>OID of the CA/Browser Forum for a code signing certificate.</summary>
    public const string OidCodeSigning = "2.23.140.1.4.1";

    /// <summary>OID of the CA/Browser Forum for a code signing certificate with extended validation.</summary>
    public const string OidExtendedValidationCodeSigning = "2.23.140.1.3";

    /// <summary>OID of the CA/Browser Forum for the certificate of a time stamping authority.</summary>
    public const string OidTimeStamping = "2.23.140.1.4.2";

    /// <summary>OID of the CA/Browser Forum for an e-mail certificate with a validated mailbox, multipurpose profile.</summary>
    public const string OidEmailMailboxValidatedMultipurpose = "2.23.140.1.5.1.2";

    /// <summary>OID of the CA/Browser Forum for an e-mail certificate with a validated mailbox, strict profile.</summary>
    public const string OidEmailMailboxValidatedStrict = "2.23.140.1.5.1.3";

    /// <summary>OID of the CA/Browser Forum for an e-mail certificate with a validated organization, multipurpose profile.</summary>
    public const string OidEmailOrganizationValidatedMultipurpose = "2.23.140.1.5.2.2";

    /// <summary>OID of the CA/Browser Forum for an e-mail certificate with a validated organization, strict profile.</summary>
    public const string OidEmailOrganizationValidatedStrict = "2.23.140.1.5.2.3";

    /// <summary>OID of the CA/Browser Forum for an e-mail certificate with a validated person in a validated organization, multipurpose profile.</summary>
    public const string OidEmailSponsorValidatedMultipurpose = "2.23.140.1.5.3.2";

    /// <summary>OID of the CA/Browser Forum for an e-mail certificate with a validated person in a validated organization, strict profile.</summary>
    public const string OidEmailSponsorValidatedStrict = "2.23.140.1.5.3.3";

    /// <summary>OID of the CA/Browser Forum for an e-mail certificate with a validated person, multipurpose profile.</summary>
    public const string OidEmailIndividualValidatedMultipurpose = "2.23.140.1.5.4.2";

    /// <summary>OID of the CA/Browser Forum for an e-mail certificate with a validated person, strict profile.</summary>
    public const string OidEmailIndividualValidatedStrict = "2.23.140.1.5.4.3";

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

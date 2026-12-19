// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

/// <summary>
/// The rules for the extensions of a certificate that is being built. They bind the issuer, not a reader.
/// </summary>
internal static class CertificateExtensionRules
{
    /// <summary>
    /// Converts an extension to the type for its OID.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <exception cref="ArgumentNullException">The extension is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension is malformed.</exception>
    public static X509Extension DecodeArgument(X509Extension extension)
    {
        if (extension is null) throw new ArgumentNullException(nameof(extension));

        try
        {
            return X509ExtensionType.Decode(extension);
        }
        catch (CryptographicException e)
        {
            throw new ArgumentException(e.Message, nameof(extension), e);
        }
    }

    /// <summary>
    /// Checks an extension on its own.
    /// </summary>
    /// <param name="extension">The extension, with its own type if it is known.</param>
    /// <exception cref="ArgumentException">The extension cannot be in a certificate, or its criticality is wrong.</exception>
    public static void CheckArgument(X509Extension extension)
    {
        bool isForCertificates = extension switch {
            X509CrlNumberExtension or X509DeltaCrlIndicatorExtension or X509IssuingDistributionPointExtension or X509CrlReasonExtension
                or X509InvalidityDateExtension or X509CertificateIssuerExtension => false,
            OcspNonceExtension or OcspCrlReferencesExtension or OcspAcceptableResponsesExtension or OcspArchiveCutoffExtension
                or OcspServiceLocatorExtension or OcspPreferredSignatureAlgorithmsExtension or OcspExtendedRevokedExtension => false,
            X509SignedCertificateTimestampsExtension => extension.OidValue == X509SignedCertificateTimestampsExtension.ExtensionOid,
            _ => true
        };
        if (!isForCertificates) throw new ArgumentException($"The extension {extension.OidValue} is not for certificates.", nameof(extension));

        bool? critical = extension switch {
            X509BasicConstraintsExtension { CertificateAuthority: true } => true,
            X509NameConstraintsExtension or X509PolicyConstraintsExtension or X509InhibitAnyPolicyExtension or X509PrecertificatePoisonExtension => true,
            X509AuthorityKeyIdentifierExtension or X509SubjectKeyIdentifierExtension or X509FreshestCrlExtension
                or X509AuthorityInformationAccessExtension or X509SubjectInformationAccessExtension or X509NoRevocationAvailableExtension => false,
            _ => null
        };
        CheckCritical(extension, critical);
    }

    /// <summary>
    /// Checks whether an extension is critical as required.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="critical">Whether it must be critical, or <c>null</c> if both are allowed.</param>
    /// <exception cref="ArgumentException">The criticality is wrong.</exception>
    public static void CheckCritical(X509Extension extension, bool? critical)
    {
        if (critical is not null && critical != extension.Critical)
            throw new ArgumentException($"The extension {extension.OidValue} must {(critical.Value ? "" : "not ")}be critical.", nameof(extension));
    }

    /// <summary>
    /// Checks that no extension occurs twice.
    /// </summary>
    /// <param name="extensions">The extensions.</param>
    /// <exception cref="InvalidOperationException">An extension occurs twice.</exception>
    public static void CheckUnique(IReadOnlyList<X509Extension> extensions)
    {
        var oids = new HashSet<ObjectIdentifier>();
        foreach (X509Extension extension in extensions)
        {
            Require(oids.Add(extension.EncodedOid), $"The extension {extension.OidValue} is set twice.");
        }
    }

    /// <summary>
    /// Checks all extensions together.
    /// </summary>
    /// <param name="extensions">The extensions.</param>
    /// <param name="subject">The subject of the certificate.</param>
    /// <param name="key">The key of the certificate.</param>
    /// <param name="isAuthority">Whether the certificate is meant for a CA.</param>
    /// <param name="issuer">The certificate of the CA, or <c>null</c> if the certificate is signed with its own key.</param>
    /// <exception cref="InvalidOperationException">A rule is violated.</exception>
    public static void Check(List<X509Extension> extensions, X509Name subject, CertificatePublicKey key, bool isAuthority, X509Certificate? issuer)
    {
        CheckUnique(extensions);
        CheckRole(extensions, isAuthority);
        CheckSubject(extensions, subject, isAuthority);
        CheckKey(Find<X509KeyUsageExtension>(extensions)!.KeyUsages, key, isAuthority, isSelfSigned: issuer is null);
        CheckPurposes(extensions);
        CheckRevocation(extensions, issuer?.Subject ?? subject);
        if (issuer is not null) CheckIssuer(extensions, issuer);
    }

    /// <summary>
    /// Checks the names that a kind of certificate needs.
    /// </summary>
    /// <param name="profile">The kind of certificate.</param>
    /// <param name="subject">The subject of the certificate.</param>
    /// <param name="names">The alternative names.</param>
    /// <exception cref="InvalidOperationException">A rule is violated.</exception>
    public static void CheckProfile(CertificateProfile profile, X509Name subject, IReadOnlyList<X509GeneralName> names)
    {
        switch (profile)
        {
            case CertificateProfile.OpcUaApplication:
                RequireAttribute(X509Name.OidCN, "a common name");
                RequireAttribute(X509Name.OidO, "an organization");
                RequireSingleUri();
                break;

            case CertificateProfile.OpcUaAuthority:
                RequireAttribute(X509Name.OidCN, "a common name");
                break;

            case CertificateProfile.SpiffeWorkload:
                RequireSingleUri();
                break;

            case CertificateProfile.DeviceIdentity:
                RequireAttribute(X509Name.OidSerialNumber, "the serial number of the device");
                break;
        }

        void RequireAttribute(string oid, string name) => Require(
            subject.RelativeNames.Any(attributes => attributes.Any(attribute => attribute.Oid == oid)),
            $"The subject needs {name} for this kind of certificate.");

        void RequireSingleUri() => Require(
            names.Count(name => name.Type == X509GeneralNameType.Uri) == 1,
            "The URI that identifies the application must be the only URI.");
    }

    /// <summary>
    /// Gets an extension of the issuer.
    /// </summary>
    /// <param name="issuer">The certificate of the CA.</param>
    /// <exception cref="InvalidOperationException">The extension is malformed.</exception>
    public static T? Get<T>(X509Certificate issuer) where T : X509Extension
    {
        try
        {
            return issuer.Extensions.Get<T>();
        }
        catch (CryptographicException e)
        {
            throw new InvalidOperationException($"The certificate of the issuer cannot be used. {e.Message}", e);
        }
    }

    /// <summary>
    /// Creates the authority key identifier for what an issuer signs.
    /// </summary>
    /// <param name="issuer">The certificate of the issuer.</param>
    /// <exception cref="InvalidOperationException">The subject key identifier of the issuer is malformed.</exception>
    public static X509AuthorityKeyIdentifierExtension CreateAuthorityKeyIdentifier(X509Certificate issuer) =>
        X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier(
            Get<X509SubjectKeyIdentifierExtension>(issuer) ?? new X509SubjectKeyIdentifierExtension(issuer.PublicKey));

    /// <summary>
    /// Checks that an issuer has a name and its key usage allows signing.
    /// </summary>
    /// <param name="issuer">The certificate of the issuer.</param>
    /// <param name="usage">The required key usage.</param>
    /// <exception cref="InvalidOperationException">The issuer cannot sign.</exception>
    public static void CheckIssuerUsage(X509Certificate issuer, X509KeyUsageFlags usage)
    {
        Require(issuer.Subject.RelativeNames.Count > 0, "The issuer has no subject.");
        CheckSignerUsage(issuer, usage);
    }

    /// <summary>
    /// Checks that the key usage of a certificate allows signing.
    /// </summary>
    /// <param name="signer">The certificate of the signer.</param>
    /// <param name="usage">The key usages, of which one is required.</param>
    /// <exception cref="InvalidOperationException">The certificate cannot sign.</exception>
    public static void CheckSignerUsage(X509Certificate signer, X509KeyUsageFlags usage) => Require(
        Get<X509KeyUsageExtension>(signer) is not { } extension || (extension.KeyUsages & usage) != 0,
        $"The key usage of the signer does not have {usage}.");

    /// <summary>
    /// Finds an extension by its type.
    /// </summary>
    /// <param name="extensions">The extensions.</param>
    public static T? Find<T>(IReadOnlyList<X509Extension> extensions) where T : X509Extension => extensions.OfType<T>().FirstOrDefault();

    /// <summary>
    /// Throws if a rule is violated.
    /// </summary>
    /// <param name="condition">Whether the rule is met.</param>
    /// <param name="message">The message.</param>
    /// <exception cref="InvalidOperationException">The rule is violated.</exception>
    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void CheckSubject(List<X509Extension> extensions, X509Name subject, bool isAuthority)
    {
        if (subject.RelativeNames.Count > 0) return;

        Require(!isAuthority, "A CA needs a subject.");
        Require(
            Find<X509SubjectAlternativeNameExtension>(extensions) is { Critical: true },
            "A certificate without a subject needs a critical subject alternative name.");
    }

    private static void CheckKey(X509KeyUsageFlags usage, CertificatePublicKey key, bool isAuthority, bool isSelfSigned)
    {
        bool signsCertificates = (usage & X509KeyUsageFlags.KeyCertSign) != 0;
        Require(!isAuthority || key.CanVerify, $"A CA cannot have an {key.Algorithm} key, which does not sign.");
        Require(!isAuthority || signsCertificates, "The key usage of a CA needs keyCertSign.");

        // OPC UA requires keyCertSign in self-signed certificates of applications (OPC 10000-6 section 6.2.2).
        Require(isAuthority || isSelfSigned || !signsCertificates, "The key usage keyCertSign is only for a CA.");
        Require(
            KeyUsageRules.Fits(key.Algorithm, usage, isAuthority || isSelfSigned),
            $"The key usage {usage} does not fit the {key.Algorithm} key.");
    }

    private static void CheckRole(List<X509Extension> extensions, bool isAuthority)
    {
        foreach (X509Extension extension in extensions)
        {
            bool isAllowed = extension switch {
                X509BasicConstraintsExtension { CertificateAuthority: true } or X509NameConstraintsExtension or X509PolicyMappingsExtension
                    or X509PolicyConstraintsExtension or X509InhibitAnyPolicyExtension => isAuthority,
                X509NoRevocationAvailableExtension => !isAuthority,
                _ => true
            };
            Require(isAllowed, $"The extension {extension.OidValue} is only for {(isAuthority ? "end entities" : "a CA")}.");
        }
    }

    private static void CheckPurposes(List<X509Extension> extensions)
    {
        X509EnhancedKeyUsageExtension? purposes = Find<X509EnhancedKeyUsageExtension>(extensions);
        Require(
            purposes is not { Critical: true } || !purposes.Purposes.Contains(X509EnhancedKeyUsageExtension.OidAnyExtendedKeyUsage),
            "The extended key usage must not be critical if it allows any purpose.");
        Require(
            Find<X509OcspNoCheckExtension>(extensions) is null ||
                purposes?.Purposes.Contains(X509EnhancedKeyUsageExtension.OidOcspSigning) == true,
            "The OCSP no check extension needs the extended key usage for OCSP signing.");
    }

    private static void CheckRevocation(List<X509Extension> extensions, X509Name issuer)
    {
        X509CrlDistributionPointsExtension? points = Find<X509CrlDistributionPointsExtension>(extensions);
        X509GeneralName issuerName = X509GeneralName.FromDirectoryName(issuer);
        Require(
            points?.DistributionPoints.Any(point => point.CrlIssuer.Contains(issuerName)) != true,
            "A distribution point must not name the issuer of the certificate as the issuer of the CRL.");

        if (Find<X509NoRevocationAvailableExtension>(extensions) is null) return;

        X509AuthorityInformationAccessExtension? access = Find<X509AuthorityInformationAccessExtension>(extensions);
        Require(
            points is null
                && Find<X509FreshestCrlExtension>(extensions) is null
                && access?.Descriptions.Any(description => description.Method == X509AccessDescription.OidOcsp) != true,
            "A certificate without revocation information must not have the address of a CRL or OCSP service.");
    }

    private static void CheckIssuer(List<X509Extension> extensions, X509Certificate issuer)
    {
        X509BasicConstraintsExtension? issuerConstraints = Get<X509BasicConstraintsExtension>(issuer);
        Require(issuerConstraints is { CertificateAuthority: true }, "The issuer is not a CA.");
        CheckIssuerUsage(issuer, X509KeyUsageFlags.KeyCertSign);

        if (Find<X509BasicConstraintsExtension>(extensions) is { CertificateAuthority: true } constraints && issuerConstraints!.HasPathLengthConstraint)
        {
            Require(
                issuerConstraints.PathLengthConstraint > 0
                    && (!constraints.HasPathLengthConstraint || constraints.PathLengthConstraint < issuerConstraints.PathLengthConstraint),
                "The path length of the issuer does not allow this CA.");
        }

        if (Get<X509TlsFeatureExtension>(issuer) is { } issuerFeatures)
        {
            IReadOnlyList<int> features = Find<X509TlsFeatureExtension>(extensions)?.Features ?? [];
            Require(issuerFeatures.Features.All(features.Contains), "The certificate needs all TLS features of the issuer.");
        }
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The rules for the extensions of a CRL and its entries.
/// </summary>
internal static class CrlExtensionRules
{
    /// <summary>
    /// Returns whether this library processes an extension of a CRL.
    /// </summary>
    /// <param name="extension">The extension.</param>
    public static bool IsProcessed(X509Extension extension) => extension is X509AuthorityKeyIdentifierExtension
        or X509CrlNumberExtension or X509DeltaCrlIndicatorExtension or X509IssuingDistributionPointExtension;

    /// <summary>
    /// Returns whether this library processes an extension of a CRL entry.
    /// </summary>
    /// <param name="extension">The extension.</param>
    public static bool IsProcessedInEntry(X509Extension extension) =>
        extension is X509CrlReasonExtension or X509InvalidityDateExtension or X509CertificateIssuerExtension;

    /// <summary>
    /// Checks an extension for a new CRL.
    /// </summary>
    /// <param name="extension">The extension, with its own type if it is known.</param>
    /// <exception cref="ArgumentException">The extension cannot be in a CRL, or its content or criticality is wrong.</exception>
    public static void CheckArgument(X509Extension extension)
    {
        if (!IsProcessed(extension)
            && extension is not X509IssuerAlternativeNameExtension and not X509FreshestCrlExtension and not X509AuthorityInformationAccessExtension)
        {
            CheckUnknown(extension, "CRLs");
            return;
        }

        bool? critical = extension switch {
            X509DeltaCrlIndicatorExtension or X509IssuingDistributionPointExtension => true,
            X509IssuerAlternativeNameExtension => null,
            _ => false
        };
        CertificateExtensionRules.CheckCritical(extension, critical);
        if (extension is X509IssuingDistributionPointExtension { Scope: X509CrlScope.AttributeCertificates })
            throw new ArgumentException("CRLs for attribute certificates are not supported.", nameof(extension));
        if (extension is X509AuthorityInformationAccessExtension access && access.Descriptions.Any(d => d.Method != X509AccessDescription.OidCaIssuers))
            throw new ArgumentException("The authority information access of a CRL only has addresses of certificates.", nameof(extension));
    }

    /// <summary>
    /// Checks the extensions for a new entry.
    /// </summary>
    /// <param name="extensions">The extensions.</param>
    /// <param name="name">The name of the parameter of the caller.</param>
    /// <exception cref="ArgumentException">An extension is malformed, occurs twice or cannot be in an entry.</exception>
    public static X509ExtensionCollection CheckEntryArgument(IEnumerable<X509Extension>? extensions, string name)
    {
        if (extensions is null) return X509ExtensionCollection.Empty;

        var result = new List<X509Extension>();
        foreach (X509Extension item in extensions)
        {
            X509Extension extension = CertificateExtensionRules.DecodeArgument(item);
            if (IsProcessedInEntry(extension))
            {
                CertificateExtensionRules.CheckCritical(extension, extension is X509CertificateIssuerExtension);
            }
            else
            {
                CheckUnknown(extension, "CRL entries");
            }

            if (result.Exists(e => e.EncodedOid.Equals(extension.EncodedOid)))
                throw new ArgumentException($"The extension {extension.OidValue} is set twice.", name);
            result.Add(extension);
        }

        return new X509ExtensionCollection(result);
    }

    private static void CheckUnknown(X509Extension extension, string target)
    {
        if (extension.GetType() != typeof(X509Extension))
            throw new ArgumentException($"The extension {extension.OidValue} is not for {target}.", nameof(extension));
    }
}

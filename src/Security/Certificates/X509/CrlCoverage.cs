// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

/// <summary>
/// Decides whether a CRL is about a certificate (RFC 5280 section 6.3.3 step b).
/// </summary>
internal static class CrlCoverage
{
    /// <summary>All reasons, without the bit that is not used.</summary>
    public const CrlReasons AllReasons = (CrlReasons)((int)CrlReasons.AaCompromise * 2 - 1) & ~CrlReasons.Unused;

    /// <summary>
    /// Returns whether a CRL covers a certificate.
    /// </summary>
    /// <param name="crl">The CRL.</param>
    /// <param name="issuingPoint">The issuing distribution point of the CRL.</param>
    /// <param name="certificate">The certificate.</param>
    /// <param name="reasons">The reasons for which the CRL would list the certificate.</param>
    public static bool Covers(X509Crl crl, X509IssuingDistributionPointExtension? issuingPoint, X509Certificate certificate, out CrlReasons reasons)
    {
        reasons = CrlReasons.None;
        List<X509DistributionPoint> points;
        try
        {
            if (issuingPoint is not null && !IsInScope(issuingPoint.Scope, certificate)) return false;

            points = GetPoints(crl, issuingPoint, certificate);
        }
        catch (CryptographicException)
        {
            return false;
        }

        foreach (X509DistributionPoint point in points) reasons |= point.Reasons ?? AllReasons;
        reasons &= (issuingPoint?.OnlySomeReasons ?? AllReasons) & AllReasons;
        return points.Count > 0;
    }

    /// <summary>
    /// Gets the names of all who may issue a CRL for a certificate.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    public static IEnumerable<X509Name> GetIssuers(X509Certificate certificate)
    {
        IEnumerable<X509Name> issuers = [certificate.Issuer];
        try
        {
            if (certificate.Extensions.Get<X509CrlDistributionPointsExtension>() is { } points)
                issuers = issuers.Concat(points.DistributionPoints.SelectMany(point => point.CrlIssuer).Select(name => name.DirectoryName).OfType<X509Name>());
        }
        catch (CryptographicException)
        {
            // No CRL covers such a certificate.
        }

        return issuers.Distinct();
    }

    private static List<X509DistributionPoint> GetPoints(
        X509Crl crl, X509IssuingDistributionPointExtension? issuingPoint, X509Certificate certificate)
    {
        bool isOwnIssuer = crl.Issuer.Equals(certificate.Issuer);
        X509GeneralName crlIssuer = X509GeneralName.FromDirectoryName(crl.Issuer);
        IEnumerable<X509DistributionPoint> points =
            certificate.Extensions.Get<X509CrlDistributionPointsExtension>()?.DistributionPoints ?? [];
        points = points.Where(point => point.CrlIssuer.Count == 0
            ? isOwnIssuer
            : issuingPoint is { IsIndirect: true } && point.CrlIssuer.Contains(crlIssuer));

        // The CRL of the issuer itself needs no distribution point in the certificate.
        if (isOwnIssuer) points = points.Concat([new X509DistributionPoint([crlIssuer])]);
        return points.Where(point => HasSameName(crl, issuingPoint, point)).ToList();
    }

    private static bool HasSameName(X509Crl crl, X509IssuingDistributionPointExtension? issuingPoint, X509DistributionPoint point)
    {
        if (issuingPoint is null || (issuingPoint.FullName.Count == 0 && issuingPoint.RelativeName.Count == 0)) return true;

        // A relative name is not allowed if the CRL has several issuers (RFC 5280 section 4.2.1.13).
        if (point.RelativeName.Count > 0 && point.CrlIssuer.Count > 1) return false;

        IReadOnlyList<X509GeneralName> pointNames = GetFullName(crl, point.FullName, point.RelativeName);
        return GetFullName(crl, issuingPoint.FullName, issuingPoint.RelativeName)
            .Intersect(pointNames.Count > 0 ? pointNames : point.CrlIssuer)
            .Any();
    }

    // Only points for the issuer of the CRL get here, so both kinds are relative to its name.
    private static IReadOnlyList<X509GeneralName> GetFullName(
        X509Crl crl, IReadOnlyList<X509GeneralName> fullName, IReadOnlyList<X509NameAttribute> relativeName) =>
        relativeName.Count == 0 ? fullName : [X509GeneralName.FromDirectoryName(crl.Issuer.Append(relativeName))];

    private static bool IsInScope(X509CrlScope scope, X509Certificate certificate)
    {
        if (scope == X509CrlScope.All) return true;
        if (certificate.Version < 3) return false;

        bool isAuthority = certificate.Extensions.Get<X509BasicConstraintsExtension>() is { CertificateAuthority: true };
        return scope == (isAuthority ? X509CrlScope.Authorities : X509CrlScope.EndEntities);
    }
}

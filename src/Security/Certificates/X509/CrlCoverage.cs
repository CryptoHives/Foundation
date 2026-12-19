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
    /// <summary>
    /// Returns whether a CRL covers a certificate.
    /// </summary>
    /// <param name="crl">The CRL.</param>
    /// <param name="issuingPoint">The issuing distribution point of the CRL.</param>
    /// <param name="certificate">The certificate.</param>
    /// <param name="isComplete">Whether the CRL covers all reasons for a revocation.</param>
    public static bool Covers(X509Crl crl, X509IssuingDistributionPointExtension? issuingPoint, X509Certificate certificate, out bool isComplete)
    {
        isComplete = false;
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

        isComplete = issuingPoint?.OnlySomeReasons is null && points.Any(point => point.Reasons is null);
        return points.Count > 0;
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
        return points.Where(point => HasSameName(issuingPoint, point)).ToList();
    }

    // Names relative to the issuer never match, so that the status stays unknown.
    private static bool HasSameName(X509IssuingDistributionPointExtension? issuingPoint, X509DistributionPoint point)
    {
        if (issuingPoint is null || (issuingPoint.FullName.Count == 0 && issuingPoint.RelativeName.Count == 0)) return true;

        bool hasName = point.FullName.Count > 0 || point.RelativeName.Count > 0;
        return issuingPoint.FullName.Intersect(hasName ? point.FullName : point.CrlIssuer).Any();
    }

    private static bool IsInScope(X509CrlScope scope, X509Certificate certificate)
    {
        if (scope == X509CrlScope.All) return true;
        if (certificate.Version < 3) return false;

        bool isAuthority = certificate.Extensions.Get<X509BasicConstraintsExtension>() is { CertificateAuthority: true };
        return scope == (isAuthority ? X509CrlScope.Authorities : X509CrlScope.EndEntities);
    }
}

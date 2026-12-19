// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Numerics;

/// <summary>
/// Creates CRLs (RFC 5280 section 5).
/// </summary>
/// <example>
/// <code>
/// X509Crl crl = X509CrlBuilder.WithNumber(42)
///     .ValidFor(days: 7)
///     .Revoke(certificate, DateTimeOffset.UtcNow, X509RevocationReason.Superseded)
///     .IssueFrom(issuer);
/// </code>
/// </example>
public static class X509CrlBuilder
{
    /// <summary>
    /// Starts a CRL.
    /// </summary>
    /// <param name="number">The number, which must be higher than the one of the previous CRL of the issuer.</param>
    /// <returns>The first stage, which sets the validity.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="number"/> is negative or has more than 20 bytes.</exception>
    public static ICrlValidityStage WithNumber(BigInteger number) => new CrlValidityStage(new X509CrlNumberExtension(number));
}

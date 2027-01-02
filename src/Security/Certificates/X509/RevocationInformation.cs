// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// What is known about the revocation of a certificate of a path.
/// </summary>
internal readonly struct RevocationInformation
{
    /// <summary>The certificate is not revoked.</summary>
    public static readonly RevocationInformation NotRevoked = new(CertificateRevocationState.NotRevoked, null, null);

    private RevocationInformation(CertificateRevocationState state, X509RevocationReason? reason, DateTimeOffset? date)
    {
        State = state;
        Reason = reason;
        Date = date;
    }

    /// <summary>Gets whether the certificate is revoked.</summary>
    public CertificateRevocationState State { get; }

    /// <summary>Gets the reason, or <c>null</c> if the certificate is not revoked.</summary>
    public X509RevocationReason? Reason { get; }

    /// <summary>Gets the date, or <c>null</c> if the certificate is not revoked.</summary>
    public DateTimeOffset? Date { get; }

    /// <summary>
    /// Creates the information about a revoked certificate.
    /// </summary>
    /// <param name="reason">The reason, or <c>null</c> if there is none.</param>
    /// <param name="date">The date.</param>
    public static RevocationInformation Revoked(X509RevocationReason? reason, DateTimeOffset? date) =>
        new(CertificateRevocationState.Revoked, reason ?? X509RevocationReason.Unspecified, date);
}

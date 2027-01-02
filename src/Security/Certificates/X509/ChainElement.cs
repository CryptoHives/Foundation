// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// A certificate of the path that <see cref="X509ChainValidator"/> has checked.
/// </summary>
public sealed class ChainElement
{
    internal ChainElement(X509Certificate certificate, ChainValidationStatus status, RevocationInformation revocation)
    {
        Certificate = certificate;
        Status = status;
        RevocationState = revocation.State;
        RevocationReason = revocation.Reason;
        RevocationDate = revocation.Date;
    }

    /// <summary>
    /// Gets the certificate.
    /// </summary>
    public X509Certificate Certificate { get; }

    /// <summary>
    /// Gets the problems of this certificate.
    /// </summary>
    public ChainValidationStatus Status { get; }

    /// <summary>
    /// Gets whether the certificate is revoked.
    /// </summary>
    /// <remarks>
    /// It is <see cref="CertificateRevocationState.Unknown"/> for the trust anchor, below a revoked CA, and if the options or the
    /// certificate say that there is no check.
    /// </remarks>
    public CertificateRevocationState RevocationState { get; }

    /// <summary>
    /// Gets the reason for the revocation, or <c>null</c> if the certificate is not known to be revoked.
    /// </summary>
    public X509RevocationReason? RevocationReason { get; }

    /// <summary>
    /// Gets the date of the revocation, or <c>null</c> if the certificate is not known to be revoked.
    /// </summary>
    /// <remarks>It can be after <see cref="ChainValidationOptions.Time"/>.</remarks>
    public DateTimeOffset? RevocationDate { get; }
}

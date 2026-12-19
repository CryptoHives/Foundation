// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// What a CRL says about a certificate.
/// </summary>
public enum CertificateRevocationState
{
    /// <summary>The CRL does not cover the certificate, or only in part.</summary>
    Unknown,

    /// <summary>The certificate is not revoked.</summary>
    NotRevoked,

    /// <summary>The certificate is revoked.</summary>
    Revoked
}

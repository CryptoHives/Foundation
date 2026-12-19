// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// Whether a certificate is revoked.
/// </summary>
public enum CertificateRevocationState
{
    /// <summary>There is no usable information about the certificate, or only for some reasons.</summary>
    Unknown,

    /// <summary>The certificate is not revoked.</summary>
    NotRevoked,

    /// <summary>The certificate is revoked.</summary>
    Revoked
}

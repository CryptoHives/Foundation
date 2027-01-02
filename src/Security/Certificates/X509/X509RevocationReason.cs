// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// The reason for the revocation of a certificate (RFC 5280 section 5.3.1).
/// </summary>
public enum X509RevocationReason
{
    /// <summary>There is no specific reason.</summary>
    Unspecified = 0,

    /// <summary>The private key of the certificate was compromised.</summary>
    KeyCompromise = 1,

    /// <summary>The private key of the CA was compromised.</summary>
    CACompromise = 2,

    /// <summary>The name or other information in the certificate has changed.</summary>
    AffiliationChanged = 3,

    /// <summary>The certificate was replaced.</summary>
    Superseded = 4,

    /// <summary>The certificate is no longer needed.</summary>
    CessationOfOperation = 5,

    /// <summary>The certificate is on hold, which can be undone.</summary>
    CertificateHold = 6,

    /// <summary>The certificate is no longer revoked. This is only for delta CRLs.</summary>
    RemoveFromCrl = 8,

    /// <summary>A privilege in the certificate was withdrawn.</summary>
    PrivilegeWithdrawn = 9,

    /// <summary>The private key of the attribute authority was compromised.</summary>
    AACompromise = 10,

    /// <summary>The key or an algorithm of the certificate is weak (X.509, 2019).</summary>
    WeakAlgorithmOrKey = 11
}

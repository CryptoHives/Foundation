// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// What a missing revocation status means for the validation of a certificate.
/// </summary>
public enum RevocationRequirement
{
    /// <summary>The status of every certificate below the trust anchor must be known.</summary>
    Required,

    /// <summary>Only a certificate that is known to be revoked is rejected.</summary>
    /// <remarks>An attacker who can hold back the revocation information can use a revoked certificate.</remarks>
    WhenKnown,

    /// <summary>Nothing is checked.</summary>
    None
}

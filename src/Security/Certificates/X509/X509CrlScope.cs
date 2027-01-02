// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// The kinds of certificates that a CRL covers (RFC 5280 §5.2.5).
/// </summary>
public enum X509CrlScope
{
    /// <summary>All certificates.</summary>
    All,

    /// <summary>Only certificates of end entities.</summary>
    EndEntities,

    /// <summary>Only certificates of CAs.</summary>
    Authorities,

    /// <summary>Only attribute certificates.</summary>
    AttributeCertificates
}

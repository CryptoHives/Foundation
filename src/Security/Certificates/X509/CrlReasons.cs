// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// A set of reasons for which a CRL lists certificates (RFC 5280 §4.2.1.13).
/// </summary>
[Flags]
public enum CrlReasons
{
    /// <summary>No reason.</summary>
    None = 0,

    /// <summary>Not used.</summary>
    Unused = 1 << 0,

    /// <summary>The private key was compromised.</summary>
    KeyCompromise = 1 << 1,

    /// <summary>The private key of the CA was compromised.</summary>
    CaCompromise = 1 << 2,

    /// <summary>The affiliation of the subject has changed.</summary>
    AffiliationChanged = 1 << 3,

    /// <summary>The certificate has been replaced.</summary>
    Superseded = 1 << 4,

    /// <summary>The certificate is no longer needed.</summary>
    CessationOfOperation = 1 << 5,

    /// <summary>The certificate is on hold.</summary>
    CertificateHold = 1 << 6,

    /// <summary>A privilege that the certificate grants has been withdrawn.</summary>
    PrivilegeWithdrawn = 1 << 7,

    /// <summary>The private key of the attribute authority was compromised.</summary>
    AaCompromise = 1 << 8
}

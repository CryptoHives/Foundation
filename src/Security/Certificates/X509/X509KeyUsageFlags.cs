// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// Specifies the key usage flags per RFC 5280 §4.2.1.3, with the same values as in .NET.
/// </summary>
[Flags]
public enum X509KeyUsageFlags
{
    /// <summary>No usage specified.</summary>
    None = 0,

    /// <summary>Digital signature.</summary>
    DigitalSignature = 1 << 7,

    /// <summary>Non-repudiation / content commitment.</summary>
    NonRepudiation = 1 << 6,

    /// <summary>Key encipherment.</summary>
    KeyEncipherment = 1 << 5,

    /// <summary>Data encipherment.</summary>
    DataEncipherment = 1 << 4,

    /// <summary>Key agreement.</summary>
    KeyAgreement = 1 << 3,

    /// <summary>Certificate signing.</summary>
    KeyCertSign = 1 << 2,

    /// <summary>CRL signing.</summary>
    CrlSign = 1 << 1,

    /// <summary>With <see cref="KeyAgreement"/>, the key only enciphers data.</summary>
    EncipherOnly = 1 << 0,

    /// <summary>With <see cref="KeyAgreement"/>, the key only deciphers data.</summary>
    DecipherOnly = 1 << 15,
}

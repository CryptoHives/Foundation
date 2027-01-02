// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The problems that <see cref="X509Crl.Verify"/> has found.
/// </summary>
[Flags]
public enum CrlVerificationStatus
{
    /// <summary>The CRL can be used, if the certificate of its issuer is trusted.</summary>
    Valid = 0,

    /// <summary>The signature is wrong, or its algorithm or the key is not supported.</summary>
    InvalidSignature = 1 << 0,

    /// <summary>The issuer of the CRL is not the subject of the certificate.</summary>
    IssuerMismatch = 1 << 1,

    /// <summary>The key usage of the certificate does not allow signing CRLs.</summary>
    IssuerCannotSignCrls = 1 << 2,

    /// <summary>The authority key identifier of the CRL does not match the certificate.</summary>
    AuthorityKeyMismatch = 1 << 3,

    /// <summary>The CRL is from the future.</summary>
    NotYetValid = 1 << 4,

    /// <summary>The time of the next update is over, so there should be a newer CRL.</summary>
    Expired = 1 << 5,

    /// <summary>The CRL does not say when the next one comes, so its age cannot be judged.</summary>
    NoNextUpdate = 1 << 6,

    /// <summary>The CRL or one of its entries has a critical extension that this library does not process.</summary>
    UnknownCriticalExtension = 1 << 7
}

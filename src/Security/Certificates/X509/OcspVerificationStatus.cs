// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The problems that <see cref="OcspResponse.Verify"/> has found.
/// </summary>
[Flags]
public enum OcspVerificationStatus
{
    /// <summary>The response can be used. It does not mean that the certificate is good.</summary>
    Valid = 0,

    /// <summary>The responder has returned an error instead of a signed response.</summary>
    NotSuccessful = 1 << 0,

    /// <summary>The certificate identifier does not belong to the CA.</summary>
    IssuerMismatch = 1 << 1,

    /// <summary>The responder is neither the CA, nor authorized by it, nor configured as trusted.</summary>
    UnauthorizedResponder = 1 << 2,

    /// <summary>The signature is wrong, or its algorithm or the key is not supported.</summary>
    InvalidSignature = 1 << 3,

    /// <summary>The response does not have the certificate.</summary>
    NoResponse = 1 << 4,

    /// <summary>The status of the certificate is from the future.</summary>
    NotYetValid = 1 << 5,

    /// <summary>The time of the next update is over, so there should be a newer response.</summary>
    Expired = 1 << 6,

    /// <summary>The response does not say when the next one comes, so its age cannot be judged.</summary>
    NoNextUpdate = 1 << 7,

    /// <summary>The nonce is malformed or not the one of the request.</summary>
    NonceMismatch = 1 << 8,

    /// <summary>There is a critical extension that this library does not process.</summary>
    UnknownCriticalExtension = 1 << 9
}

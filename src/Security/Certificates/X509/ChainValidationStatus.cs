// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The problems that <see cref="X509ChainValidator"/> has found.
/// </summary>
[Flags]
public enum ChainValidationStatus
{
    /// <summary>There is no problem.</summary>
    Valid = 0,

    /// <summary>The path does not end at a trust anchor. The flag is set on the last certificate, whose issuer is missing.</summary>
    UntrustedRoot = 1 << 0,

    /// <summary>The signature is wrong, or its algorithm is not supported. The certificates below are not checked.</summary>
    InvalidSignature = 1 << 1,

    /// <summary>The certificate has expired or is not yet valid.</summary>
    NotTimeValid = 1 << 2,

    /// <summary>The certificate has issued another one, but is not marked as a CA.</summary>
    InvalidBasicConstraints = 1 << 3,

    /// <summary>The certificate has issued another one, but its key usage does not allow it.</summary>
    InvalidKeyUsage = 1 << 4,

    /// <summary>A certificate above allows fewer CAs below it.</summary>
    PathLengthExceeded = 1 << 5,

    /// <summary>The certificate is revoked.</summary>
    Revoked = 1 << 6,

    /// <summary>The certificate is a precertificate, which is never valid.</summary>
    Precertificate = 1 << 7,

    /// <summary>The key usage or extended key usage does not allow the purpose.</summary>
    WrongPurpose = 1 << 8,

    /// <summary>The certificate is for another host.</summary>
    HostNameMismatch = 1 << 9,

    /// <summary>A certificate above does not allow a name of this one, or the name cannot be compared.</summary>
    NameConstraintViolation = 1 << 10,

    /// <summary>The certificate has a critical extension that is not processed.</summary>
    UnknownCriticalExtension = 1 << 11,

    /// <summary>An extension that is needed cannot be decoded.</summary>
    MalformedExtension = 1 << 12,

    /// <summary>It is not known whether the certificate is revoked.</summary>
    RevocationStatusUnknown = 1 << 13,

    /// <summary>The certificate is signed with SHA-1, or its key is too short or not supported.</summary>
    WeakAlgorithm = 1 << 14,

    /// <summary>There was too much to check, so the search stopped without a valid path.</summary>
    LimitExceeded = 1 << 15,

    /// <summary>The certificate says that there is no revocation information, but is a CA or has an address for it.</summary>
    InvalidRevocationInformation = 1 << 16,

    /// <summary>The caller or a CA requires a certificate policy, but none is valid for the path from here on.</summary>
    PolicyViolation = 1 << 17
}

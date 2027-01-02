// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// Specifies how to compute the identifier of a key, with the same values as in .NET.
/// </summary>
public enum X509SubjectKeyIdentifierHashAlgorithm
{
    /// <summary>The SHA-1 hash of the key (RFC 5280 §4.2.1.2, method 1).</summary>
    Sha1 = 0,

    /// <summary>The bits 0100 and the last 60 bits of the SHA-1 hash of the key (RFC 5280 §4.2.1.2, method 2).</summary>
    ShortSha1 = 1,

    /// <summary>The SHA-1 hash of the whole <c>SubjectPublicKeyInfo</c>.</summary>
    CapiSha1 = 2,

    /// <summary>The SHA-256 hash of the whole <c>SubjectPublicKeyInfo</c> (RFC 7093 §2, method 4).</summary>
    Sha256 = 3,

    /// <summary>The SHA-384 hash of the whole <c>SubjectPublicKeyInfo</c> (RFC 7093 §2, method 4).</summary>
    Sha384 = 4,

    /// <summary>The SHA-512 hash of the whole <c>SubjectPublicKeyInfo</c> (RFC 7093 §2, method 4).</summary>
    Sha512 = 5,

    /// <summary>The first 160 bits of the SHA-256 hash of the key (RFC 7093 §2, method 1).</summary>
    ShortSha256 = 6,

    /// <summary>The first 160 bits of the SHA-384 hash of the key (RFC 7093 §2, method 2).</summary>
    ShortSha384 = 7,

    /// <summary>The first 160 bits of the SHA-512 hash of the key (RFC 7093 §2, method 3).</summary>
    ShortSha512 = 8,
}

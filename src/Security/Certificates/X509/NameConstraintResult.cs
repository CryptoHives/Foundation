// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// What <see cref="NameConstraintChecker"/> has found.
/// </summary>
internal enum NameConstraintResult
{
    /// <summary>All names are allowed.</summary>
    Allowed,

    /// <summary>A name is excluded, not permitted, or cannot be compared.</summary>
    Forbidden,

    /// <summary>There are too many names and constraints.</summary>
    LimitExceeded
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// Decides whether a certificate can be trusted (RFC 5280 §6).
/// </summary>
/// <remarks>
/// Nothing is downloaded. Revocation and certificate policies are not processed yet. A certificate with a critical policy
/// extension is rejected.
/// </remarks>
public static class X509ChainValidator
{
    /// <summary>
    /// Validates a certificate with a path to a trust anchor.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="options">The purpose, the trust anchors and other certificates that may be needed.</param>
    /// <returns>The path and its problems. A malformed certificate is a problem, not an exception.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> or <paramref name="options"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">A certificate in the options is <c>null</c>.</exception>
    public static ChainValidationResult Validate(X509Certificate certificate, ChainValidationOptions options)
    {
        if (certificate is null) throw new ArgumentNullException(nameof(certificate));
        if (options is null) throw new ArgumentNullException(nameof(options));

        return new PathSearch(options).Run(certificate);
    }
}

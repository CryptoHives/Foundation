// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// Decides whether a certificate can be trusted (RFC 5280 §6).
/// </summary>
/// <remarks>
/// Nothing is downloaded. Certificate policies are not processed yet. A certificate with a critical policy extension is rejected.
/// </remarks>
public static class X509ChainValidator
{
    /// <summary>
    /// Validates a certificate with a path to a trust anchor.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="options">The purpose, the trust anchors, other certificates and the revocation information.</param>
    /// <returns>The path and its problems. A malformed certificate is a problem, not an exception.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> or <paramref name="options"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">A certificate, CRL or OCSP response in the options is <c>null</c>.</exception>
    public static ChainValidationResult Validate(X509Certificate certificate, ChainValidationOptions options)
    {
        if (certificate is null) throw new ArgumentNullException(nameof(certificate));
        if (options is null) throw new ArgumentNullException(nameof(options));

        DateTimeOffset time = options.Time ?? DateTimeOffset.UtcNow;
        var limits = new ValidationLimits();
        var certificates = new CertificatePool(options);
        var validator = new PathValidator(options, limits, time);
        var revocation = new RevocationChecker(options, certificates, limits, time);
        return new PathSearch(options, certificates, validator, revocation, limits).Run(certificate);
    }
}

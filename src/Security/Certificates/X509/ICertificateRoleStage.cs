// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The stage of <see cref="X509CertificateBuilder"/> that decides between a CA and an end-entity certificate. Any other option
/// continues with an end-entity certificate.
/// </summary>
public interface ICertificateRoleStage : IEndEntityStage
{
    /// <summary>
    /// Makes the certificate one of a CA.
    /// </summary>
    /// <param name="maxIntermediates">The highest number of CA certificates between this and the end-entity certificate, or
    /// <c>null</c> for no limit.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxIntermediates"/> is negative.</exception>
    IAuthorityStage AsAuthority(int? maxIntermediates = null);
}

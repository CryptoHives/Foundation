// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// The options of <see cref="X509CertificateBuilder"/> for an end-entity certificate.
/// </summary>
public interface IEndEntityStage : ICertificateOptions<IEndEntityStage>
{
    /// <summary>
    /// States that there will be no information on the revocation of the certificate (RFC 9608), which is usual for short-lived
    /// certificates. The certificate cannot have the address of a CRL or OCSP service then.
    /// </summary>
    /// <returns>The next stage.</returns>
    IEndEntityStage WithoutRevocationInformation();
}

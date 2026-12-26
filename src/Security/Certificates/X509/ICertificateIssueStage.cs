// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The stage of <see cref="X509CertificateBuilder"/> that has the key of the certificate and needs the CA to sign it.
/// </summary>
public interface ICertificateIssueStage
{
    /// <summary>
    /// Signs the certificate with the key of a CA.
    /// </summary>
    /// <param name="issuer">The certificate and key of the CA.</param>
    /// <returns>The certificate. Each call has another random serial number, unless one was set.</returns>
    /// <remarks>The validity is not compared with the one of the CA.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="issuer"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">The options do not fit each other, the key or the issuer,
    /// or the key of the issuer only signs asynchronously.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key that signs.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    X509Certificate IssueFrom(CertificateWithKey issuer);

    /// <summary>
    /// Signs the certificate with the key of a CA. Works with every key.
    /// </summary>
    /// <param name="issuer">The certificate and key of the CA.</param>
    /// <param name="cancellationToken">The token that is passed to the signer.</param>
    /// <returns>The certificate. Each call has another random serial number, unless one was set.</returns>
    /// <remarks>The validity is not compared with the one of the CA.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="issuer"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">The options do not fit each other, the key or the issuer.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key that signs.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    Task<X509Certificate> IssueFromAsync(CertificateWithKey issuer, CancellationToken cancellationToken = default);
}

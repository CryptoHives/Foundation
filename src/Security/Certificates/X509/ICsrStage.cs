// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The options of <see cref="CsrBuilder"/>. The CA decides which of them it puts into the certificate. Signing does not change
/// them, so one builder can create several requests. Instances are not thread-safe.
/// </summary>
public interface ICsrStage
{
    /// <summary>
    /// Adds a DNS name to the subject alternative name.
    /// </summary>
    /// <param name="name">The name. Non-ASCII names must be in their A-label form.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or not ASCII.</exception>
    ICsrStage WithDnsName(string name);

    /// <summary>
    /// Adds an IP address to the subject alternative name.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="address"/> is <c>null</c>.</exception>
    ICsrStage WithIPAddress(IPAddress address);

    /// <summary>
    /// Adds a URI to the subject alternative name.
    /// </summary>
    /// <param name="uri">The absolute URI.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="uri"/> is not an absolute URI or not ASCII.</exception>
    ICsrStage WithUri(string uri);

    /// <summary>
    /// Adds an e-mail address to the subject alternative name.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="address"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="address"/> is empty or not ASCII.</exception>
    ICsrStage WithEmail(string address);

    /// <summary>
    /// Asks for a key usage.
    /// </summary>
    /// <param name="usage">The allowed uses. They replace those of an earlier call.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentException"><paramref name="usage"/> has no or an unknown flag.</exception>
    ICsrStage WithKeyUsage(X509KeyUsageFlags usage);

    /// <summary>
    /// Asks for purposes of the key.
    /// </summary>
    /// <param name="oids">The dotted-decimal OIDs, such as <see cref="X509EnhancedKeyUsageExtension.OidServerAuthentication"/>. They replace
    /// those of an earlier call.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="oids"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oids"/> is empty or has an invalid OID.</exception>
    ICsrStage WithExtendedKeyUsage(params string[] oids);

    /// <summary>
    /// Asks for an extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension is malformed, or not one for certificates.</exception>
    ICsrStage WithExtension(X509Extension extension);

    /// <summary>
    /// Sets the signature algorithm, instead of the default of the key.
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="algorithm"/> is <c>null</c>.</exception>
    ICsrStage SignedWith(CertificateSignatureAlgorithm algorithm);

    /// <summary>
    /// Signs the request with the key that the certificate is for.
    /// </summary>
    /// <param name="key">The key, which stays owned by the caller.</param>
    /// <returns>The request.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">An extension is set twice, the key usage does not fit the key, or the key cannot
    /// sign or only signs asynchronously.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    X509CertificateSigningRequest Sign(CertificateKey key);

    /// <summary>
    /// Signs the request with the key that the certificate is for. Works with every key that can sign.
    /// </summary>
    /// <param name="key">The key, which stays owned by the caller.</param>
    /// <param name="cancellationToken">The token that is passed to the signer.</param>
    /// <returns>The request.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">An extension is set twice, the key usage does not fit the key, or the key cannot
    /// sign.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    Task<X509CertificateSigningRequest> SignAsync(CertificateKey key, CancellationToken cancellationToken = default);
}

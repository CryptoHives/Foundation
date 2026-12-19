// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The options of <see cref="OcspResponseBuilder"/>. Signing does not change them. Instances are not thread-safe.
/// </summary>
public interface IOcspResponseStage
{
    /// <summary>
    /// Adds a certificate that is not revoked.
    /// </summary>
    /// <param name="certId">The identifier from the request.</param>
    /// <param name="extensions">The extensions for this certificate, such as <see cref="OcspArchiveCutoffExtension"/>.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certId"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">An extension is malformed, occurs twice or is not for this place.</exception>
    IOcspResponseStage Good(OcspCertId certId, IEnumerable<X509Extension>? extensions = null);

    /// <summary>
    /// Adds a certificate that is revoked or on hold.
    /// </summary>
    /// <param name="certId">The identifier from the request.</param>
    /// <param name="revokedAt">The time of the revocation.</param>
    /// <param name="reason">The reason.</param>
    /// <param name="extensions">The extensions for this certificate, such as <see cref="X509InvalidityDateExtension"/>.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certId"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="reason"/> is unknown or <see cref="X509RevocationReason.RemoveFromCrl"/>, or an
    /// extension is malformed, occurs twice or is not for this place.</exception>
    IOcspResponseStage Revoked(
        OcspCertId certId,
        DateTimeOffset revokedAt,
        X509RevocationReason reason = X509RevocationReason.Unspecified,
        IEnumerable<X509Extension>? extensions = null);

    /// <summary>
    /// Adds a certificate that the responder does not know, usually as it is from another CA.
    /// </summary>
    /// <param name="certId">The identifier from the request.</param>
    /// <param name="extensions">The extensions for this certificate.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certId"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">An extension is malformed, occurs twice or is not for this place.</exception>
    IOcspResponseStage Unknown(OcspCertId certId, IEnumerable<X509Extension>? extensions = null);

    /// <summary>
    /// Repeats the nonce of the request, which proves that the response is new.
    /// </summary>
    /// <param name="nonce">The nonce, or <c>null</c> if the request has none.</param>
    /// <returns>This stage.</returns>
    IOcspResponseStage WithNonce(OcspNonceExtension? nonce);

    /// <summary>
    /// Adds an extension for the whole response.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension is malformed, or not one for responses.</exception>
    IOcspResponseStage WithExtension(X509Extension extension);

    /// <summary>
    /// Identifies the responder by the hash of its key instead of its name, which is usually shorter.
    /// </summary>
    /// <returns>This stage.</returns>
    IOcspResponseStage WithResponderKeyHash();

    /// <summary>
    /// Sets the signature algorithm, instead of the default of the key that signs.
    /// </summary>
    /// <param name="algorithm">The algorithm, for example one that the client prefers.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="algorithm"/> is <c>null</c>.</exception>
    IOcspResponseStage SignedWith(CertificateSignatureAlgorithm algorithm);

    /// <summary>
    /// Signs the response.
    /// </summary>
    /// <param name="responder">The certificate and key of the CA of all the certificates, or of a responder with the extended key usage
    /// for OCSP signing. The certificate of such a responder is added to the response.</param>
    /// <returns>The response.</returns>
    /// <remarks>If the responder has a key usage, it needs digitalSignature. This is also the case for a CA, where it is not a default.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="responder"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">There is no certificate or one is added twice, the responder is not allowed to sign, or
    /// the key only signs asynchronously.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key of the responder.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    OcspResponse SignFrom(CertificateWithKey responder);

    /// <summary>
    /// Signs the response. Works with every key that can sign.
    /// </summary>
    /// <param name="responder">The certificate and key of the CA of all the certificates, or of a responder with the extended key usage
    /// for OCSP signing. The certificate of such a responder is added to the response.</param>
    /// <param name="cancellationToken">The token that is passed to the signer.</param>
    /// <returns>The response.</returns>
    /// <remarks>If the responder has a key usage, it needs digitalSignature. This is also the case for a CA, where it is not a default.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="responder"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">There is no certificate or one is added twice, or the responder is not allowed to
    /// sign.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key of the responder.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    Task<OcspResponse> SignFromAsync(CertificateWithKey responder, CancellationToken cancellationToken = default);
}

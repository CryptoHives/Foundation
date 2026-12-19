// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The options of <see cref="X509CertificateBuilder"/> for every certificate. Signing does not change them, so one builder can
/// issue several certificates. Instances are not thread-safe.
/// </summary>
/// <typeparam name="TStage">The stage that continues.</typeparam>
public interface ICertificateOptions<TStage>
{
    /// <summary>
    /// Adds a DNS name to the subject alternative name.
    /// </summary>
    /// <param name="name">The name. Non-ASCII names must be in their A-label form.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or not ASCII.</exception>
    TStage WithDnsName(string name);

    /// <summary>
    /// Adds an IP address to the subject alternative name.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="address"/> is <c>null</c>.</exception>
    TStage WithIPAddress(IPAddress address);

    /// <summary>
    /// Adds a URI to the subject alternative name.
    /// </summary>
    /// <param name="uri">The absolute URI.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="uri"/> is not an absolute URI or not ASCII.</exception>
    TStage WithUri(string uri);

    /// <summary>
    /// Adds an e-mail address to the subject alternative name.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="address"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="address"/> is empty or not ASCII.</exception>
    TStage WithEmail(string address);

    /// <summary>
    /// Sets the key usage, instead of the default for the key.
    /// </summary>
    /// <param name="usage">The allowed uses. They replace those of an earlier call.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentException"><paramref name="usage"/> has no or an unknown flag.</exception>
    TStage WithKeyUsage(X509KeyUsageFlags usage);

    /// <summary>
    /// Sets the purposes of the key.
    /// </summary>
    /// <param name="oids">The dotted-decimal OIDs, such as <see cref="X509EnhancedKeyUsageExtension.OidServerAuthentication"/>. They replace
    /// those of an earlier call.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="oids"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oids"/> is empty or has an invalid OID.</exception>
    TStage WithExtendedKeyUsage(params string[] oids);

    /// <summary>
    /// Adds a CRL distribution point.
    /// </summary>
    /// <param name="uris">The absolute URIs at which the same CRL can be found.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uris"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="uris"/> is empty or has an invalid URI.</exception>
    TStage WithCrlDistributionPoint(params string[] uris);

    /// <summary>
    /// Adds addresses of services of the issuer.
    /// </summary>
    /// <param name="ocspUri">The absolute URI of the OCSP service.</param>
    /// <param name="caIssuersUri">The absolute URI of the certificate of the issuer.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentException">There is no URI, or one is invalid.</exception>
    TStage WithAuthorityInformation(string? ocspUri = null, string? caIssuersUri = null);

    /// <summary>
    /// Sets the serial number, instead of a random one.
    /// </summary>
    /// <param name="bigEndian">The positive number as a big-endian two's complement integer of at most 20 bytes.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentException">The number is zero, negative or too long.</exception>
    TStage WithSerialNumber(ReadOnlySpan<byte> bigEndian);

    /// <summary>
    /// Leaves out the subject key identifier, which a CA must have.
    /// </summary>
    /// <returns>The next stage.</returns>
    TStage WithoutSubjectKeyIdentifier();

    /// <summary>
    /// Adds an extension, which replaces the default for its type.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension is malformed, or not one for certificates.</exception>
    TStage WithExtension(X509Extension extension);

    /// <summary>
    /// Sets the signature algorithm, instead of the default of the key that signs.
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="algorithm"/> is <c>null</c>.</exception>
    TStage SignedWith(CertificateSignatureAlgorithm algorithm);

    /// <summary>
    /// Sets the key of the certificate, which a CA then signs.
    /// </summary>
    /// <param name="key">The public key.</param>
    /// <returns>The next stage. It does not see later changes of this one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="key"/> is an RSA key with less than 2048 bits.</exception>
    ICertificateIssueStage WithKey(CertificatePublicKey key);

    /// <summary>
    /// Sets the key of the certificate, which can be an RSA key from 1024 bits.
    /// </summary>
    /// <param name="key">The public key.</param>
    /// <returns>The next stage. It does not see later changes of this one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="key"/> is an RSA key with less than 1024 bits.</exception>
    [Obsolete("Short RSA keys are insecure. Use this only for devices that support nothing else.")]
    ICertificateIssueStage WithLegacyKey(CertificatePublicKey key);

    /// <summary>
    /// Signs the certificate with its own key.
    /// </summary>
    /// <param name="key">The key, which stays owned by the caller.</param>
    /// <returns>The certificate with the key. Each call has another random serial number, unless one was set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">The options do not fit each other, the key cannot sign, or it
    /// only signs asynchronously.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key that signs.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    CertificateWithKey SelfSign(CertificateKey key);

    /// <summary>
    /// Signs the certificate with its own key. Works with every key that can sign.
    /// </summary>
    /// <param name="key">The key, which stays owned by the caller.</param>
    /// <param name="cancellationToken">The token that is passed to the signer.</param>
    /// <returns>The certificate with the key. Each call has another random serial number, unless one was set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">The options do not fit each other, the key cannot sign.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key that signs.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    Task<CertificateWithKey> SelfSignAsync(CertificateKey key, CancellationToken cancellationToken = default);
}

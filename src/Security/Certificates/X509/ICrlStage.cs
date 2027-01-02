// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Numerics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The options of <see cref="X509CrlBuilder"/>. Signing does not change them. Instances are not thread-safe.
/// </summary>
public interface ICrlStage
{
    /// <summary>
    /// Adds a certificate.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="revokedAt">The time of the revocation.</param>
    /// <param name="reason">The reason.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="reason"/> is unknown, or the time is before the year 1950.</exception>
    ICrlStage Revoke(X509Certificate certificate, DateTimeOffset revokedAt, X509RevocationReason reason = X509RevocationReason.Unspecified);

    /// <summary>
    /// Adds a certificate of the issuer of the CRL.
    /// </summary>
    /// <param name="serialNumber">The positive serial number as a big-endian two's complement integer of at most 20 bytes.</param>
    /// <param name="revokedAt">The time of the revocation.</param>
    /// <param name="reason">The reason.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentException"><paramref name="serialNumber"/> is zero, negative or too long, <paramref name="reason"/> is
    /// unknown, or the time is before the year 1950.</exception>
    ICrlStage Revoke(ReadOnlySpan<byte> serialNumber, DateTimeOffset revokedAt, X509RevocationReason reason = X509RevocationReason.Unspecified);

    /// <summary>
    /// Adds an entry, which can have further extensions.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="entry"/> is <c>null</c>.</exception>
    ICrlStage Revoke(X509CrlEntry entry);

    /// <summary>
    /// Adds the entries of another CRL, usually the previous one.
    /// </summary>
    /// <param name="previous">The other CRL.</param>
    /// <param name="filter">Returns whether to add an entry, or <c>null</c> for all. Use it to leave out certificates that have expired,
    /// are no longer on hold or get another reason.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="previous"/> is <c>null</c>.</exception>
    ICrlStage WithEntriesFrom(X509Crl previous, Func<X509CrlEntry, bool>? filter = null);

    /// <summary>
    /// Makes this a delta CRL, which only has the changes since a complete CRL.
    /// </summary>
    /// <param name="baseCrlNumber">The number of the complete CRL.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="baseCrlNumber"/> is negative or has more than 20 bytes.</exception>
    ICrlStage AsDeltaOf(BigInteger baseCrlNumber);

    /// <summary>
    /// Limits the CRL to some certificates or reasons, or extends it to those of other issuers.
    /// </summary>
    /// <param name="extension">The issuing distribution point.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The CRL is for attribute certificates.</exception>
    ICrlStage WithIssuingDistributionPoint(X509IssuingDistributionPointExtension extension);

    /// <summary>
    /// Adds an extension. An authority key identifier replaces the default.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension is malformed, or not one for CRLs.</exception>
    ICrlStage WithExtension(X509Extension extension);

    /// <summary>
    /// Sets the signature algorithm, instead of the default of the key that signs.
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>This stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="algorithm"/> is <c>null</c>.</exception>
    ICrlStage SignedWith(CertificateSignatureAlgorithm algorithm);

    /// <summary>
    /// Signs the CRL.
    /// </summary>
    /// <param name="issuer">The certificate and key of the CA, or of another issuer that the CA has chosen for its CRLs.</param>
    /// <returns>The CRL.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="issuer"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">The options do not fit each other or the issuer, a certificate is revoked twice, or the
    /// key only signs asynchronously.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key of the issuer.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    X509Crl IssueFrom(CertificateWithKey issuer);

    /// <summary>
    /// Signs the CRL. Works with every key that can sign.
    /// </summary>
    /// <param name="issuer">The certificate and key of the CA, or of another issuer that the CA has chosen for its CRLs.</param>
    /// <param name="cancellationToken">The token that is passed to the signer.</param>
    /// <returns>The CRL.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="issuer"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">The options do not fit each other or the issuer, a certificate is revoked twice.</exception>
    /// <exception cref="ArgumentException">The algorithm does not fit the key of the issuer.</exception>
    /// <exception cref="CryptographicException">Signing failed.</exception>
    Task<X509Crl> IssueFromAsync(CertificateWithKey issuer, CancellationToken cancellationToken = default);
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// Builds signed OCSP responses (RFC 6960). Errors are not signed, see <see cref="OcspResponse.CreateError"/>.
/// </summary>
/// <example>
/// <code>
/// OcspRequest request = OcspRequest.Decode(body);
/// var builder = OcspResponseBuilder.ValidFor(TimeSpan.FromHours(12)).WithNonce(request.Nonce);
/// foreach (OcspCertId certId in request.CertIds) builder.Good(certId);
/// OcspResponse response = builder.SignFrom(responder);
/// </code>
/// </example>
public static class OcspResponseBuilder
{
    // A single second would end when it starts, as the end is inclusive.
    private static readonly TimeSpan _minDuration = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Starts a response that is valid from the time of signing.
    /// </summary>
    /// <param name="duration">The time from the start to the end. The end is inclusive, so it is one second less.</param>
    /// <returns>The options of the response.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is less than two seconds, or the end is after the year
    /// 9999.</exception>
    public static IOcspResponseStage ValidFor(TimeSpan duration)
    {
        if (duration < _minDuration) throw new ArgumentOutOfRangeException(nameof(duration));
        return new OcspResponseStage(CertificateValidity.FromNow(start => start + duration, TimeSpan.Zero));
    }

    /// <summary>
    /// Starts a response that is valid between two times.
    /// </summary>
    /// <param name="thisUpdate">The time at which the status is known to be correct.</param>
    /// <param name="nextUpdate">The time at which newer information is available at the latest.</param>
    /// <returns>The options of the response.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="thisUpdate"/> is before the year 1950.</exception>
    /// <exception cref="ArgumentException"><paramref name="nextUpdate"/> is not after <paramref name="thisUpdate"/>.</exception>
    public static IOcspResponseStage ValidBetween(DateTimeOffset thisUpdate, DateTimeOffset nextUpdate)
    {
        var validity = CertificateValidity.Between(thisUpdate, nextUpdate, nameof(thisUpdate), nameof(nextUpdate));
        (DateTimeOffset start, DateTimeOffset end) = validity.Get();
        if (end <= start) throw new ArgumentException("The next update is not after this one.", nameof(nextUpdate));

        return new OcspResponseStage(validity);
    }
}

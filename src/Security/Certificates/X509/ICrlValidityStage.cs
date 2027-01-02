// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The stage of <see cref="X509CrlBuilder"/> that sets when the CRL is issued and when the next one comes at the latest.
/// </summary>
public interface ICrlValidityStage
{
    /// <summary>
    /// Makes the CRL valid from the time of signing.
    /// </summary>
    /// <param name="days">The number of days.</param>
    /// <returns>The next stage.</returns>
    /// <remarks>The end is inclusive, so it is one second before the end of the last day.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="days"/> is not positive, or the end is after the year 9999.</exception>
    ICrlStage ValidFor(int days);

    /// <summary>
    /// Makes the CRL valid from the time of signing.
    /// </summary>
    /// <param name="duration">The time from the start to the end. The end is inclusive, so it is one second less.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is less than two seconds, or the end is after the year
    /// 9999.</exception>
    ICrlStage ValidFor(TimeSpan duration);

    /// <summary>
    /// Makes the CRL valid between two times.
    /// </summary>
    /// <param name="thisUpdate">The time at which the CRL is issued.</param>
    /// <param name="nextUpdate">The time at which the next CRL is issued at the latest.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="thisUpdate"/> is before the year 1950.</exception>
    /// <exception cref="ArgumentException"><paramref name="nextUpdate"/> is not after <paramref name="thisUpdate"/>.</exception>
    ICrlStage ValidBetween(DateTimeOffset thisUpdate, DateTimeOffset nextUpdate);
}

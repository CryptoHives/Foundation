// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The stage of <see cref="X509CertificateBuilder"/> that sets how long the certificate is valid.
/// </summary>
public interface ICertificateValidityStage
{
    /// <summary>
    /// Makes the certificate valid from the time of signing.
    /// </summary>
    /// <param name="years">The number of years.</param>
    /// <param name="days">The number of days, in addition to the years.</param>
    /// <returns>The next stage.</returns>
    /// <remarks>The end is inclusive, so it is one second before the end of the last day.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative, both are zero, or the end is after the year 9999.</exception>
    ICertificateRoleStage ValidFor(int years = 0, int days = 0);

    /// <summary>
    /// Makes the certificate valid from the time of signing, or a little before it.
    /// </summary>
    /// <param name="duration">The time from the start to the end. The end is inclusive, so it is one second less.</param>
    /// <param name="backdate">How far the start is before the time of signing, for clients whose clock is behind. It is part
    /// of the duration.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is less than a second, <paramref name="backdate"/>
    /// is negative or not less than the duration, or the end is after the year 9999.</exception>
    ICertificateRoleStage ValidFor(TimeSpan duration, TimeSpan backdate = default);

    /// <summary>
    /// Makes the certificate valid between two times.
    /// </summary>
    /// <param name="notBefore">The first second in which the certificate is valid.</param>
    /// <param name="notAfter">The last second in which the certificate is valid. <see cref="DateTimeOffset.MaxValue"/> means
    /// that it does not expire.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="notBefore"/> is before the year 1950.</exception>
    /// <exception cref="ArgumentException"><paramref name="notAfter"/> is before <paramref name="notBefore"/>.</exception>
    ICertificateRoleStage ValidBetween(DateTimeOffset notBefore, DateTimeOffset notAfter);
}

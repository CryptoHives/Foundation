// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The validity of a certificate or CRL, which can start when it is signed.
/// </summary>
internal sealed class CertificateValidity
{
    // UTCTime cannot express earlier years (RFC 5280 section 4.1.2.5.1).
    private const int MinYear = 1950;

    private readonly Func<(DateTimeOffset NotBefore, DateTimeOffset NotAfter)> _get;

    private CertificateValidity(Func<(DateTimeOffset NotBefore, DateTimeOffset NotAfter)> get) => _get = get;

    public static CertificateValidity FromNow(Func<DateTimeOffset, DateTimeOffset> getEnd, TimeSpan backdate)
    {
        var result = new CertificateValidity(() => {
            DateTimeOffset start = ToWholeSeconds(DateTimeOffset.UtcNow - backdate);
            return (start, ToWholeSeconds(getEnd(start)).AddSeconds(-1));
        });
        result._get();
        return result;
    }

    public static CertificateValidity Between(
        DateTimeOffset notBefore, DateTimeOffset notAfter, string startName = "notBefore", string endName = "notAfter")
    {
        notBefore = ToWholeSeconds(notBefore);
        notAfter = ToWholeSeconds(notAfter);
        CheckYear(notBefore, startName);
        if (notAfter < notBefore) throw new ArgumentException("The end of the validity is before its start.", endName);

        return new CertificateValidity(() => (notBefore, notAfter));
    }

    public (DateTimeOffset NotBefore, DateTimeOffset NotAfter) Get() => _get();

    /// <summary>
    /// Checks that a time can be encoded.
    /// </summary>
    /// <param name="time">The time.</param>
    /// <param name="name">The name of the parameter of the caller.</param>
    /// <exception cref="ArgumentOutOfRangeException">The year is before 1950.</exception>
    public static void CheckYear(DateTimeOffset time, string name)
    {
        if (time.UtcDateTime.Year < MinYear) throw new ArgumentOutOfRangeException(name, "The year is before 1950.");
    }

    private static DateTimeOffset ToWholeSeconds(DateTimeOffset time) =>
        new(time.UtcTicks - (time.UtcTicks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The validity of a certificate, which can start when the certificate is signed.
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

    public static CertificateValidity Between(DateTimeOffset notBefore, DateTimeOffset notAfter)
    {
        notBefore = ToWholeSeconds(notBefore);
        notAfter = ToWholeSeconds(notAfter);
        if (notBefore.Year < MinYear) throw new ArgumentOutOfRangeException(nameof(notBefore), "The year is before 1950.");
        if (notAfter < notBefore) throw new ArgumentException("The end of the validity is before its start.", nameof(notAfter));

        return new CertificateValidity(() => (notBefore, notAfter));
    }

    public (DateTimeOffset NotBefore, DateTimeOffset NotAfter) Get() => _get();

    private static DateTimeOffset ToWholeSeconds(DateTimeOffset time) =>
        new(time.UtcTicks - (time.UtcTicks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
}

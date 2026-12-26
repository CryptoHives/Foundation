// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;

/// <summary>
/// The options of <see cref="OcspResponse.Verify"/>.
/// </summary>
public sealed class OcspVerificationOptions
{
    /// <summary>
    /// Gets or sets the time at which the response is used, or <c>null</c> for now.
    /// </summary>
    public DateTimeOffset? Time { get; set; }

    /// <summary>
    /// Gets or sets how much the clocks of the responder and the verifier may differ. The default is zero.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan ClockTolerance
    {
        get;
        set => field = value >= TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the nonce of the request, or <c>null</c> if it had none.
    /// </summary>
    /// <remarks>
    /// Many responders do not return the nonce, which is not an error. To insist on it, check <see cref="OcspResponse.Nonce"/> as well.
    /// </remarks>
    public OcspNonceExtension? Nonce { get; set; }

    /// <summary>
    /// Gets or sets the certificates of responders that are trusted although the CA has not authorized them.
    /// </summary>
    public IReadOnlyList<X509Certificate> TrustedResponders
    {
        get;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System.Collections.Generic;

/// <summary>
/// The result of <see cref="X509ChainValidator.Validate"/>.
/// </summary>
public sealed class ChainValidationResult
{
    internal ChainValidationResult(IReadOnlyList<ChainElement> elements, X509Certificate? trustAnchor)
    {
        Elements = elements;
        TrustAnchor = trustAnchor;
        foreach (ChainElement element in elements) Status |= element.Status;
    }

    /// <summary>
    /// Gets a value indicating whether the certificate can be trusted.
    /// </summary>
    public bool IsValid => Status == ChainValidationStatus.Valid;

    /// <summary>
    /// Gets the problems of all certificates in <see cref="Elements"/>.
    /// </summary>
    public ChainValidationStatus Status { get; }

    /// <summary>
    /// Gets the path from the certificate that was validated to the trust anchor, or as far as it could be built.
    /// </summary>
    /// <remarks>If there is no valid path, this is the one with the fewest problems.</remarks>
    public IReadOnlyList<ChainElement> Elements { get; }

    /// <summary>
    /// Gets the trust anchor at the end of the path, or <c>null</c> if there is none.
    /// </summary>
    /// <remarks>It may not have issued the certificates below it unless <see cref="IsValid"/> is <c>true</c>.</remarks>
    public X509Certificate? TrustAnchor { get; }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The options of <see cref="X509CertificateBuilder"/> for the certificate of a CA.
/// </summary>
public interface IAuthorityStage : ICertificateOptions<IAuthorityStage>
{
    /// <summary>
    /// Limits the names in the certificates below this one.
    /// </summary>
    /// <param name="constraints">The permitted and excluded names.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="constraints"/> is <c>null</c>.</exception>
    IAuthorityStage WithNameConstraints(X509NameConstraintsExtension constraints);
}

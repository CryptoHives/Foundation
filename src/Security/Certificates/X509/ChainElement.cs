// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// A certificate of the path that <see cref="X509ChainValidator"/> has checked.
/// </summary>
public sealed class ChainElement
{
    internal ChainElement(X509Certificate certificate, ChainValidationStatus status)
    {
        Certificate = certificate;
        Status = status;
    }

    /// <summary>
    /// Gets the certificate.
    /// </summary>
    public X509Certificate Certificate { get; }

    /// <summary>
    /// Gets the problems of this certificate.
    /// </summary>
    public ChainValidationStatus Status { get; }
}

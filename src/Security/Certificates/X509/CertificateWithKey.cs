// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// A certificate with its private key.
/// </summary>
public sealed class CertificateWithKey : IDisposable
{
    private readonly bool _ownsKey;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="key">The private key.</param>
    /// <param name="ownsKey">Whether <see cref="Dispose"/> disposes the key.</param>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> or <paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key does not belong to the certificate.</exception>
    public CertificateWithKey(X509Certificate certificate, CertificateKey key, bool ownsKey = false)
    {
        Certificate = certificate ?? throw new ArgumentNullException(nameof(certificate));
        Key = key ?? throw new ArgumentNullException(nameof(key));
        if (!key.PublicKey.SubjectPublicKeyInfo.Span.SequenceEqual(certificate.SubjectPublicKeyInfoDer.Span))
            throw new ArgumentException("The key does not belong to the certificate.", nameof(key));

        _ownsKey = ownsKey;
    }

    /// <summary>
    /// Gets the certificate.
    /// </summary>
    public X509Certificate Certificate { get; }

    /// <summary>
    /// Gets the private key.
    /// </summary>
    public CertificateKey Key { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_ownsKey) Key.Dispose();
    }
}

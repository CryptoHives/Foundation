// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// Creates X.509 v3 certificates (RFC 5280) for every key type.
/// </summary>
/// <remarks>
/// <code>
/// using CertificateWithKey root = X509CertificateBuilder.ForSubject("CN=Root,O=Company").ValidFor(years: 10)
///     .AsAuthority().SelfSign(rootKey);
/// X509Certificate server = X509CertificateBuilder.ForSubject("CN=example.com").ValidFor(days: 90)
///     .AsTlsServer("example.com").WithKey(serverKey.PublicKey).IssueFrom(root);
/// </code>
/// </remarks>
public static class X509CertificateBuilder
{
    /// <summary>
    /// Starts a certificate for a subject.
    /// </summary>
    /// <param name="distinguishedName">The name in the form of RFC 4514, such as <c>CN=Example,O=Company</c>. It can be empty if
    /// the certificate has another name.</param>
    /// <returns>The first stage, which sets the validity.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="distinguishedName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="distinguishedName"/> is not a valid name.</exception>
    public static ICertificateValidityStage ForSubject(string distinguishedName) => ForSubject(X509Name.FromString(distinguishedName));

    /// <summary>
    /// Starts a certificate for a subject.
    /// </summary>
    /// <param name="name">The name, which can be empty if the certificate has another name.</param>
    /// <returns>The first stage, which sets the validity.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    public static ICertificateValidityStage ForSubject(X509Name name) =>
        new CertificateValidityStage(name ?? throw new ArgumentNullException(nameof(name)));
}

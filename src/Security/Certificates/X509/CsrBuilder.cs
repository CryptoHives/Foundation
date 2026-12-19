// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// Creates requests for certificates (PKCS#10, RFC 2986) for every key type that can sign.
/// </summary>
/// <remarks>
/// <code>
/// X509CertificateSigningRequest request = CsrBuilder.ForSubject("CN=example.com").WithDnsName("example.com").Sign(key);
/// </code>
/// </remarks>
public static class CsrBuilder
{
    /// <summary>
    /// Starts a request for a subject.
    /// </summary>
    /// <param name="distinguishedName">The name in the form of RFC 4514, such as <c>CN=Example,O=Company</c>. It can be empty.</param>
    /// <returns>The stage that sets the options and signs.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="distinguishedName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="distinguishedName"/> is not a valid name.</exception>
    public static ICsrStage ForSubject(string distinguishedName) => ForSubject(X509Name.FromString(distinguishedName));

    /// <summary>
    /// Starts a request for a subject.
    /// </summary>
    /// <param name="name">The name, which can be empty.</param>
    /// <returns>The stage that sets the options and signs.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    public static ICsrStage ForSubject(X509Name name) => new CsrStage(name ?? throw new ArgumentNullException(nameof(name)));
}

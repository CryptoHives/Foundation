// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Net;

/// <summary>
/// Sets the options of <see cref="X509CertificateBuilder"/> for common kinds of certificates. The caller can still change them.
/// </summary>
/// <example>
/// <code>
/// X509Certificate certificate = X509CertificateBuilder.ForSubject("CN=example.com")
///     .ValidFor(days: 47)
///     .AsTlsServer("example.com", "www.example.com")
///     .WithKey(publicKey)
///     .IssueFrom(issuer);
/// </code>
/// </example>
public static class CertificateProfiles
{
    /// <summary>
    /// Makes the certificate one of a TLS server.
    /// </summary>
    /// <param name="stage">The stage of the builder.</param>
    /// <param name="hosts">The DNS names and IP addresses of the server. The subject of the certificate can be empty.</param>
    /// <returns>The next stage.</returns>
    /// <remarks>The key only signs. Cipher suites in which the client encrypts with the key of the server are obsolete.</remarks>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">There is no host, or one is invalid.</exception>
    public static IEndEntityStage AsTlsServer(this ICertificateRoleStage stage, params string[] hosts)
    {
        CertificateContent content = CopyContent(stage);
        AddHosts(content, hosts);
        return Create(content, X509EnhancedKeyUsageExtension.OidServerAuthentication);
    }

    /// <summary>
    /// Makes the certificate one of a TLS server that expires within days, and so needs no revocation.
    /// </summary>
    /// <param name="stage">The stage of the builder.</param>
    /// <param name="hosts">The DNS names and IP addresses of the server. The subject of the certificate can be empty.</param>
    /// <returns>The next stage.</returns>
    /// <remarks>
    /// The certificate has no subject key identifier. It does not say that there is no information on its revocation, as some clients
    /// may not know that extension. Add it with <see cref="IEndEntityStage.WithoutRevocationInformation"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">There is no host, or one is invalid.</exception>
    public static IEndEntityStage AsShortLivedTlsServer(this ICertificateRoleStage stage, params string[] hosts) =>
        stage.AsTlsServer(hosts).WithoutSubjectKeyIdentifier();

    /// <summary>
    /// Makes the certificate one of a TLS client.
    /// </summary>
    /// <param name="stage">The stage of the builder.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stage"/> is <c>null</c>.</exception>
    public static IEndEntityStage AsTlsClient(this ICertificateRoleStage stage) =>
        Create(CopyContent(stage), X509EnhancedKeyUsageExtension.OidClientAuthentication);

    /// <summary>
    /// Makes the certificate one of an OPC UA application (OPC 10000-6 section 6.2.2), which is a server, a client or both.
    /// </summary>
    /// <param name="stage">The stage of the builder. The subject needs a common name and an organization.</param>
    /// <param name="applicationUri">The URI of the application, such as <c>urn:host:company:application</c>.</param>
    /// <param name="hosts">The DNS names and IP addresses of the machine.</param>
    /// <returns>The next stage.</returns>
    /// <remarks>The key usage depends on the key, and on whether the certificate is signed with its own key.</remarks>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The URI is not absolute, or there is no host, or one is invalid.</exception>
    public static IEndEntityStage AsOpcUaApplication(this ICertificateRoleStage stage, string applicationUri, params string[] hosts)
    {
        CertificateContent content = CopyContent(stage);
        content.IsOpcUa = true;
        content.Names.Add(X509GeneralName.FromUri(applicationUri));
        AddHosts(content, hosts);
        content.ExtendedKeyUsage = new X509EnhancedKeyUsageExtension(
            [X509EnhancedKeyUsageExtension.OidServerAuthentication, X509EnhancedKeyUsageExtension.OidClientAuthentication]);
        content.AddExtension(X509BasicConstraintsExtension.CreateForEndEntity());
        return new EndEntityStage(content);
    }

    /// <summary>
    /// Makes the certificate one of a CA for OPC UA applications (OPC 10000-6 section 6.2.4).
    /// </summary>
    /// <param name="stage">The stage of the builder. The subject needs a common name.</param>
    /// <param name="maxIntermediates">The highest number of CA certificates between this and the end-entity certificate, or
    /// <c>null</c> for no limit.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stage"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxIntermediates"/> is negative.</exception>
    public static IAuthorityStage AsOpcUaAuthority(this ICertificateRoleStage stage, int? maxIntermediates = null)
    {
        CertificateContent content = CopyContent(stage);
        content.IsOpcUa = true;
        content.BasicConstraints = X509BasicConstraintsExtension.CreateForCertificateAuthority(maxIntermediates);
        return new AuthorityStage(content);
    }

    /// <summary>
    /// Makes the certificate one of an OCSP responder that answers for the CA (RFC 6960 section 4.2.2.2). The CA has to issue it.
    /// </summary>
    /// <param name="stage">The stage of the builder.</param>
    /// <returns>The next stage.</returns>
    /// <remarks>Clients do not check whether the certificate is revoked, so it should expire soon.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="stage"/> is <c>null</c>.</exception>
    public static IEndEntityStage AsOcspResponder(this ICertificateRoleStage stage)
    {
        CertificateContent content = CopyContent(stage);
        content.AddExtension(new X509OcspNoCheckExtension());
        return Create(content, X509EnhancedKeyUsageExtension.OidOcspSigning);
    }

    private static CertificateContent CopyContent(ICertificateRoleStage stage)
    {
        if (stage is null) throw new ArgumentNullException(nameof(stage));
        return (stage as EndEntityStage ?? throw new ArgumentException("The stage is not one of the certificate builder.", nameof(stage))).CopyContent();
    }

    private static EndEntityStage Create(CertificateContent content, string purpose)
    {
        content.KeyUsage = new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature);
        content.ExtendedKeyUsage = new X509EnhancedKeyUsageExtension([purpose]);
        return new EndEntityStage(content);
    }

    private static void AddHosts(CertificateContent content, string[] hosts)
    {
        if (hosts is null) throw new ArgumentNullException(nameof(hosts));
        if (hosts.Length == 0) throw new ArgumentException("There is no host.", nameof(hosts));

        foreach (string host in hosts)
        {
            bool isAddress = Uri.CheckHostName(host) is UriHostNameType.IPv4 or UriHostNameType.IPv6;
            content.Names.Add(isAddress ? X509GeneralName.FromIPAddress(IPAddress.Parse(host)) : X509GeneralName.FromDnsName(host));
        }
    }
}

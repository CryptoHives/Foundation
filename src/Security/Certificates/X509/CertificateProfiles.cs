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
        content.Profile = CertificateProfile.OpcUaApplication;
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
        content.Profile = CertificateProfile.OpcUaAuthority;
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

    /// <summary>
    /// Makes the certificate one for signing code.
    /// </summary>
    /// <param name="stage">The stage of the builder.</param>
    /// <returns>The next stage.</returns>
    /// <remarks>Public CAs need an RSA key with at least 3072 bits or an EC key, which is not checked here.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="stage"/> is <c>null</c>.</exception>
    public static IEndEntityStage AsCodeSigner(this ICertificateRoleStage stage) =>
        Create(CopyContent(stage), X509EnhancedKeyUsageExtension.OidCodeSigning);

    /// <summary>
    /// Makes the certificate one of a time stamping authority (RFC 3161 section 2.3). The key must have no other purpose.
    /// </summary>
    /// <param name="stage">The stage of the builder.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stage"/> is <c>null</c>.</exception>
    public static IEndEntityStage AsTimestampAuthority(this ICertificateRoleStage stage) =>
        Create(CopyContent(stage), X509EnhancedKeyUsageExtension.OidTimeStamping, isCritical: true);

    /// <summary>
    /// Makes the certificate one for signing and encrypting e-mail (S/MIME).
    /// </summary>
    /// <param name="stage">The stage of the builder. The subject can be empty.</param>
    /// <param name="addresses">The e-mail addresses, which must be ASCII.</param>
    /// <returns>The next stage.</returns>
    /// <remarks>
    /// RSA and EC keys sign and encrypt, unless <see cref="ICertificateOptions{TStage}.WithKeyUsage"/> limits them. Other keys do what
    /// their algorithm is for.
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">There is no address, or one is empty or not ASCII.</exception>
    public static IEndEntityStage AsEmail(this ICertificateRoleStage stage, params string[] addresses)
    {
        CertificateContent content = CopyContent(stage);
        if (addresses is null) throw new ArgumentNullException(nameof(addresses));
        if (addresses.Length == 0) throw new ArgumentException("There is no address.", nameof(addresses));

        content.Profile = CertificateProfile.Email;
        content.Names.AddRange(Array.ConvertAll(addresses, X509GeneralName.FromEmail));
        content.ExtendedKeyUsage = new X509EnhancedKeyUsageExtension([X509EnhancedKeyUsageExtension.OidEmailProtection]);
        return new EndEntityStage(content);
    }

    /// <summary>
    /// Makes the certificate one of a workload in SPIFFE (X.509-SVID), which is a TLS server and client.
    /// </summary>
    /// <param name="stage">The stage of the builder. The subject can be empty.</param>
    /// <param name="spiffeId">The identity with a path, such as <c>spiffe://example.com/service</c>.</param>
    /// <returns>The next stage.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="spiffeId"/> is not the identity of a workload.</exception>
    public static IEndEntityStage AsSpiffeWorkload(this ICertificateRoleStage stage, string spiffeId)
    {
        CertificateContent content = CopyContent(stage);
        if (spiffeId is null) throw new ArgumentNullException(nameof(spiffeId));
        if (!IsSpiffeWorkload(spiffeId)) throw new ArgumentException("The SPIFFE ID is malformed or has no path.", nameof(spiffeId));

        content.Profile = CertificateProfile.SpiffeWorkload;
        content.Names.Add(X509GeneralName.FromUri(spiffeId));
        return Create(content, X509EnhancedKeyUsageExtension.OidServerAuthentication, X509EnhancedKeyUsageExtension.OidClientAuthentication);
    }

    /// <summary>
    /// Makes the certificate the identity that a device gets from its manufacturer (IDevID of IEEE 802.1AR).
    /// </summary>
    /// <param name="stage">The stage of the builder. The subject needs the serial number of the device, such as
    /// <c>SERIALNUMBER=1234</c>. Use <see cref="DateTimeOffset.MaxValue"/> as the end of the validity if the identity does not
    /// expire.</param>
    /// <returns>The next stage.</returns>
    /// <remarks>The certificate has no purposes, so that it is not limited to some protocols.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="stage"/> is <c>null</c>.</exception>
    public static IEndEntityStage AsDeviceIdentity(this ICertificateRoleStage stage)
    {
        CertificateContent content = CopyContent(stage);
        content.Profile = CertificateProfile.DeviceIdentity;
        return Create(content);
    }

    private static CertificateContent CopyContent(ICertificateRoleStage stage)
    {
        if (stage is null) throw new ArgumentNullException(nameof(stage));
        return (stage as EndEntityStage ?? throw new ArgumentException("The stage is not one of the certificate builder.", nameof(stage))).CopyContent();
    }

    private static EndEntityStage Create(CertificateContent content, params string[] purposes) => Create(content, purposes, isCritical: false);

    private static EndEntityStage Create(CertificateContent content, string purpose, bool isCritical) => Create(content, [purpose], isCritical);

    private static EndEntityStage Create(CertificateContent content, string[] purposes, bool isCritical)
    {
        content.KeyUsage = new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature);
        if (purposes.Length > 0) content.ExtendedKeyUsage = new X509EnhancedKeyUsageExtension(purposes, isCritical);
        return new EndEntityStage(content);
    }

    // SPIFFE ID sections 2.1 to 2.3
    private static bool IsSpiffeWorkload(string id)
    {
        const string scheme = "spiffe://";
        const int maxLength = 2048;
        const int maxDomainLength = 255;

        if (id.Length > maxLength || !id.StartsWith(scheme, StringComparison.Ordinal)) return false;

        string[] parts = id.Substring(scheme.Length).Split('/');
        if (parts.Length < 2 || parts[0].Length > maxDomainLength) return false;

        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0 || (i > 0 && parts[i] is "." or "..")) return false;
            foreach (char c in parts[i])
            {
                bool isAllowed = c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '-' or '_' || (i > 0 && c is >= 'A' and <= 'Z');
                if (!isAllowed) return false;
            }
        }

        return true;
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

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The first stage of the builder.
/// </summary>
internal sealed class CertificateValidityStage(X509Name subject) : ICertificateValidityStage
{
    public ICertificateRoleStage ValidFor(int years = 0, int days = 0)
    {
        if (years < 0) throw new ArgumentOutOfRangeException(nameof(years));
        if (days < 0 || (years == 0 && days == 0)) throw new ArgumentOutOfRangeException(nameof(days));

        return Create(CertificateValidity.FromNow(start => start.AddYears(years).AddDays(days), TimeSpan.Zero));
    }

    public ICertificateRoleStage ValidFor(TimeSpan duration, TimeSpan backdate = default)
    {
        if (duration < TimeSpan.FromSeconds(1)) throw new ArgumentOutOfRangeException(nameof(duration));
        if (backdate < TimeSpan.Zero || backdate >= duration) throw new ArgumentOutOfRangeException(nameof(backdate));

        return Create(CertificateValidity.FromNow(start => start + duration, backdate));
    }

    public ICertificateRoleStage ValidBetween(DateTimeOffset notBefore, DateTimeOffset notAfter) =>
        Create(CertificateValidity.Between(notBefore, notAfter));

    private EndEntityStage Create(CertificateValidity validity) => new(new CertificateContent(subject, validity));
}

/// <summary>
/// The options for every certificate.
/// </summary>
internal abstract class CertificateStage<TStage>(CertificateContent content) : ICertificateOptions<TStage>
{
    protected CertificateContent Content { get; } = content;

    protected abstract TStage Next { get; }

    public TStage WithDnsName(string name) => WithName(X509GeneralName.FromDnsName(name));

    public TStage WithIPAddress(IPAddress address) => WithName(X509GeneralName.FromIPAddress(address));

    public TStage WithUri(string uri) => WithName(X509GeneralName.FromUri(uri));

    public TStage WithEmail(string address) => WithName(X509GeneralName.FromEmail(address));

    public TStage WithKeyUsage(X509KeyUsageFlags usage)
    {
        Content.KeyUsage = new X509KeyUsageExtension(usage);
        return Next;
    }

    public TStage WithExtendedKeyUsage(params string[] oids)
    {
        Content.ExtendedKeyUsage = new X509EnhancedKeyUsageExtension(oids);
        return Next;
    }

    public TStage WithCrlDistributionPoint(params string[] uris)
    {
        if (uris is null) throw new ArgumentNullException(nameof(uris));

        Content.DistributionPoints.Add(new X509DistributionPoint(Array.ConvertAll(uris, X509GeneralName.FromUri)));
        return Next;
    }

    public TStage WithAuthorityInformation(string? ocspUri = null, string? caIssuersUri = null)
    {
        if (ocspUri is null && caIssuersUri is null) throw new ArgumentException("There is no URI.");

        X509GeneralName? ocsp = ocspUri is null ? null : X509GeneralName.FromUri(ocspUri);
        X509GeneralName? caIssuers = caIssuersUri is null ? null : X509GeneralName.FromUri(caIssuersUri);
        if (ocsp is not null) Content.AuthorityInformation.Add(new X509AccessDescription(X509AccessDescription.OidOcsp, ocsp));
        if (caIssuers is not null) Content.AuthorityInformation.Add(new X509AccessDescription(X509AccessDescription.OidCaIssuers, caIssuers));
        return Next;
    }

    public TStage WithSerialNumber(ReadOnlySpan<byte> bigEndian)
    {
        Content.SetSerialNumber(bigEndian, nameof(bigEndian));
        return Next;
    }

    public TStage WithoutSubjectKeyIdentifier()
    {
        Content.HasSubjectKeyIdentifier = false;
        return Next;
    }

    public TStage WithExtension(X509Extension extension)
    {
        Content.AddExtension(extension);
        return Next;
    }

    public TStage SignedWith(CertificateSignatureAlgorithm algorithm)
    {
        Content.Algorithm = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
        return Next;
    }

    public ICertificateIssueStage WithKey(CertificatePublicKey key) =>
        WithKey(key, CertificatePublicKey.MinRsaSigningBits, $"An RSA key needs 2048 bits, unless it is set with {nameof(WithLegacyKey)}.");

    public ICertificateIssueStage WithLegacyKey(CertificatePublicKey key) =>
        WithKey(key, CertificatePublicKey.MinLegacyRsaSigningBits, "An RSA key needs at least 1024 bits.");

    public CertificateWithKey SelfSign(CertificateKey key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return Content.Sign(key.PublicKey, null, key, nameof(SelfSignAsync)).WithKey(key);
    }

    public async Task<CertificateWithKey> SelfSignAsync(CertificateKey key, CancellationToken cancellationToken = default)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return (await Content.SignAsync(key.PublicKey, null, key, cancellationToken).ConfigureAwait(false)).WithKey(key);
    }

    private TStage WithName(X509GeneralName name)
    {
        Content.Names.Add(name);
        return Next;
    }

    private CertificateIssueStage WithKey(CertificatePublicKey key, int minRsaBits, string message)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (key.Algorithm == CertificateKeyAlgorithm.Rsa && key.KeySizeBits < minRsaBits) throw new ArgumentException(message, nameof(key));

        return new CertificateIssueStage(new CertificateContent(Content), key);
    }
}

/// <summary>
/// The options for an end-entity certificate.
/// </summary>
internal sealed class EndEntityStage(CertificateContent content) : CertificateStage<IEndEntityStage>(content), ICertificateRoleStage
{
    protected override IEndEntityStage Next => this;

    public IEndEntityStage WithoutRevocationInformation()
    {
        Content.HasRevocationInformation = false;
        return this;
    }

    /// <summary>
    /// Copies the options for another stage.
    /// </summary>
    public CertificateContent CopyContent() => new(Content);

    public IAuthorityStage AsAuthority(int? maxIntermediates = null) =>
        new AuthorityStage(new CertificateContent(Content) {
            BasicConstraints = X509BasicConstraintsExtension.CreateForCertificateAuthority(maxIntermediates)
        });
}

/// <summary>
/// The options for the certificate of a CA.
/// </summary>
internal sealed class AuthorityStage(CertificateContent content) : CertificateStage<IAuthorityStage>(content), IAuthorityStage
{
    protected override IAuthorityStage Next => this;

    public IAuthorityStage WithNameConstraints(X509NameConstraintsExtension constraints)
    {
        Content.NameConstraints = constraints ?? throw new ArgumentNullException(nameof(constraints));
        return this;
    }
}

/// <summary>
/// The last stage of a certificate that is signed by a CA.
/// </summary>
internal sealed class CertificateIssueStage(CertificateContent content, CertificatePublicKey key) : ICertificateIssueStage
{
    public X509Certificate IssueFrom(CertificateWithKey issuer)
    {
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));
        return content.Sign(key, issuer.Certificate, issuer.Key, nameof(IssueFromAsync));
    }

    public async Task<X509Certificate> IssueFromAsync(CertificateWithKey issuer, CancellationToken cancellationToken = default)
    {
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));
        return await content.SignAsync(key, issuer.Certificate, issuer.Key, cancellationToken).ConfigureAwait(false);
    }
}

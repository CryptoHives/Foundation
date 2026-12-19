// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Linq;
using System.Net;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CertificateProfileTests
{
    private const string ApplicationUri = "urn:host:Company:App";
    private const X509KeyUsageFlags OpcUaRsaUsage = X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation
        | X509KeyUsageFlags.KeyEncipherment | X509KeyUsageFlags.DataEncipherment;

    private static readonly DateTimeOffset _start = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Test]
    public void TlsServer()
    {
        using var key = new TestKey("RSA");
        CertificateWithKey root = Subject("CN=Root").AsAuthority().SelfSign(key.Key);

        X509Certificate certificate = Subject("").AsTlsServer("example.com", "*.example.com", "192.0.2.1", "::1").WithKey(key.Key.PublicKey).IssueFrom(root);

        X509SubjectAlternativeNameExtension names = certificate.Extensions.Get<X509SubjectAlternativeNameExtension>()!;
        Assert.That(names.Critical, Is.True);
        Assert.That(names.Names, Is.EqualTo(new[] {
            X509GeneralName.FromDnsName("example.com"), X509GeneralName.FromDnsName("*.example.com"),
            X509GeneralName.FromIPAddress(IPAddress.Parse("192.0.2.1")), X509GeneralName.FromIPAddress(IPAddress.IPv6Loopback)
        }));
        AssertUsage(certificate, X509KeyUsageFlags.DigitalSignature, X509EnhancedKeyUsageExtension.OidServerAuthentication);
        Assert.That(certificate.Extensions.Get<X509SubjectKeyIdentifierExtension>(), Is.Not.Null);
        AssertValid(certificate, root, ChainValidationOptions.ForTlsServer("a.example.com"));
        AssertValid(certificate, root, ChainValidationOptions.ForTlsServer("192.0.2.1"));
    }

    [Test]
    public void ShortLivedTlsServerIsRenewed()
    {
        using var key = new TestKey("Ed25519");
        using var newKey = new TestKey("P-256");
        CertificateWithKey root = Subject("CN=Root").AsAuthority().SelfSign(key.Key);
        IEndEntityStage builder = X509CertificateBuilder.ForSubject("").ValidFor(TimeSpan.FromHours(160), TimeSpan.FromHours(1))
            .AsShortLivedTlsServer("example.com");

        X509Certificate first = builder.WithKey(key.Key.PublicKey).IssueFrom(root);
        X509Certificate second = builder.WithoutRevocationInformation().WithKey(newKey.Key.PublicKey).IssueFrom(root);

        Assert.That(first.NotAfter - first.NotBefore, Is.EqualTo(TimeSpan.FromHours(160) - TimeSpan.FromSeconds(1)));
        Assert.That(first.Extensions.Get<X509SubjectKeyIdentifierExtension>(), Is.Null);
        Assert.That(first.Extensions.Get<X509CrlDistributionPointsExtension>(), Is.Null);
        Assert.That(first.Extensions.Get<X509AuthorityInformationAccessExtension>(), Is.Null);
        Assert.That(first.Extensions.Get<X509NoRevocationAvailableExtension>(), Is.Null);
        Assert.That(second.Extensions.Get<X509NoRevocationAvailableExtension>(), Is.Not.Null);
        Assert.That(second.PublicKey, Is.EqualTo(newKey.Key.PublicKey));
        Assert.That(second.SerialNumber.ToArray(), Is.Not.EqualTo(first.SerialNumber.ToArray()));
    }

    [Test]
    public void TlsClient()
    {
        using var key = new TestKey("P-256");
        X509Certificate certificate = Subject("CN=client").AsTlsClient().SelfSign(key.Key).Certificate;

        AssertUsage(certificate, X509KeyUsageFlags.DigitalSignature, X509EnhancedKeyUsageExtension.OidClientAuthentication);
    }

    [TestCase("RSA", OpcUaRsaUsage)]
    [TestCase("P-256", X509KeyUsageFlags.DigitalSignature)]
    [TestCase("Ed25519", X509KeyUsageFlags.DigitalSignature)]
    public void OpcUaApplication(string keyName, X509KeyUsageFlags usage)
    {
        using var key = new TestKey(keyName);
        CertificateWithKey root = Subject("CN=Root").AsOpcUaAuthority(0).SelfSign(key.Key);
        IEndEntityStage builder = Subject("CN=App,O=Company").AsOpcUaApplication(ApplicationUri, "host");

        X509Certificate selfSigned = builder.SelfSign(key.Key).Certificate;
        X509Certificate issued = builder.WithKey(key.Key.PublicKey).IssueFrom(root);

        foreach (X509Certificate certificate in new[] { selfSigned, issued })
        {
            AssertUsage(
                certificate,
                certificate == selfSigned ? usage | X509KeyUsageFlags.KeyCertSign : usage,
                X509EnhancedKeyUsageExtension.OidServerAuthentication,
                X509EnhancedKeyUsageExtension.OidClientAuthentication);
            Assert.That(
                certificate.Extensions.Get<X509SubjectAlternativeNameExtension>()!.Names,
                Is.EqualTo(new[] { X509GeneralName.FromUri(ApplicationUri), X509GeneralName.FromDnsName("host") }));
            Assert.That(certificate.Extensions.Get<X509BasicConstraintsExtension>()!.CertificateAuthority, Is.False);
        }

        AssertNamesOwnKey(selfSigned);
        AssertNamesOwnKey(root.Certificate);
        AssertUsage(root.Certificate, X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign);
        AssertValid(issued, root, ChainValidationOptions.ForTlsClient());
        AssertValid(issued, root, ChainValidationOptions.ForTlsServer("host"));
        Assert.That(
            X509CrlBuilder.WithNumber(1).ValidBetween(_start, _start.AddDays(1)).IssueFrom(root).Verify(root.Certificate, _start),
            Is.EqualTo(CrlVerificationStatus.Valid));
    }

    [Test]
    public void OpcUaAuthorityKeyIdentifierFollowsCustomSubjectKeyIdentifier()
    {
        using var key = new TestKey("Ed25519");
        X509Certificate certificate = Subject("CN=Root").AsOpcUaAuthority().WithExtension(new X509SubjectKeyIdentifierExtension([1, 2])).SelfSign(key.Key).Certificate;

        AssertNamesOwnKey(certificate);
    }

    [Test]
    public void OcspResponder()
    {
        using var key = new TestKey("P-256");
        CertificateWithKey root = Subject("CN=Root").AsAuthority().SelfSign(key.Key);
        X509Certificate certificate = Subject("CN=OCSP").AsOcspResponder().WithKey(key.Key.PublicKey).IssueFrom(root);

        AssertUsage(certificate, X509KeyUsageFlags.DigitalSignature, X509EnhancedKeyUsageExtension.OidOcspSigning);
        Assert.That(certificate.Extensions.Get<X509OcspNoCheckExtension>(), Is.Not.Null);
    }

    [Test]
    public void CodeSigner()
    {
        using var key = new TestKey("P-256");
        X509Certificate certificate = Subject("CN=Publisher").AsCodeSigner()
            .WithExtension(new X509CertificatePoliciesExtension([new X509PolicyInformation(X509PolicyInformation.OidCodeSigning)]))
            .SelfSign(key.Key).Certificate;

        AssertUsage(certificate, X509KeyUsageFlags.DigitalSignature, X509EnhancedKeyUsageExtension.OidCodeSigning);
        Assert.That(certificate.Extensions.Get<X509CertificatePoliciesExtension>()!.Policies[0].Oid, Is.EqualTo("2.23.140.1.4.1"));
    }

    [Test]
    public void TimestampAuthority()
    {
        using var key = new TestKey("RSA");
        X509Certificate certificate = Subject("CN=TSA").AsTimestampAuthority().SelfSign(key.Key).Certificate;

        AssertUsage(certificate, X509KeyUsageFlags.DigitalSignature, X509EnhancedKeyUsageExtension.OidTimeStamping);
        Assert.That(certificate.Extensions.Get<X509EnhancedKeyUsageExtension>()!.Critical, Is.True);
        Assert.DoesNotThrow(() => Org.BouncyCastle.Tsp.TspUtil.ValidateCertificate(
            new Org.BouncyCastle.X509.X509CertificateParser().ReadCertificate(certificate.ExportDer())));
    }

    [TestCase("RSA", X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment)]
    [TestCase("P-256", X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyAgreement)]
    [TestCase("Ed25519", X509KeyUsageFlags.DigitalSignature)]
    [TestCase("ML-DSA", X509KeyUsageFlags.DigitalSignature)]
    public void Email(string keyName, X509KeyUsageFlags usage)
    {
        using var key = new TestKey(keyName);
        X509Certificate certificate = Subject("").AsEmail("a@example.com", "b@example.com").SelfSign(key.Key).Certificate;

        AssertUsage(certificate, usage, X509EnhancedKeyUsageExtension.OidEmailProtection);
        Assert.That(
            certificate.Extensions.Get<X509SubjectAlternativeNameExtension>()!.Names,
            Is.EqualTo(new[] { X509GeneralName.FromEmail("a@example.com"), X509GeneralName.FromEmail("b@example.com") }));
    }

    [Test]
    public void SpiffeWorkload()
    {
        const string id = "spiffe://example.com/ns/Prod/api_1";
        using var key = new TestKey("P-256");
        X509Certificate certificate = Subject("").AsSpiffeWorkload(id).WithDnsName("api.example.com").SelfSign(key.Key).Certificate;

        AssertUsage(
            certificate,
            X509KeyUsageFlags.DigitalSignature,
            X509EnhancedKeyUsageExtension.OidServerAuthentication,
            X509EnhancedKeyUsageExtension.OidClientAuthentication);
        X509SubjectAlternativeNameExtension names = certificate.Extensions.Get<X509SubjectAlternativeNameExtension>()!;
        Assert.That(names.Critical, Is.True);
        Assert.That(names.Names[0], Is.EqualTo(X509GeneralName.FromUri(id)));
        Assert.That(() => Subject("").AsSpiffeWorkload(id).WithUri("urn:a").SelfSign(key.Key), Throws.InvalidOperationException);
    }

    [TestCase("spiffe://example.com")]
    [TestCase("spiffe://example.com/")]
    [TestCase("spiffe://example.com/a/")]
    [TestCase("spiffe://example.com/a//b")]
    [TestCase("spiffe://example.com/../a")]
    [TestCase("spiffe://example.com/a%20b")]
    [TestCase("spiffe://example.com:8080/a")]
    [TestCase("spiffe://Example.com/a")]
    [TestCase("spiffe:///a")]
    [TestCase("https://example.com/a")]
    public void MalformedSpiffeIdIsRejected(string id) => Assert.Throws<ArgumentException>(() => Subject("").AsSpiffeWorkload(id));

    [Test]
    public void DeviceIdentity()
    {
        using var key = new TestKey("P-256");
        X509Certificate certificate = X509CertificateBuilder.ForSubject("SERIALNUMBER=1234,O=Company").ValidBetween(_start, DateTimeOffset.MaxValue)
            .AsDeviceIdentity().SelfSign(key.Key).Certificate;

        AssertUsage(certificate, X509KeyUsageFlags.DigitalSignature);
        Assert.That(certificate.NotAfter, Is.EqualTo(new DateTimeOffset(9999, 12, 31, 23, 59, 59, TimeSpan.Zero)));
        Assert.That(() => Subject("CN=1234").AsDeviceIdentity().SelfSign(key.Key), Throws.InvalidOperationException);
    }

    [Test]
    public void OptionsCanBeChanged()
    {
        using var key = new TestKey("RSA");
        ICertificateRoleStage stage = Subject("CN=App,O=Company");
        X509Certificate server = stage.AsTlsServer("host").WithExtendedKeyUsage(
            X509EnhancedKeyUsageExtension.OidServerAuthentication, X509EnhancedKeyUsageExtension.OidClientAuthentication).SelfSign(key.Key).Certificate;
        X509Certificate client = stage.AsTlsClient().SelfSign(key.Key).Certificate;
        X509Certificate application = stage.AsOpcUaApplication(ApplicationUri, "host").WithKeyUsage(X509KeyUsageFlags.DigitalSignature).SelfSign(key.Key).Certificate;

        Assert.That(server.Extensions.Get<X509EnhancedKeyUsageExtension>()!.Purposes, Has.Count.EqualTo(2));
        Assert.That(client.Extensions.Get<X509SubjectAlternativeNameExtension>(), Is.Null);
        Assert.That(application.Extensions.Get<X509KeyUsageExtension>()!.KeyUsages, Is.EqualTo(X509KeyUsageFlags.DigitalSignature));
    }

    [Test]
    public void InvalidProfilesAreRejected()
    {
        using var keys = new TestKey("Ed25519");
        CertificateKey key = keys.Key;
        Assert.Throws<ArgumentNullException>(() => CertificateProfiles.AsTlsClient(null!));
        Assert.Throws<ArgumentException>(() => Subject("CN=a").AsTlsServer());
        Assert.Throws<ArgumentNullException>(() => Subject("CN=a").AsTlsServer(null!));
        Assert.That(() => Subject("CN=a").AsTlsServer("b\u00FCcher.example"), Throws.InstanceOf<ArgumentException>());
        Assert.That(() => Subject("CN=a").AsTlsServer([null!]), Throws.InstanceOf<ArgumentException>());
        Assert.Throws<ArgumentException>(() => Subject("CN=a,O=b").AsOpcUaApplication(ApplicationUri));
        Assert.Throws<ArgumentException>(() => Subject("CN=a,O=b").AsOpcUaApplication("app", "host"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Subject("CN=a").AsOpcUaAuthority(-1));
        Assert.Throws<ArgumentException>(() => Subject("CN=a").AsEmail());
        Assert.Throws<ArgumentNullException>(() => Subject("CN=a").AsEmail(null!));
        Assert.Throws<ArgumentNullException>(() => Subject("CN=a").AsSpiffeWorkload(null!));

        Rejected(() => Subject("O=b").AsOpcUaApplication(ApplicationUri, "host").SelfSign(key), "common name");
        Rejected(() => Subject("CN=a").AsOpcUaApplication(ApplicationUri, "host").SelfSign(key), "organization");
        Rejected(() => Subject("CN=a,O=b").AsOpcUaApplication(ApplicationUri, "host").WithUri("urn:b").SelfSign(key), "only URI");
        Rejected(() => Subject("O=b").AsOpcUaAuthority().SelfSign(key), "common name");
        Rejected(
            () => Subject("CN=a").AsShortLivedTlsServer("a").WithoutRevocationInformation().WithAuthorityInformation("http://a").SelfSign(key), "without revocation");

        static void Rejected(Func<object> action, string message) =>
            Assert.That(() => action(), Throws.InvalidOperationException.With.Message.Contains(message));
    }

    private static void AssertValid(X509Certificate certificate, CertificateWithKey root, ChainValidationOptions options)
    {
        options.TrustAnchors = [root.Certificate];
        options.Time = _start;
        options.Revocation = RevocationRequirement.None;
        Assert.That(X509ChainValidator.Validate(certificate, options).Status, Is.EqualTo(ChainValidationStatus.Valid));
    }

    private static ICertificateRoleStage Subject(string name) => X509CertificateBuilder.ForSubject(name).ValidBetween(_start, _start.AddDays(30));

    private static void AssertUsage(X509Certificate certificate, X509KeyUsageFlags usage, params string[] purposes)
    {
        Assert.That(certificate.Extensions.Get<X509KeyUsageExtension>()!.KeyUsages, Is.EqualTo(usage));
        Assert.That(certificate.Extensions.Get<X509EnhancedKeyUsageExtension>()?.Purposes ?? [], Is.EqualTo(purposes));
    }

    private static void AssertNamesOwnKey(X509Certificate certificate) => Assert.That(
        certificate.Extensions.Get<X509AuthorityKeyIdentifierExtension>()!.KeyIdentifier!.Value.ToArray(),
        Is.EqualTo(certificate.Extensions.Get<X509SubjectKeyIdentifierExtension>()!.SubjectKeyIdentifierBytes.ToArray()));
}

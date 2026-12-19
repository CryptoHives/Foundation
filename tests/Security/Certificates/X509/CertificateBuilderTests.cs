// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#pragma warning disable CS0618 // The options for legacy devices are tested too
#pragma warning disable SYSLIB0057 // The replacement does not exist on all targets
#pragma warning disable SYSLIB5006 // The ML-DSA support of the platform is for evaluation

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Certificates.X509;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Dsa = CryptoHives.Foundation.Security.Cryptography.Dsa;
using Kem = CryptoHives.Foundation.Security.Cryptography.Kem;
using Platform = System.Security.Cryptography.X509Certificates;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CertificateBuilderTests
{
    private static readonly DateTimeOffset _start = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly Dictionary<string, RSAParameters> _rsaParameters = new() {
        ["RSA"] = CreateRsaParameters(2048),
        ["RSA 1024"] = CreateRsaParameters(1024)
    };

    private static readonly string[] _signingKeys = ["RSA", "P-256", "P-384", "P-521", "Ed25519", "Ed448", "ML-DSA", "SLH-DSA"];

    private static readonly CertificatePublicKey _x25519 = CertificatePublicKey.Create(KnownOids.X25519, default, [9, .. new byte[31]]);
    private static readonly CertificatePublicKey _mlKem = CreateMLKemKey();

    private static IEnumerable<TestCaseData> IssuersAndKeys() =>
        from issuer in _signingKeys from key in _signingKeys.Concat(["X25519", "ML-KEM"]) select new TestCaseData(issuer, key);

    [TestCaseSource(nameof(_signingKeys))]
    public void EveryKeySelfSigns(string name)
    {
        using var keys = new TestKey(name);
        CertificateWithKey root = Root().SelfSign(keys.Key);

        Assert.That(root.Key, Is.SameAs(keys.Key));
        Assert.That(root.Certificate.VerifySelfSigned(), Is.True);
        Assert.That(root.Certificate.SignatureAlgorithmOid, Is.EqualTo(keys.Key.DefaultSignatureAlgorithm!.Oid));
        Assert.That(root.Certificate.Issuer.Encoded.ToArray(), Is.EqualTo(root.Certificate.Subject.Encoded.ToArray()));

        Org.BouncyCastle.X509.X509Certificate bouncyCastle =
            new Org.BouncyCastle.X509.X509CertificateParser().ReadCertificate(root.Certificate.RawDer.ToArray());
        Assert.DoesNotThrow(() => bouncyCastle.Verify(bouncyCastle.GetPublicKey()));
    }

    [TestCaseSource(nameof(IssuersAndKeys))]
    public void EveryIssuerSignsEveryKey(string issuerName, string keyName)
    {
        using var issuer = new TestKey(issuerName);
        using TestKey? key = keyName is "X25519" or "ML-KEM" ? null : new TestKey(keyName);
        CertificatePublicKey publicKey = key?.Key.PublicKey ?? (keyName == "X25519" ? _x25519 : _mlKem);
        CertificateWithKey root = Root().SelfSign(issuer.Key);

        X509Certificate leaf = Leaf().WithKey(publicKey).IssueFrom(root);

        Assert.That(leaf.VerifySignature(root.Certificate), Is.True);
        Assert.That(leaf.PublicKey, Is.EqualTo(publicKey));
        Assert.That(leaf.Issuer, Is.EqualTo(root.Certificate.Subject));
        Assert.That(leaf.Extensions.Get<X509KeyUsageExtension>()!.KeyUsages, Is.EqualTo(keyName switch {
            "X25519" => X509KeyUsageFlags.KeyAgreement,
            "ML-KEM" => X509KeyUsageFlags.KeyEncipherment,
            _ => X509KeyUsageFlags.DigitalSignature
        }));
        Assert.That(X509ChainValidator.Validate(leaf, [], [root.Certificate], validationTime: _start).Status, Is.EqualTo(ChainValidationStatus.Valid));
    }

    [TestCase("RSA")]
    [TestCase("P-256")]
    [TestCase("P-521")]
    public void PlatformAcceptsChain(string name)
    {
        using var rootKey = new TestKey(name);
        using var authorityKey = new TestKey("P-384");
        using var leafKey = new TestKey("RSA");
        CertificateWithKey root = X509CertificateBuilder.ForSubject("CN=Root,O=Test").ValidFor(years: 1).AsAuthority(1).SelfSign(rootKey.Key);
        X509Certificate authority = X509CertificateBuilder.ForSubject("CN=CA").ValidFor(days: 90).AsAuthority(0).WithKey(authorityKey.Key.PublicKey).IssueFrom(root);
        X509Certificate leaf = X509CertificateBuilder.ForSubject("CN=host").ValidFor(TimeSpan.FromHours(160), TimeSpan.FromHours(1))
            .WithDnsName("host.example")
            .WithExtendedKeyUsage(X509EnhancedKeyUsageExtension.OidServerAuthentication)
            .WithKey(leafKey.Key.PublicKey)
            .IssueFrom(authority.WithKey(authorityKey.Key));

        AssertPlatformChain(leaf, authority, root.Certificate);
    }

    [Test]
    public void IssuerNameOfPlatformCertificateIsCopied()
    {
        using RSA rsa = ImportRsa("RSA");
        var request = new Platform.CertificateRequest("CN=Root, O=Test, C=US", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new Platform.X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new Platform.X509SubjectKeyIdentifierExtension([1, 2, 3], false));
        using Platform.X509Certificate2 platform = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        X509Certificate root = X509CertificateParser.ParseDer(platform.RawData);
        using CertificateKey key = CertificateKey.Create(rsa);

        X509Certificate leaf = X509CertificateBuilder.ForSubject("CN=host").ValidFor(days: 1).WithKey(key.PublicKey).IssueFrom(root.WithKey(key));

        Assert.That(leaf.Issuer.Encoded.ToArray(), Is.EqualTo(platform.SubjectName.RawData));
        Assert.That(leaf.Extensions.Get<X509AuthorityKeyIdentifierExtension>()!.KeyIdentifier!.Value.ToArray(), Is.EqualTo(new byte[] { 1, 2, 3 }));
        AssertPlatformChain(leaf, root);
    }

#if NET10_0_OR_GREATER
    [Test]
    public void PlatformVerifiesMLDsa()
    {
        if (!MLDsa.IsSupported) Assert.Ignore("The platform has no ML-DSA.");

        using var key = new TestKey("ML-DSA");
        X509Certificate certificate = Root().SelfSign(key.Key).Certificate;
        using Platform.X509Certificate2 platform = Platform.X509CertificateLoader.LoadCertificate(certificate.RawDer.Span);
        using MLDsa publicKey = platform.GetMLDsaPublicKey()!;

        Assert.That(publicKey.VerifyData(certificate.TbsCertificateDer.Span, certificate.SignatureValue.Span), Is.True);
    }
#endif

    [Test]
    public void AuthorityHasDefaults()
    {
        using var key = new TestKey("P-256");
        X509Certificate certificate = Validity("CN=Root").AsAuthority(2).SelfSign(key.Key).Certificate;

        Assert.That(certificate.Version, Is.EqualTo(3));
        Assert.That(certificate.Extensions.Select(e => (e.OidValue, e.Critical)), Is.EqualTo(new[] {
            (X509BasicConstraintsExtension.ExtensionOid, true),
            (X509KeyUsageExtension.ExtensionOid, true),
            (X509SubjectKeyIdentifierExtension.ExtensionOid, false)
        }));
        Assert.That(certificate.Extensions.Get<X509BasicConstraintsExtension>()!.PathLengthConstraint, Is.EqualTo(2));
        Assert.That(
            certificate.Extensions.Get<X509KeyUsageExtension>()!.KeyUsages,
            Is.EqualTo(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign));
        Assert.That(
            certificate.Extensions.Get<X509SubjectKeyIdentifierExtension>()!.RawDataMemory.ToArray(),
            Is.EqualTo(new X509SubjectKeyIdentifierExtension(key.Key.PublicKey).RawDataMemory.ToArray()));
    }

    [Test]
    public void OptionsAreWritten()
    {
        using var keys = new TestKey("P-256");
        CertificateWithKey root = Root().SelfSign(keys.Key);
        var policies = new X509CertificatePoliciesExtension([new("1.2.3")]);

        X509Certificate certificate = Leaf()
            .WithDnsName("example.com")
            .WithIPAddress(IPAddress.IPv6Loopback)
            .WithUri("urn:example:app")
            .WithEmail("user@example.com")
            .WithKeyUsage(X509KeyUsageFlags.KeyAgreement)
            .WithExtendedKeyUsage(X509EnhancedKeyUsageExtension.OidCodeSigning)
            .WithExtendedKeyUsage(X509EnhancedKeyUsageExtension.OidClientAuthentication)
            .WithCrlDistributionPoint("http://example.com/1", "http://example.com/2")
            .WithCrlDistributionPoint("http://example.com/3")
            .WithAuthorityInformation("http://example.com/ocsp", "http://example.com/ca")
            .WithSerialNumber([0, 0, 0x80, 1])
            .WithExtension(policies)
            .WithExtension(new X509Extension("1.2.3.4", [5, 0], true))
            .SignedWith(CertificateSignatureAlgorithm.ECDsaSha512)
            .WithKey(keys.Key.PublicKey)
            .IssueFrom(root);

        X509ExtensionCollection extensions = certificate.Extensions;
        X509SubjectAlternativeNameExtension names = extensions.Get<X509SubjectAlternativeNameExtension>()!;
        Assert.That(names.Critical, Is.False);
        Assert.That(names.Names, Is.EqualTo(new[] {
            X509GeneralName.FromDnsName("example.com"), X509GeneralName.FromIPAddress(IPAddress.IPv6Loopback),
            X509GeneralName.FromUri("urn:example:app"), X509GeneralName.FromEmail("user@example.com")
        }));
        Assert.That(extensions.Get<X509KeyUsageExtension>()!.KeyUsages, Is.EqualTo(X509KeyUsageFlags.KeyAgreement));
        Assert.That(extensions.Get<X509EnhancedKeyUsageExtension>()!.Purposes, Is.EqualTo(new[] { X509EnhancedKeyUsageExtension.OidClientAuthentication }));
        Assert.That(extensions.Get<X509CrlDistributionPointsExtension>()!.DistributionPoints.Select(p => p.FullName.Count), Is.EqualTo(new[] { 2, 1 }));
        Assert.That(extensions.Get<X509AuthorityInformationAccessExtension>()!.EnumerateOcspUris(), Is.EqualTo(new[] { "http://example.com/ocsp" }));
        Assert.That(extensions.Get<X509CertificatePoliciesExtension>()!.Policies[0].Oid, Is.EqualTo("1.2.3"));
        Assert.That(extensions["1.2.3.4"]!.Critical, Is.True);
        Assert.That(certificate.SerialNumber.ToArray(), Is.EqualTo(new byte[] { 0, 0x80, 1 }));
        Assert.That(certificate.SignatureAlgorithmOid, Is.EqualTo(CertificateSignatureAlgorithm.ECDsaSha512.Oid));
        Assert.That(certificate.VerifySignature(root.Certificate), Is.True);
    }

    [Test]
    public void EmptySubjectMakesAlternativeNameCritical()
    {
        using var key = new TestKey("Ed25519");
        X509Certificate certificate = Validity("").WithDnsName("example.com").SelfSign(key.Key).Certificate;

        Assert.That(certificate.Subject, Is.EqualTo(X509Name.Empty));
        Assert.That(certificate.Extensions.Get<X509SubjectAlternativeNameExtension>()!.Critical, Is.True);
    }

    [Test]
    public void BuilderIsReusable()
    {
        using var key = new TestKey("Ed25519");
        CertificateWithKey root = Root().SelfSign(key.Key);
        IEndEntityStage builder = Leaf().WithDnsName("a.example");
        ICertificateIssueStage issue = builder.WithKey(key.Key.PublicKey);
        builder.WithDnsName("b.example");

        X509Certificate first = issue.IssueFrom(root);
        X509Certificate second = issue.IssueFrom(root);
        X509Certificate third = builder.WithKey(_x25519).IssueFrom(root);

        Assert.That(first.SerialNumber.ToArray(), Is.Not.EqualTo(second.SerialNumber.ToArray()));
        Assert.That(first.SerialNumber.Length, Is.EqualTo(16));
        Assert.That(first.SerialNumber.Span[0], Is.InRange(1, 0x7F));
        Assert.That(first.Extensions.Get<X509SubjectAlternativeNameExtension>()!.Names, Has.Count.EqualTo(1));
        Assert.That(third.Extensions.Get<X509SubjectAlternativeNameExtension>()!.Names, Has.Count.EqualTo(2));
        Assert.That(third.Extensions.Get<X509KeyUsageExtension>()!.KeyUsages, Is.EqualTo(X509KeyUsageFlags.KeyAgreement));
    }

    [Test]
    public void ValidityIsInclusive()
    {
        using var key = new TestKey("Ed25519");
        var backdate = TimeSpan.FromHours(2);
        foreach ((ICertificateRoleStage stage, TimeSpan duration, TimeSpan early) in new[] {
            (X509CertificateBuilder.ForSubject("CN=a").ValidFor(days: 47), TimeSpan.FromDays(47), TimeSpan.Zero),
            (X509CertificateBuilder.ForSubject("CN=a").ValidFor(TimeSpan.FromHours(160)), TimeSpan.FromHours(160), TimeSpan.Zero),
            (X509CertificateBuilder.ForSubject("CN=a").ValidFor(TimeSpan.FromHours(160), backdate), TimeSpan.FromHours(160), backdate)
        })
        {
            DateTimeOffset before = DateTimeOffset.UtcNow.AddSeconds(-1) - early;
            X509Certificate certificate = stage.SelfSign(key.Key).Certificate;

            Assert.That(certificate.NotAfter - certificate.NotBefore, Is.EqualTo(duration - TimeSpan.FromSeconds(1)));
            Assert.That(certificate.NotBefore, Is.InRange(before, DateTimeOffset.UtcNow - early));
        }

        X509Certificate years = X509CertificateBuilder.ForSubject("CN=a").ValidFor(years: 3).SelfSign(key.Key).Certificate;
        Assert.That(years.NotAfter.AddSeconds(1), Is.EqualTo(years.NotBefore.AddYears(3)));
    }

    [Test]
    public void ValidityUsesWholeSecondsAndBothTimeFormats()
    {
        using var key = new TestKey("Ed25519");
        var local = new DateTimeOffset(2049, 12, 31, 23, 59, 59, 999, TimeSpan.FromHours(-1));
        X509Certificate certificate = X509CertificateBuilder.ForSubject("CN=a").ValidBetween(_start.AddMilliseconds(5), local).SelfSign(key.Key).Certificate;
        Assert.That(certificate.NotBefore, Is.EqualTo(_start));
        Assert.That(certificate.NotAfter, Is.EqualTo(new DateTimeOffset(2050, 1, 1, 0, 59, 59, TimeSpan.Zero)));

        certificate = X509CertificateBuilder.ForSubject("CN=a").ValidBetween(_start, DateTimeOffset.MaxValue).SelfSign(key.Key).Certificate;
        Assert.That(certificate.TbsCertificateDer.Span.IndexOf((ReadOnlySpan<byte>)[0x18, 0x0F, .. "99991231235959Z"u8]), Is.Positive);
        Assert.That(certificate.TbsCertificateDer.Span.IndexOf((ReadOnlySpan<byte>)[0x17, 0x0D, .. "260102030405Z"u8]), Is.Positive);
    }

    [Test]
    public void SelfSignedApplicationCanHaveKeyCertSign()
    {
        using var key = new TestKey("RSA");
        X509Certificate certificate = Leaf()
            .WithKeyUsage(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyCertSign)
            .WithExtension(X509BasicConstraintsExtension.CreateForEndEntity())
            .WithExtension(X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier(new X509SubjectKeyIdentifierExtension(key.Key.PublicKey)))
            .SelfSign(key.Key).Certificate;

        Assert.That(certificate.VerifySelfSigned(), Is.True);
        Assert.That(certificate.Extensions.Get<X509BasicConstraintsExtension>()!.CertificateAuthority, Is.False);
    }

    [Test]
    public void WeakKeyNeedsLegacyOption()
    {
        using var strong = new TestKey("RSA");
        using RSA rsa = ImportRsa("RSA 1024");
        using CertificateKey weak = CertificateKey.CreateLegacy(rsa);
        CertificateWithKey root = Root().SelfSign(strong.Key);

        Assert.Throws<ArgumentException>(() => Leaf().WithKey(weak.PublicKey));
        Assert.That(Leaf().WithLegacyKey(weak.PublicKey).IssueFrom(root).VerifySignature(root.Certificate), Is.True);
        X509Certificate selfSigned = Leaf().SignedWith(CertificateSignatureAlgorithm.RsaPkcs1Sha1).SelfSign(weak).Certificate;
        Assert.That(selfSigned.SignatureAlgorithmOid, Is.EqualTo(CertificateSignatureAlgorithm.RsaPkcs1Sha1.Oid));
        Assert.Throws<ArgumentException>(() => Leaf().SignedWith(CertificateSignatureAlgorithm.RsaPkcs1Sha1).SelfSign(strong.Key));
    }

    [Test]
    public void InvalidArgumentsAreRejected()
    {
        ICertificateValidityStage validity = X509CertificateBuilder.ForSubject("CN=a");
        Invalid(() => X509CertificateBuilder.ForSubject((string)null!));
        Invalid(() => X509CertificateBuilder.ForSubject((X509Name)null!));
        Invalid(() => validity.ValidFor(years: 0));
        Invalid(() => validity.ValidFor(days: -1));
        Invalid(() => validity.ValidFor(years: 9000));
        Invalid(() => validity.ValidFor(TimeSpan.FromMilliseconds(999)));
        Invalid(() => validity.ValidFor(TimeSpan.FromHours(1), TimeSpan.FromHours(1)));
        Invalid(() => validity.ValidFor(TimeSpan.FromHours(1), TimeSpan.FromHours(-1)));
        Invalid(() => validity.ValidBetween(_start, _start.AddSeconds(-1)));
        Invalid(() => validity.ValidBetween(new DateTimeOffset(1949, 12, 31, 0, 0, 0, TimeSpan.Zero), _start));
        Invalid(() => Validity("CN=a").AsAuthority(-1));
        Invalid(() => Leaf().WithDnsName("b\u00FCcher.example"));
        Invalid(() => Leaf().WithUri("example.com"));
        Invalid(() => Leaf().WithKeyUsage(X509KeyUsageFlags.None));
        Invalid(() => Leaf().WithExtendedKeyUsage());
        Invalid(() => Leaf().WithCrlDistributionPoint());
        Invalid(() => Leaf().WithAuthorityInformation());
        Invalid(() => Leaf().WithSerialNumber([]));
        Invalid(() => Leaf().WithSerialNumber([0, 0]));
        Invalid(() => Leaf().WithSerialNumber([0x80]));
        Invalid(() => Leaf().WithSerialNumber([1, .. new byte[20]]));
        Invalid(() => Leaf().WithExtension(null!));
        Invalid(() => Leaf().WithExtension(new X509Extension(X509KeyUsageExtension.ExtensionOid, [1], true)));
        Invalid(() => Leaf().WithExtension(new X509CrlNumberExtension(1)));
        Invalid(() => Leaf().WithExtension(new OcspNonceExtension()));
        Invalid(() => Leaf().WithExtension(new X509SubjectKeyIdentifierExtension([1], critical: true)));
        Invalid(() => Leaf().WithExtension(new X509Extension(X509InhibitAnyPolicyExtension.ExtensionOid, [2, 1, 0], false)));
        Invalid(() => Leaf().SignedWith(null!));
        Invalid(() => Leaf().WithKey(null!));
        Invalid(() => Leaf().SelfSign(null!));
        Invalid(() => Leaf().WithKey(_x25519).IssueFrom(null!));

        static void Invalid(Func<object> action) => Assert.That(() => action(), Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public void RulesAreChecked()
    {
        using var keys = new TestKey("P-256");
        using var edKeys = new TestKey("Ed25519");
        CertificateKey key = keys.Key;
        CertificatePublicKey publicKey = key.PublicKey;
        CertificateWithKey root = Root().SelfSign(key);

        // Subject
        Rejected(() => Validity("").SelfSign(key), "subject");
        Rejected(() => Validity("").WithExtension(new X509SubjectAlternativeNameExtension([X509GeneralName.FromDnsName("a")])).SelfSign(key), "subject");
        Rejected(() => Validity("").AsAuthority().WithDnsName("a").SelfSign(key), "subject");

        // Extensions that occur twice
        Rejected(() => Leaf().WithKeyUsage(X509KeyUsageFlags.DigitalSignature).WithExtension(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature)).SelfSign(key), "twice");
        Rejected(() => Leaf().WithExtension(new X509OcspNoCheckExtension()).WithExtension(new X509OcspNoCheckExtension()).SelfSign(key), "twice");
        Rejected(() => Root().WithExtension(X509BasicConstraintsExtension.CreateForEndEntity()).SelfSign(key), "twice");
        Rejected(() => Root().WithoutSubjectKeyIdentifier().SelfSign(key), "subject key identifier");
        Rejected(() => Leaf().WithoutSubjectKeyIdentifier().WithExtension(new X509SubjectKeyIdentifierExtension([1])).SelfSign(key), "subject key identifier");

        // Key usage and role
        Rejected(() => Leaf().WithKeyUsage(X509KeyUsageFlags.KeyCertSign).WithKey(publicKey).IssueFrom(root), "keyCertSign");
        Rejected(() => Root().WithKeyUsage(X509KeyUsageFlags.CrlSign).SelfSign(key), "keyCertSign");
        Rejected(() => Leaf().WithKeyUsage(X509KeyUsageFlags.KeyEncipherment).SelfSign(edKeys.Key), "does not fit");
        Rejected(() => Leaf().WithKeyUsage(X509KeyUsageFlags.CrlSign).WithKey(edKeys.Key.PublicKey).IssueFrom(root), "does not fit");
        Rejected(() => Leaf().WithKeyUsage(X509KeyUsageFlags.DigitalSignature).WithKey(_mlKem).IssueFrom(root), "does not fit");
        Rejected(() => Leaf().WithKeyUsage(X509KeyUsageFlags.KeyAgreement | X509KeyUsageFlags.EncipherOnly | X509KeyUsageFlags.DecipherOnly).WithKey(_x25519).IssueFrom(root), "does not fit");
        Rejected(() => Root().WithKey(_mlKem).IssueFrom(root), "does not sign");
        Rejected(() => Root().WithKey(_x25519).IssueFrom(root), "does not sign");
        Rejected(() => Leaf().WithExtension(X509BasicConstraintsExtension.CreateForCertificateAuthority()).SelfSign(key), "only for a CA");
        Rejected(() => Leaf().WithExtension(X509BasicConstraintsExtension.CreateForCertificateAuthority()).WithKeyUsage(X509KeyUsageFlags.KeyCertSign).SelfSign(key), "only for a CA");
        Rejected(() => Leaf().WithExtension(new X509InhibitAnyPolicyExtension(1)).SelfSign(key), "only for a CA");
        Rejected(() => Root().WithExtension(new X509NoRevocationAvailableExtension()).SelfSign(key), "only for end entities");
        Rejected(() => Leaf().WithExtension(new X509OcspNoCheckExtension()).SelfSign(key), "OCSP signing");

        // Revocation
        Rejected(() => Leaf().WithoutRevocationInformation().WithCrlDistributionPoint("http://a").SelfSign(key), "without revocation");
        Rejected(() => Leaf().WithoutRevocationInformation().WithAuthorityInformation("http://a").SelfSign(key), "without revocation");
        Rejected(() => Leaf().WithoutRevocationInformation().WithExtension(new X509FreshestCrlExtension([X509DistributionPoint.FromUri("http://a")])).SelfSign(key), "without revocation");
        Assert.DoesNotThrow(() => Leaf().WithoutRevocationInformation().WithAuthorityInformation(caIssuersUri: "http://a").SelfSign(key));
        var point = new X509DistributionPoint([X509GeneralName.FromUri("http://a")], null, [X509GeneralName.FromDirectoryName(root.Certificate.Subject)]);
        Rejected(() => Leaf().WithExtension(new X509CrlDistributionPointsExtension([point])).WithKey(publicKey).IssueFrom(root), "issuer of the CRL");

        // Issuer
        Rejected(() => Leaf().WithKey(publicKey).IssueFrom(Leaf().SelfSign(key)), "not a CA");
        CertificateWithKey limited = Validity("CN=Limited").AsAuthority(1).SelfSign(key);
        Rejected(() => Validity("CN=b").AsAuthority(1).WithKey(publicKey).IssueFrom(limited), "path length");
        CertificateWithKey last = Validity("CN=Last").AsAuthority(0).WithKey(publicKey).IssueFrom(limited).WithKey(key);
        Rejected(() => Validity("CN=b").AsAuthority().WithKey(publicKey).IssueFrom(last), "path length");
        Assert.DoesNotThrow(() => Leaf().WithKey(publicKey).IssueFrom(last));
        CertificateWithKey stapling = Root().WithExtension(new X509TlsFeatureExtension([X509TlsFeatureExtension.StatusRequest])).SelfSign(key);
        Rejected(() => Leaf().WithKey(publicKey).IssueFrom(stapling), "TLS features");
        Assert.DoesNotThrow(() => Leaf().WithExtension(new X509TlsFeatureExtension([17, 5])).WithKey(publicKey).IssueFrom(stapling));

        using Kem.MLKem mlKem = Kem.MLKem.GenerateKey(Kem.MLKemAlgorithm.MLKem512);
        using CertificateKey mlKemKey = CertificateKey.Create(mlKem);
        Rejected(() => Leaf().SelfSign(mlKemKey), "cannot sign");
        Assert.Throws<ArgumentException>(() => Leaf().SignedWith(CertificateSignatureAlgorithm.Ed25519).SelfSign(key));

        static void Rejected(Func<object> action, string message) =>
            Assert.That(() => action(), Throws.InvalidOperationException.With.Message.Contains(message));
    }

    [Test]
    public void IssuerNeedsKeyCertSign()
    {
        using RSA rsa = ImportRsa("RSA");
        var request = new Platform.CertificateRequest("CN=Root", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new Platform.X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new Platform.X509KeyUsageExtension(Platform.X509KeyUsageFlags.CrlSign, true));
        using Platform.X509Certificate2 platform = request.CreateSelfSigned(_start, _start.AddDays(1));
        using CertificateKey key = CertificateKey.Create(rsa);
        CertificateWithKey issuer = X509CertificateParser.ParseDer(platform.RawData).WithKey(key);

        Assert.Throws<InvalidOperationException>(() => Leaf().WithKey(key.PublicKey).IssueFrom(issuer));
    }

    [TestCaseSource(nameof(_signingKeys))]
    public async Task EveryKeySignsAsynchronously(string name)
    {
        using var key = new TestKey(name);
        CertificateWithKey root = await Root().SelfSignAsync(key.Key).ConfigureAwait(false);
        X509Certificate leaf = await Leaf().WithKey(_x25519).IssueFromAsync(root).ConfigureAwait(false);

        Assert.That(root.Certificate.VerifySelfSigned(), Is.True);
        Assert.That(leaf.VerifySignature(root.Certificate), Is.True);
    }

    [Test]
    public async Task ChangesWhileSigningHaveNoEffect()
    {
        var pending = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        ReadOnlyMemory<byte> digest = default;
        using CertificateKey key = CertificateKey.CreateExternal(GetPublicKey(ecdsa), (d, _, _) => {
            digest = d;
            return pending.Task;
        });

        Assert.That(() => Root().SelfSign(key), Throws.InvalidOperationException.With.Message.Contains("SelfSignAsync"));
        IAuthorityStage builder = Root().WithDnsName("a.example");
        Task<CertificateWithKey> task = builder.SelfSignAsync(key);
        Assert.That(task.IsCompleted, Is.False);
        builder.WithDnsName("b.example");
        pending.SetResult(ecdsa.SignHash(digest.ToArray()));
        CertificateWithKey root = await task.ConfigureAwait(false);

        Assert.That(root.Certificate.VerifySelfSigned(), Is.True);
        Assert.That(root.Certificate.Extensions.Get<X509SubjectAlternativeNameExtension>()!.Names, Has.Count.EqualTo(1));
        Assert.That(() => Leaf().WithKey(_x25519).IssueFrom(root), Throws.InvalidOperationException.With.Message.Contains("IssueFromAsync"));
    }

    [Test]
    public void FailuresOfAsynchronousSignerReachCaller()
    {
        using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var cancellation = new CancellationTokenSource();
        using CertificateKey canceled = CertificateKey.CreateExternal(GetPublicKey(ecdsa), async (_, _, token) => {
            await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
            return [];
        });
        using CertificateKey failing = CertificateKey.CreateExternal(
            GetPublicKey(ecdsa), (_, _, _) => Task.FromException<byte[]>(new TimeoutException()));
        using CertificateKey wrong = CertificateKey.CreateExternal(GetPublicKey(ecdsa), (_, _) => new byte[64]);

        Task task = Root().SelfSignAsync(canceled, cancellation.Token);
        cancellation.Cancel();
        Assert.That(async () => await task.ConfigureAwait(false), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(async () => await Root().SelfSignAsync(failing).ConfigureAwait(false), Throws.TypeOf<TimeoutException>());
        Assert.Throws<CryptographicException>(() => Root().SelfSign(wrong));
    }

    private static ICertificateRoleStage Validity(string subject) => X509CertificateBuilder.ForSubject(subject).ValidBetween(_start, _start.AddDays(30));

    private static IAuthorityStage Root() => Validity("CN=Root,O=Test").AsAuthority();

    private static IEndEntityStage Leaf() => Validity("CN=host");

    private static void AssertPlatformChain(params X509Certificate[] certificates)
    {
        Platform.X509Certificate2[] loaded = [.. certificates.Select(c => new Platform.X509Certificate2(c.RawDer.ToArray()))];
        using var chain = new Platform.X509Chain();
        chain.ChainPolicy.RevocationMode = Platform.X509RevocationMode.NoCheck;
        chain.ChainPolicy.VerificationFlags = Platform.X509VerificationFlags.AllowUnknownCertificateAuthority;
        chain.ChainPolicy.ExtraStore.AddRange(loaded);

        Assert.That(chain.Build(loaded[0]), Is.True, () => string.Join(", ", chain.ChainStatus.Select(s => s.StatusInformation)));
        Assert.That(chain.ChainElements, Has.Count.EqualTo(certificates.Length));
        foreach (Platform.X509Certificate2 certificate in loaded) certificate.Dispose();
    }

    private static RSAParameters CreateRsaParameters(int bits)
    {
        using RSA rsa = CreateRsa(bits);
        return rsa.ExportParameters(true);
    }

    private static RSA CreateRsa(int bits)
    {
#if NETFRAMEWORK
        return new RSACng(bits);
#else
        return RSA.Create(bits);
#endif
    }

    // The platform objects are not thread-safe, so each test imports its own.
    private static RSA ImportRsa(string name)
    {
        RSA rsa = CreateRsa(2048);
        rsa.ImportParameters(_rsaParameters[name]);
        return rsa;
    }

    private static CertificatePublicKey GetPublicKey(ECDsa ecdsa)
    {
        ECParameters parameters = ecdsa.ExportParameters(false);
        return CertificatePublicKey.FromPoint(WeierstrassCurve.P256, parameters.Q.X, parameters.Q.Y);
    }

    private static CertificatePublicKey CreateMLKemKey()
    {
        using Kem.MLKem mlKem = Kem.MLKem.GenerateKey(Kem.MLKemAlgorithm.MLKem768);
        using CertificateKey key = CertificateKey.Create(mlKem);
        return key.PublicKey;
    }

    private sealed class TestKey : IDisposable
    {
        private readonly IDisposable? _owned;

        public TestKey(string name)
        {
            switch (name)
            {
                case "RSA":
                    using (RSA rsa = ImportRsa(name)) Key = CertificateKey.Create(rsa);
                    break;
                case "Ed25519":
                    Key = CertificateKey.CreateEd25519(new byte[32]);
                    break;
                case "Ed448":
                    Key = CertificateKey.CreateEd448(new byte[57]);
                    break;
                case "ML-DSA":
                    var mlDsa = Dsa.MLDsa.GenerateKey(Dsa.MLDsaAlgorithm.MLDsa44);
                    _owned = mlDsa;
                    Key = CertificateKey.Create(mlDsa);
                    break;
                case "SLH-DSA":
                    var slhDsa = Dsa.SlhDsa.GenerateKey(Dsa.SlhDsaAlgorithm.SlhDsaSha2_128f);
                    _owned = slhDsa;
                    Key = CertificateKey.Create(slhDsa);
                    break;
                default:
                    using (var cipher = new EcDsaCipher(name)) Key = CertificateKey.CreateECDsa(name, cipher.ExportPrivateKey());
                    break;
            }
        }

        public CertificateKey Key { get; }

        public void Dispose()
        {
            Key.Dispose();
            _owned?.Dispose();
        }
    }
}

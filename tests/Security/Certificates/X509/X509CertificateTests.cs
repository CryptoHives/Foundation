// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class X509CertificateTests
{
    [Test]
    public void ExportedFormsRoundTrip()
    {
        using var key = new TestKey("P-256");
        X509Certificate certificate = X509CertificateBuilder.ForSubject("CN=host").ValidFor(days: 1).SelfSign(key.Key).Certificate;

        string pem = certificate.ExportPem();

        Assert.That(pem, Does.StartWith("-----BEGIN CERTIFICATE-----"));
        Assert.That(pem, Does.EndWith("-----END CERTIFICATE-----"));
        Assert.That(X509CertificateParser.ParsePem(pem).ExportDer(), Is.EqualTo(certificate.ExportDer()));
    }

    [Test]
    public void ParseRealWorldCert()
    {
        X509Certificate certificate = X509CertificateParser.ParseDer(Convert.FromBase64String(IsrgRootX1Base64));

        Assert.That(certificate.Version, Is.EqualTo(3));
        Assert.That(certificate.Subject.ToString(), Does.Contain("O=Internet Security Research Group"));
        Assert.That(certificate.IsSelfSigned, Is.True);
        Assert.That(certificate.PublicKey.Algorithm, Is.EqualTo(CertificateKeyAlgorithm.Rsa));
        Assert.That(certificate.Thumbprint, Is.EqualTo("96bcec06264976f37460779acf28c5a7cfe8a3c0aae11a8ffcee05c0bddf08c6"));
        Assert.That(certificate.Extensions.Get<X509BasicConstraintsExtension>()!.CertificateAuthority, Is.True);
        Assert.That(certificate.VerifySelfSigned(), Is.True);
    }

    [Test]
    public void SignatureIsVerifiedWithKeyOrCertificate()
    {
        using var key = new TestKey("Ed25519");
        using var otherKey = new TestKey("P-256");
        X509Certificate certificate = X509CertificateBuilder.ForSubject("CN=host").ValidFor(days: 1).SelfSign(key.Key).Certificate;

        Assert.That(certificate.VerifySignature(certificate), Is.True);
        Assert.That(certificate.VerifySignature(key.Key.PublicKey), Is.True);
        Assert.That(certificate.VerifySignature(otherKey.Key.PublicKey), Is.False);
        Assert.That(certificate.SignatureAlgorithmOid, Is.EqualTo(CertificateSignatureAlgorithm.Ed25519.Oid));
        Assert.That(certificate.GetPublicKey(), Is.EqualTo(key.Key.PublicKey.KeyBits.ToArray()));
        Assert.Throws<ArgumentNullException>(() => certificate.VerifySignature((X509Certificate)null!));
        Assert.Throws<ArgumentNullException>(() => certificate.VerifySignature((CertificatePublicKey)null!));
    }

    [TestCase(-2, -1, false)]
    [TestCase(-1, 1, true)]
    [TestCase(1, 2, false)]
    public void IsValidComparesWithCurrentTime(int startDays, int endDays, bool expected)
    {
        using var key = new TestKey("P-256");
        DateTimeOffset now = DateTimeOffset.UtcNow;
        X509Certificate certificate = X509CertificateBuilder.ForSubject("CN=host")
            .ValidBetween(now.AddDays(startDays), now.AddDays(endDays)).SelfSign(key.Key).Certificate;

        Assert.That(certificate.IsValid, Is.EqualTo(expected));
    }

    // ISRG Root X1 (Let's Encrypt Root CA) — DER as Base64
    private const string IsrgRootX1Base64 =
        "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";
}

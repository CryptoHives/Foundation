// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if NET8_0_OR_GREATER

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System.Security.Cryptography;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class Pkcs12Tests
{
    private static readonly byte[] _password = "test-password-123!"u8.ToArray();

    [Test]
    public void RsaRoundTrips()
    {
        using RSA rsa = TestKey.ImportRsa("RSA");
        using CertificateKey key = CertificateKey.Create(rsa);

        AssertRoundTrips(key, rsa.ExportPkcs8PrivateKey());
    }

    [Test]
    public void ECDsaRoundTrips()
    {
        using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using CertificateKey key = CertificateKey.Create(ecdsa);

        AssertRoundTrips(key, ecdsa.ExportPkcs8PrivateKey());
    }

    [Test]
    public void WrongPasswordIsRejected()
    {
        using RSA rsa = TestKey.ImportRsa("RSA");
        using CertificateKey key = CertificateKey.Create(rsa);
        byte[] encoded = Pkcs12.Export(CreateCertificate(key), rsa.ExportPkcs8PrivateKey(), _password, 1000);

        Assert.Throws<CryptographicException>(() => Pkcs12.Import(encoded, "other"u8));
    }

    private static void AssertRoundTrips(CertificateKey key, byte[] privateKey)
    {
        X509Certificate certificate = CreateCertificate(key);
        byte[] encoded = Pkcs12.Export(certificate, privateKey, _password, 1000);

        (X509Certificate importedCertificate, byte[] importedKey) = Pkcs12.Import(encoded, _password);

        Assert.That(importedCertificate.ExportDer(), Is.EqualTo(certificate.ExportDer()));
        Assert.That(importedKey, Is.EqualTo(privateKey));
    }

    private static X509Certificate CreateCertificate(CertificateKey key) =>
        X509CertificateBuilder.ForSubject("CN=host").ValidFor(days: 1).SelfSign(key).Certificate;
}

#endif

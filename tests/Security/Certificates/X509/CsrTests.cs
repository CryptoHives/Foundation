// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Platform = System.Security.Cryptography.X509Certificates;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CsrTests
{
    private static readonly string[] _signingKeys = TestKey.Names;

    [TestCaseSource(nameof(_signingKeys))]
    public void EveryKeyRequests(string name)
    {
        using var key = new TestKey(name);
        X509CertificateSigningRequest request = CsrBuilder.ForSubject("CN=host,O=Test").WithDnsName("host.example.com").Sign(key.Key);

        Assert.That(request.Version, Is.EqualTo(1));
        Assert.That(request.Subject.ToString(), Is.EqualTo("CN=host,O=Test"));
        Assert.That(request.PublicKey, Is.EqualTo(key.Key.PublicKey));
        Assert.That(request.VerifySignature(), Is.True);

        X509CertificateSigningRequest fromPem = CsrParser.ParsePem(request.ExportPem());
        Assert.That(fromPem.ExportDer(), Is.EqualTo(request.ExportDer()));
        Assert.That(fromPem.VerifySignature(), Is.True);

        Assert.That(request.GetPublicKey(), Is.EqualTo(key.Key.PublicKey.KeyBits.ToArray()));
        Assert.That(
            key.Key.PublicKey.VerifyData(
                request.CertificationRequestInfoDer.Span, request.SignatureValue.Span, key.Key.DefaultSignatureAlgorithm!),
            Is.True);
    }

    [TestCase("RSA")]
    [TestCase("P-256")]
    [TestCase("P-521")]
    [TestCase("Ed25519")]
    public void BouncyCastleVerifies(string name)
    {
        using var key = new TestKey(name);
        X509CertificateSigningRequest request = CsrBuilder.ForSubject("CN=host").WithDnsName("host.example.com").Sign(key.Key);

        var other = new Org.BouncyCastle.Pkcs.Pkcs10CertificationRequest(request.ExportDer());
        Assert.That(other.Verify(), Is.True);
        Assert.That(other.GetRequestedExtensions().GetExtensionOids(), Has.Length.EqualTo(1));
    }

#if NET8_0_OR_GREATER
    [Test]
    public void PlatformRequestIsRead()
    {
        using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        var platform = new Platform.CertificateRequest("CN=host", ecdsa, HashAlgorithmName.SHA384);
        platform.CertificateExtensions.Add(new Platform.X509KeyUsageExtension(Platform.X509KeyUsageFlags.DigitalSignature, critical: true));

        X509CertificateSigningRequest request = CsrParser.ParseDer(platform.CreateSigningRequest());

        Assert.That(request.VerifySignature(), Is.True);
        Assert.That(request.Extensions.Get<X509KeyUsageExtension>()!.KeyUsages, Is.EqualTo(X509KeyUsageFlags.DigitalSignature));
    }

    [Test]
    public void PlatformReadsRequest()
    {
        using var key = new TestKey("P-256");
        byte[] encoded = CsrBuilder.ForSubject("CN=host").WithDnsName("host.example.com").Sign(key.Key).ExportDer();

        Platform.CertificateRequest platform = Platform.CertificateRequest.LoadSigningRequest(
            encoded, HashAlgorithmName.SHA256, Platform.CertificateRequestLoadOptions.UnsafeLoadCertificateExtensions);

        Assert.That(platform.SubjectName.Name, Is.EqualTo("CN=host"));
        Assert.That(platform.CertificateExtensions, Has.Count.EqualTo(1));
    }
#endif

    [Test]
    public void OptionsAreWritten()
    {
        using var key = new TestKey("P-256");
        X509CertificateSigningRequest request = CsrBuilder.ForSubject("CN=host")
            .WithDnsName("host.example.com")
            .WithIPAddress(IPAddress.Loopback)
            .WithUri("urn:host")
            .WithEmail("host@example.com")
            .WithKeyUsage(X509KeyUsageFlags.DigitalSignature)
            .WithExtendedKeyUsage(X509EnhancedKeyUsageExtension.OidServerAuthentication)
            .WithExtension(X509BasicConstraintsExtension.CreateForCertificateAuthority(1))
            .SignedWith(CertificateSignatureAlgorithm.ECDsaSha512)
            .Sign(key.Key);

        X509GeneralName[] names =
        [
            X509GeneralName.FromDnsName("host.example.com"),
            X509GeneralName.FromIPAddress(IPAddress.Loopback),
            X509GeneralName.FromUri("urn:host"),
            X509GeneralName.FromEmail("host@example.com")
        ];
        string[] purposes = [X509EnhancedKeyUsageExtension.OidServerAuthentication];

        Assert.That(request.VerifySignature(), Is.True);
        Assert.That(request.SignatureAlgorithmOid, Is.EqualTo("1.2.840.10045.4.3.4"));
        Assert.That(request.Extensions.Count, Is.EqualTo(4));
        Assert.That(request.Extensions.Get<X509SubjectAlternativeNameExtension>()!.Names, Is.EqualTo(names));
        Assert.That(request.Extensions.Get<X509KeyUsageExtension>()!.KeyUsages, Is.EqualTo(X509KeyUsageFlags.DigitalSignature));
        Assert.That(request.Extensions.Get<X509EnhancedKeyUsageExtension>()!.Purposes, Is.EqualTo(purposes));
        Assert.That(request.Extensions.Get<X509BasicConstraintsExtension>()!.PathLengthConstraint, Is.EqualTo(1));
    }

    [Test]
    public void RequestWithoutOptionsHasNoExtensions()
    {
        using var key = new TestKey("P-256");
        X509CertificateSigningRequest request = CsrBuilder.ForSubject("CN=host").Sign(key.Key);

        Assert.That(request.VerifySignature(), Is.True);
        Assert.That(request.Extensions.Count, Is.Zero);
    }

    [Test]
    public void CertificateIsIssuedForRequest()
    {
        using var rootKey = new TestKey("P-384");
        using var key = new TestKey("P-256");
        CertificateWithKey root = X509CertificateBuilder.ForSubject("CN=Root").ValidFor(years: 1).AsAuthority().SelfSign(rootKey.Key);
        X509CertificateSigningRequest request = CsrBuilder.ForSubject("CN=host").WithDnsName("host.example.com").Sign(key.Key);

        X509Certificate certificate = X509CertificateBuilder.ForSubject(request.Subject).ValidFor(days: 1)
            .WithExtension(request.Extensions.Get<X509SubjectAlternativeNameExtension>()!)
            .WithKey(request.PublicKey)
            .IssueFrom(root);

        Assert.That(certificate.VerifySignature(root.Certificate), Is.True);
        Assert.That(certificate.Subject, Is.EqualTo(request.Subject));
        Assert.That(certificate.PublicKey, Is.EqualTo(key.Key.PublicKey));
    }

    [Test]
    public async Task AsynchronousSignerNeedsAsynchronousMethod()
    {
        using RSA rsa = TestKey.ImportRsa("RSA");
        using var key = new TestKey("RSA");
        using CertificateKey external = CertificateKey.CreateExternal(key.Key.PublicKey, async (digest, algorithm, cancellationToken) => {
            await Task.Delay(1, cancellationToken).ConfigureAwait(false);
            return rsa.SignHash(digest.ToArray(), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        });
        ICsrStage builder = CsrBuilder.ForSubject("CN=host");

        X509CertificateSigningRequest request = await builder.SignAsync(external).ConfigureAwait(false);

        Assert.That(request.VerifySignature(), Is.True);
        Assert.That(() => builder.Sign(external), Throws.InvalidOperationException.With.Message.Contains(nameof(ICsrStage.SignAsync)));
    }

    [Test]
    public void ChangedRequestDoesNotVerify()
    {
        using var key = new TestKey("Ed25519");
        byte[] encoded = CsrBuilder.ForSubject("CN=host").Sign(key.Key).ExportDer();
        encoded[encoded.AsSpan().IndexOf("host"u8)] ^= 1;

        Assert.That(CsrParser.ParseDer(encoded).VerifySignature(), Is.False);
    }

    [Test]
    public void InvalidOptionsAreRejected()
    {
        using var key = new TestKey("Ed25519");
        ICsrStage builder = CsrBuilder.ForSubject("CN=host");

        Assert.Throws<ArgumentNullException>(() => CsrBuilder.ForSubject((string)null!));
        Assert.Throws<ArgumentNullException>(() => CsrBuilder.ForSubject((X509Name)null!));
        Assert.Throws<ArgumentNullException>(() => builder.WithExtension(null!));
        Assert.Throws<ArgumentNullException>(() => builder.SignedWith(null!));
        Assert.Throws<ArgumentNullException>(() => builder.Sign(null!));
        Assert.Throws<ArgumentException>(() => builder.WithExtension(new X509CrlNumberExtension(1)));
        Assert.Throws<InvalidOperationException>(() =>
            CsrBuilder.ForSubject("CN=host").WithKeyUsage(X509KeyUsageFlags.KeyEncipherment).Sign(key.Key));
        Assert.Throws<InvalidOperationException>(() => CsrBuilder.ForSubject("CN=host")
            .WithKeyUsage(X509KeyUsageFlags.DigitalSignature)
            .WithExtension(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature))
            .Sign(key.Key));
    }

    [Test]
    public void MalformedRequestThrowsCryptographicException()
    {
        using var key = new TestKey("P-256");
        byte[] encoded = CsrBuilder.ForSubject("CN=host").WithDnsName("host.example.com").Sign(key.Key).ExportDer();

        ParserTests.AssertMalformedInputIsHandled(encoded, der => CsrParser.ParseDer(der));
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Platform = System.Security.Cryptography.X509Certificates;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class Pkcs12Tests
{
    private const string Password = "pässwörd €";
    private const int Iterations = 1000;

    private static readonly string[] _keys = TestKey.Names;
    private static readonly byte[] _seed = [.. Enumerable.Range(1, 32).Select(i => (byte)i)];
    private static readonly TestData _data = CreateTestData();

    [TestCaseSource(nameof(_keys))]
    public void CertificateWithKeyRoundTrips(string name)
    {
        using var key = new TestKey(name);
        CertificateWithKey certificate = X509CertificateBuilder.ForSubject("CN=host").ValidFor(days: 1).SelfSign(key.Key);

        (CertificateWithKey imported, var otherCertificates) = Pkcs12.ImportWithKey(
            Pkcs12.Export(certificate, Password, [_data.Root], Iterations), Password);

        using (imported)
        {
            Assert.That(imported.Certificate.ExportDer(), Is.EqualTo(certificate.Certificate.ExportDer()));
            Assert.That(otherCertificates, Has.Count.EqualTo(1));
            byte[] signature = imported.Key.SignData(_seed);
            Assert.That(key.Key.PublicKey.VerifyData(_seed, signature, imported.Key.DefaultSignatureAlgorithm!), Is.True);
        }

        Assert.Throws<ObjectDisposedException>(() => imported.Key.SignData(_seed));
    }

    [TestCase(CertificateKeyAlgorithm.MLKem)]
    [TestCase(CertificateKeyAlgorithm.X25519)]
    [TestCase(CertificateKeyAlgorithm.X448)]
    public void KeyThatCannotSignRoundTrips(CertificateKeyAlgorithm algorithm)
    {
        using var issuer = new TestKey("Ed448");
        using CertificateKey key = TestKey.CreateNonSigning(algorithm, out IDisposable owned);
        using IDisposable source = owned;
        CertificateWithKey root = X509CertificateBuilder.ForSubject("CN=root").ValidFor(days: 2).AsAuthority().SelfSign(issuer.Key);
        X509Certificate leaf = X509CertificateBuilder.ForSubject("CN=host").ValidFor(days: 1).WithKey(key.PublicKey).IssueFrom(root);

        (CertificateWithKey imported, _) = Pkcs12.ImportWithKey(
            Pkcs12.Export(leaf.WithKey(key), Password, [root.Certificate], Iterations), Password);

        using (imported)
        {
            Assert.That(imported.Certificate.ExportDer(), Is.EqualTo(leaf.ExportDer()));
            Assert.That(imported.Key.ExportPkcs8PrivateKey(), Is.EqualTo(key.ExportPkcs8PrivateKey()));
        }
    }

    [Test]
    public void KeyOfOtherCertificateIsRejected()
    {
        byte[] encoded = Pkcs12.Export(_data.Root, _data.PrivateKey, Password, iterations: 1);

        Assert.Throws<CryptographicException>(() => Pkcs12.ImportWithKey(encoded, Password));
    }

    [TestCase(Password)]
    [TestCase("")]
    public void ExportRoundTrips(string password)
    {
        byte[] encoded = Pkcs12.Export(_data.Leaf, _data.PrivateKey, password, [_data.Root], Iterations);

        AssertImported(encoded, password);
    }

    // BouncyCastle only supports ASCII passwords with PBES2.
    [TestCase("password")]
    [TestCase("")]
    public void BouncyCastleReadsExport(string password)
    {
        byte[] encoded = Pkcs12.Export(_data.Leaf, _data.PrivateKey, password, [_data.Root], Iterations);

        Pkcs12Store store = new Pkcs12StoreBuilder().Build();
        store.Load(new MemoryStream(encoded), password.ToCharArray());

        string alias = store.Aliases.Single(store.IsKeyEntry);
        Assert.That(store.GetCertificate(alias).Certificate.GetEncoded(), Is.EqualTo(_data.Leaf.ExportDer()));
        Assert.That(store.GetKey(alias).Key, Is.EqualTo(_data.BouncyCastleKey));
    }

    [TestCase(Password)]
    [TestCase("")]
    public void PlatformReadsExport(string password) =>
        AssertPlatformReads(Pkcs12.Export(_data.Leaf, _data.PrivateKey, password, [_data.Root], Iterations), password);

#if NET9_0_OR_GREATER
    [Test]
    public void PlatformLoaderAcceptsDefaultIterations()
    {
        byte[] encoded = Pkcs12.Export(_data.Leaf, _data.PrivateKey, Password);

        using Platform.X509Certificate2 platform = Platform.X509CertificateLoader.LoadPkcs12(encoded, Password);

        Assert.That(platform.HasPrivateKey, Is.True);
    }
#endif

#if NET10_0_OR_GREATER
    [TestCase(Platform.Pkcs12ExportPbeParameters.Pbes2Aes256Sha256, Password)]
    [TestCase(Platform.Pkcs12ExportPbeParameters.Pbes2Aes256Sha256, "")]
    [TestCase(Platform.Pkcs12ExportPbeParameters.Pkcs12TripleDesSha1, Password)]
    [TestCase(Platform.Pkcs12ExportPbeParameters.Pkcs12TripleDesSha1, "")]
    public void PlatformExportIsRead(Platform.Pkcs12ExportPbeParameters parameters, string password)
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new Platform.CertificateRequest("CN=host", key, HashAlgorithmName.SHA256);
        using Platform.X509Certificate2 platform = request.CreateSelfSigned(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));

        (X509Certificate certificate, byte[] privateKey, _) = Pkcs12.Import(platform.ExportPkcs12(parameters, password), password);

        using ECDsa imported = ECDsa.Create();
        imported.ImportPkcs8PrivateKey(privateKey, out _);
        Assert.That(certificate.ExportDer(), Is.EqualTo(platform.RawData));
        Assert.That(imported.ExportSubjectPublicKeyInfo(), Is.EqualTo(key.ExportSubjectPublicKeyInfo()));
    }
#endif

    [TestCase(true, Password)]
    [TestCase(false, Password)]
    [TestCase(true, "")]
    public void BouncyCastleExportIsRead(bool useDer, string password) =>
        AssertBouncyCastleExportIsRead(PkcsObjectIdentifiers.PbeWithShaAnd3KeyTripleDesCbc, useDer, password);

    [TestCase("1.2.840.113549.1.12.1.4")]
    [TestCase("1.2.840.113549.1.12.1.5")]
    [TestCase("1.2.840.113549.1.12.1.6")]
    public void OlderEncryptionIsRead(string algorithm) =>
        AssertBouncyCastleExportIsRead(new DerObjectIdentifier(algorithm), useDer: true, Password);

    private static void AssertBouncyCastleExportIsRead(DerObjectIdentifier algorithm, bool useDer, string password)
    {
        Pkcs12Store store = new Pkcs12StoreBuilder()
            .SetUseDerEncoding(useDer)
            .SetKeyAlgorithm(algorithm)
            .SetCertAlgorithm(algorithm)
            .Build();
        store.SetKeyEntry("key", new AsymmetricKeyEntry(_data.BouncyCastleKey), [Convert(_data.Leaf), Convert(_data.Root)]);
        using var stream = new MemoryStream();
        store.Save(stream, password.ToCharArray(), new SecureRandom());

        AssertImported(stream.ToArray(), password);
    }

    [TestCase("1.3.14.3.2.26", 1)]
    [TestCase("2.16.840.1.101.3.4.2.1", 1)]
    [TestCase("2.16.840.1.101.3.4.2.2", 3)]
    [TestCase("2.16.840.1.101.3.4.2.3", 3)]
    public void MacAlgorithmsAreRead(string hashOid, int iterations) =>
        AssertImported(ReplaceMac(Encode(), Password, hashOid, iterations), Password);

    [TestCase("1.2.840.113549.2.9", 1)]
    [TestCase("2.16.840.1.101.3.4.2.1", 0)]
    [TestCase("2.16.840.1.101.3.4.2.1", -1)]
    [TestCase("2.16.840.1.101.3.4.2.1", int.MaxValue)]
    public void UnusableMacParametersAreRejected(string hashOid, int iterations)
    {
        Pfx pfx = Pfx.GetInstance(Encode());
        var algorithm = new AlgorithmIdentifier(new DerObjectIdentifier(hashOid));
        var macData = new DerSequence(
            new DerSequence(algorithm, new DerOctetString(new byte[32])), new DerOctetString(new byte[8]), DerInteger.ValueOf(iterations));
        byte[] encoded = new DerSequence(DerInteger.ValueOf(3), pfx.AuthSafe, macData).GetEncoded();

        Assert.Throws<CryptographicException>(() => Pkcs12.Import(encoded, Password));
    }

    [Test]
    public void ExcessiveEncryptionIterationsAreRejected()
    {
        var parameters = new Pkcs12PbeParams(new byte[8], int.MaxValue);
        var info = new EncryptedPrivateKeyInfo(
            new AlgorithmIdentifier(PkcsObjectIdentifiers.PbeWithShaAnd3KeyTripleDesCbc, parameters), new byte[64]);
        byte[] encoded = EncodeBags(Password, new DerSequence(
            PkcsObjectIdentifiers.Pkcs8ShroudedKeyBag, new DerTaggedObject(true, 0, info)));

        Assert.That(
            () => Pkcs12.Import(encoded, Password), Throws.InstanceOf<CryptographicException>().With.Message.Contains("iteration"));
    }

    [Test]
    public void WrongPasswordIsRejected()
    {
        byte[] encoded = Encode();

        Assert.Throws<CryptographicException>(() => Pkcs12.Import(encoded, "other"));
        Assert.Throws<CryptographicException>(() => Pkcs12.Import(encoded, ""));
    }

    [Test]
    public void MissingMacIsRejected()
    {
        byte[] encoded = new DerSequence(DerInteger.ValueOf(3), Pfx.GetInstance(Encode()).AuthSafe).GetEncoded();

        Assert.Throws<CryptographicException>(() => Pkcs12.Import(encoded, Password));
    }

    [Test]
    public void CertificateOfKeyIsFoundWithoutKeyId()
    {
        byte[] encoded = EncodeBags(Password, KeyBag(), CertBag(_data.Root), CertBag(_data.Leaf));

        AssertImported(encoded, Password);
    }

    [Test]
    public void UnclearContentIsRejected()
    {
        byte[] noKey = EncodeBags(Password, CertBag(_data.Leaf));
        byte[] noCertificate = EncodeBags(Password, KeyBag());
        byte[] twoKeys = EncodeBags(Password, KeyBag(), KeyBag(), CertBag(_data.Leaf));
        byte[] twoLeaves = EncodeBags(Password, KeyBag(), CertBag(_data.Leaf), CertBag(_data.Leaf));

        Assert.Throws<CryptographicException>(() => Pkcs12.Import(noKey, Password));
        Assert.Throws<CryptographicException>(() => Pkcs12.Import(noCertificate, Password));
        Assert.Throws<CryptographicException>(() => Pkcs12.Import(twoKeys, Password));
        Assert.Throws<CryptographicException>(() => Pkcs12.Import(twoLeaves, Password));
    }

    [Test]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => Pkcs12.Export(null!, _data.PrivateKey, Password));
        Assert.Throws<ArgumentNullException>(() => Pkcs12.Export(_data.Leaf, _data.PrivateKey, Password, [null!], 1));
        Assert.Throws<ArgumentException>(() => Pkcs12.Export(_data.Leaf, default, Password));
        Assert.Throws<ArgumentOutOfRangeException>(() => Pkcs12.Export(_data.Leaf, _data.PrivateKey, Password, iterations: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Pkcs12.Export(_data.Leaf, _data.PrivateKey, Password, iterations: 5_000_001));
    }

    [Test]
    public void MalformedFileThrowsCryptographicException()
    {
        byte[] encoded = Pkcs12.Export(_data.Leaf, _data.PrivateKey, Password, iterations: 1);

        ParserTests.AssertMalformedInputIsHandled(encoded, der => Pkcs12.Import(der, Password));
    }

    [Test]
    public void MalformedContentThrowsCryptographicException()
    {
        // The MAC is valid, so the changed bytes reach the parser of the content.
        byte[] content = Content(Pfx.GetInstance(EncodeBags(Password, KeyBag(), CertBag(_data.Leaf))));

        ParserTests.AssertMalformedInputIsHandled(content, der => Pkcs12.Import(Protect(der, Password), Password));
    }

    private static byte[] Encode() => Pkcs12.Export(_data.Leaf, _data.PrivateKey, Password, [_data.Root], 1);

    private static void AssertImported(byte[] encoded, string password)
    {
        (X509Certificate certificate, byte[] privateKey, var otherCertificates) = Pkcs12.Import(encoded, password);

        Assert.That(certificate.ExportDer(), Is.EqualTo(_data.Leaf.ExportDer()));
        Assert.That(PrivateKeyFactory.CreateKey(privateKey), Is.EqualTo(_data.BouncyCastleKey));
        Assert.That(otherCertificates, Has.Count.EqualTo(1));
        Assert.That(otherCertificates[0].ExportDer(), Is.EqualTo(_data.Root.ExportDer()));
    }

    private static void AssertPlatformReads(byte[] encoded, string password)
    {
#if NET9_0_OR_GREATER
        using Platform.X509Certificate2 platform = Platform.X509CertificateLoader.LoadPkcs12(encoded, password);
#else
        using var platform = new Platform.X509Certificate2(encoded, password);
#endif
        Assert.That(platform.HasPrivateKey, Is.True);
        Assert.That(platform.RawData, Is.EqualTo(_data.Leaf.ExportDer()));
    }

    private static Org.BouncyCastle.Asn1.Asn1Encodable KeyBag() => new DerSequence(
        PkcsObjectIdentifiers.KeyBag, new DerTaggedObject(true, 0, Asn1Object.FromByteArray(_data.PrivateKey)));

    private static Org.BouncyCastle.Asn1.Asn1Encodable CertBag(X509Certificate certificate) => new DerSequence(
        PkcsObjectIdentifiers.CertBag,
        new DerTaggedObject(true, 0, new CertBag(PkcsObjectIdentifiers.X509Certificate, new DerOctetString(certificate.ExportDer()))));

    private static byte[] EncodeBags(string password, params Org.BouncyCastle.Asn1.Asn1Encodable[] bags) => Protect(
        new DerSequence(new ContentInfo(PkcsObjectIdentifiers.Data, new DerOctetString(new DerSequence(bags)))).GetEncoded(), password);

    private static byte[] Protect(byte[] content, string password) =>
        EncodeFile(new ContentInfo(PkcsObjectIdentifiers.Data, new DerOctetString(content)), content, password, "2.16.840.1.101.3.4.2.1", 1);

    private static byte[] ReplaceMac(byte[] encoded, string password, string hashOid, int iterations)
    {
        Pfx pfx = Pfx.GetInstance(encoded);
        return EncodeFile(pfx.AuthSafe, Content(pfx), password, hashOid, iterations);
    }

    private static byte[] EncodeFile(ContentInfo contentInfo, byte[] content, string password, string hashOid, int iterations)
    {
        byte[] salt = [1, 2, 3, 4, 5, 6, 7, 8];
        var oid = new DerObjectIdentifier(hashOid);
        IDigest digest = DigestUtilities.GetDigest(oid);
        var generator = new Org.BouncyCastle.Crypto.Generators.Pkcs12ParametersGenerator(digest);
        generator.Init(PbeParametersGenerator.Pkcs12PasswordToBytes(password.ToCharArray()), salt, iterations);
        var hmac = new Org.BouncyCastle.Crypto.Macs.HMac(DigestUtilities.GetDigest(oid));
        hmac.Init(generator.GenerateDerivedMacParameters(digest.GetDigestSize() * 8));
        hmac.BlockUpdate(content, 0, content.Length);
        byte[] mac = new byte[hmac.GetMacSize()];
        hmac.DoFinal(mac, 0);

        var digestInfo = new DerSequence(new AlgorithmIdentifier(oid), new DerOctetString(mac));
        var macData = iterations == 1
            ? new DerSequence(digestInfo, new DerOctetString(salt))
            : new DerSequence(digestInfo, new DerOctetString(salt), DerInteger.ValueOf(iterations));
        return new DerSequence(DerInteger.ValueOf(3), contentInfo, macData).GetEncoded();
    }

    private static byte[] Content(Pfx pfx) => Asn1OctetString.GetInstance(pfx.AuthSafe.Content).GetOctets();

    private static X509CertificateEntry Convert(X509Certificate certificate) =>
        new(new Org.BouncyCastle.X509.X509Certificate(certificate.ExportDer()));

    private static TestData CreateTestData()
    {
        var key = new ECPrivateKeyParameters("EC", new BigInteger(1, _seed), Org.BouncyCastle.Asn1.Sec.SecObjectIdentifiers.SecP256r1);
        using CertificateKey certificateKey = CertificateKey.CreateECDsa("P-256", _seed);
        using var rootKey = new TestKey("P-256");
        CertificateWithKey root = X509CertificateBuilder.ForSubject("CN=Root").ValidFor(years: 1).AsAuthority().SelfSign(rootKey.Key);
        X509Certificate leaf = X509CertificateBuilder.ForSubject("CN=host").ValidFor(days: 1)
            .WithKey(certificateKey.PublicKey).IssueFrom(root);

        return new(leaf, root.Certificate, key, PrivateKeyInfoFactory.CreatePrivateKeyInfo(key).GetDerEncoded());
    }

    private sealed class TestData(X509Certificate leaf, X509Certificate root, ECPrivateKeyParameters bouncyCastleKey, byte[] privateKey)
    {
        public X509Certificate Leaf { get; } = leaf;

        public X509Certificate Root { get; } = root;

        public ECPrivateKeyParameters BouncyCastleKey { get; } = bouncyCastleKey;

        public byte[] PrivateKey { get; } = privateKey;
    }
}

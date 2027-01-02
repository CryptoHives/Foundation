// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Certificates.X509;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Dsa = CryptoHives.Foundation.Security.Cryptography.Dsa;
using ECDsa = System.Security.Cryptography.ECDsa;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;
using RSA = System.Security.Cryptography.RSA;
using RSAParameters = System.Security.Cryptography.RSAParameters;
using RSASignaturePadding = System.Security.Cryptography.RSASignaturePadding;
using X509Certificate = CryptoHives.Foundation.Security.Certificates.X509.X509Certificate;
#if !NET462
using ECCurve = System.Security.Cryptography.ECCurve;
#endif

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CertificateKeyTests
{
    private static readonly byte[] _data = [0x30, 0x03, 0x02, 0x01, 0x05];

    private static readonly RSAParameters _rsaParameters = CreateRsaParameters();
    private static readonly Dsa.MLDsa _mlDsa = Dsa.MLDsa.GenerateKey(Dsa.MLDsaAlgorithm.MLDsa44);
    private static readonly Dsa.SlhDsa _slhDsa = Dsa.SlhDsa.GenerateKey(Dsa.SlhDsaAlgorithm.SlhDsaSha2_128f);

    // The platform supports SHA-3 only on some systems.
    private static readonly CertificateSignatureAlgorithm[] _platformRsaAlgorithms =
    [
        CertificateSignatureAlgorithm.RsaPkcs1Sha256, CertificateSignatureAlgorithm.RsaPkcs1Sha384, CertificateSignatureAlgorithm.RsaPkcs1Sha512,
        CertificateSignatureAlgorithm.RsaPssSha256, CertificateSignatureAlgorithm.RsaPssSha384, CertificateSignatureAlgorithm.RsaPssSha512
    ];

    private static readonly CertificateSignatureAlgorithm[] _rsaAlgorithms =
    [
        .. _platformRsaAlgorithms,
        CertificateSignatureAlgorithm.RsaPkcs1Sha3_256, CertificateSignatureAlgorithm.RsaPkcs1Sha3_384, CertificateSignatureAlgorithm.RsaPkcs1Sha3_512,
        CertificateSignatureAlgorithm.RsaPssSha3_256, CertificateSignatureAlgorithm.RsaPssSha3_384, CertificateSignatureAlgorithm.RsaPssSha3_512
    ];

    private static readonly CertificateSignatureAlgorithm[] _rsaPssAlgorithms =
        [.. _rsaAlgorithms.Where(algorithm => algorithm.RsaPadding == RSASignaturePadding.Pss)];

    private static readonly CertificateSignatureAlgorithm[] _platformECDsaAlgorithms =
    [
        CertificateSignatureAlgorithm.ECDsaSha256, CertificateSignatureAlgorithm.ECDsaSha384, CertificateSignatureAlgorithm.ECDsaSha512
    ];

    private static readonly CertificateSignatureAlgorithm[] _ecdsaAlgorithms =
    [
        .. _platformECDsaAlgorithms,
        CertificateSignatureAlgorithm.ECDsaSha3_256, CertificateSignatureAlgorithm.ECDsaSha3_384, CertificateSignatureAlgorithm.ECDsaSha3_512
    ];

    private static readonly CertificateSignatureAlgorithm[] _allAlgorithms =
    [
        .. _rsaAlgorithms, .. _ecdsaAlgorithms, CertificateSignatureAlgorithm.Ed25519, CertificateSignatureAlgorithm.Ed448,
        CertificateSignatureAlgorithm.ForMLDsa(Dsa.MLDsaAlgorithm.MLDsa44),
        CertificateSignatureAlgorithm.ForSlhDsa(Dsa.SlhDsaAlgorithm.SlhDsaSha2_128f)
    ];

    private static IEnumerable<TestCaseData> SigningKeys()
    {
        yield return Case("RSA", CreateRsaKey, _rsaAlgorithms);
        yield return Case("RSA-PSS", () => CreateRsaPssKey(null), _rsaPssAlgorithms);
        yield return Case(
            "RSA-PSS with SHA3-384", () => CreateRsaPssKey(CertificateSignatureAlgorithm.RsaPssSha3_384), [CertificateSignatureAlgorithm.RsaPssSha3_384]);
        yield return Case("P-256", () => CertificateKey.GenerateECDsa("P-256"), _ecdsaAlgorithms);
        yield return Case("P-384", () => CertificateKey.GenerateECDsa("P-384"), _ecdsaAlgorithms);
        yield return Case("P-521", () => CertificateKey.GenerateECDsa("P-521"), _ecdsaAlgorithms);
        yield return Case("Ed25519", () => CertificateKey.CreateEd25519(new byte[32]), [CertificateSignatureAlgorithm.Ed25519]);
        yield return Case("Ed448", () => CertificateKey.CreateEd448(new byte[57]), [CertificateSignatureAlgorithm.Ed448]);
        yield return Case("ML-DSA", () => CertificateKey.Create(_mlDsa), [CertificateSignatureAlgorithm.ForMLDsa(_mlDsa.Algorithm)]);
        yield return Case("SLH-DSA", () => CertificateKey.Create(_slhDsa), [CertificateSignatureAlgorithm.ForSlhDsa(_slhDsa.Algorithm)]);

        static TestCaseData Case(string name, Func<CertificateKey> create, CertificateSignatureAlgorithm[] algorithms) =>
            new TestCaseData(create, algorithms).SetArgDisplayNames(name);
    }

    [OneTimeTearDown]
    public void DisposeKeys()
    {
        _mlDsa.Dispose();
        _slhDsa.Dispose();
    }

    [TestCaseSource(nameof(SigningKeys))]
    public async Task SignsWithEveryAlgorithmThatFits(Func<CertificateKey> create, CertificateSignatureAlgorithm[] algorithms)
    {
        using CertificateKey key = create();
        Assert.That(key.CanSign, Is.True);
        Assert.That(key.RequiresAsync, Is.False);
        Assert.That(algorithms, Does.Contain(key.DefaultSignatureAlgorithm));
        Assert.That(CertificatePublicKey.FromSubjectPublicKeyInfo(key.PublicKey.SubjectPublicKeyInfo.Span), Is.EqualTo(key.PublicKey));

        byte[] changed = [.. _data.Take(4), 6];
        foreach (CertificateSignatureAlgorithm algorithm in algorithms)
        {
            byte[] signature = key.SignData(_data, algorithm);
            byte[] asyncSignature = await key.SignDataAsync(_data, algorithm).ConfigureAwait(false);
            byte[] wrong = (byte[])signature.Clone();
            wrong[^1] ^= 1;

            Assert.That(key.PublicKey.VerifyData(_data, signature, algorithm), Is.True, algorithm.Oid);
            Assert.That(key.PublicKey.VerifyData(_data, asyncSignature, algorithm), Is.True, algorithm.Oid);
            Assert.That(key.PublicKey.VerifyData(changed, signature, algorithm), Is.False, algorithm.Oid);
            Assert.That(key.PublicKey.VerifyData(_data, wrong, algorithm), Is.False, algorithm.Oid);
            Assert.That(key.PublicKey.VerifyData(_data, [], algorithm), Is.False, algorithm.Oid);
        }

        foreach (CertificateSignatureAlgorithm algorithm in _allAlgorithms.Except(algorithms))
        {
            Assert.Throws<ArgumentException>(() => key.SignData(_data, algorithm), algorithm.Oid);
            Assert.That(key.PublicKey.VerifyData(_data, new byte[64], algorithm), Is.False, algorithm.Oid);
        }
    }

    [TestCaseSource(nameof(SigningKeys))]
    public async Task SignedShapeRoundTrips(Func<CertificateKey> create, CertificateSignatureAlgorithm[] algorithms)
    {
        using CertificateKey key = create();
        foreach (CertificateSignatureAlgorithm algorithm in algorithms)
        {
            foreach (byte[] encoded in new[] {
                SignedData.Sign(_data, key, algorithm), await SignedData.SignAsync(_data, key, algorithm, CancellationToken.None).ConfigureAwait(false) })
            {
                SignedData signed = SignedData.Read(new AsnReader(encoded, AsnEncodingRules.DER).ReadSequence());
                Assert.That(signed.Content.ToArray(), Is.EqualTo(_data));
                Assert.That(signed.Verify(key.PublicKey), Is.True, algorithm.Oid);
            }
        }
    }

    [TestCaseSource(nameof(SigningKeys))]
    public void DisposedKeyDoesNotSign(Func<CertificateKey> create, CertificateSignatureAlgorithm[] algorithms)
    {
        CertificateKey key = create();
        key.Dispose();
        key.Dispose();

        Assert.Throws<ObjectDisposedException>(() => key.SignData(_data, algorithms[0]));
        Assert.Throws<ObjectDisposedException>(() => key.SignDataAsync(_data, algorithms[0]));
    }

    [Test]
    public void BorrowedKeysAreNotDisposed()
    {
        using Dsa.MLDsa mlDsa = Dsa.MLDsa.GenerateKey(Dsa.MLDsaAlgorithm.MLDsa44);
        CertificateKey.Create(mlDsa).Dispose();

        Assert.DoesNotThrow(() => mlDsa.SignData(_data));
    }

    [Test]
    public void PlatformVerifiesRsa()
    {
        using RSA rsa = ImportRsa();
        using CertificateKey key = CertificateKey.Create(rsa);
        foreach (CertificateSignatureAlgorithm algorithm in _platformRsaAlgorithms)
        {
            byte[] signature = key.SignData(_data, algorithm);
            byte[] platform = rsa.SignData(_data, algorithm.HashAlgorithm!.Value, algorithm.RsaPadding!);

            Assert.That(rsa.VerifyData(_data, signature, algorithm.HashAlgorithm!.Value, algorithm.RsaPadding!), Is.True, algorithm.Oid);
            Assert.That(key.PublicKey.VerifyData(_data, platform, algorithm), Is.True, algorithm.Oid);
        }
    }

#if NET462
    [Test]
    public void PlatformECDsaKeyCannotBeCopied()
    {
        using var ecdsa = ECDsa.Create();

        Assert.Throws<PlatformNotSupportedException>(() => CertificateKey.Create(ecdsa));
    }
#else
    [Test]
    public void PlatformVerifiesECDsa()
    {
        foreach (ECCurve curve in new[] { ECCurve.NamedCurves.nistP256, ECCurve.NamedCurves.nistP384, ECCurve.NamedCurves.nistP521 })
        {
            using var ecdsa = ECDsa.Create(curve);
            using CertificateKey key = CertificateKey.Create(ecdsa);
            int fieldSize = key.PublicKey.Curve!.FieldSize;
            foreach (CertificateSignatureAlgorithm algorithm in _platformECDsaAlgorithms)
            {
                byte[] concatenated = new byte[2 * fieldSize];
                Assert.That(
                    X509DerDecoding.TryReadECDsaSignature(
                        key.SignData(_data, algorithm), concatenated.AsSpan(0, fieldSize), concatenated.AsSpan(fieldSize)),
                    Is.True);
                byte[] platform = ecdsa.SignData(_data, algorithm.HashAlgorithm!.Value);
                byte[] platformDer = X509DerEncoding.EncodeEcdsaSignature(platform.AsSpan(0, fieldSize), platform.AsSpan(fieldSize));

                Assert.That(ecdsa.VerifyData(_data, concatenated, algorithm.HashAlgorithm!.Value), Is.True, algorithm.Oid);
                Assert.That(key.PublicKey.VerifyData(_data, platformDer, algorithm), Is.True, algorithm.Oid);
            }
        }
    }
#endif

    [Test]
    public void BouncyCastleVerifiesMessageSignatures()
    {
        using CertificateKey ed25519 = CertificateKey.CreateEd25519(Enumerable.Range(0, 32).Select(i => (byte)i).ToArray());
        using CertificateKey ed448 = CertificateKey.CreateEd448(Enumerable.Range(0, 57).Select(i => (byte)i).ToArray());
        using CertificateKey mlDsa = CertificateKey.Create(_mlDsa);

        var ed25519Verifier = new Ed25519Signer();
        ed25519Verifier.Init(false, PublicKeyFactory.CreateKey(ed25519.PublicKey.SubjectPublicKeyInfo.ToArray()));
        ed25519Verifier.BlockUpdate(_data, 0, _data.Length);
        Assert.That(ed25519Verifier.VerifySignature(ed25519.SignData(_data)), Is.True);

        var ed448Verifier = new Ed448Signer([]);
        ed448Verifier.Init(false, PublicKeyFactory.CreateKey(ed448.PublicKey.SubjectPublicKeyInfo.ToArray()));
        ed448Verifier.BlockUpdate(_data, 0, _data.Length);
        Assert.That(ed448Verifier.VerifySignature(ed448.SignData(_data)), Is.True);

        var mlDsaVerifier = new MLDsaSigner(MLDsaParameters.ml_dsa_44, deterministic: false);
        mlDsaVerifier.Init(false, PublicKeyFactory.CreateKey(mlDsa.PublicKey.SubjectPublicKeyInfo.ToArray()));
        mlDsaVerifier.BlockUpdate(_data, 0, _data.Length);
        Assert.That(mlDsaVerifier.VerifySignature(mlDsa.SignData(_data)), Is.True);
    }

#if !NET462
    [Test]
    public void PlatformCertificatesVerify()
    {
        using RSA rsa = ImportRsa();
        var requests = new List<(CertificateRequest Request, CertificateSignatureAlgorithm Algorithm)>();
        foreach (CertificateSignatureAlgorithm algorithm in _platformRsaAlgorithms)
            requests.Add((new CertificateRequest("CN=Test", rsa, algorithm.HashAlgorithm!.Value, algorithm.RsaPadding!), algorithm));

        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        foreach (CertificateSignatureAlgorithm algorithm in _platformECDsaAlgorithms)
            requests.Add((new CertificateRequest("CN=Test", ecdsa, algorithm.HashAlgorithm!.Value), algorithm));

        foreach ((CertificateRequest request, CertificateSignatureAlgorithm algorithm) in requests)
        {
            using X509Certificate2 platform = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            X509Certificate certificate = X509CertificateParser.ParseDer(platform.RawData);
            SignedData signed = SignedData.Read(new AsnReader(platform.RawData, AsnEncodingRules.DER).ReadSequence());

            Assert.That(certificate.VerifySelfSigned(), Is.True, algorithm.Oid);
            Assert.That(certificate.VerifySignature(certificate.PublicKey), Is.True, algorithm.Oid);
            Assert.That(signed.EncodedAlgorithm.ToArray(), Is.EqualTo(algorithm.EncodedAlgorithmIdentifier.ToArray()), algorithm.Oid);
        }
    }
#endif

    [TestCaseSource(typeof(OpenSslCertificates), nameof(OpenSslCertificates.All))]
    public void OpenSslCertificatesVerify(string pem, string oid, string hash, CertificateKeyAlgorithm keyAlgorithm)
    {
        X509Certificate certificate = X509CertificateParser.ParsePem(pem);
        CertificateSignatureAlgorithm algorithm = CertificateSignatureAlgorithm.TryDecode(ReadSignedData(certificate).EncodedAlgorithm)!;

        Assert.That(algorithm.Oid, Is.EqualTo(oid));
        Assert.That(algorithm.HashAlgorithm!.Value.Name, Is.EqualTo(hash));
        Assert.That(certificate.PublicKey.Algorithm, Is.EqualTo(keyAlgorithm));
        Assert.That(certificate.VerifySelfSigned(), Is.True);
    }

    [TestCase("SHA224WITHRSA", false)]
    [TestCase("SHA3-256WITHRSA", true)]
    [TestCase("SHA3-384WITHRSA", true)]
    [TestCase("SHA3-512WITHRSA", true)]
    [TestCase("SHA224WITHRSAANDMGF1", false)]
    [TestCase("SHA224WITHECDSA", false)]
    [TestCase("SHA3-256WITHECDSA", true)]
    [TestCase("SHA3-384WITHECDSA", true)]
    [TestCase("SHA3-512WITHECDSA", true)]
    public void BouncyCastleCertificatesVerify(string name, bool canSign)
    {
        using var key = new TestKey(name.EndsWith("ECDSA", StringComparison.Ordinal) ? "P-256" : "RSA");
        X509Certificate certificate = TestKey.IssueWithBouncyCastle("CN=Test", key.Key.PublicKey, "CN=Test", key.Key, name);
        CertificateSignatureAlgorithm algorithm = CertificateSignatureAlgorithm.TryDecode(ReadSignedData(certificate).EncodedAlgorithm)!;

        Assert.That(name, Does.StartWith(algorithm.HashAlgorithm!.Value.Name!));
        Assert.That(certificate.VerifySelfSigned(), Is.True);
        Assert.That(algorithm.CanSignWith(key.Key.PublicKey), Is.EqualTo(canSign));
        if (!canSign) Assert.Throws<ArgumentException>(() => key.Key.SignData(_data, algorithm));
    }

    [Test]
    public void BouncyCastleVerifiesSha3Certificates()
    {
        using var rsa = new TestKey("RSA");
        using var rsaPss = new TestKey("RSA-PSS");
        using var ec = new TestKey("P-256");
        IEnumerable<(CertificateKey Key, CertificateSignatureAlgorithm Algorithm)> cases =
        [
            .. _rsaAlgorithms.Except(_platformRsaAlgorithms).Except(_rsaPssAlgorithms).Select(algorithm => (rsa.Key, algorithm)),
            .. _ecdsaAlgorithms.Except(_platformECDsaAlgorithms).Select(algorithm => (ec.Key, algorithm)),
            (rsaPss.Key, CertificateSignatureAlgorithm.RsaPssSha256)
        ];

        foreach ((CertificateKey key, CertificateSignatureAlgorithm algorithm) in cases)
        {
            X509Certificate certificate = X509CertificateBuilder.ForSubject("CN=Test").ValidFor(days: 1).SignedWith(algorithm).SelfSign(key).Certificate;
            var other = new Org.BouncyCastle.X509.X509Certificate(certificate.ExportDer());

            Assert.DoesNotThrow(() => other.Verify(other.GetPublicKey()), algorithm.Oid);
        }
    }

    [TestCase(256)]
    [TestCase(384)]
    [TestCase(512)]
    public void PssWithSha3MatchesBouncyCastle(int hashBits)
    {
        // BouncyCastle has no certificates with this combination.
        using var key = new TestKey("RSA");
        CertificateSignatureAlgorithm algorithm = _rsaPssAlgorithms.Single(a => a.HashAlgorithm!.Value.Name == $"SHA3-{hashBits}");
        AsymmetricKeyParameter privateKey = PrivateKeyFactory.CreateKey(key.Key.ExportPkcs8PrivateKey());
        AsymmetricKeyParameter publicKey = PublicKeyFactory.CreateKey(key.Key.PublicKey.SubjectPublicKeyInfo.ToArray());

        Assert.That(key.Key.PublicKey.VerifyData(_data, CreateSigner(true, privateKey).GenerateSignature(), algorithm), Is.True);
        Assert.That(CreateSigner(false, publicKey).VerifySignature(key.Key.SignData(_data, algorithm)), Is.True);

        PssSigner CreateSigner(bool forSigning, AsymmetricKeyParameter parameters)
        {
            var signer = new PssSigner(
                new Org.BouncyCastle.Crypto.Engines.RsaEngine(), new Org.BouncyCastle.Crypto.Digests.Sha3Digest(hashBits), hashBits / 8);
            signer.Init(forSigning, parameters);
            signer.BlockUpdate(_data, 0, _data.Length);
            return signer;
        }
    }

    [Test]
    public void PssKeyIsLimitedToPssAlgorithmsThatCanSign()
    {
        using RSA rsa = ImportRsa();
        using RSA small = CreateRsa(1024);
        CertificateSignatureAlgorithm sha1 = CertificateSignatureAlgorithm.Decode(
            X509DerEncoding.EncodeAlgorithmIdentifier(KnownOids.RsaPss, [0x30, 0]));
        using CertificateKey key = CertificateKey.CreateRsaPss(rsa);
        using CertificateKey limited = CertificateKey.CreateRsaPss(rsa, CertificateSignatureAlgorithm.RsaPssSha512);

        Assert.That(key.DefaultSignatureAlgorithm, Is.EqualTo(CertificateSignatureAlgorithm.RsaPssSha256));
        Assert.That(limited.DefaultSignatureAlgorithm, Is.EqualTo(CertificateSignatureAlgorithm.RsaPssSha512));
        Assert.Throws<ArgumentNullException>(() => CertificateKey.CreateRsaPss(null!));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateRsaPss(small));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateRsaPss(rsa, CertificateSignatureAlgorithm.RsaPkcs1Sha256));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateRsaPss(rsa, sha1));
    }

    [Test]
    public void ExternalPssKeySigns()
    {
        using RSA rsa = ImportRsa();
        using CertificateKey source = CertificateKey.CreateRsaPss(rsa, CertificateSignatureAlgorithm.RsaPssSha384);
        using CertificateKey key = CertificateKey.CreateExternal(
            source.PublicKey, (digest, algorithm) => rsa.SignHash(digest.ToArray(), algorithm.HashAlgorithm!.Value, algorithm.RsaPadding!));

        Assert.That(source.PublicKey.VerifyData(_data, key.SignData(_data), CertificateSignatureAlgorithm.RsaPssSha384), Is.True);
        Assert.Throws<ArgumentException>(() => key.SignData(_data, CertificateSignatureAlgorithm.RsaPssSha256));
    }

    [Test]
    public void PssWithOneBitInTheFirstModulusByteRoundTrips()
    {
        // The platform only makes keys of whole bytes, so BouncyCastle generates this one.
        var generator = new Org.BouncyCastle.Crypto.Generators.RsaKeyPairGenerator();
        generator.Init(new RsaKeyGenerationParameters(
            Org.BouncyCastle.Math.BigInteger.ValueOf(65537), new Org.BouncyCastle.Security.SecureRandom(), 2049, 100));
        Org.BouncyCastle.Crypto.AsymmetricCipherKeyPair pair = generator.GenerateKeyPair();
        var modulus = ((Org.BouncyCastle.Crypto.Parameters.RsaKeyParameters)pair.Public).Modulus;
        CertificatePublicKey key = CertificatePublicKey.FromRsa(modulus.ToByteArrayUnsigned(), [1, 0, 1]);

        var signer = new PssSigner(
            new Org.BouncyCastle.Crypto.Engines.RsaEngine(), new Org.BouncyCastle.Crypto.Digests.Sha256Digest(), 32);
        signer.Init(true, pair.Private);
        signer.BlockUpdate(_data, 0, _data.Length);

        Assert.That(key.VerifyData(_data, signer.GenerateSignature(), CertificateSignatureAlgorithm.RsaPssSha256), Is.True);
    }

    [Test]
    public void GeneratedECDsaKeyRoundTrips([Values("P-256", "nistP384", "1.3.132.0.35")] string curve)
    {
        using CertificateKey key = CertificateKey.GenerateECDsa(curve);
        using CertificateKey other = CertificateKey.GenerateECDsa(curve);
        using CertificateKey imported = CertificateKey.ImportPkcs8PrivateKey(key.ExportPkcs8PrivateKey());

        Assert.That(imported.PublicKey, Is.EqualTo(key.PublicKey));
        Assert.That(other.PublicKey, Is.Not.EqualTo(key.PublicKey));
        Assert.That(key.PublicKey.VerifyData(_data, imported.SignData(_data), key.DefaultSignatureAlgorithm!), Is.True);
    }

    [Test]
    public void UnsupportedCurvesAreNotGenerated()
    {
        Assert.Throws<ArgumentNullException>(() => CertificateKey.GenerateECDsa(null!));
        Assert.Throws<ArgumentException>(() => CertificateKey.GenerateECDsa("secp256k1"));
        Assert.Throws<ArgumentException>(() => CertificateKey.GenerateECDsa("unknown"));
    }

    [Test]
    public void NullArgumentsAreRejected()
    {
        using CertificateKey key = CertificateKey.GenerateECDsa("P-256");
        CertificateDigestSigner signer = (_, _) => [];

        Assert.Throws<ArgumentNullException>(() => CertificateKey.Create((RSA)null!));
        Assert.Throws<ArgumentNullException>(() => CertificateKey.Create((Dsa.MLDsa)null!));
        Assert.Throws<ArgumentNullException>(() => CertificateKey.Create((Dsa.SlhDsa)null!));
        Assert.Throws<ArgumentNullException>(() => CertificateKey.CreateExternal(null!, signer));
        Assert.Throws<ArgumentNullException>(() => CertificateKey.CreateExternal(key.PublicKey, (CertificateDigestSigner)null!));
        Assert.Throws<ArgumentNullException>(() => CertificateKey.CreateExternal(key.PublicKey, (CertificateDigestSignerAsync)null!));
    }

    [Test]
    public void InvalidPrivateKeysAreRejected()
    {
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateEd25519(new byte[31]));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateEd448(new byte[32]));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateECDsa("P-256", new byte[31]));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateECDsa("secp256k1", new byte[32]));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateECDsa("unknown", new byte[32]));
        Assert.Throws<CryptographicException>(() => CertificateKey.CreateECDsa("P-256", new byte[32]));
        Assert.Throws<CryptographicException>(() => CertificateKey.CreateECDsa("P-256", WeierstrassCurve.P256.N));

        using RSA small = CreateRsa(1024);
        Assert.Throws<ArgumentException>(() => CertificateKey.Create(small));

        using RSA rsa = ImportRsa();
        RSAParameters parameters = rsa.ExportParameters(true);
        using RSA other = CreateRsa(2048);
        parameters.Modulus = other.ExportParameters(false).Modulus;
        using var mismatch = new StubRsa(parameters);
        Assert.Throws<CryptographicException>(() => CertificateKey.Create(mismatch));

        using Dsa.MLDsa mlDsa = Dsa.MLDsa.ImportSubjectPublicKeyInfo(_mlDsa.ExportSubjectPublicKeyInfo());
        using Dsa.SlhDsa slhDsa = Dsa.SlhDsa.ImportSubjectPublicKeyInfo(_slhDsa.ExportSubjectPublicKeyInfo());
        Assert.Throws<ArgumentException>(() => CertificateKey.Create(mlDsa));
        Assert.Throws<ArgumentException>(() => CertificateKey.Create(slhDsa));
    }

    [Test]
    public void OnlyLegacyKeysAllowShortKeysAndSha1()
    {
        using RSA shortRsa = CreateRsa(1024);
        using RSA rsa = ImportRsa();
#pragma warning disable CS0618 // The legacy API is under test
        using CertificateKey shortKey = CertificateKey.CreateLegacy(shortRsa);
        using CertificateKey longKey = CertificateKey.CreateLegacy(rsa);
        // macOS does not create such short keys.
        var generator = new RsaKeyPairGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), 512));
        using var tooShort = new StubRsa(DotNetUtilities.ToRSAParameters((RsaPrivateCrtKeyParameters)generator.GenerateKeyPair().Private));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateLegacy(tooShort));
#pragma warning restore CS0618

        foreach ((CertificateKey key, RSA platform) in new[] { (shortKey, shortRsa), (longKey, rsa) })
        {
            Assert.That(key.DefaultSignatureAlgorithm, Is.EqualTo(CertificateSignatureAlgorithm.RsaPkcs1Sha256));
            foreach (CertificateSignatureAlgorithm algorithm in new[] {
                CertificateSignatureAlgorithm.RsaPkcs1Sha1, CertificateSignatureAlgorithm.RsaPkcs1Sha256 })
            {
                byte[] signature = key.SignData(_data, algorithm);
                Assert.That(platform.VerifyData(_data, signature, algorithm.HashAlgorithm!.Value, RSASignaturePadding.Pkcs1), Is.True);
                Assert.That(key.PublicKey.VerifyData(_data, signature, algorithm), Is.True);
            }
        }

        using CertificateKey normal = CertificateKey.Create(rsa);
        Assert.Throws<ArgumentException>(() => normal.SignData(_data, CertificateSignatureAlgorithm.RsaPkcs1Sha1));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateExternal(
            normal.PublicKey, (_, _) => [], CertificateSignatureAlgorithm.RsaPkcs1Sha1));
    }

    [Test]
    public void NonExportableKeyNamesCreateExternal()
    {
        using var rsa = new StubRsa(null);
        CryptographicException e = Assert.Throws<CryptographicException>(() => CertificateKey.Create(rsa))!;
        Assert.That(e.Message, Does.Contain(nameof(CertificateKey.CreateExternal)));

        using RSA platform = ImportRsa();
        using var publicOnly = new StubRsa(platform.ExportParameters(false));
        Assert.Throws<CryptographicException>(() => CertificateKey.Create(publicOnly));
    }

    [Test]
    public void ExternalRsaSigns()
    {
        using RSA rsa = ImportRsa();
        CertificatePublicKey publicKey = GetPublicKey(rsa);
        using CertificateKey key = CertificateKey.CreateExternal(publicKey, (digest, algorithm) => {
            Assert.That(digest.ToArray(), Is.EqualTo(Hash(algorithm.HashAlgorithm!.Value, _data)));
            return rsa.SignHash(digest.ToArray(), algorithm.HashAlgorithm!.Value, algorithm.RsaPadding!);
        }, CertificateSignatureAlgorithm.RsaPssSha384);

        Assert.That(key.DefaultSignatureAlgorithm, Is.EqualTo(CertificateSignatureAlgorithm.RsaPssSha384));
        foreach (CertificateSignatureAlgorithm algorithm in _platformRsaAlgorithms)
            Assert.That(publicKey.VerifyData(_data, key.SignData(_data, algorithm), algorithm), Is.True, algorithm.Oid);
    }

    [Test]
    public void ExternalECDsaSignsInBothFormats(
        [Values("P-256", "P-384", "P-521")] string curve, [Values] ECDsaSignatureFormat format, [Values] ECDsaSignatureFormat declared)
    {
        using var ecdsa = new ECDsaKey(curve);
        CertificatePublicKey publicKey = TestKey.GetPublicKey(ecdsa);
        using CertificateKey key = CertificateKey.CreateExternal(publicKey, (digest, _) => {
            byte[] signature = ecdsa.SignHash(digest);
            int half = signature.Length / 2;
            return format == ECDsaSignatureFormat.Der
                ? X509DerEncoding.EncodeEcdsaSignature(signature.AsSpan(0, half), signature.AsSpan(half))
                : signature;
        }, ecdsaFormat: declared);

        if (format == declared)
            Assert.That(publicKey.VerifyData(_data, key.SignData(_data), key.DefaultSignatureAlgorithm!), Is.True);
        else
            Assert.Throws<CryptographicException>(() => key.SignData(_data));
    }

    [Test]
    public void ExternalSignaturesAreChecked()
    {
        using RSA rsa = ImportRsa();
        CertificatePublicKey publicKey = GetPublicKey(rsa);
        using RSA other = CreateRsa(2048);

        AssertRejected((digest, _) => other.SignHash(digest.ToArray(), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        AssertRejected((digest, _) => rsa.SignHash(digest.ToArray(), HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
        AssertRejected((_, _) => new byte[10]);
        AssertRejected((_, _) => null!);

        using CertificateKey throwing = CertificateKey.CreateExternal(publicKey, (_, _) => throw new TimeoutException());
        Assert.Throws<TimeoutException>(() => throwing.SignData(_data));

        void AssertRejected(CertificateDigestSigner signer)
        {
            using CertificateKey key = CertificateKey.CreateExternal(publicKey, signer);
            Assert.Throws<CryptographicException>(() => key.SignData(_data));
        }
    }

    [Test]
    public void ExternalRejectsUnsuitableKeysAndAlgorithms()
    {
        using RSA rsa = ImportRsa();
        CertificateDigestSigner signer = (_, _) => [];
        using CertificateKey ed25519 = CertificateKey.CreateEd25519(new byte[32]);
        using CertificateKey mlDsa = CertificateKey.Create(_mlDsa);
        using RSA small = CreateRsa(1024);

        Assert.Throws<ArgumentException>(() => CertificateKey.CreateExternal(ed25519.PublicKey, signer));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateExternal(mlDsa.PublicKey, signer));
        Assert.Throws<ArgumentException>(() => CertificateKey.CreateExternal(GetPublicKey(small), signer));
        Assert.Throws<ArgumentException>(
            () => CertificateKey.CreateExternal(GetPublicKey(rsa), signer, CertificateSignatureAlgorithm.ECDsaSha256));
    }

    [Test]
    public async Task AsynchronousSignerCompletesOnAnotherThread()
    {
        using RSA rsa = ImportRsa();
        using var source = new CancellationTokenSource();
        CancellationToken received = default;
        using CertificateKey key = CertificateKey.CreateExternal(GetPublicKey(rsa), async (digest, algorithm, token) => {
            received = token;
            await Task.Delay(10, token).ConfigureAwait(false);
            return rsa.SignHash(digest.ToArray(), algorithm.HashAlgorithm!.Value, algorithm.RsaPadding!);
        });

        byte[] signature = await key.SignDataAsync(_data, cancellationToken: source.Token).ConfigureAwait(false);

        Assert.That(received, Is.EqualTo(source.Token));
        Assert.That(key.PublicKey.VerifyData(_data, signature, key.DefaultSignatureAlgorithm!), Is.True);
        Assert.That(key.RequiresAsync, Is.True);
        InvalidOperationException e = Assert.Throws<InvalidOperationException>(() => key.SignData(_data))!;
        Assert.That(e.Message, Does.Contain(nameof(CertificateKey.SignDataAsync)));
    }

    [Test]
    public async Task AsynchronousErrorsReachTheCaller()
    {
        using RSA rsa = ImportRsa();
        using var source = new CancellationTokenSource();
        var started = new TaskCompletionSource<bool>();
        using CertificateKey pending = CertificateKey.CreateExternal(GetPublicKey(rsa), async (_, _, token) => {
            started.SetResult(true);
            await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
            return [];
        });
        Task<byte[]> task = pending.SignDataAsync(_data, cancellationToken: source.Token);
        await started.Task.ConfigureAwait(false);
        source.Cancel();
        Assert.That(async () => await task.ConfigureAwait(false), Throws.InstanceOf<OperationCanceledException>());

        using CertificateKey failing = CertificateKey.CreateExternal(
            GetPublicKey(rsa), (_, _, _) => Task.FromException<byte[]>(new TimeoutException()));
        Assert.That(async () => await failing.SignDataAsync(_data).ConfigureAwait(false), Throws.InstanceOf<TimeoutException>());

        using CertificateKey wrong = CertificateKey.CreateExternal(GetPublicKey(rsa), (_, _, _) => Task.FromResult(new byte[256]));
        Assert.That(async () => await wrong.SignDataAsync(_data).ConfigureAwait(false), Throws.InstanceOf<CryptographicException>());

        using CertificateKey local = CertificateKey.CreateEd25519(new byte[32]);
        Assert.That(async () => await local.SignDataAsync(_data, cancellationToken: source.Token).ConfigureAwait(false), Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void SignaturesOfDerivedKeysAreChecked()
    {
        using CertificateKey inner = CertificateKey.CreateEd25519(new byte[32]);
        using var good = new DerivedKey(inner, change: false);
        using var bad = new DerivedKey(inner, change: true);

        Assert.That(inner.PublicKey.VerifyData(_data, good.SignData(_data), CertificateSignatureAlgorithm.Ed25519), Is.True);
        Assert.Throws<CryptographicException>(() => bad.SignData(_data));
        Assert.That(async () => await bad.SignDataAsync(_data).ConfigureAwait(false), Throws.InstanceOf<CryptographicException>());
    }

    [TestCase(CertificateKeyAlgorithm.MLKem)]
    [TestCase(CertificateKeyAlgorithm.X25519)]
    [TestCase(CertificateKeyAlgorithm.X448)]
    public void KeyEstablishmentKeyCannotSign(CertificateKeyAlgorithm algorithm)
    {
        using CertificateKey key = TestKey.CreateNonSigning(algorithm, out IDisposable owned);
        using IDisposable source = owned;

        Assert.That(key.CanSign, Is.False);
        Assert.That(key.DefaultSignatureAlgorithm, Is.Null);
        Assert.That(key.PublicKey.CanVerify, Is.False);
        Assert.Throws<InvalidOperationException>(() => key.SignData(_data));
        Assert.Throws<InvalidOperationException>(() => key.PublicKey.VerifyData(_data, [], CertificateSignatureAlgorithm.Ed25519));
    }

    [Test]
    public void CertificateWithKeyChecksAndOwnsKey()
    {
        using RSA rsa = ImportRsa();
        using CertificateKey key = CertificateKey.Create(rsa);
        using CertificateKey other = CertificateKey.CreateEd25519(new byte[32]);
        X509Certificate certificate = X509CertificateBuilder.ForSubject("CN=Test").ValidFor(days: 1).AsAuthority().SelfSign(key).Certificate;

        Assert.Throws<ArgumentException>(() => certificate.WithKey(other));

        certificate.WithKey(key).Dispose();
        Assert.DoesNotThrow(() => key.SignData(_data));

        new CertificateWithKey(certificate, key, ownsKey: true).Dispose();
        Assert.Throws<ObjectDisposedException>(() => key.SignData(_data));
    }

    private static RSAParameters CreateRsaParameters()
    {
        using RSA rsa = CreateRsa(2048);
        return rsa.ExportParameters(true);
    }

    // The platform objects are not thread-safe, so each test imports its own.
    private static RSA ImportRsa()
    {
        RSA rsa = CreateRsa(2048);
        rsa.ImportParameters(_rsaParameters);
        return rsa;
    }

    private static SignedData ReadSignedData(X509Certificate certificate) =>
        SignedData.Read(new AsnReader(certificate.RawDer, AsnEncodingRules.DER).ReadSequence());

    private static CertificateKey CreateRsaPssKey(CertificateSignatureAlgorithm? algorithm)
    {
        using RSA rsa = ImportRsa();
        return CertificateKey.CreateRsaPss(rsa, algorithm);
    }

    private static CertificateKey CreateRsaKey()
    {
        using RSA rsa = ImportRsa();
        return CertificateKey.Create(rsa);
    }

    private static RSA CreateRsa(int bits)
    {
#if NETFRAMEWORK
        return new RSACng(bits);
#else
        return RSA.Create(bits);
#endif
    }

    private static CertificatePublicKey GetPublicKey(RSA rsa)
    {
        RSAParameters parameters = rsa.ExportParameters(false);
        return CertificatePublicKey.FromRsa(parameters.Modulus, parameters.Exponent);
    }

    private static byte[] Hash(HashAlgorithmName name, byte[] data)
    {
        using var hash = IncrementalHash.CreateHash(name);
        hash.AppendData(data);
        return hash.GetHashAndReset();
    }

    private sealed class DerivedKey(CertificateKey inner, bool change) : CertificateKey(inner.PublicKey)
    {
        public override bool CanSign => true;

        public override CertificateSignatureAlgorithm? DefaultSignatureAlgorithm => inner.DefaultSignatureAlgorithm;

        protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm)
        {
            byte[] signature = inner.SignData(data, algorithm);
            if (change) signature[0] ^= 1;
            return signature;
        }
    }

    private sealed class StubRsa(RSAParameters? parameters) : RSA
    {
        public override RSAParameters ExportParameters(bool includePrivateParameters) =>
            parameters ?? throw new CryptographicException("not exportable");

        public override void ImportParameters(RSAParameters parameters) => throw new NotSupportedException();
    }
}

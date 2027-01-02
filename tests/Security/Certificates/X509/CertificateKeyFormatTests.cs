// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using CryptoHives.Foundation.Security.Cryptography;
using NUnit.Framework;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
using System;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;
using Asymmetric = CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using Kem = CryptoHives.Foundation.Security.Cryptography.Kem;
using PbeEncryptionAlgorithm = CryptoHives.Foundation.Security.Cryptography.PbeEncryptionAlgorithm;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CertificateKeyFormatTests
{
    private const string Password = "pässwörd €";
    private const string OidRsaPss = "1.2.840.113549.1.1.10";

    private static readonly string[] _keys = TestKey.Names;
    private static readonly byte[] _data = [1, 2, 3];
    private static readonly PbeOptions _pbeOptions = new(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 1000);

    [TestCaseSource(nameof(_keys))]
    public void EveryFormatRoundTrips(string name)
    {
        using var key = new TestKey(name);
        byte[] encoded = key.Key.ExportPkcs8PrivateKey();

        using CertificateKey fromDer = CertificateKey.ImportPkcs8PrivateKey(encoded);
        Assert.That(fromDer.PublicKey, Is.EqualTo(key.Key.PublicKey));
        Assert.That(fromDer.ExportPkcs8PrivateKey(), Is.EqualTo(encoded));
        Assert.That(key.Key.PublicKey.VerifyData(_data, fromDer.SignData(_data), fromDer.DefaultSignatureAlgorithm!), Is.True);

        char[] pem = new char[key.Key.GetPkcs8PrivateKeyPemSize()];
        Assert.That(key.Key.TryExportPkcs8PrivateKeyPem(pem, out int written), Is.True);
        Assert.That(written, Is.EqualTo(pem.Length));
        using CertificateKey fromPem = CertificateKey.ImportFromPem(pem);
        Assert.That(fromPem.PublicKey, Is.EqualTo(key.Key.PublicKey));

        using CertificateKey fromEncrypted = CertificateKey.ImportEncryptedPkcs8PrivateKey(
            Password, key.Key.ExportEncryptedPkcs8PrivateKey(Password, _pbeOptions));
        Assert.That(fromEncrypted.PublicKey, Is.EqualTo(key.Key.PublicKey));

        using CertificateKey fromEncryptedPem = CertificateKey.ImportFromEncryptedPem(
            key.Key.ExportEncryptedPkcs8PrivateKeyPem(Password, _pbeOptions), Password);
        Assert.That(fromEncryptedPem.PublicKey, Is.EqualTo(key.Key.PublicKey));
    }

    [TestCase(CertificateKeyAlgorithm.MLKem)]
    [TestCase(CertificateKeyAlgorithm.X25519)]
    [TestCase(CertificateKeyAlgorithm.X448)]
    public void KeysThatCannotSignRoundTrip(CertificateKeyAlgorithm algorithm)
    {
        using CertificateKey key = TestKey.CreateNonSigning(algorithm, out IDisposable owned);
        using IDisposable source = owned;
        byte[] encoded = key.ExportPkcs8PrivateKey();

        using CertificateKey fromDer = CertificateKey.ImportPkcs8PrivateKey(encoded);
        char[] pem = new char[key.GetPkcs8PrivateKeyPemSize()];
        Assert.That(key.TryExportPkcs8PrivateKeyPem(pem, out _), Is.True);
        using CertificateKey fromPem = CertificateKey.ImportFromPem(pem);
        using CertificateKey fromEncryptedPem = CertificateKey.ImportFromEncryptedPem(
            key.ExportEncryptedPkcs8PrivateKeyPem(Password, _pbeOptions), Password);

        foreach (CertificateKey imported in new[] { fromDer, fromPem, fromEncryptedPem })
        {
            Assert.That(imported.PublicKey.Algorithm, Is.EqualTo(algorithm));
            Assert.That(imported.PublicKey, Is.EqualTo(key.PublicKey));
            Assert.That(imported.ExportPkcs8PrivateKey(), Is.EqualTo(encoded));
            Assert.That(imported.CanSign, Is.False);
        }
    }

    [Test]
    public void KeyAgreementKeyNeedsItsPrivatePart()
    {
        using Asymmetric.X25519DiffieHellman x25519 = Asymmetric.X25519DiffieHellman.ImportPublicKey(new byte[32]);
        using Asymmetric.X448DiffieHellman x448 = Asymmetric.X448DiffieHellman.ImportPublicKey(new byte[56]);

        Assert.Throws<ArgumentException>(() => CertificateKey.Create(x25519));
        Assert.Throws<ArgumentException>(() => CertificateKey.Create(x448));
        Assert.Throws<ArgumentNullException>(() => CertificateKey.Create((Asymmetric.X25519DiffieHellman)null!));
        Assert.Throws<ArgumentNullException>(() => CertificateKey.Create((Asymmetric.X448DiffieHellman)null!));
    }

    [TestCase("RSA")]
    [TestCase("P-256")]
    [TestCase("P-384")]
    [TestCase("P-521")]
    [TestCase("Ed25519")]
    [TestCase("Ed448")]
    public void BouncyCastleExchangesKeys(string name)
    {
        using var key = new TestKey(name);

        AsymmetricKeyParameter other = PrivateKeyFactory.CreateKey(key.Key.ExportPkcs8PrivateKey());
        using CertificateKey imported = CertificateKey.ImportPkcs8PrivateKey(PrivateKeyInfoFactory.CreatePrivateKeyInfo(other).GetDerEncoded());

        Assert.That(imported.PublicKey, Is.EqualTo(key.Key.PublicKey));
        Assert.That(GetPublicKey(other), Is.EqualTo(PublicKeyFactory.CreateKey(key.Key.PublicKey.SubjectPublicKeyInfo.ToArray())));
    }

#if NET8_0_OR_GREATER
    [Test]
    public void PlatformExchangesRsaKeys()
    {
        using var key = new TestKey("RSA");
        using RSA platform = RSA.Create();
        platform.ImportPkcs8PrivateKey(key.Key.ExportPkcs8PrivateKey(), out _);

        using CertificateKey imported = CertificateKey.ImportPkcs8PrivateKey(platform.ExportPkcs8PrivateKey());

        Assert.That(platform.ExportSubjectPublicKeyInfo(), Is.EqualTo(key.Key.PublicKey.SubjectPublicKeyInfo.ToArray()));
        Assert.That(imported.PublicKey, Is.EqualTo(key.Key.PublicKey));
    }

    [TestCase("P-256")]
    [TestCase("P-521")]
    public void PlatformExchangesECDsaKeys(string name)
    {
        using var key = new TestKey(name);
        using ECDsa platform = ECDsa.Create();
        platform.ImportPkcs8PrivateKey(key.Key.ExportPkcs8PrivateKey(), out _);

        using CertificateKey imported = CertificateKey.ImportPkcs8PrivateKey(platform.ExportPkcs8PrivateKey());
        using CertificateKey decrypted = CertificateKey.ImportEncryptedPkcs8PrivateKey(
            Password,
            platform.ExportEncryptedPkcs8PrivateKey(
                Password,
                new PbeParameters(System.Security.Cryptography.PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000)));

        Assert.That(platform.ExportSubjectPublicKeyInfo(), Is.EqualTo(key.Key.PublicKey.SubjectPublicKeyInfo.ToArray()));
        Assert.That(imported.PublicKey, Is.EqualTo(key.Key.PublicKey));
        Assert.That(decrypted.PublicKey, Is.EqualTo(key.Key.PublicKey));
    }
#endif

    [Test]
    public void Ed25519KeysMatchRfc8410()
    {
        // RFC 8410 section 10.3, without and with attributes and public key
        byte[] seed = FromHex("D4EE72DBF913584AD5B6D8F1F769F8AD3AFE7C28CBF1D4FBE097A88F44755842");
        byte[] version1 = FromHex("302E020100300506032B657004220420" + ToHex(seed));
        byte[] version2 = FromHex(
            "3072020101300506032B657004220420" + ToHex(seed) +
            "A01F301D060A2A864886F70D01090914310F0C0D437572646C6520436861697273" +
            "81210019BF44096984CDFE8541BAC167DC3B96C85086AA30B6B6CB0C5C38AD703166E1");
        using CertificateKey key = CertificateKey.CreateEd25519(seed);

        using CertificateKey first = CertificateKey.ImportPkcs8PrivateKey(version1);
        using CertificateKey second = CertificateKey.ImportPkcs8PrivateKey(version2);

        Assert.That(key.ExportPkcs8PrivateKey(), Is.EqualTo(version1));
        Assert.That(first.PublicKey, Is.EqualTo(key.PublicKey));
        Assert.That(second.PublicKey, Is.EqualTo(key.PublicKey));
    }

    [Test]
    public void ECPublicKeyIsOptionalAndChecked()
    {
        using var key = new TestKey("P-256");
        byte[] privateKey = ReadECPrivateKey(key.Key.ExportPkcs8PrivateKey());
        byte[] point = key.Key.PublicKey.KeyBits.ToArray();
        byte[] compressed = [(byte)(2 + (point[64] & 1)), .. point.Take(33).Skip(1)];
        byte[] wrong = (byte[])point.Clone();
        wrong[64] ^= 1;
        byte[] wrongCompressed = (byte[])compressed.Clone();
        wrongCompressed[0] ^= 1;

        foreach (byte[]? publicKey in new[] { null, point, compressed })
        {
            using CertificateKey imported = CertificateKey.ImportPkcs8PrivateKey(WriteECKey(privateKey, publicKey));
            Assert.That(imported.PublicKey, Is.EqualTo(key.Key.PublicKey));
        }

        foreach (byte[] publicKey in new[] { wrong, wrongCompressed, [], [4] })
            Assert.Throws<CryptographicException>(() => CertificateKey.ImportPkcs8PrivateKey(WriteECKey(privateKey, publicKey)));

        Assert.DoesNotThrow(() => CertificateKey.ImportPkcs8PrivateKey(WriteECKey(privateKey, null, "1.2.840.10045.3.1.7")).Dispose());
        Assert.Throws<CryptographicException>(() => CertificateKey.ImportPkcs8PrivateKey(WriteECKey(privateKey, null, "1.3.132.0.34")));
    }

    [TestCase(nameof(RSAParameters.D))]
    [TestCase(nameof(RSAParameters.P))]
    [TestCase(nameof(RSAParameters.DP))]
    [TestCase(nameof(RSAParameters.DQ))]
    [TestCase(nameof(RSAParameters.InverseQ))]
    public void InconsistentRsaKeyIsRejected(string changed)
    {
        using RSA rsa = TestKey.ImportRsa("RSA");
        RSAParameters parameters = rsa.ExportParameters(true);
        byte[] value = changed switch {
            nameof(RSAParameters.D) => parameters.D!,
            nameof(RSAParameters.P) => parameters.P!,
            nameof(RSAParameters.DP) => parameters.DP!,
            nameof(RSAParameters.DQ) => parameters.DQ!,
            _ => parameters.InverseQ!,
        };
        Assert.DoesNotThrow(() => CertificateKey.ImportPkcs8PrivateKey(WriteRsaKey(parameters)).Dispose());

        value[^2] ^= 1;

        Assert.Throws<CryptographicException>(() => CertificateKey.ImportPkcs8PrivateKey(WriteRsaKey(parameters)));
    }

    [Test]
    public void PssKeyKeepsItsAlgorithm()
    {
        using RSA rsa = TestKey.ImportRsa("RSA");
        using CertificateKey key = CertificateKey.CreateRsaPss(rsa);
        using var limited = new TestKey("RSA-PSS");
        RSAParameters parameters = rsa.ExportParameters(true);

        Assert.That(key.ExportPkcs8PrivateKey(), Is.EqualTo(WriteRsaKey(parameters, OidRsaPss, _ => { })));
        foreach (CertificateKey source in new[] { key, limited.Key })
        {
            byte[] encoded = source.ExportPkcs8PrivateKey();
            using CertificateKey imported = CertificateKey.ImportPkcs8PrivateKey(encoded);
            var other = (RsaPrivateCrtKeyParameters)PrivateKeyFactory.CreateKey(encoded);

            Assert.That(imported.PublicKey, Is.EqualTo(source.PublicKey));
            Assert.That(imported.PublicKey.Algorithm, Is.EqualTo(CertificateKeyAlgorithm.RsaPss));
            Assert.That(imported.DefaultSignatureAlgorithm, Is.EqualTo(CertificateSignatureAlgorithm.RsaPssSha256));
            Assert.That(other.Modulus.ToByteArrayUnsigned(), Is.EqualTo(parameters.Modulus));
        }

        // Empty parameters mean SHA-1, which does not sign.
        foreach (Action<AsnWriter> write in new Action<AsnWriter>[] { w => w.WriteNull(), w => w.WriteEncodedValue([0x30, 0]) })
            Assert.Throws<CryptographicException>(() => CertificateKey.ImportPkcs8PrivateKey(WriteRsaKey(parameters, OidRsaPss, write)));
    }

    [Test]
    public void UnsupportedKeysAreRejected()
    {
        using RSA shortRsa = TestKey.ImportRsa("RSA 1024");
        byte[] unknown = FromHex("302E020100300506032B656D04220420" + ToHex(new byte[32]));

        Assert.Throws<CryptographicException>(() => CertificateKey.ImportPkcs8PrivateKey(WriteRsaKey(shortRsa.ExportParameters(true))));
        Assert.Throws<CryptographicException>(() => CertificateKey.ImportPkcs8PrivateKey(unknown));
    }

    [Test]
    public void OnlyReadableKeysAreExported()
    {
        using var key = new TestKey("P-256");
        using CertificateKey external = CertificateKey.CreateExternal(key.Key.PublicKey, (_, _) => []);
        CertificateKey disposed = CertificateKey.CreateEd25519(new byte[32]);
        disposed.Dispose();

        Assert.Throws<CryptographicException>(() => external.ExportPkcs8PrivateKey());
        Assert.Throws<CryptographicException>(() => external.ExportEncryptedPkcs8PrivateKey(Password, _pbeOptions));
        Assert.Throws<ObjectDisposedException>(() => disposed.ExportPkcs8PrivateKey());
        Assert.Throws<ArgumentNullException>(() => key.Key.ExportEncryptedPkcs8PrivateKey(Password, null!));
    }

    [Test]
    public void ImportedKeyOwnsItsPrivateKey()
    {
        using var key = new TestKey("ML-DSA");
        CertificateKey imported = CertificateKey.ImportPkcs8PrivateKey(key.Key.ExportPkcs8PrivateKey());

        imported.Dispose();

        Assert.Throws<ObjectDisposedException>(() => imported.SignData(_data));
        Assert.DoesNotThrow(() => key.Key.SignData(_data));
    }

    [Test]
    public void PemNeedsExactlyOneKey()
    {
        using var key = new TestKey("Ed25519");
        string certificate = X509CertificateBuilder.ForSubject("CN=host").ValidFor(days: 1).SelfSign(key.Key).Certificate.ExportPem();
        char[] pem = new char[key.Key.GetPkcs8PrivateKeyPemSize()];
        Assert.That(key.Key.TryExportPkcs8PrivateKeyPem(pem, out _), Is.True);

        char[] withCertificate = [.. certificate, '\n', .. pem];
        using CertificateKey imported = CertificateKey.ImportFromPem(withCertificate);
        Assert.That(imported.PublicKey, Is.EqualTo(key.Key.PublicKey));

        char[] twoKeys = [.. pem, '\n', .. pem];
        Assert.Throws<ArgumentException>(() => CertificateKey.ImportFromPem(twoKeys));
        Assert.Throws<ArgumentException>(() => CertificateKey.ImportFromPem(certificate));
        Assert.Throws<ArgumentException>(() => CertificateKey.ImportFromEncryptedPem(pem, Password));
        Assert.Throws<ArgumentException>(() => CertificateKey.ImportFromPem("-----BEGIN PRIVATE KEY-----\nA===\n-----END PRIVATE KEY-----"));
        Assert.That(key.Key.TryExportPkcs8PrivateKeyPem(new char[pem.Length - 1], out int written), Is.False);
        Assert.That(written, Is.Zero);
    }

    [Test]
    public void WrongPasswordIsRejected()
    {
        using var key = new TestKey("Ed25519");
        byte[] encrypted = key.Key.ExportEncryptedPkcs8PrivateKey(Password, _pbeOptions);

        Assert.Throws<CryptographicException>(() => CertificateKey.ImportEncryptedPkcs8PrivateKey("other", encrypted));
    }

    [TestCase("RSA")]
    [TestCase("RSA-PSS")]
    [TestCase("P-256")]
    [TestCase("Ed25519")]
    public void MalformedKeyThrowsCryptographicException(string name)
    {
        using var key = new TestKey(name);

        ParserTests.AssertMalformedInputIsHandled(
            key.Key.ExportPkcs8PrivateKey(), der => CertificateKey.ImportPkcs8PrivateKey(der).Dispose());
    }

    private static AsymmetricKeyParameter GetPublicKey(AsymmetricKeyParameter key) => key switch {
        RsaPrivateCrtKeyParameters rsa => new RsaKeyParameters(false, rsa.Modulus, rsa.PublicExponent),
        ECPrivateKeyParameters ec => new ECPublicKeyParameters(ec.Parameters.G.Multiply(ec.D), ec.Parameters),
        Ed25519PrivateKeyParameters ed25519 => ed25519.GeneratePublicKey(),
        _ => ((Ed448PrivateKeyParameters)key).GeneratePublicKey(),
    };

    private static byte[] ReadECPrivateKey(byte[] pkcs8)
    {
        AsnReader info = new AsnReader(pkcs8, AsnEncodingRules.DER).ReadSequence();
        info.ReadInteger();
        info.ReadSequence();
        AsnReader key = new AsnReader(info.ReadOctetString(), AsnEncodingRules.DER).ReadSequence();
        key.ReadInteger();
        return key.ReadOctetString();
    }

    private static byte[] WriteECKey(byte[] privateKey, byte[]? publicKey, string? innerCurve = null)
    {
        var content = new AsnWriter(AsnEncodingRules.DER);
        using (content.PushSequence())
        {
            content.WriteInteger(1);
            content.WriteOctetString(privateKey);
            if (innerCurve is not null)
            {
                using (content.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0))) content.WriteObjectIdentifier(innerCurve);
            }

            if (publicKey is not null)
            {
                using (content.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 1))) content.WriteBitString(publicKey);
            }
        }

        return WritePkcs8("1.2.840.10045.2.1", w => w.WriteObjectIdentifier("1.2.840.10045.3.1.7"), content.Encode());
    }

    private static byte[] WriteRsaKey(RSAParameters key) => WriteRsaKey(key, "1.2.840.113549.1.1.1", w => w.WriteNull());

    private static byte[] WriteRsaKey(RSAParameters key, string oid, Action<AsnWriter> writeParameters)
    {
        var content = new AsnWriter(AsnEncodingRules.DER);
        using (content.PushSequence())
        {
            content.WriteInteger(0);
            foreach (byte[]? value in new[] { key.Modulus, key.Exponent, key.D, key.P, key.Q, key.DP, key.DQ, key.InverseQ })
                content.WriteIntegerUnsigned(value.AsSpan(value!.TakeWhile(b => b == 0).Count()));
        }

        return WritePkcs8(oid, writeParameters, content.Encode());
    }

    private static byte[] WritePkcs8(string oid, Action<AsnWriter> writeParameters, byte[] content)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteInteger(0);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(oid);
                writeParameters(writer);
            }

            writer.WriteOctetString(content);
        }

        return writer.Encode();
    }

    private static byte[] FromHex(string hex) => Org.BouncyCastle.Utilities.Encoders.Hex.Decode(hex);

    private static string ToHex(byte[] data) => Org.BouncyCastle.Utilities.Encoders.Hex.ToHexString(data);
}

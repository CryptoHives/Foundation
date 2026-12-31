// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462
namespace Cryptography.Tests.Asymmetric.RSA;

using NUnit.Framework;
using System;
using System.Security.Cryptography;
using Managed = CryptoHives.Foundation.Security.Cryptography.Asymmetric;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class RSATests
{
    [OneTimeSetUp]
    public void OneTimeSetUp() => TestHelpers.AssumeNotBrowser("in-box RSA");

    [TestCase("SHA256")]
    [TestCase("SHA384")]
    [TestCase("SHA512")]
    public void Pkcs1SignVerifyRoundTrip(string hashName)
    {
        var hashAlg = new HashAlgorithmName(hashName);
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] data = "Test data for PKCS1 signature"u8.ToArray();
        byte[] hash = ComputeHash(data, hashAlg);

        byte[] signature = managed.SignHash(hash, hashAlg, RSASignaturePadding.Pkcs1);
        bool valid = managed.VerifyHash(hash, signature, hashAlg, RSASignaturePadding.Pkcs1);

        Assert.That(valid, Is.True);
    }

    [Test]
    public void Pkcs1SignatureVerifiableByBcl()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] data = "Cross validate PKCS1"u8.ToArray();
        byte[] hash = ComputeHash(data, HashAlgorithmName.SHA256);

        // Sign with managed
        byte[] signature = managed.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        // Verify with BCL
        bool valid = bclRsa.VerifyHash(hash, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        Assert.That(valid, Is.True);
    }

    [Test]
    public void BclSignatureVerifiableByManaged()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] data = "BCL signs, managed verifies"u8.ToArray();
        byte[] hash = ComputeHash(data, HashAlgorithmName.SHA256);

        // Sign with BCL
        byte[] signature = bclRsa.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        // Verify with managed
        bool valid = managed.VerifyHash(hash, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        Assert.That(valid, Is.True);
    }

    [Test]
    public void Pkcs1WrongHashFails()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] data = "Original data"u8.ToArray();
        byte[] hash = ComputeHash(data, HashAlgorithmName.SHA256);
        byte[] wrongHash = ComputeHash("Wrong data"u8.ToArray(), HashAlgorithmName.SHA256);

        byte[] signature = managed.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        bool valid = managed.VerifyHash(wrongHash, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        Assert.That(valid, Is.False);
    }

    [TestCase("SHA256")]
    [TestCase("SHA384")]
    [TestCase("SHA512")]
    public void PssSignVerifyRoundTrip(string hashName)
    {
        var hashAlg = new HashAlgorithmName(hashName);
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] data = "Test data for PSS signature"u8.ToArray();
        byte[] hash = ComputeHash(data, hashAlg);

        byte[] signature = managed.SignHash(hash, hashAlg, RSASignaturePadding.Pss);
        bool valid = managed.VerifyHash(hash, signature, hashAlg, RSASignaturePadding.Pss);

        Assert.That(valid, Is.True);
    }

    [Test]
    public void PssSignatureVerifiableByBcl()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] data = "Cross validate PSS"u8.ToArray();
        byte[] hash = ComputeHash(data, HashAlgorithmName.SHA256);

        // Sign with managed
        byte[] signature = managed.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);

        // Verify with BCL
        bool valid = bclRsa.VerifyHash(hash, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        Assert.That(valid, Is.True);
    }

    [Test]
    public void BclPssSignatureVerifiableByManaged()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] data = "BCL PSS signs, managed verifies"u8.ToArray();
        byte[] hash = ComputeHash(data, HashAlgorithmName.SHA256);

        // Sign with BCL
        byte[] signature = bclRsa.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);

        // Verify with managed
        bool valid = managed.VerifyHash(hash, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        Assert.That(valid, Is.True);
    }

    [Test]
    public void VerifyHashThrowsForUnsupportedHash(
        [Values("Pkcs1", "Pss")] string paddingName,
        [Values("MD5", "Unknown")] string hashName,
        [Values(256, 10)] int signatureLength)
    {
        using var managed = Managed.RSA.Create(2048);
        RSASignaturePadding padding = paddingName == "Pkcs1" ? RSASignaturePadding.Pkcs1 : RSASignaturePadding.Pss;

        Assert.Throws<CryptographicException>(() =>
            managed.VerifyHash(new byte[16], new byte[signatureLength], new HashAlgorithmName(hashName), padding));
    }

    [Test]
    public void VerifyHashReturnsFalseForWrongLengthWithSupportedHash([Values("Pkcs1", "Pss")] string paddingName)
    {
        using var managed = Managed.RSA.Create(2048);
        RSASignaturePadding padding = paddingName == "Pkcs1" ? RSASignaturePadding.Pkcs1 : RSASignaturePadding.Pss;

        Assert.That(managed.VerifyHash(new byte[32], new byte[10], HashAlgorithmName.SHA256, padding), Is.False);
        Assert.That(managed.VerifyHash(new byte[16], new byte[256], HashAlgorithmName.SHA256, padding), Is.False);
    }

    [Test]
    public void Pkcs1EncryptDecryptRoundTrip()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] plaintext = "Hello PKCS1 encryption!"u8.ToArray();
        byte[] ciphertext = managed.Encrypt(plaintext, RSAEncryptionPadding.Pkcs1);
        byte[] decrypted = managed.Decrypt(ciphertext, RSAEncryptionPadding.Pkcs1);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    [Test]
    public void Pkcs1ManagedEncryptBclDecrypt()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] plaintext = "Managed encrypts, BCL decrypts"u8.ToArray();
        byte[] ciphertext = managed.Encrypt(plaintext, RSAEncryptionPadding.Pkcs1);
        byte[] decrypted = bclRsa.Decrypt(ciphertext, RSAEncryptionPadding.Pkcs1);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    [Test]
    public void Pkcs1BclEncryptManagedDecrypt()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] plaintext = "BCL encrypts, managed decrypts"u8.ToArray();
        byte[] ciphertext = bclRsa.Encrypt(plaintext, RSAEncryptionPadding.Pkcs1);
        byte[] decrypted = managed.Decrypt(ciphertext, RSAEncryptionPadding.Pkcs1);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    [TestCase("OaepSHA1")]
    [TestCase("OaepSHA256")]
    [TestCase("OaepSHA384")]
    [TestCase("OaepSHA512")]
    public void OaepEncryptDecryptRoundTrip(string paddingName)
    {
        var padding = GetPadding(paddingName);
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] plaintext = "Hello OAEP!"u8.ToArray();
        byte[] ciphertext = managed.Encrypt(plaintext, padding);
        byte[] decrypted = managed.Decrypt(ciphertext, padding);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    [Test]
    public void OaepManagedEncryptBclDecrypt()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] plaintext = "OAEP cross-validation"u8.ToArray();
        byte[] ciphertext = managed.Encrypt(plaintext, RSAEncryptionPadding.OaepSHA256);
        byte[] decrypted = bclRsa.Decrypt(ciphertext, RSAEncryptionPadding.OaepSHA256);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    [Test]
    public void OaepBclEncryptManagedDecrypt()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);

        byte[] plaintext = "BCL OAEP to managed"u8.ToArray();
        byte[] ciphertext = bclRsa.Encrypt(plaintext, RSAEncryptionPadding.OaepSHA256);
        byte[] decrypted = managed.Decrypt(ciphertext, RSAEncryptionPadding.OaepSHA256);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    [Test]
    public void Sha224IsForVerificationOnly([Values("Pkcs1", "Pss")] string paddingName)
    {
        var sha224 = new HashAlgorithmName("SHA224");
        RSASignaturePadding padding = paddingName == "Pss" ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1;
        var oaep = RSAEncryptionPadding.CreateOaep(sha224);
        byte[] data = [1, 2, 3];
        using var key = new Managed.RSAKey(RSATestKey.Create());
        using Managed.RSAKeyParameters publicKey = key.ExportKey(includePrivateParameters: false);
        byte[] hash = Managed.CryptoHelper.HashData(sha224, data);
        byte[] signature = paddingName == "Pss" ? key.SignPss(hash, "SHA224") : key.SignPkcs1(hash, "SHA224");

        using var managed = Managed.RSA.Create();
        Assert.Throws<CryptographicException>(() => managed.SignData(data, sha224, padding));
        Assert.Throws<CryptographicException>(() => managed.SignHash(hash, sha224, padding));
        Assert.Throws<CryptographicException>(() => managed.Encrypt(data, oaep));
        Assert.Throws<CryptographicException>(() => managed.Decrypt(new byte[256], oaep));

        managed.ImportParameters(new RSAParameters { Modulus = publicKey.Modulus, Exponent = publicKey.PublicExponent });
        Assert.That(managed.VerifyData(data, signature, sha224, padding), Is.True);
        data[0] ^= 1;
        Assert.That(managed.VerifyData(data, signature, sha224, padding), Is.False);
    }

#if NET8_0_OR_GREATER
    [Test]
    public void Sha3InteroperatesWithThePlatform([Values("SHA3-256", "SHA3-384", "SHA3-512")] string hashName)
    {
        if (!SHA3_256.IsSupported) Assert.Ignore("The platform has no SHA-3.");

        var hashAlgorithm = new HashAlgorithmName(hashName);
        var oaep = RSAEncryptionPadding.CreateOaep(hashAlgorithm);
        byte[] data = [1, 2, 3];
        using var platform = RSA.Create(2048);
        using var managed = Managed.RSA.Create();
        managed.ImportParameters(platform.ExportParameters(true));

        foreach (RSASignaturePadding padding in new[] { RSASignaturePadding.Pkcs1, RSASignaturePadding.Pss })
        {
            Assert.That(platform.VerifyData(data, managed.SignData(data, hashAlgorithm, padding), hashAlgorithm, padding), Is.True);
            Assert.That(managed.VerifyData(data, platform.SignData(data, hashAlgorithm, padding), hashAlgorithm, padding), Is.True);
        }

        Assert.That(platform.Decrypt(managed.Encrypt(data, oaep), oaep), Is.EqualTo(data));
        Assert.That(managed.Decrypt(platform.Encrypt(data, oaep), oaep), Is.EqualTo(data));
    }
#endif

    [Test]
    public void ExportImportRoundTrip()
    {
        using var bclRsa = RSA.Create(2048);
        var original = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(original);
        var exported = managed.ExportParameters(true);

        Assert.That(exported.Modulus, Is.EqualTo(original.Modulus));
        Assert.That(exported.Exponent, Is.EqualTo(original.Exponent));
        Assert.That(exported.D, Is.EqualTo(original.D));
        Assert.That(exported.P, Is.EqualTo(original.P));
        Assert.That(exported.Q, Is.EqualTo(original.Q));
        Assert.That(exported.DP, Is.EqualTo(original.DP));
        Assert.That(exported.DQ, Is.EqualTo(original.DQ));
        Assert.That(exported.InverseQ, Is.EqualTo(original.InverseQ));
    }

    [Test]
    public void PublicOnlyExportOmitsPrivate()
    {
        using var bclRsa = RSA.Create(2048);
        var p = bclRsa.ExportParameters(true);

        using var managed = Managed.RSA.Create();
        managed.ImportParameters(p);
        var pubOnly = managed.ExportParameters(false);

        Assert.That(pubOnly.Modulus, Is.Not.Null);
        Assert.That(pubOnly.Exponent, Is.Not.Null);
        Assert.That(pubOnly.D, Is.Null);
        Assert.That(pubOnly.P, Is.Null);
    }

    [Test]
    public void PublicKeyCannotExportPrivateParameters()
    {
        using var platform = RSA.Create(2048);
        using var managed = Managed.RSA.Create();
        managed.ImportParameters(platform.ExportParameters(false));

        Assert.Throws<CryptographicException>(() => managed.ExportParameters(true));
#if NET8_0_OR_GREATER
        Assert.Throws<CryptographicException>(() => managed.ExportPkcs8PrivateKey());
#endif
    }

#if NET8_0_OR_GREATER
    [Test]
    public void KeyFormatsInteroperateWithThePlatform()
    {
        using var platform = RSA.Create(2048);
        using var managed = Managed.RSA.Create();

        managed.ImportPkcs8PrivateKey(platform.ExportPkcs8PrivateKey(), out _);
        Assert.That(managed.ExportPkcs8PrivateKey(), Is.EqualTo(platform.ExportPkcs8PrivateKey()));
        Assert.That(managed.ExportSubjectPublicKeyInfo(), Is.EqualTo(platform.ExportSubjectPublicKeyInfo()));
    }
#endif

    [TestCase(1024)]
    [TestCase(2112)]
    [TestCase(3072)]
    public void KeyIsGeneratedOnFirstUse(int keySize)
    {
        using var managed = Managed.RSA.Create(keySize);
        byte[] data = [1, 2, 3];

        byte[] signature = managed.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var platform = RSA.Create(managed.ExportParameters(false));

        Assert.That(platform.KeySize, Is.EqualTo(keySize));
        Assert.That(platform.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), Is.True);
    }

    [Test]
    public void ChangingKeySizeDiscardsKey()
    {
        using var managed = Managed.RSA.Create();
        byte[] first = managed.ExportParameters(false).Modulus!;

        managed.KeySize = 2048;
        Assert.That(managed.ExportParameters(false).Modulus, Is.EqualTo(first));

        managed.KeySize = 3072;
        Assert.That(managed.ExportParameters(false).Modulus, Has.Length.EqualTo(384));
    }

    [TestCase(512)]
    [TestCase(1032)]
    [TestCase(16448)]
    public void UnsupportedKeySizeThrows(int keySize)
    {
        Assert.Throws<CryptographicException>(() => Managed.RSA.Create(keySize));
    }

    [Test]
    public void DisposeDoesNotEraseImportedParameters()
    {
        using var platform = RSA.Create(2048);
        RSAParameters parameters = platform.ExportParameters(true);
        byte[] expected = (byte[])parameters.P!.Clone();

        var managed = Managed.RSA.Create();
        managed.ImportParameters(parameters);
        managed.Dispose();

        Assert.That(parameters.P, Is.EqualTo(expected));
        Assert.Throws<ObjectDisposedException>(() => managed.ExportParameters(false));
    }

    private static byte[] ComputeHash(byte[] data, HashAlgorithmName hashAlgorithm)
    {
        using var hasher = IncrementalHash.CreateHash(hashAlgorithm);
        hasher.AppendData(data);
        return hasher.GetHashAndReset();
    }

    private static RSAEncryptionPadding GetPadding(string name)
    {
        return name switch {
            "OaepSHA1" => RSAEncryptionPadding.OaepSHA1,
            "OaepSHA256" => RSAEncryptionPadding.OaepSHA256,
            "OaepSHA384" => RSAEncryptionPadding.OaepSHA384,
            "OaepSHA512" => RSAEncryptionPadding.OaepSHA512,
            _ => throw new ArgumentException($"Unknown padding: {name}")
        };
    }
}

#endif

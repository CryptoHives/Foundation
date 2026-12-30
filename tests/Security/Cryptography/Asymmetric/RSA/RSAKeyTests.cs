// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.RSA;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Encodings;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Signers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class RSAKeyTests
{
    // With 2049 bits the PSS encoding is one byte shorter than the modulus, and the primes differ in limb count.
    private static readonly int[] _keySizes = [1024, 2048, 2049, 3072];

    private static readonly string[] _hashNames = ["SHA1", "SHA224", "SHA256", "SHA384", "SHA512", "SHA3-256", "SHA3-384", "SHA3-512"];

    private static readonly byte[] _message = [1, 2, 3, 4, 5];

    // PSS and OAEP need room for two hashes and two bytes.
    private static IEnumerable<(int Bits, string HashName)> PaddedHashes =>
        from bits in _keySizes from hashName in _hashNames where bits / 8 >= (2 * Hash(hashName).Length) + 2 select (bits, hashName);

    [Test]
    public void Pkcs1SignatureMatchesBouncyCastle(
        [ValueSource(nameof(_keySizes))] int bits, [ValueSource(nameof(_hashNames))] string hashName)
    {
        using var rsa = new RSAKey(RSATestKey.Create(bits));
        var signer = new RsaDigestSigner(CreateDigest(hashName));
        signer.Init(true, RSATestKey.Pair(bits).Private);
        signer.BlockUpdate(_message, 0, _message.Length);
        byte[] expected = signer.GenerateSignature();
        byte[] hash = Hash(hashName);

        Assert.That(rsa.SignPkcs1(hash, hashName), Is.EqualTo(expected));
        Assert.That(rsa.VerifyPkcs1(hash, expected, hashName), Is.True);
    }

    [Test]
    public void PssSignaturesInteroperateWithBouncyCastle(
        [ValueSource(nameof(PaddedHashes))] (int Bits, string HashName) key, [Values(-1, 0, 11)] int saltLength)
    {
        (int bits, string hashName) = key;
        using var rsa = new RSAKey(RSATestKey.Create(bits));
        byte[] hash = Hash(hashName);
        IDigest digest = CreateDigest(hashName);
        var signer = new PssSigner(new RsaEngine(), digest, saltLength < 0 ? digest.GetDigestSize() : saltLength);

        signer.Init(true, RSATestKey.Pair(bits).Private);
        signer.BlockUpdate(_message, 0, _message.Length);
        Assert.That(rsa.VerifyPss(hash, signer.GenerateSignature(), hashName, saltLength), Is.True);

        byte[] signature = rsa.SignPss(hash, hashName, saltLength);
        signer.Init(false, RSATestKey.Pair(bits).Public);
        signer.BlockUpdate(_message, 0, _message.Length);
        Assert.That(signer.VerifySignature(signature), Is.True);
        Assert.That(rsa.VerifyPss(hash, signature, hashName, saltLength + 2), Is.False);
    }

    [Test]
    public void OaepInteroperatesWithBouncyCastle(
        [ValueSource(nameof(PaddedHashes))] (int Bits, string HashName) key, [Values] bool longest)
    {
        (int bits, string hashName) = key;
        using var rsa = new RSAKey(RSATestKey.Create(bits));
        var engine = new OaepEncoding(new RsaBlindedEngine(), CreateDigest(hashName));
        byte[] plaintext = longest ? CreatePlaintext(((bits + 7) / 8) - (2 * Hash(hashName).Length) - 2) : [];

        engine.Init(false, RSATestKey.Pair(bits).Private);
        byte[] ciphertext = rsa.EncryptOaep(plaintext, hashName);
        Assert.That(engine.ProcessBlock(ciphertext, 0, ciphertext.Length), Is.EqualTo(plaintext));

        engine.Init(true, RSATestKey.Pair(bits).Public);
        Assert.That(rsa.DecryptOaep(engine.ProcessBlock(plaintext, 0, plaintext.Length), hashName), Is.EqualTo(plaintext));
        Assert.Throws<CryptographicException>(() => rsa.EncryptOaep(new byte[bits / 8], hashName));
    }

    [Test]
    public void Pkcs1EncryptionInteroperatesWithBouncyCastle([ValueSource(nameof(_keySizes))] int bits, [Values] bool longest)
    {
        using var rsa = new RSAKey(RSATestKey.Create(bits));
        var engine = new Pkcs1Encoding(new RsaBlindedEngine());
        int maximum = ((bits + 7) / 8) - 11;
        byte[] plaintext = CreatePlaintext(longest ? maximum : 1);

        engine.Init(false, RSATestKey.Pair(bits).Private);
        byte[] ciphertext = rsa.EncryptPkcs1(plaintext);
        Assert.That(engine.ProcessBlock(ciphertext, 0, ciphertext.Length), Is.EqualTo(plaintext));

        engine.Init(true, RSATestKey.Pair(bits).Public);
        Assert.That(rsa.DecryptPkcs1(engine.ProcessBlock(plaintext, 0, plaintext.Length)), Is.EqualTo(plaintext));
        Assert.Throws<CryptographicException>(() => rsa.EncryptPkcs1(new byte[maximum + 1]));
    }

    [Test]
    public void OaepWithAnotherHashOrChangedCiphertextThrows()
    {
        using var rsa = new RSAKey(RSATestKey.Create());
        byte[] ciphertext = rsa.EncryptOaep(_message, "SHA256");

        Assert.Throws<CryptographicException>(() => rsa.DecryptOaep(ciphertext, "SHA1"));
        ciphertext[^1] ^= 1;
        Assert.Throws<CryptographicException>(() => rsa.DecryptOaep(ciphertext, "SHA256"));
    }

    [Test]
    public void CiphertextNotBelowTheModulusThrows()
    {
        using var rsa = new RSAKey(RSATestKey.Create());
        byte[] ciphertext = RSATestKey.Values()[0];

        Assert.Throws<CryptographicException>(() => rsa.DecryptPkcs1(ciphertext));
        Assert.Throws<CryptographicException>(() => rsa.DecryptOaep(ciphertext, "SHA256"));
    }

    [TestCase(1)]
    [TestCase(5)]
    [TestCase(-1)]
    public void SignatureOfWrongLengthIsRejected(int extraBytes)
    {
        using var rsa = new RSAKey(RSATestKey.Create());
        byte[] hash = Hash("SHA256");
        byte[] pkcs1 = rsa.SignPkcs1(hash, "SHA256");
        byte[] pss = rsa.SignPss(hash, "SHA256");
        Array.Resize(ref pkcs1, pkcs1.Length + extraBytes);
        Array.Resize(ref pss, pss.Length + extraBytes);

        Assert.That(rsa.VerifyPkcs1(hash, pkcs1, "SHA256"), Is.False);
        Assert.That(rsa.VerifyPss(hash, pss, "SHA256"), Is.False);
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void CiphertextOfWrongLengthIsRejected(int extraBytes)
    {
        using var rsa = new RSAKey(RSATestKey.Create());
        byte[] pkcs1 = rsa.EncryptPkcs1(_message);
        byte[] oaep = rsa.EncryptOaep(_message, "SHA256");
        Array.Resize(ref pkcs1, pkcs1.Length + extraBytes);
        Array.Resize(ref oaep, oaep.Length + extraBytes);

        Assert.Throws<CryptographicException>(() => rsa.DecryptPkcs1(pkcs1));
        Assert.Throws<CryptographicException>(() => rsa.DecryptOaep(oaep, "SHA256"));
    }

    [TestCase(0)]
    [TestCase(31)]
    [TestCase(33)]
    [TestCase(64)]
    public void HashOfWrongLengthIsRejected(int length)
    {
        using var rsa = new RSAKey(RSATestKey.Create());
        byte[] hash = new byte[length];
        byte[] signature = new byte[256];

        Assert.Throws<CryptographicException>(() => rsa.SignPkcs1(hash, "SHA256"));
        Assert.Throws<CryptographicException>(() => rsa.SignPss(hash, "SHA256"));
        Assert.That(rsa.VerifyPkcs1(hash, signature, "SHA256"), Is.False);
        Assert.That(rsa.VerifyPss(hash, signature, "SHA256"), Is.False);
    }

    /// <summary>RFC 8017 §7.2.2 needs at least eight non-zero padding octets.</summary>
    [TestCase(2, false)]
    [TestCase(5, false)]
    [TestCase(9, false)]
    [TestCase(10, true)]
    public void Pkcs1PaddingNeedsEightNonZeroOctets(int zeroIndex, bool valid)
    {
        using RSAKeyParameters key = RSATestKey.Create();
        byte[] encoded = new byte[key.Modulus.Length];
        encoded.AsSpan().Fill(0xFF);
        encoded[0] = 0x00;
        encoded[1] = 0x02;
        encoded[zeroIndex] = 0x00;
        encoded[100] = 0x00;
        byte[] ciphertext = RSACore.PublicOp(encoded, key);

        if (valid)
        {
            Assert.That(RSAPkcs1.Decrypt(ciphertext, key), Is.EqualTo(encoded.AsSpan(zeroIndex + 1).ToArray()));
        }
        else
        {
            Assert.Throws<CryptographicException>(() => RSAPkcs1.Decrypt(ciphertext, key));
        }
    }

    [Test]
    public void ExportedKeyOutlivesTheCipher()
    {
        var rsa = new RSAKey(RSATestKey.Create());
        using RSAKeyParameters exported = rsa.ExportKey(includePrivateParameters: true);
        rsa.Dispose();

        Assert.That(exported.P, Is.EqualTo(RSATestKey.Values()[3]));
        Assert.Throws<CryptographicException>(() => rsa.ExportKey(includePrivateParameters: false));
    }

    [Test]
    public void ImportErasesThePreviousKey()
    {
        RSAKeyParameters first = RSATestKey.Create();
        using var rsa = new RSAKey(first);

        rsa.ImportKey(first);
        Assert.That(first.P, Is.EqualTo(RSATestKey.Values()[3]));

        rsa.ImportKey(RSATestKey.Create(1024));
        Assert.That(first.P, Is.All.Zero);
        Assert.That(rsa.KeySizeBits, Is.EqualTo(1024));
    }

    [Test]
    public void PublicKeyCannotSignDecryptOrExportPrivateParameters()
    {
        using RSAKeyParameters key = RSATestKey.Create();
        using var rsa = new RSAKey(key.ToPublicKey());

        Assert.That(rsa.HasPrivateKey, Is.False);
        Assert.Throws<CryptographicException>(() => rsa.SignPkcs1(Hash("SHA256"), "SHA256"));
        Assert.Throws<CryptographicException>(() => rsa.DecryptOaep(new byte[256], "SHA256"));
        Assert.Throws<CryptographicException>(() => rsa.ExportKey(includePrivateParameters: true));
    }

    [Test]
    public void KeyParametersOfUnsupportedSizeThrow()
    {
        byte[] exponent = [1, 0, 1];
        byte[] largest = [.. Enumerable.Repeat((byte)0xFF, 2048)];

        Assert.Throws<CryptographicException>(() => new RSAKeyParameters([], exponent));
        Assert.Throws<CryptographicException>(() => new RSAKeyParameters(new byte[2049], exponent));
        Assert.Throws<CryptographicException>(() => new RSAKeyParameters(new byte[128], new byte[129]));

        using var rsa = new RSAKey(new RSAKeyParameters(largest, exponent));
        Assert.That(rsa.KeySizeBits, Is.EqualTo(16384));
        Assert.That(rsa.VerifyPkcs1(Hash("SHA256"), new byte[2048], "SHA256"), Is.False);
    }

    private static byte[] CreatePlaintext(int length) => [.. Enumerable.Range(1, length).Select(i => (byte)(i % 251))];

    private static byte[] Hash(string hashName) => CryptoHelper.HashData(new HashAlgorithmName(hashName), _message);

    private static IDigest CreateDigest(string hashName) => hashName switch {
        "SHA1" => new Sha1Digest(),
        "SHA224" => new Sha224Digest(),
        "SHA256" => new Sha256Digest(),
        "SHA384" => new Sha384Digest(),
        "SHA512" => new Sha512Digest(),
        "SHA3-256" or "SHA3-384" or "SHA3-512" => new Sha3Digest(Hash(hashName).Length * 8),
        _ => throw new ArgumentException("Unknown hash.", nameof(hashName))
    };
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Cipher.Kalyna;

using CryptoHives.Foundation.Security.Cryptography.Cipher;
using NUnit.Framework;
using System;

/// <summary>
/// Tests for Kalyna cipher (DSTU 7624:2014) using DSTU test vectors
/// and BouncyCastle (Dstu7624Engine) cross-validation.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class KalynaTests
{
    // ========================================================================
    // DSTU 7624:2014 examples
    // ========================================================================

    /// <summary>
    /// DSTU 7624:2014 encryption examples. Key, IV and plaintext are the bytes 00, 01, 02 and so on.
    /// </summary>
    /// <param name="mode">The cipher mode.</param>
    /// <param name="blockSize">The block size in bits.</param>
    /// <param name="keySize">The key size in bits.</param>
    /// <param name="length">The length of the plaintext in bytes.</param>
    /// <param name="expectedHex">The ciphertext.</param>
    [TestCase(CipherMode.ECB, 128, 128, 16,
        "81bf1c7d779bac20e1c9ea39b4d2ad06")]
    [TestCase(CipherMode.ECB, 128, 256, 16,
        "58ec3e091000158a1148f7166f334f14")]
    [TestCase(CipherMode.ECB, 256, 256, 32,
        "f66e3d570ec92135aedae323dcbd2a8ca03963ec206a0d5a88385c24617fd92c")]
    [TestCase(CipherMode.ECB, 256, 512, 32,
        "606990e9e6b7b67a4bd6d893d72268b78e02c83c3cd7e102fd2e74a8fdfe5dd9")]
    [TestCase(CipherMode.CBC, 128, 128, 48,
        "a73625d7be994e85469a9faabcedaab6dbc5f65dd77bb35e06bd7d1d8eafc8624d6cb31ce189c82b8979f2936de9bf14")]
    [TestCase(CipherMode.CBC, 256, 256, 96,
        "9cdfdaa75929e7c2a5cfc1bf16b42c5ae3886d0258e8c577dc01daf62d185fb999b9867736b87110f5f1bc7481912c59" +
        "3f48ff79e2afdfab9f704a277ec3e557b1b0a9f223dae6ed5af591c4f2d6fb22e48334f5e9b96b1a2ea5200f30a406ce")]
    [TestCase(CipherMode.CBC, 256, 512, 96,
        "b8a2474578c2febf3f94703587bd5fdc3f4a4d2f43575b6144a1e1031fb3d1452b7fd52f5e3411461dac506869ff8d2f" +
        "aef4fee60379ae00b33aa3eaf911645af8091cd8a45d141d1fb150e5a01c1f26ff3dbd26ac4225ec7577b2ce57a5b0ff")]
    [TestCase(CipherMode.CFB, 128, 128, 48,
        "a19e3e5e53be8a07c9e0c01298ff83291f8ee6212110be3fa5c72c88a082520b265570fe28680719d9b4465e169bc37a")]
    [TestCase(CipherMode.OFB, 128, 128, 48,
        "a19e3e5e53be8a07c9e0c01298ff832953205c661bd85a51f3a94113bc785cab634b36e89a8fdd16a12e4467f5cc5a26")]
    [TestCase(CipherMode.OFB, 256, 256, 81,
        "b62f7f144a8c6772e693a96890f064c3f06831bf743f5b0dd061067f3d22877331aa6a99d939f05b7550e9402bd1615c" +
        "c7b2d4a167e83ec0d8a894f92c72e176f3880b61c311d69ce1210c59184e818e19")]
    [TestCase(CipherMode.OFB, 256, 512, 81,
        "0008f28a82d2d01d23bfb2f8bb4f06d8fe73ba4f48a2977585570ed3818323a668883c9dcff610cc7e3ea5c025fbbc5c" +
        "a6520f8f11ca35ceb9b07031e6dbfabe39001e9a3cc0a24bbc565939592b4dedbd")]
    public void Dstu7624Encrypt(CipherMode mode, int blockSize, int keySize, int length, string expectedHex)
    {
        int keyLength = keySize / 8;
        int ivLength = mode == CipherMode.ECB ? 0 : blockSize / 8;
        byte[] plaintext = CountUp(keyLength + ivLength, length);
        byte[] ciphertext = FromHex(expectedHex);

        using SymmetricCipher kalyna = CreateKalyna(mode, blockSize, CountUp(0, keyLength), CountUp(keyLength, ivLength));

        Assert.That(kalyna.Encrypt(plaintext), Is.EqualTo(ciphertext));
        Assert.That(kalyna.Decrypt(ciphertext), Is.EqualTo(plaintext));
    }

    /// <summary>
    /// DSTU 7624:2014 decryption examples. Key, IV and ciphertext have the bytes of whole blocks in descending order.
    /// </summary>
    /// <param name="mode">The cipher mode.</param>
    /// <param name="blockSize">The block size in bits.</param>
    /// <param name="keySize">The key size in bits.</param>
    /// <param name="length">The length of the ciphertext in bytes.</param>
    /// <param name="expectedHex">The plaintext.</param>
    [TestCase(CipherMode.ECB, 128, 128, 16,
        "7291ef2b470cc7846f09c2303973dad7")]
    [TestCase(CipherMode.ECB, 128, 256, 16,
        "f36db456cefddfe1b45b5f7030cad996")]
    [TestCase(CipherMode.ECB, 256, 256, 32,
        "7fc5237896674e8603c1e9b03f8b4ba3ab5b7c592c3fc3d361edd12586b20fe3")]
    [TestCase(CipherMode.ECB, 256, 512, 32,
        "18317a2767dad482bccd07b9a1788d075e7098189e5f84972d0b916d79ba6ae0")]
    [TestCase(CipherMode.CBC, 128, 128, 48,
        "88f2f048ba696170e3818915e0dbc0afa6f141febc2f817138da4aab2dbf9ce490a488c9c82ac83fb0a6c0eeb64cfd22")]
    [TestCase(CipherMode.CBC, 128, 256, 48,
        "bc8f026fc603ece05c24fde87542730999b381870882ac0535d4368c4babd81b884e96e853ee7e055262d9d204fbe212")]
    [TestCase(CipherMode.CBC, 256, 512, 96,
        "c69a59e10d00f087319b62288a57417c074ead07c732a87055f0a5ad2bb288105705c45e091a9a6726e9672dc7d8c76f" +
        "c45c782bcfef7c39d94deb84b17035bc8651255a0d34373451b6e1a2c827db97566c9ff5506c5579f982a0efc5ba7c28")]
    [TestCase(CipherMode.OFB, 128, 128, 48,
        "649a1eaae160af20f5b3ef2f58d66c1178b82e00d26f30689c8ec22e8e86e9cbb0bd4ffee39eb13c2311276a906dd636")]
    [TestCase(CipherMode.OFB, 128, 256, 41,
        "1a66cfbfec00c6d52e39923e858dd64b214ab787798d3d5059a6b498ad66b34eac48c4074bec0d98c6")]
    [TestCase(CipherMode.OFB, 256, 256, 81,
        "7758a939dd6bd00caf9153e5a5d5a66129105ca1ea54a97c06fa4a40960a068f55e34f9339a14436216948f92fa2fb52" +
        "86d3ab1e81543fc0018a0c4e8c493475f4d35dcfb0a7a5377f6669b857cdc978e4")]
    [TestCase(CipherMode.OFB, 256, 512, 81,
        "98e122708fdabb1b1a5765c396dc79d7573221ec486addabd1770b147a6dd00b5fbc4f1ec68c59775b7aaa4d43c4cce4" +
        "f396d982df64d30b03ef6c3b997ba0ed940bbc590bd30d64b5ae207147d71086b5")]
    public void Dstu7624Decrypt(CipherMode mode, int blockSize, int keySize, int length, string expectedHex)
    {
        int keyLength = keySize / 8;
        int blockLength = blockSize / 8;
        int ivLength = mode == CipherMode.ECB ? 0 : blockLength;
        int wholeBlocks = (length + blockLength - 1) / blockLength * blockLength;
        byte[] ciphertext = CountDown(keyLength + ivLength, wholeBlocks).AsSpan(0, length).ToArray();
        byte[] plaintext = FromHex(expectedHex);

        using SymmetricCipher kalyna = CreateKalyna(mode, blockSize, CountDown(0, keyLength), CountDown(keyLength, ivLength));

        Assert.That(kalyna.Decrypt(ciphertext), Is.EqualTo(plaintext));
        Assert.That(kalyna.Encrypt(plaintext), Is.EqualTo(ciphertext));
    }

    // ========================================================================
    // Kalyna-128/128 (10 rounds)
    // ========================================================================

    /// <summary>
    /// Verifies Kalyna-128 ECB round-trip.
    /// </summary>
    [Test]
    public void RoundTripEcb128()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f");
        byte[] plaintext = FromHex("101112131415161718191a1b1c1d1e1f");

        using var enc = Kalyna128.Create();
        enc.Mode = CipherMode.ECB;
        enc.Padding = PaddingMode.None;
        enc.Key = key;
        enc.IV = new byte[16];
        byte[] ciphertext = enc.Encrypt(plaintext);

        using var dec = Kalyna128.Create();
        dec.Mode = CipherMode.ECB;
        dec.Padding = PaddingMode.None;
        dec.Key = key;
        dec.IV = new byte[16];
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    // ========================================================================
    // Kalyna-128/256 (14 rounds)
    // ========================================================================

    /// <summary>
    /// Verifies Kalyna-256 ECB round-trip with 256-bit key.
    /// </summary>
    [Test]
    public void RoundTripEcb256()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f");
        byte[] plaintext = FromHex("202122232425262728292a2b2c2d2e2f");

        using var enc = Kalyna256.Create();
        enc.Mode = CipherMode.ECB;
        enc.Padding = PaddingMode.None;
        enc.Key = key;
        enc.IV = new byte[16];
        byte[] ciphertext = enc.Encrypt(plaintext);

        using var dec = Kalyna256.Create();
        dec.Mode = CipherMode.ECB;
        dec.Padding = PaddingMode.None;
        dec.Key = key;
        dec.IV = new byte[16];
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    // ========================================================================
    // Kalyna-512/256 (18 rounds)
    // ========================================================================

    /// <summary>
    /// Verifies Kalyna-512 ECB round-trip with a 512-bit key.
    /// </summary>
    [Test]
    public void RoundTripEcb512()
    {
        byte[] key = FromHex(
            "000102030405060708090a0b0c0d0e0f" +
            "101112131415161718191a1b1c1d1e1f" +
            "202122232425262728292a2b2c2d2e2f" +
            "303132333435363738393a3b3c3d3e3f");
        byte[] plaintext = FromHex("404142434445464748494a4b4c4d4e4f505152535455565758595a5b5c5d5e5f");

        using var enc = Kalyna512.Create();
        enc.Mode = CipherMode.ECB;
        enc.Padding = PaddingMode.None;
        enc.Key = key;
        enc.IV = new byte[32];
        byte[] ciphertext = enc.Encrypt(plaintext);

        using var dec = Kalyna512.Create();
        dec.Mode = CipherMode.ECB;
        dec.Padding = PaddingMode.None;
        dec.Key = key;
        dec.IV = new byte[32];
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    /// <summary>
    /// Verifies Kalyna-512 CBC round-trip with PKCS7 padding.
    /// </summary>
    [Test]
    public void RoundTripCbc512()
    {
        byte[] key = FromHex(
            "000102030405060708090a0b0c0d0e0f" +
            "101112131415161718191a1b1c1d1e1f" +
            "202122232425262728292a2b2c2d2e2f" +
            "303132333435363738393a3b3c3d3e3f");
        byte[] iv = FromHex("00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff");
        byte[] plaintext = FromHex(
            "0123456789abcdeffedcba98765432100011223344556677fedcba9876543210" +
            "8899aabbccddeeff0011223344556677");

        using var enc = Kalyna512.Create();
        enc.Mode = CipherMode.CBC;
        enc.Padding = PaddingMode.PKCS7;
        enc.Key = key;
        enc.IV = iv;
        byte[] ciphertext = enc.Encrypt(plaintext);

        using var dec = Kalyna512.Create();
        dec.Mode = CipherMode.CBC;
        dec.Padding = PaddingMode.PKCS7;
        dec.Key = key;
        dec.IV = iv;
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    /// <summary>
    /// PKCS#7 padding must be rejected regardless of which byte in the pad is corrupted -
    /// covers the constant-time padding check in the shared <c>BlockCipherTransform</c> base
    /// at Kalyna-512's 32-byte block size (the other covering test, in Sm4Tests, only
    /// exercises the common 16-byte block size). Uses a full block of plaintext so PKCS#7
    /// adds a full 32-byte padding block; flipping a byte of the first ciphertext block
    /// corrupts exactly the corresponding byte of the decrypted padding block via CBC's
    /// XOR chaining, without touching the rest.
    /// </summary>
    [Test]
    [TestCase(0, Description = "First byte of the pad block corrupted")]
    [TestCase(16, Description = "Middle byte of the pad block corrupted")]
    [TestCase(31, Description = "Pad-length byte itself corrupted")]
    public void Kalyna512CbcCorruptedPadding_AnyPosition_Throws(int corruptIndexInPadBlock)
    {
        byte[] key = FromHex(
            "000102030405060708090a0b0c0d0e0f" +
            "101112131415161718191a1b1c1d1e1f" +
            "202122232425262728292a2b2c2d2e2f" +
            "303132333435363738393a3b3c3d3e3f");
        byte[] iv = FromHex("00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff");
        byte[] plaintext = new byte[32]; // exactly one block -> PKCS7 adds a full padding block

        using var enc = Kalyna512.Create();
        enc.Mode = CipherMode.CBC;
        enc.Padding = PaddingMode.PKCS7;
        enc.Key = key;
        enc.IV = iv;
        byte[] ciphertext = enc.Encrypt(plaintext);
        Assert.That(ciphertext, Has.Length.EqualTo(64), "Expected two ciphertext blocks (data + full pad block).");

        ciphertext[corruptIndexInPadBlock] ^= 0xFF;

        using var dec = Kalyna512.Create();
        dec.Mode = CipherMode.CBC;
        dec.Padding = PaddingMode.PKCS7;
        dec.Key = key;
        dec.IV = iv;

        Assert.Throws<System.Security.Cryptography.CryptographicException>(() => dec.Decrypt(ciphertext));
    }

    // ========================================================================
    // CBC and CTR round-trips
    // ========================================================================

    /// <summary>
    /// Verifies Kalyna-128 CBC round-trip with PKCS7 padding.
    /// </summary>
    [Test]
    public void RoundTripCbc128()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f");
        byte[] iv = FromHex("00112233445566778899aabbccddeeff");
        byte[] plaintext = FromHex(
            "0123456789abcdeffedcba98765432100011223344556677fedcba9876543210");

        using var enc = Kalyna128.Create();
        enc.Mode = CipherMode.CBC;
        enc.Padding = PaddingMode.PKCS7;
        enc.Key = key;
        enc.IV = iv;
        byte[] ciphertext = enc.Encrypt(plaintext);

        using var dec = Kalyna128.Create();
        dec.Mode = CipherMode.CBC;
        dec.Padding = PaddingMode.PKCS7;
        dec.Key = key;
        dec.IV = iv;
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    /// <summary>
    /// Verifies Kalyna-128 CTR round-trip with non-block-aligned data.
    /// </summary>
    [Test]
    public void RoundTripCtr128()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f");
        byte[] nonce = FromHex("fedcba98765432100123456789abcdef");
        byte[] plaintext = FromHex("0102030405060708090a0b0c0d0e0f101112131415");

        using var enc = Kalyna128.Create();
        enc.Mode = CipherMode.CTR;
        enc.Padding = PaddingMode.None;
        enc.Key = key;
        enc.IV = nonce;
        byte[] ciphertext = enc.Encrypt(plaintext);

        using var dec = Kalyna128.Create();
        dec.Mode = CipherMode.CTR;
        dec.Padding = PaddingMode.None;
        dec.Key = key;
        dec.IV = nonce;
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    // ========================================================================
    // BouncyCastle cross-validation
    // ========================================================================

    /// <summary>
    /// Cross-validates Kalyna-128/128 ECB with BouncyCastle Dstu7624Engine.
    /// </summary>
    [Test]
    public void CrossValidateWithBouncyCastle128()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f");
        byte[] plaintext = FromHex("101112131415161718191a1b1c1d1e1f");

        using var kalyna = Kalyna128.Create();
        kalyna.Mode = CipherMode.ECB;
        kalyna.Padding = PaddingMode.None;
        kalyna.Key = key;
        kalyna.IV = new byte[16];
        byte[] managed = kalyna.Encrypt(plaintext);

        var bcEngine = new Org.BouncyCastle.Crypto.Engines.Dstu7624Engine(128);
        bcEngine.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        byte[] bcOutput = new byte[16];
        bcEngine.ProcessBlock(plaintext, 0, bcOutput, 0);

        Assert.That(managed, Is.EqualTo(bcOutput), "Kalyna-128 output mismatch with BouncyCastle");
    }

    /// <summary>
    /// Cross-validates Kalyna-128/128 ECB decryption with BouncyCastle Dstu7624Engine.
    /// </summary>
    [Test]
    public void CrossValidateDecryptWithBouncyCastle128()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f");
        byte[] plaintext = FromHex("101112131415161718191a1b1c1d1e1f");

        // Use BC to encrypt
        var bcEnc = new Org.BouncyCastle.Crypto.Engines.Dstu7624Engine(128);
        bcEnc.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        byte[] ciphertext = new byte[16];
        bcEnc.ProcessBlock(plaintext, 0, ciphertext, 0);

        // Our implementation decrypts
        using var dec = Kalyna128.Create();
        dec.Mode = CipherMode.ECB;
        dec.Padding = PaddingMode.None;
        dec.Key = key;
        dec.IV = new byte[16];
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext), "Kalyna-128 decrypt mismatch with BouncyCastle");
    }

    /// <summary>
    /// Cross-validates Kalyna-128/256 ECB with BouncyCastle Dstu7624Engine.
    /// </summary>
    [Test]
    public void CrossValidateWithBouncyCastle256()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f");
        byte[] plaintext = FromHex("202122232425262728292a2b2c2d2e2f");

        using var kalyna = Kalyna256.Create();
        kalyna.Mode = CipherMode.ECB;
        kalyna.Padding = PaddingMode.None;
        kalyna.Key = key;
        kalyna.IV = new byte[16];
        byte[] managed = kalyna.Encrypt(plaintext);

        var bcEngine = new Org.BouncyCastle.Crypto.Engines.Dstu7624Engine(128);
        bcEngine.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        byte[] bcOutput = new byte[16];
        bcEngine.ProcessBlock(plaintext, 0, bcOutput, 0);

        Assert.That(managed, Is.EqualTo(bcOutput), "Kalyna-256 output mismatch with BouncyCastle");
    }

    /// <summary>
    /// Cross-validates Kalyna-512 ECB with BouncyCastle Dstu7624Engine.
    /// </summary>
    [Test]
    public void CrossValidateWithBouncyCastle512()
    {
        byte[] key = FromHex(
            "000102030405060708090a0b0c0d0e0f" +
            "101112131415161718191a1b1c1d1e1f" +
            "202122232425262728292a2b2c2d2e2f" +
            "303132333435363738393a3b3c3d3e3f");
        byte[] plaintext = FromHex("404142434445464748494a4b4c4d4e4f505152535455565758595a5b5c5d5e5f");

        using var kalyna = Kalyna512.Create();
        kalyna.Mode = CipherMode.ECB;
        kalyna.Padding = PaddingMode.None;
        kalyna.Key = key;
        kalyna.IV = new byte[32];
        byte[] managed = kalyna.Encrypt(plaintext);

        var bcEngine = new Org.BouncyCastle.Crypto.Engines.Dstu7624Engine(256);
        bcEngine.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        byte[] bcOutput = new byte[32];
        bcEngine.ProcessBlock(plaintext, 0, bcOutput, 0);

        Assert.That(managed, Is.EqualTo(bcOutput), "Kalyna-512 output mismatch with BouncyCastle");
    }

    [Test]
    public void Kalyna512AcceptsEveryLegalKeySize([Values(256, 512)] int keySize)
    {
        byte[] plaintext = FromHex("404142434445464748494a4b4c4d4e4f505152535455565758595a5b5c5d5e5f");

        using var kalyna = Kalyna512.Create();
        kalyna.Mode = CipherMode.ECB;
        kalyna.Padding = PaddingMode.None;
        kalyna.IV = new byte[32];
        kalyna.KeySize = keySize;
        kalyna.GenerateKey();
        byte[] key = kalyna.Key;
        Assert.That(key, Has.Length.EqualTo(keySize / 8));

        using var imported = Kalyna512.Create();
        imported.Mode = CipherMode.ECB;
        imported.Padding = PaddingMode.None;
        imported.Key = key;
        imported.IV = new byte[32];
        Assert.That(imported.KeySize, Is.EqualTo(keySize));

        var engine = new Org.BouncyCastle.Crypto.Engines.Dstu7624Engine(256);
        engine.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        byte[] expected = new byte[32];
        engine.ProcessBlock(plaintext, 0, expected, 0);

        Assert.That(kalyna.Encrypt(plaintext), Is.EqualTo(expected));
        Assert.That(imported.Encrypt(plaintext), Is.EqualTo(expected));
        Assert.That(imported.Decrypt(expected), Is.EqualTo(plaintext));
    }

    /// <summary>
    /// Cross-validates Kalyna-128/256 ECB decryption with BouncyCastle Dstu7624Engine.
    /// </summary>
    [Test]
    public void CrossValidateDecryptWithBouncyCastle256()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f");
        byte[] plaintext = FromHex("202122232425262728292a2b2c2d2e2f");

        var bcEnc = new Org.BouncyCastle.Crypto.Engines.Dstu7624Engine(128);
        bcEnc.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        byte[] ciphertext = new byte[16];
        bcEnc.ProcessBlock(plaintext, 0, ciphertext, 0);

        using var dec = Kalyna256.Create();
        dec.Mode = CipherMode.ECB;
        dec.Padding = PaddingMode.None;
        dec.Key = key;
        dec.IV = new byte[16];
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext), "Kalyna-256 decrypt mismatch with BouncyCastle");
    }

    /// <summary>
    /// Cross-validates Kalyna-128/128 CBC encryption with BouncyCastle.
    /// </summary>
    [Test]
    public void CrossValidateCbcEncryptWithBouncyCastle128()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f");
        byte[] iv = FromHex("00112233445566778899aabbccddeeff");
        byte[] plaintext = FromHex("0123456789abcdeffedcba98765432100011223344556677fedcba9876543210");

        using var enc = Kalyna128.Create();
        enc.Mode = CipherMode.CBC;
        enc.Padding = PaddingMode.None;
        enc.Key = key;
        enc.IV = iv;
        byte[] managed = enc.Encrypt(plaintext);

        var bcCbc = new Org.BouncyCastle.Crypto.Modes.CbcBlockCipher(new Org.BouncyCastle.Crypto.Engines.Dstu7624Engine(128));
        bcCbc.Init(true, new Org.BouncyCastle.Crypto.Parameters.ParametersWithIV(
            new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key), iv));
        byte[] bcOutput = new byte[plaintext.Length];
        for (int i = 0; i < plaintext.Length / 16; i++)
            bcCbc.ProcessBlock(plaintext, i * 16, bcOutput, i * 16);

        Assert.That(managed, Is.EqualTo(bcOutput), "Kalyna-128 CBC encrypt mismatch with BouncyCastle");
    }

    /// <summary>
    /// Cross-validates Kalyna-128/128 CBC decryption with BouncyCastle.
    /// </summary>
    [Test]
    public void CrossValidateCbcDecryptWithBouncyCastle128()
    {
        byte[] key = FromHex("000102030405060708090a0b0c0d0e0f");
        byte[] iv = FromHex("00112233445566778899aabbccddeeff");
        byte[] plaintext = FromHex("0123456789abcdeffedcba98765432100011223344556677fedcba9876543210");

        // Encrypt with BC to generate ciphertext
        var bcEnc = new Org.BouncyCastle.Crypto.Modes.CbcBlockCipher(new Org.BouncyCastle.Crypto.Engines.Dstu7624Engine(128));
        bcEnc.Init(true, new Org.BouncyCastle.Crypto.Parameters.ParametersWithIV(
            new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key), iv));
        byte[] ciphertext = new byte[plaintext.Length];
        for (int i = 0; i < plaintext.Length / 16; i++)
            bcEnc.ProcessBlock(plaintext, i * 16, ciphertext, i * 16);

        // Our implementation decrypts
        using var dec = Kalyna128.Create();
        dec.Mode = CipherMode.CBC;
        dec.Padding = PaddingMode.None;
        dec.Key = key;
        dec.IV = iv;
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext), "Kalyna-128 CBC decrypt mismatch with BouncyCastle");
    }

    /// <summary>
    /// Randomized round-trip: verifies encrypt(decrypt(x)) == x for many random keys and plaintexts.
    /// </summary>
    [Test]
    public void RandomizedRoundTrip128()
    {
        var rng = new System.Random(42);
        byte[] key = new byte[16];
        byte[] plaintext = new byte[64];
        for (int i = 0; i < 200; i++)
        {
            rng.NextBytes(key);
            rng.NextBytes(plaintext);

            using var enc = Kalyna128.Create();
            enc.Mode = CipherMode.ECB;
            enc.Padding = PaddingMode.None;
            enc.Key = key;
            enc.IV = new byte[16];
            byte[] ciphertext = enc.Encrypt(plaintext);

            using var dec = Kalyna128.Create();
            dec.Mode = CipherMode.ECB;
            dec.Padding = PaddingMode.None;
            dec.Key = key;
            dec.IV = new byte[16];
            byte[] decrypted = dec.Decrypt(ciphertext);

            Assert.That(decrypted, Is.EqualTo(plaintext), $"Round-trip failed at iteration {i}");
        }
    }

    // ========================================================================
    // Property tests
    // ========================================================================

    [Test]
    public void AlgorithmNameIsKalyna128()
    {
        using var kalyna = Kalyna128.Create();
        Assert.That(kalyna.AlgorithmName, Is.EqualTo("Kalyna-128"));
    }

    [Test]
    public void AlgorithmNameIsKalyna256()
    {
        using var kalyna = Kalyna256.Create();
        Assert.That(kalyna.AlgorithmName, Is.EqualTo("Kalyna-256"));
    }

    [Test]
    public void AlgorithmNameIsKalyna512()
    {
        using var kalyna = Kalyna512.Create();
        Assert.That(kalyna.AlgorithmName, Is.EqualTo("Kalyna-512"));
    }

    [Test]
    public void RejectsInvalidKeySize128()
    {
        using var kalyna = Kalyna128.Create();
        Assert.Throws<System.Security.Cryptography.CryptographicException>(
            () => kalyna.Key = new byte[24]);
    }

    [Test]
    public void RejectsInvalidKeySize512()
    {
        using var kalyna = Kalyna512.Create();
        Assert.Throws<System.Security.Cryptography.CryptographicException>(
            () => kalyna.Key = new byte[48]);
    }

    // ========================================================================
    // Helper
    // ========================================================================

    private static SymmetricCipher CreateKalyna(CipherMode mode, int blockSize, byte[] key, byte[] iv)
    {
        SymmetricCipher kalyna = blockSize == 256 ? Kalyna512.Create() : key.Length == 16 ? Kalyna128.Create() : Kalyna256.Create();
        kalyna.Mode = mode;
        kalyna.Padding = PaddingMode.None;
        kalyna.FeedbackSize = blockSize;
        kalyna.Key = key;
        kalyna.IV = iv.Length > 0 ? iv : new byte[blockSize / 8];
        return kalyna;
    }

    private static byte[] CountUp(int first, int count)
    {
        byte[] bytes = new byte[count];
        for (int i = 0; i < count; i++) bytes[i] = (byte)(first + i);
        return bytes;
    }

    private static byte[] CountDown(int last, int count)
    {
        byte[] bytes = CountUp(last, count);
        Array.Reverse(bytes);
        return bytes;
    }

    private static byte[] FromHex(string hex)
    {
        byte[] bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        }

        return bytes;
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Cipher;

using CryptoHives.Foundation.Security.Cryptography.Cipher;
using NUnit.Framework;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;
using System;

/// <summary>
/// Tests for RC2 and TripleDES, which only decrypt older key files.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class LegacyCipherTests
{
    private const string NistPlaintext = "6BC1BEE22E409F96E93D7E117393172AAE2D8A571E03AC9C9EB76FAC45AF8E51";

    [TestCase(63, "0000000000000000", "0000000000000000", "ebb773f993278eff")]
    [TestCase(64, "ffffffffffffffff", "ffffffffffffffff", "278b27e42e2f0d49")]
    [TestCase(64, "3000000000000000", "1000000000000001", "30649edf9be7d2c2")]
    [TestCase(64, "88", "0000000000000000", "61a8a244adacccf0")]
    [TestCase(64, "88bca90e90875a", "0000000000000000", "6ccf4308974c267f")]
    [TestCase(64, "88bca90e90875a7f0f79c384627bafb2", "0000000000000000", "1a807d272bbe5db1")]
    [TestCase(128, "88bca90e90875a7f0f79c384627bafb2", "0000000000000000", "2269552ab0f85ca6")]
    [TestCase(129, "88bca90e90875a7f0f79c384627bafb216f80a6f85920584c42fceb0be255daf1e", "0000000000000000", "5b78d3a43dfff1f1")]
    public void Rc2_Rfc2268Section5_Decrypt(int effectiveKeyBits, string key, string plaintext, string ciphertext)
    {
        byte[] result = new byte[8];

        Rc2Core.DecryptCbc(
            TestHelpers.FromHexString(key), effectiveKeyBits, new byte[8], TestHelpers.FromHexString(ciphertext), result);

        Assert.That(result, Is.EqualTo(TestHelpers.FromHexString(plaintext)));
    }

    [TestCase("0123456789ABCDEF23456789ABCDEF01456789ABCDEF0123", "2079C3D53AA763E193B79E2569AB5262516570481F25B50F73C0BDA85C8E0DA7")]
    [TestCase("0123456789ABCDEF23456789ABCDEF01", "7401CE1EAB6D003CAFF84BF47B36CC2154F0238F9FFECD8F6ACF118392B45581")]
    public void TripleDesCbc_NistExample_Decrypt(string key, string ciphertext)
    {
        byte[] result = new byte[32];

        TripleDesCore.DecryptCbc(
            TestHelpers.FromHexString(key), TestHelpers.FromHexString("F69F2445DF4F9B17"), TestHelpers.FromHexString(ciphertext), result);

        Assert.That(result, Is.EqualTo(TestHelpers.FromHexString(NistPlaintext)));
    }

    [Test]
    public void Rc2_DecryptsBouncyCastle([Values(5, 8, 16, 128)] int keyLength, [Values(40, 61, 128, 1024)] int effectiveKeyBits)
    {
        var random = new Random(keyLength * effectiveKeyBits);
        for (int blocks = 1; blocks <= 50; blocks++)
        {
            byte[] key = NextBytes(random, keyLength);
            byte[] iv = NextBytes(random, 8);
            byte[] plaintext = NextBytes(random, 8 * blocks);
            byte[] ciphertext = Encrypt(new RC2Engine(), new RC2Parameters(key, effectiveKeyBits), iv, plaintext);
            byte[] result = new byte[plaintext.Length];

            Rc2Core.DecryptCbc(key, effectiveKeyBits, iv, ciphertext, result);

            Assert.That(result, Is.EqualTo(plaintext));
        }
    }

    [Test]
    public void TripleDes_DecryptsBouncyCastle([Values(16, 24)] int keyLength)
    {
        var random = new Random(keyLength);
        for (int blocks = 1; blocks <= 50; blocks++)
        {
            byte[] key = NextBytes(random, keyLength);
            byte[] iv = NextBytes(random, 8);
            byte[] plaintext = NextBytes(random, 8 * blocks);
            byte[] ciphertext = Encrypt(new DesEdeEngine(), new DesEdeParameters(key), iv, plaintext);
            byte[] result = new byte[plaintext.Length];

            TripleDesCore.DecryptCbc(key, iv, ciphertext, result);

            Assert.That(result, Is.EqualTo(plaintext));
        }
    }

    [Test]
    public void InvalidLengthsAreRejected()
    {
        byte[] block = new byte[8];
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => Rc2Core.DecryptCbc([], 40, block, block, new byte[8]));
            Assert.Throws<ArgumentException>(() => Rc2Core.DecryptCbc(new byte[129], 40, block, block, new byte[8]));
            Assert.Throws<ArgumentOutOfRangeException>(() => Rc2Core.DecryptCbc(new byte[5], 0, block, block, new byte[8]));
            Assert.Throws<ArgumentOutOfRangeException>(() => Rc2Core.DecryptCbc(new byte[5], 1025, block, block, new byte[8]));
            Assert.Throws<ArgumentException>(() => Rc2Core.DecryptCbc(new byte[5], 40, new byte[7], block, new byte[8]));
            Assert.Throws<ArgumentException>(() => Rc2Core.DecryptCbc(new byte[5], 40, block, new byte[9], new byte[9]));
            Assert.Throws<ArgumentException>(() => Rc2Core.DecryptCbc(new byte[5], 40, block, block, new byte[16]));
            Assert.Throws<ArgumentException>(() => TripleDesCore.DecryptCbc(new byte[8], block, block, new byte[8]));
            Assert.Throws<ArgumentException>(() => TripleDesCore.DecryptCbc(new byte[24], new byte[7], block, new byte[8]));
            Assert.Throws<ArgumentException>(() => TripleDesCore.DecryptCbc(new byte[24], block, new byte[9], new byte[9]));
            Assert.Throws<ArgumentException>(() => TripleDesCore.DecryptCbc(new byte[24], block, block, new byte[16]));
        }
    }

    private static byte[] Encrypt(IBlockCipher engine, ICipherParameters key, byte[] iv, byte[] plaintext)
    {
        var cipher = new BufferedBlockCipher(new CbcBlockCipher(engine));
        cipher.Init(true, new ParametersWithIV(key, iv));
        return cipher.DoFinal(plaintext);
    }

    private static byte[] NextBytes(Random random, int length)
    {
        byte[] bytes = new byte[length];
        random.NextBytes(bytes);
        return bytes;
    }
}

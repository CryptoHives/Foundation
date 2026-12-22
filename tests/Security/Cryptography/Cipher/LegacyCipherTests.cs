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
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OS = System.Security.Cryptography;

/// <summary>
/// Tests for RC2 and TripleDES, which only decrypt older key files, and for the padding check.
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
    public void Rc2Cbc_OpenSsl40Bit_Decrypt()
    {
        byte[] result = new byte[16];

        Rc2Core.DecryptCbc(
            TestHelpers.FromHexString("0123456789"), 40, TestHelpers.FromHexString("FEDCBA9876543210"),
            TestHelpers.FromHexString("F505DC71183DC7A7F471213E39A7E5E2"), result);

        Assert.That(result, Is.EqualTo(TestHelpers.FromHexString("00112233445566778899AABBCCDDEEFF")));
    }

    [TestCase("TCBCinvperm")]
    [TestCase("TCBCpermop")]
    [TestCase("TCBCsubtab")]
    [TestCase("TCBCvarkey")]
    [TestCase("TCBCvartext")]
    [TestCase("TCBCMMT2")]
    [TestCase("TCBCMMT3")]
    public async Task TripleDesCbc_NistCavp_Decrypt(string file)
    {
        CavpArchive archive = file.Contains("MMT") ? CavpArchive.TripleDesMultiBlock : CavpArchive.TripleDesKnownAnswers;
        foreach (CavpVector vector in await archive.Read(file).ConfigureAwait(false))
        {
            byte[] key = vector.Has("KEYs")
                ? [.. vector.Bytes("KEYs"), .. vector.Bytes("KEYs"), .. vector.Bytes("KEYs")]
                : [.. vector.Bytes("KEY1"), .. vector.Bytes("KEY2"), .. vector.Bytes("KEY3")];
            byte[] iv = vector.Bytes("IV");
            byte[] ciphertext = vector.Bytes("CIPHERTEXT");
            byte[] plaintext = vector.Bytes("PLAINTEXT");
            byte[] result = new byte[plaintext.Length];

            TripleDesCore.DecryptCbc(key, iv, ciphertext, result);
            Assert.That(result, Is.EqualTo(plaintext));

            if (key.AsSpan(0, 8).SequenceEqual(key.AsSpan(16)))
            {
                TripleDesCore.DecryptCbc(key.AsSpan(0, 16), iv, ciphertext, result);
                Assert.That(result, Is.EqualTo(plaintext), "two keys");
            }
        }
    }

    // Only the decryption of the CBC files applies, as TripleDES only decrypts in CBC mode. Each record starts from its
    // own values, so a few of them are enough for a quick run.
    [TestCase("TCBCMonte2", 3)]
    [TestCase("TCBCMonte3", 3)]
    [TestCase("TCBCMonte2", int.MaxValue, Explicit = true, Reason = "Slow: every record.", Category = "Slow")]
    [TestCase("TCBCMonte3", int.MaxValue, Explicit = true, Reason = "Slow: every record.", Category = "Slow")]
    public async Task TripleDesCbc_NistCavpMonteCarlo_Decrypt(string file, int records)
    {
        IReadOnlyList<CavpVector> vectors = await CavpArchive.TripleDesMonteCarlo.Read(file).ConfigureAwait(false);
        foreach (CavpVector vector in vectors.Where(v => v.Has("DECRYPT")).Take(records))
        {
            byte[] key = [.. vector.Bytes("KEY1"), .. vector.Bytes("KEY2"), .. vector.Bytes("KEY3")];
            byte[] chaining = vector.Bytes("IV");
            byte[] ciphertext = vector.Bytes("CIPHERTEXT");
            byte[] plaintext = new byte[TripleDesCore.BlockSizeBytes];

            // Each plaintext is the next ciphertext, and each ciphertext the next chaining value.
            for (int step = 0; step < 10_000; step++)
            {
                TripleDesCore.DecryptCbc(key, chaining, ciphertext, plaintext);
                (chaining, ciphertext, plaintext) = (ciphertext, plaintext, chaining);
            }

            Assert.That(ciphertext, Is.EqualTo(vector.Bytes("PLAINTEXT")), vector.Text("COUNT"));
        }
    }

    [Test]
    public void TripleDes_DecryptsPlatform([Values(16, 24)] int keyLength)
    {
        TestHelpers.AssumeNotBrowser("in-box TripleDES");
        var random = new Random(keyLength);
#pragma warning disable CA5350 // The tested algorithm.
        using OS.TripleDES platform = OS.TripleDES.Create();
#pragma warning restore CA5350

        for (int blocks = 1; blocks <= 50; blocks++)
        {
            AssertDecryptsPlatform(platform, NextBytes(random, keyLength), random, blocks,
                static (key, iv, data) => TripleDesCore.DecryptCbc(key, iv, data, data));
        }
    }

    [Test]
    public void Rc2_DecryptsPlatform([Range(5, 16)] int keyLength)
    {
        var random = new Random(keyLength);
        try
        {
#pragma warning disable CA5351 // The tested algorithm.
            using OS.RC2 probe = OS.RC2.Create();
#pragma warning restore CA5351
            probe.KeySize = 40;
            using OS.ICryptoTransform transform = probe.CreateEncryptor();
        }
        catch (Exception e) when (e is PlatformNotSupportedException or OS.CryptographicException)
        {
            Assert.Ignore("The platform has no RC2.");
        }

#pragma warning disable CA5351 // The tested algorithm.
        using OS.RC2 platform = OS.RC2.Create();
#pragma warning restore CA5351
        for (int blocks = 1; blocks <= 10; blocks++)
        {
            AssertDecryptsPlatform(platform, NextBytes(random, keyLength), random, blocks,
                static (key, iv, data) => Rc2Core.DecryptCbc(key, key.Length * 8, iv, data, data));
        }
    }

    [Test]
    public void Rc2_EveryKeyLengthDecryptsBouncyCastle()
    {
        var random = new Random(1);
        for (int keyLength = 1; keyLength <= 128; keyLength++)
        {
            byte[] key = NextBytes(random, keyLength);
            byte[] iv = NextBytes(random, 8);
            byte[] plaintext = NextBytes(random, 32);
            int effectiveKeyBits = random.Next(1, 1025);
            byte[] data = Encrypt(new RC2Engine(), new RC2Parameters(key, effectiveKeyBits), iv, plaintext);

            Rc2Core.DecryptCbc(key, effectiveKeyBits, iv, data, data);

            Assert.That(data, Is.EqualTo(plaintext), $"{keyLength} bytes, {effectiveKeyBits} bits");
        }
    }

    // The platform rejects keys where two neighboring DES keys are equal.
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void TripleDes_RepeatedKeysDecryptBouncyCastle(bool firstIsSecond, bool secondIsThird)
    {
        var random = new Random(2);
        byte[] key = NextBytes(random, 24);
        if (firstIsSecond) key.AsSpan(8, 8).CopyTo(key);
        if (secondIsThird) key.AsSpan(8, 8).CopyTo(key.AsSpan(16));
        byte[] iv = NextBytes(random, 8);
        byte[] plaintext = NextBytes(random, 32);
        byte[] data = Encrypt(new DesEdeEngine(), new DesEdeParameters(key), iv, plaintext);

        TripleDesCore.DecryptCbc(key, iv, data, data);

        Assert.That(data, Is.EqualTo(plaintext));
    }

    [Test]
    public void TripleDes_ParityBitsAreIgnored()
    {
        var random = new Random(3);
        byte[] key = NextBytes(random, 24);
        byte[] iv = NextBytes(random, 8);
        byte[] ciphertext = NextBytes(random, 32);
        byte[] expected = new byte[32];
        byte[] result = new byte[32];
        TripleDesCore.DecryptCbc(key, iv, ciphertext, expected);

        for (int i = 0; i < key.Length; i++) key[i] ^= 1;
        TripleDesCore.DecryptCbc(key, iv, ciphertext, result);

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void EmptyInputIsAccepted()
    {
        Assert.DoesNotThrow(() => Rc2Core.DecryptCbc(new byte[5], 40, new byte[8], [], []));
        Assert.DoesNotThrow(() => TripleDesCore.DecryptCbc(new byte[24], new byte[8], [], []));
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
            Rc2Core.DecryptCbc(key, effectiveKeyBits, iv, ciphertext, ciphertext);

            Assert.That(result, Is.EqualTo(plaintext));
            Assert.That(ciphertext, Is.EqualTo(plaintext), "in place");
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
            TripleDesCore.DecryptCbc(key, iv, ciphertext, ciphertext);

            Assert.That(result, Is.EqualTo(plaintext));
            Assert.That(ciphertext, Is.EqualTo(plaintext), "in place");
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

    [Test]
    public void PaddingIsAcceptedOnlyWhenWellFormed(
        [Values(PaddingMode.PKCS7, PaddingMode.ANSIX923, PaddingMode.ISO10126)] PaddingMode padding, [Values(8, 16)] int unitSize)
    {
        using (Assert.EnterMultipleScope())
        {
            for (int padLength = 0; padLength <= 255; padLength++)
            {
                byte fill = padding == PaddingMode.PKCS7 ? (byte)padLength : (byte)0;
                byte[] unit = new byte[unitSize];
                unit.AsSpan().Fill(0xA5);
                unit.AsSpan(Math.Max(0, unitSize - padLength)).Fill(fill);
                unit[unitSize - 1] = (byte)padLength;

                if (padLength < 1 || padLength > unitSize)
                {
                    Assert.Throws<OS.CryptographicException>(() => BlockPadding.GetPaddingLength(unit, padding), $"{padLength}");
                    continue;
                }

                Assert.That(BlockPadding.GetPaddingLength(unit, padding), Is.EqualTo(padLength));
                for (int i = 0; i < unitSize - 1; i++)
                {
                    byte[] changed = (byte[])unit.Clone();
                    changed[i] ^= 0x80;
                    if (padding != PaddingMode.ISO10126 && i >= unitSize - padLength)
                    {
                        Assert.Throws<OS.CryptographicException>(() => BlockPadding.GetPaddingLength(changed, padding), $"{padLength}, {i}");
                    }
                    else
                    {
                        Assert.That(BlockPadding.GetPaddingLength(changed, padding), Is.EqualTo(padLength));
                    }
                }
            }
        }
    }

    private static void AssertDecryptsPlatform(
        OS.SymmetricAlgorithm platform, byte[] key, Random random, int blocks, Action<byte[], byte[], byte[]> decrypt)
    {
        byte[] iv = NextBytes(random, 8);
        byte[] plaintext = NextBytes(random, 8 * blocks);
        platform.Mode = OS.CipherMode.CBC;
        platform.Padding = OS.PaddingMode.None;
#pragma warning disable CA5401 // The test needs a known initialization vector.
        using OS.ICryptoTransform encryptor = platform.CreateEncryptor(key, iv);
#pragma warning restore CA5401
        byte[] data = encryptor.TransformFinalBlock(plaintext, 0, plaintext.Length);

        decrypt(key, iv, data);

        Assert.That(data, Is.EqualTo(plaintext));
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

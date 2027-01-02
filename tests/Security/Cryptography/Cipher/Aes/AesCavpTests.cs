// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Cipher.Aes;

using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.Cipher;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// AES modes, Monte Carlo runs, GCM, CCM, key wrap and CMAC with the vectors of the NIST CAVP.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
internal class AesCavpTests
{
    private static readonly SimdSupport[] _tiers = [.. CipherAlgorithmRegistry.SimdTiers("AES-128-CBC")];

    private static IEnumerable<CipherAlgorithmRegistry.CipherImplementation> GcmImplementations() =>
        new[] { 128, 192, 256 }
            .SelectMany(bits => CipherAlgorithmRegistry.ByFamily($"AES-{bits}-GCM"))
            .Where(i => i.Source == CipherAlgorithmRegistry.Source.Managed);

    private static IEnumerable<CipherAlgorithmRegistry.CipherImplementation> CcmImplementations() =>
        new[] { 128, 192, 256 }
            .SelectMany(bits => CipherAlgorithmRegistry.ByFamily($"AES-{bits}-CCM"))
            .Where(i => i.Source == CipherAlgorithmRegistry.Source.Managed);

    [Test]
    public async Task Modes(
        [Values("ECB", "CBC", "CFB8", "CFB128", "OFB")] string mode,
        [Values(128, 192, 256)] int keySize,
        [ValueSource(nameof(_tiers))] SimdSupport tier)
    {
        var vectors = new List<CavpVector>(await CavpArchive.AesMultiBlock.Read($"{mode}MMT{keySize}").ConfigureAwait(false));
        foreach (string kind in new[] { "GFSbox", "KeySbox", "VarKey", "VarTxt" })
        {
            vectors.AddRange(await CavpArchive.AesKnownAnswers.Read($"{mode}{kind}{keySize}").ConfigureAwait(false));
        }

        foreach (CavpVector vector in vectors)
        {
            using SymmetricCipher aes = CreateAes(mode, keySize, tier);
            aes.Key = vector.Bytes("KEY");
            aes.IV = vector.Has("IV") ? vector.Bytes("IV") : new byte[16];

            byte[] plaintext = vector.Bytes("PLAINTEXT");
            byte[] ciphertext = vector.Bytes("CIPHERTEXT");
            Assert.That(aes.Encrypt(plaintext), Is.EqualTo(ciphertext));
            Assert.That(aes.Decrypt(ciphertext), Is.EqualTo(plaintext));
        }
    }

    [Test]
    public async Task MonteCarlo(
        [Values("ECB", "CBC", "CFB8", "CFB128", "OFB")] string mode,
        [Values(128, 192, 256)] int keySize,
        [ValueSource(nameof(_tiers))] SimdSupport tier)
    {
        int unit = mode == "CFB8" ? 1 : 16;

        foreach (CavpVector vector in await CavpArchive.AesMonteCarlo.Read($"{mode}MCT{keySize}").ConfigureAwait(false))
        {
            bool encrypt = vector.Has("ENCRYPT");
            using SymmetricCipher aes = CreateAes(mode, keySize, tier);
            aes.Key = vector.Bytes("KEY");
            byte[] iv = mode == "ECB" ? [] : vector.Bytes("IV");
            aes.IV = mode == "ECB" ? new byte[16] : iv;
            using ICipherTransform transform = encrypt ? aes.CreateEncryptor() : aes.CreateDecryptor();

            Assert.That(
                RunMonteCarlo(transform, iv, vector.Bytes(encrypt ? "PLAINTEXT" : "CIPHERTEXT"), unit),
                Is.EqualTo(vector.Bytes(encrypt ? "CIPHERTEXT" : "PLAINTEXT")),
                $"{(encrypt ? "encrypt" : "decrypt")} {vector.Text("COUNT")}");
        }
    }

    /// <summary>
    /// Runs the 1000 steps of one Monte Carlo vector for a cipher with 16-byte blocks.
    /// </summary>
    /// <param name="transform">The transform with key and IV.</param>
    /// <param name="iv">The IV, or nothing for a mode where each input is the previous output.</param>
    /// <param name="first">The first input.</param>
    /// <param name="unit">The length of an input in bytes.</param>
    /// <returns>The last output.</returns>
    internal static byte[] RunMonteCarlo(ICipherTransform transform, byte[] iv, byte[] first, int unit)
    {
        const int Steps = 1000;

        // Each input after the first is the unit of the IV and the outputs that is 16 bytes back, or without an IV
        // the previous output. No input of a 16-byte chunk depends on an output of the same chunk.
        int length = ((Steps * unit) + 15) / 16 * 16;
        byte[] chain = new byte[iv.Length + length];
        iv.CopyTo(chain, 0);
        byte[] input = new byte[16];

        for (int offset = 0; offset < length; offset += 16)
        {
            for (int k = 0; k < 16; k += unit)
            {
                int step = (offset + k) / unit;
                (step == 0 ? first : chain.AsSpan((step - 1) * unit, unit)).CopyTo(input.AsSpan(k));
            }

            transform.TransformBlock(input, chain.AsSpan(iv.Length + offset, 16));
        }

        return chain.AsSpan(iv.Length + ((Steps - 1) * unit), unit).ToArray();
    }

    [TestCaseSource(nameof(GcmImplementations))]
    public async Task GcmEncrypt(CipherAlgorithmRegistry.CipherImplementation implementation)
    {
        foreach (CavpVector vector in await CavpArchive.AesGcm.Read($"gcmEncryptExtIV{implementation.KeySizeBits}").ConfigureAwait(false))
        {
            using var gcm = (IAeadCipher)implementation.Create(vector.Bytes("Key"));
            byte[] plaintext = vector.Bytes("PT");
            byte[] ciphertext = new byte[plaintext.Length];
            byte[] tag = new byte[16];

            gcm.Encrypt(vector.Bytes("IV"), plaintext, ciphertext, tag, vector.Bytes("AAD"));

            Assert.That(ciphertext, Is.EqualTo(vector.Bytes("CT")));
            Assert.That(tag.AsSpan(0, vector.Number("Taglen") / 8).ToArray(), Is.EqualTo(vector.Bytes("Tag")));
        }
    }

    [TestCaseSource(nameof(GcmImplementations))]
    public async Task GcmDecrypt(CipherAlgorithmRegistry.CipherImplementation implementation)
    {
        IReadOnlyList<CavpVector> vectors = await CavpArchive.AesGcm.Read($"gcmDecrypt{implementation.KeySizeBits}").ConfigureAwait(false);

        // Shorter tags are not supported.
        foreach (CavpVector vector in vectors.Where(v => v.Number("Taglen") == 128))
        {
            using var gcm = (IAeadCipher)implementation.Create(vector.Bytes("Key"));
            byte[] ciphertext = vector.Bytes("CT");
            byte[] plaintext = new byte[ciphertext.Length];

            bool authentic = gcm.Decrypt(vector.Bytes("IV"), ciphertext, vector.Bytes("Tag"), plaintext, vector.Bytes("AAD"));

            Assert.That(authentic, Is.EqualTo(!vector.Has("FAIL")));
            if (authentic) Assert.That(plaintext, Is.EqualTo(vector.Bytes("PT")));
        }
    }

    [Test]
    public async Task Cmac([Values("Gen", "Ver")] string kind, [Values(128, 192, 256)] int keySize)
    {
        foreach (CavpVector vector in await CavpArchive.Cmac.Read($"CMAC{kind}AES{keySize}").ConfigureAwait(false))
        {
            using var cmac = AesCmac.Create(vector.Bytes("Key"));

            byte[] mac = cmac.ComputeHash(vector.Bytes("Msg", vector.Number("Mlen"))).AsSpan(0, vector.Number("Tlen")).ToArray();

            bool isValid = !vector.Has("Result") || vector.Text("Result").StartsWith("P", StringComparison.Ordinal);
            Assert.That(mac, isValid ? Is.EqualTo(vector.Bytes("Mac")) : Is.Not.EqualTo(vector.Bytes("Mac")));
        }
    }

    [TestCaseSource(nameof(CcmImplementations))]
    public async Task CcmEncrypt(CipherAlgorithmRegistry.CipherImplementation implementation)
    {
        foreach (string kind in new[] { "VADT", "VNT", "VPT", "VTT" })
        {
            foreach (CavpVector vector in await CavpArchive.AesCcm.Read($"{kind}{implementation.KeySizeBits}").ConfigureAwait(false))
            {
                using var ccm = (IAeadCipher)implementation.Create(vector.Bytes("Key"));
                byte[] plaintext = vector.Bytes("Payload", vector.Number("Plen"));
                byte[] ciphertext = new byte[plaintext.Length];
                byte[] tag = new byte[vector.Number("Tlen")];

                ccm.Encrypt(vector.Bytes("Nonce"), plaintext, ciphertext, tag, vector.Bytes("Adata", vector.Number("Alen")));

                Assert.That(ciphertext.Concat(tag), Is.EqualTo(vector.Bytes("CT")), $"{kind} {vector.Text("Count")}");
            }
        }
    }

    [TestCaseSource(nameof(CcmImplementations))]
    public async Task CcmDecrypt(CipherAlgorithmRegistry.CipherImplementation implementation)
    {
        foreach (CavpVector vector in await CavpArchive.AesCcm.Read($"DVPT{implementation.KeySizeBits}").ConfigureAwait(false))
        {
            using var ccm = (IAeadCipher)implementation.Create(vector.Bytes("Key"));
            byte[] ciphertextAndTag = vector.Bytes("CT");
            int length = vector.Number("Plen");
            byte[] plaintext = new byte[length];

            bool authentic = ccm.Decrypt(
                vector.Bytes("Nonce"),
                ciphertextAndTag.AsSpan(0, length),
                ciphertextAndTag.AsSpan(length),
                plaintext,
                vector.Bytes("Adata", vector.Number("Alen")));

            Assert.That(authentic, Is.EqualTo(vector.Text("Result") == "Pass"), vector.Text("Count"));
            if (authentic) Assert.That(plaintext, Is.EqualTo(vector.Bytes("Payload", length)));
        }
    }

    [Test]
    public async Task KeyWrap(
        [Values("KW", "KWP")] string kind,
        [Values(128, 192, 256)] int keySize,
        [ValueSource(nameof(_tiers))] SimdSupport tier)
    {
        bool padded = kind == "KWP";

        foreach (CavpVector vector in await CavpArchive.AesKeyWrap.Read($"{kind}_AE_{keySize}.txt").ConfigureAwait(false))
        {
            using var wrap = new AesKeyWrapPad(tier, vector.Bytes("K"));
            byte[] plaintext = vector.Bytes("P");

            Assert.That(padded ? wrap.EncryptKeyWrapPadded(plaintext) : wrap.EncryptKeyWrap(plaintext), Is.EqualTo(vector.Bytes("C")));
        }

        foreach (CavpVector vector in await CavpArchive.AesKeyWrap.Read($"{kind}_AD_{keySize}.txt").ConfigureAwait(false))
        {
            using var wrap = new AesKeyWrapPad(tier, vector.Bytes("K"));
            byte[] ciphertext = vector.Bytes("C");
            Func<byte[]> unwrap = () => padded ? wrap.DecryptKeyWrapPadded(ciphertext) : wrap.DecryptKeyWrap(ciphertext);

            if (vector.Has("FAIL")) Assert.That(unwrap, Throws.InstanceOf<System.Security.Cryptography.CryptographicException>(), vector.Text("COUNT"));
            else Assert.That(unwrap(), Is.EqualTo(vector.Bytes("P")));
        }
    }

    private static SymmetricCipher CreateAes(string mode, int keySize, SimdSupport tier)
    {
        SymmetricCipher aes = keySize switch {
            128 => Aes128.Create(tier),
            192 => Aes192.Create(tier),
            _ => Aes256.Create(tier),
        };
        aes.Padding = PaddingMode.None;
        if (mode.StartsWith("CFB", StringComparison.Ordinal))
        {
            aes.Mode = CipherMode.CFB;
            aes.FeedbackSize = mode == "CFB8" ? 8 : 128;
        }
        else
        {
            aes.Mode = mode switch { "ECB" => CipherMode.ECB, "CBC" => CipherMode.CBC, _ => CipherMode.OFB };
        }

        return aes;
    }
}

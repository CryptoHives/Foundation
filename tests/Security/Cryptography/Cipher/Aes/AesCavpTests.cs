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
/// AES modes, GCM and CMAC with the vectors of the NIST CAVP.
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
            using SymmetricCipher aes = keySize switch {
                128 => Aes128.Create(tier),
                192 => Aes192.Create(tier),
                _ => Aes256.Create(tier),
            };
            aes.Padding = PaddingMode.None;
            aes.Key = vector.Bytes("KEY");
            aes.IV = vector.Has("IV") ? vector.Bytes("IV") : new byte[16];
            if (mode.StartsWith("CFB", StringComparison.Ordinal))
            {
                aes.Mode = CipherMode.CFB;
                aes.FeedbackSize = mode == "CFB8" ? 8 : 128;
            }
            else
            {
                aes.Mode = mode switch { "ECB" => CipherMode.ECB, "CBC" => CipherMode.CBC, _ => CipherMode.OFB };
            }

            byte[] plaintext = vector.Bytes("PLAINTEXT");
            byte[] ciphertext = vector.Bytes("CIPHERTEXT");
            Assert.That(aes.Encrypt(plaintext), Is.EqualTo(ciphertext));
            Assert.That(aes.Decrypt(ciphertext), Is.EqualTo(plaintext));
        }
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
}

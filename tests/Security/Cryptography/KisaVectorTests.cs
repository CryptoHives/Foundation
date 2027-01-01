// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using Cryptography.Tests.Cipher;
using Cryptography.Tests.Cipher.Aes;
using CryptoHives.Foundation.Security.Cryptography.Cipher;
using CryptoHives.Foundation.Security.Cryptography.Hash;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// ARIA, SEED, LSH and HMAC with the vectors of the Korean validation program.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
internal class KisaVectorTests
{
    private static IEnumerable<CipherAlgorithmRegistry.CipherImplementation> GcmImplementations() =>
        new[] { "ARIA-128-GCM", "ARIA-192-GCM", "ARIA-256-GCM", "SEED-GCM" }
            .SelectMany(CipherAlgorithmRegistry.ByFamily)
            .Where(i => i.Source == CipherAlgorithmRegistry.Source.Managed);

    [Test]
    public async Task Modes(
        [Values("ARIA-128", "ARIA-192", "ARIA-256", "SEED-128")] string algorithm,
        [Values("ECB", "CBC", "CFB8", "CFB64", "CFB128", "OFB", "CTR")] string mode,
        [Values("KAT", "MMT")] string kind)
    {
        foreach (CavpVector vector in await Archive(algorithm).Read($"{algorithm}_({mode})_{kind}", "KEY").ConfigureAwait(false))
        {
            using SymmetricCipher cipher = CreateCipher(algorithm, mode);
            cipher.Key = vector.Bytes("KEY");
            cipher.IV = mode == "ECB" ? new byte[16] : vector.Bytes("IV");

            byte[] plaintext = vector.Bytes("PT");
            byte[] ciphertext = vector.Bytes("CT");
            Assert.That(cipher.Encrypt(plaintext), Is.EqualTo(ciphertext));
            Assert.That(cipher.Decrypt(ciphertext), Is.EqualTo(plaintext));
        }
    }

    [Test]
    public async Task MonteCarlo(
        [Values("ARIA-128", "ARIA-192", "ARIA-256", "SEED-128")] string algorithm,
        [Values("ECB", "CBC", "CFB8", "CFB64", "CFB128", "OFB", "CTR")] string mode)
    {
        int unit = mode switch { "CFB8" => 1, "CFB64" => 8, _ => 16 };

        foreach (CavpVector vector in await Archive(algorithm).Read($"{algorithm}_({mode})_MCT").ConfigureAwait(false))
        {
            using SymmetricCipher cipher = CreateCipher(algorithm, mode);
            cipher.Key = vector.Bytes("KEY");
            cipher.IV = mode switch { "ECB" => new byte[16], "CTR" => vector.Bytes("CTR"), _ => vector.Bytes("IV") };
            using ICipherTransform transform = cipher.CreateEncryptor();

            byte[] chainStart = mode is "ECB" or "CTR" ? [] : vector.Bytes("IV");
            Assert.That(
                AesCavpTests.RunMonteCarlo(transform, chainStart, vector.Bytes("PT"), unit),
                Is.EqualTo(vector.Bytes("CT")),
                vector.Text("COUNT"));
        }
    }

    [TestCaseSource(nameof(GcmImplementations))]
    public async Task GcmEncrypt(CipherAlgorithmRegistry.CipherImplementation implementation)
    {
        string algorithm = AlgorithmOf(implementation);

        foreach (CavpVector vector in await Archive(algorithm).Read($"GCM_{algorithm}_AE").ConfigureAwait(false))
        {
            using var gcm = (IAeadCipher)implementation.Create(vector.Bytes("Key"));
            byte[] plaintext = vector.Bytes("PT");
            byte[] ciphertext = new byte[plaintext.Length];
            byte[] tag = new byte[16];

            gcm.Encrypt(vector.Bytes("IV"), plaintext, ciphertext, tag, vector.Bytes("Adata"));

            Assert.That(ciphertext, Is.EqualTo(vector.Bytes("C")));
            Assert.That(tag.AsSpan(0, vector.Number("TagLen") / 8).ToArray(), Is.EqualTo(vector.Bytes("T")));
        }
    }

    [TestCaseSource(nameof(GcmImplementations))]
    public async Task GcmDecrypt(CipherAlgorithmRegistry.CipherImplementation implementation)
    {
        string algorithm = AlgorithmOf(implementation);
        IReadOnlyList<CavpVector> vectors = await Archive(algorithm).Read($"GCM_{algorithm}_AD").ConfigureAwait(false);

        // Shorter tags are not supported.
        foreach (CavpVector vector in vectors.Where(v => v.Number("TagLen") == 128))
        {
            using var gcm = (IAeadCipher)implementation.Create(vector.Bytes("Key"));
            byte[] ciphertext = vector.Bytes("C");
            byte[] plaintext = new byte[ciphertext.Length];

            bool authentic = gcm.Decrypt(vector.Bytes("IV"), ciphertext, vector.Bytes("T"), plaintext, vector.Bytes("Adata"));

            Assert.That(authentic, Is.EqualTo(!vector.Has("Invalid")));
            if (authentic) Assert.That(plaintext, Is.EqualTo(vector.Bytes("PT")));
        }
    }

    [Test]
    public async Task AriaCcmEncrypt([Values(128, 192, 256)] int keySize)
    {
        foreach (CavpVector vector in await KisaArchive.Aria.Read($"CCM_ARIA-{keySize}_GE").ConfigureAwait(false))
        {
            using var ccm = AriaCcm.Create(vector.Bytes("K"));
            byte[] plaintext = vector.Bytes("P");
            byte[] ciphertext = new byte[plaintext.Length];
            byte[] tag = new byte[vector.Number("Tlen") / 8];

            ccm.Encrypt(vector.Bytes("N"), plaintext, ciphertext, tag, vector.Bytes("A"));

            Assert.That(ciphertext.Concat(tag), Is.EqualTo(vector.Bytes("C")), vector.Text("COUNT"));
        }
    }

    [Test]
    public async Task AriaCcmDecrypt([Values(128, 192, 256)] int keySize)
    {
        foreach (CavpVector vector in await KisaArchive.Aria.Read($"CCM_ARIA-{keySize}_DV").ConfigureAwait(false))
        {
            using var ccm = AriaCcm.Create(vector.Bytes("K"));
            byte[] ciphertextAndTag = vector.Bytes("C");
            int length = ciphertextAndTag.Length - (vector.Number("Tlen") / 8);
            byte[] plaintext = new byte[length];

            bool authentic = ccm.Decrypt(
                vector.Bytes("N"),
                ciphertextAndTag.AsSpan(0, length),
                ciphertextAndTag.AsSpan(length),
                plaintext,
                vector.Bytes("A"));

            Assert.That(authentic, Is.EqualTo(!vector.Has("INVALID")), vector.Text("COUNT"));
            if (authentic) Assert.That(plaintext, Is.EqualTo(vector.Bytes("P")));
        }
    }

    [Test]
    public async Task Lsh(
        [Values("LSH-256-224", "LSH-256-256", "LSH-512-224", "LSH-512-256", "LSH-512-384", "LSH-512-512")] string algorithm,
        [Values("SMT", "LMT")] string kind)
    {
        using HashAlgorithm lsh = CreateHash(algorithm);

        foreach (CavpVector vector in await KisaArchive.Lsh.Read($"{algorithm}_(Byte)_{kind}", "MD").ConfigureAwait(false))
        {
            byte[] message = vector.Bytes("Msg", vector.Number("Len") / 8);

            Assert.That(lsh.ComputeHash(message), Is.EqualTo(vector.Bytes("MD")), vector.Text("Len"));
        }
    }

    [Test]
    public async Task LshMonteCarlo(
        [Values("LSH-256-224", "LSH-256-256", "LSH-512-224", "LSH-512-256", "LSH-512-384", "LSH-512-512")] string algorithm)
    {
        using HashAlgorithm lsh = CreateHash(algorithm);
        int size = lsh.HashSize / 8;

        // Unlike for SHA-2, a message is not three digests, but as many as exceed one block.
        int blockSize = algorithm.StartsWith("LSH-256", StringComparison.Ordinal) ? 128 : 256;
        byte[] message = new byte[((blockSize / size) + 1) * size];

        byte[]? digest = null;
        foreach (CavpVector vector in await KisaArchive.Lsh.Read($"{algorithm}_(Byte)_MCT", "MD").ConfigureAwait(false))
        {
            digest ??= vector.Bytes("Seed");
            for (int offset = 0; offset < message.Length; offset += size) digest.CopyTo(message, offset);

            for (int step = 0; step < 1000; step++)
            {
                digest = lsh.ComputeHash(message);
                message.AsSpan(size).CopyTo(message);
                digest.CopyTo(message, message.Length - size);
            }

            Assert.That(digest, Is.EqualTo(vector.Bytes("MD")), vector.Text("COUNT"));
        }
    }

    [Test]
    public async Task Hmac(
        [Values("LSH-256-224", "LSH-256-256", "LSH-512-224", "LSH-512-256", "LSH-512-384", "LSH-512-512",
            "SHA-224", "SHA-256", "SHA-384", "SHA-512", "SHA3-224", "SHA3-256", "SHA3-384", "SHA3-512")] string algorithm)
    {
        foreach (CavpVector vector in await KisaArchive.Hmac.Read($"HMAC_{algorithm}_KAT").ConfigureAwait(false))
        {
            using var hmac = new HmacCore($"HMAC-{algorithm}", CreateHash(algorithm), CreateHash(algorithm), vector.Bytes("Key"));

            byte[] mac = hmac.ComputeHash(vector.Bytes("Msg")).AsSpan(0, vector.Number("Tlen")).ToArray();

            Assert.That(mac, Is.EqualTo(vector.Bytes("Mac")), vector.Text("COUNT"));
        }
    }

    private static KisaArchive Archive(string algorithm) =>
        algorithm.StartsWith("ARIA", StringComparison.Ordinal) ? KisaArchive.Aria : KisaArchive.Seed;

    private static string AlgorithmOf(CipherAlgorithmRegistry.CipherImplementation implementation) =>
        $"{(implementation.AlgorithmFamily.StartsWith("ARIA", StringComparison.Ordinal) ? "ARIA" : "SEED")}-{implementation.KeySizeBits}";

    private static SymmetricCipher CreateCipher(string algorithm, string mode)
    {
        SymmetricCipher cipher = algorithm switch {
            "ARIA-128" => Aria128.Create(),
            "ARIA-192" => Aria192.Create(),
            "ARIA-256" => Aria256.Create(),
            _ => Seed.Create(),
        };
        cipher.Padding = PaddingMode.None;
        cipher.Mode = mode switch {
            "ECB" => CipherMode.ECB,
            "CBC" => CipherMode.CBC,
            "OFB" => CipherMode.OFB,
            "CTR" => CipherMode.CTR,
            _ => CipherMode.CFB,
        };
        if (cipher.Mode == CipherMode.CFB) cipher.FeedbackSize = int.Parse(mode.Substring(3), CultureInfo.InvariantCulture);
        return cipher;
    }

    private static HashAlgorithm CreateHash(string algorithm) => algorithm switch {
        "LSH-256-224" => Lsh256.Create(28),
        "LSH-256-256" => Lsh256.Create(32),
        "LSH-512-224" => Lsh512.Create(28),
        "LSH-512-256" => Lsh512.Create(32),
        "LSH-512-384" => Lsh512.Create(48),
        "LSH-512-512" => Lsh512.Create(64),
        "SHA-224" => SHA224.Create(),
        "SHA-256" => SHA256.Create(),
        "SHA-384" => SHA384.Create(),
        "SHA-512" => SHA512.Create(),
        "SHA3-224" => SHA3_224.Create(),
        "SHA3-256" => SHA3_256.Create(),
        "SHA3-384" => SHA3_384.Create(),
        "SHA3-512" => SHA3_512.Create(),
        _ => throw new ArgumentOutOfRangeException(nameof(algorithm)),
    };
}

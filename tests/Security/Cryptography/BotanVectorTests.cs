// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using Cryptography.Tests.Hash;
using CryptoHives.Foundation.Security.Cryptography.Cipher;
using CryptoHives.Foundation.Security.Cryptography.Hash;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OS = System.Security.Cryptography;

/// <summary>
/// Algorithms without official vector files, with the vectors of the Botan library.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
internal class BotanVectorTests
{
    private static readonly string[][] _hashes = [
        ["md5", "MD5", "MD5"],
        ["ripemd160", "RIPEMD-160", "RIPEMD-160"],
        ["keccak", "Keccak-1600(256)", "Keccak-256"],
        ["keccak", "Keccak-1600(384)", "Keccak-384"],
        ["keccak", "Keccak-1600(512)", "Keccak-512"],
        ["sm3", "SM3", "SM3"],
        ["streebog", "Streebog-256", "Streebog-256"],
        ["streebog", "Streebog-512", "Streebog-512"],
        ["whirlpool", "Whirlpool", "Whirlpool"],
    ];

    private static IEnumerable<TestCaseData> HashCases =>
        from names in _hashes
        from implementation in HashAlgorithmRegistry.ByFamily(names[2])
        where implementation.IsSupported
        select new TestCaseData(names[0], names[1], implementation).SetArgDisplayNames(names[2], implementation.Variant);

    [TestCaseSource(nameof(HashCases))]
    public async Task Hash(string file, string algorithm, HashAlgorithmRegistry.HashImplementation implementation)
    {
        using OS.HashAlgorithm hash = implementation.Create();

        foreach (CavpVector vector in await BotanVectorFile.Read(file, algorithm).ConfigureAwait(false))
        {
            Assert.That(hash.ComputeHash(vector.Bytes("In")), Is.EqualTo(vector.Bytes("Out")), vector.Text("In"));
        }
    }

    [TestCase("kuznyechik", "Kuznyechik")]
    [TestCase("sm4", "SM4")]
    public async Task BlockCipher(string file, string algorithm)
    {
        foreach (CavpVector vector in await BotanVectorFile.Read(file, algorithm).ConfigureAwait(false))
        {
            using SymmetricCipher cipher = algorithm == "SM4" ? Sm4.Create() : Kuznyechik.Create();
            cipher.Mode = CipherMode.ECB;
            cipher.Padding = PaddingMode.None;
            cipher.Key = vector.Bytes("Key");
            cipher.IV = new byte[16];

            Assert.That(cipher.Encrypt(vector.Bytes("In")), Is.EqualTo(vector.Bytes("Out")));
            Assert.That(cipher.Decrypt(vector.Bytes("Out")), Is.EqualTo(vector.Bytes("In")));
        }
    }

    [Test]
    public async Task Poly1305()
    {
        foreach (CavpVector vector in await BotanVectorFile.Read("poly1305", "Poly1305").ConfigureAwait(false))
        {
            using var mac = Poly1305Mac.Create(vector.Bytes("Key"));

            Assert.That(mac.ComputeHash(vector.Bytes("In")), Is.EqualTo(vector.Bytes("Out")), vector.Text("In"));
        }
    }

    [TestCase("MD5")]
    [TestCase("RIPEMD-160")]
    public async Task Hmac(string hash)
    {
        foreach (CavpVector vector in await BotanVectorFile.Read("hmac", $"HMAC({hash})").ConfigureAwait(false))
        {
            byte[] key = vector.Bytes("Key");
            using IMac hmac = hash == "MD5" ? HmacMd5.Create(key) : new HmacCore("HMAC-RIPEMD-160", Ripemd160.Create(), Ripemd160.Create(), key);
            byte[] mac = new byte[hmac.MacSize];

            hmac.Update(vector.Bytes("In"));
            hmac.Finalize(mac);

            Assert.That(mac, Is.EqualTo(vector.Bytes("Out")), vector.Text("In"));
        }
    }

    [Test]
    public async Task Pkcs12KeyDerivation(
        [Values("SHA-1", "SHA-256")] string hash,
        [Values(Pkcs12Kdf.KeyMaterialId, Pkcs12Kdf.IvMaterialId, Pkcs12Kdf.MacMaterialId)] byte id)
    {
        OS.HashAlgorithmName hashName = hash == "SHA-1" ? OS.HashAlgorithmName.SHA1 : OS.HashAlgorithmName.SHA256;

        foreach (CavpVector vector in await BotanVectorFile.Read("pkcs12_kdf", $"PKCS12-KDF({hash},{id})", "Output").ConfigureAwait(false))
        {
            byte[] password = PbePassword.FromChars(vector.Text("Passphrase").ToCharArray(), terminatesEmpty: true).ForPkcs12Kdf();
            byte[] expected = vector.Bytes("Output");
            byte[] output = new byte[expected.Length];

            Pkcs12Kdf.DeriveKey(hashName, password, vector.Bytes("Salt"), vector.Number("Iterations"), id, output);

            Assert.That(output, Is.EqualTo(expected), vector.Text("Passphrase"));
        }
    }
}

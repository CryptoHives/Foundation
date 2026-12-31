// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using Cryptography.Tests.Cipher;
using CryptoHives.Foundation.Security.Cryptography.Cipher;
using CryptoHives.Foundation.Security.Cryptography.Kdf;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using NUnit.Framework;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using static Cryptography.Tests.WycheproofFile;
using HashAlgorithm = System.Security.Cryptography.HashAlgorithm;

/// <summary>
/// The ciphers, message authentication codes and key derivation functions with the vectors of Project Wycheproof.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class SymmetricWycheproofTests
{
    private static readonly string[][] _aeadFamilies = [
        ["aes_gcm", "AES-{0}-GCM"],
        ["aes_ccm", "AES-{0}-CCM"],
        ["aes_gcm_siv", "AES-{0}-GCM-SIV"],
        ["aria_gcm", "ARIA-{0}-GCM"],
        ["aria_ccm", "ARIA-{0}-CCM"],
        ["camellia_ccm", "Camellia-{0}-CCM"],
        ["seed_gcm", "SEED-GCM"],
        ["sm4_gcm", "SM4-GCM"],
        ["sm4_ccm", "SM4-CCM"],
        ["chacha20_poly1305", "ChaCha20-Poly1305"],
        ["xchacha20_poly1305", "XChaCha20-Poly1305"],
        ["ascon_sp800_232_aead128", "Ascon-AEAD128"],
    ];

    private static IEnumerable<TestCaseData> AeadCases =>
        _aeadFamilies.SelectMany(names => Variants(names[1]).Select(variant => new TestCaseData(names[0], names[1], variant)));

    private static IEnumerable<string> ChaCha20Variants => Variants("ChaCha20");

    private static IEnumerable<TestCaseData> HmacFiles => Cases("hmac_");

    private static IEnumerable<TestCaseData> KmacFiles => Cases("kmac");

    private static IEnumerable<TestCaseData> HkdfFiles => Cases("hkdf_");

    private static IEnumerable<TestCaseData> Pbkdf2Files => Cases("pbkdf2_");

    private static IEnumerable<TestCaseData> Pbes2Files => Cases("pbes2_");

    [TestCaseSource(nameof(AeadCases))]
    public Task Aead(string file, string family, string variant) => Check(file, (group, test) => {
        string name = string.Format(CultureInfo.InvariantCulture, family, group.GetProperty("keySize"));
        using var cipher = (IAeadCipher)CipherAlgorithmRegistry.ByFamily(name).Single(c => c.Variant == variant).Create(Bytes(test, "key"));

        byte[] nonce = Bytes(test, "iv");
        byte[] associatedData = Bytes(test, "aad");
        byte[] ciphertext = Bytes(test, "ct");
        byte[] tag = Bytes(test, "tag");
        byte[] plaintext = new byte[ciphertext.Length];
        plaintext.AsSpan().Fill(0xff);
        if (!cipher.Decrypt(nonce, ciphertext, tag, plaintext, associatedData))
        {
            Assert.That(plaintext, Is.All.Zero, "The plaintext must be erased.");
            return false;
        }

        byte[] encrypted = new byte[ciphertext.Length];
        byte[] computedTag = new byte[tag.Length];
        cipher.Encrypt(nonce, plaintext, encrypted, computedTag, associatedData);
        return IsExpected(plaintext, test, "msg") && IsExpected(encrypted, test, "ct") && IsExpected(computedTag, test, "tag");
    });

    // Like the transforms of .NET, the library decrypts an empty ciphertext to an empty plaintext.
    [TestCase("aes_cbc_pkcs5")]
    [TestCase("aria_cbc_pkcs5")]
    [TestCase("camellia_cbc_pkcs5")]
    public Task Cbc(string file) => Check(file, (group, test) => {
        using SymmetricCipher cipher = CreateBlockCipher(file, group.GetProperty("keySize").GetInt32());
        cipher.Mode = CipherMode.CBC;
        cipher.Padding = PaddingMode.PKCS7;
        cipher.Key = Bytes(test, "key");
        cipher.IV = Bytes(test, "iv");

        byte[] plaintext = cipher.Decrypt(Bytes(test, "ct"));
        return IsExpected(plaintext, test, "msg") && IsExpected(cipher.Encrypt(plaintext), test, "ct");
    }, accepted: ["NoPadding"]);

    // The library has no XChaCha20 without Poly1305.
    [TestCaseSource(nameof(ChaCha20Variants))]
    public Task ChaCha20Counter(string variant) => Check("chacha20_counter", (_, test) => {
        using var cipher = (SymmetricCipher)CipherAlgorithmRegistry.ByFamily("ChaCha20").Single(c => c.Variant == variant).Create();
        cipher.Key = Bytes(test, "key");
        cipher.IV = Bytes(test, "iv");
        cipher.InitialCounter = BinaryPrimitives.ReadUInt32LittleEndian(Bytes(test, "initialCounter"));

        return IsExpected(cipher.Encrypt(Bytes(test, "msg")), test, "ct");
    }, applies: (group, _) => Text(group, "algorithm") == "ChaCha20-IETF");

    // RFC 3394 needs at least 16 bytes of key data.
    [Test]
    public Task AesKeyWrap() => Check("aes_wrap", (_, test) => {
        using var cipher = new AesKeyWrapPad(Bytes(test, "key"));
        byte[] wrapped = cipher.EncryptKeyWrap(Bytes(test, "msg"));
        return IsExpected(cipher.DecryptKeyWrap(Bytes(test, "ct")), test, "msg") && IsExpected(wrapped, test, "ct");
    }, rejected: ["ShortKey"]);

    [Test]
    public Task AesKeyWrapPadded() => Check("aes_kwp", (_, test) => {
        using var cipher = new AesKeyWrapPad(Bytes(test, "key"));
        byte[] key = cipher.DecryptKeyWrapPadded(Bytes(test, "ct"));
        return IsExpected(key, test, "msg") && IsExpected(cipher.EncryptKeyWrapPadded(key), test, "ct");
    });

    [TestCaseSource(nameof(HmacFiles))]
    public Task Hmac(string file) => Check(file, (group, test) => {
        using IMac mac = Hmac(file.Substring("hmac_".Length), Bytes(test, "key"));
        return IsTag(mac, group, test);
    });

    [Test]
    public Task Cmac() => Check("aes_cmac", (group, test) => {
        using IMac mac = new AesCmac(Bytes(test, "key"));
        return IsTag(mac, group, test);
    });

    [TestCaseSource(nameof(KmacFiles))]
    public Task Kmac(string file) => Check(file, (group, test) => {
        byte[] key = Bytes(test, "key");
        int size = group.GetProperty("tagSize").GetInt32() / 8;
        using HashAlgorithm mac = file.StartsWith("kmac128", StringComparison.Ordinal) ? new KMac128(key, size) : new KMac256(key, size);
        return mac.ComputeHash(Bytes(test, "msg")).AsSpan().SequenceEqual(Bytes(test, "tag"));
    });

    [Test]
    public Task Gmac() => Check("aes_gmac", (_, test) => {
        using var mac = new AesGmac(Bytes(test, "key"));
        return mac.VerifyTag(Bytes(test, "iv"), Bytes(test, "msg"), Bytes(test, "tag"));
    });

    [TestCaseSource(nameof(HkdfFiles))]
    public Task HkdfKey(string file) => Check(file, (_, test) => IsExpected(
        Hkdf.DeriveKey(
            key => Hmac(file.Substring("hkdf_".Length), key), Bytes(test, "ikm"), test.GetProperty("size").GetInt32(),
            Bytes(test, "salt"), Bytes(test, "info")),
        test, "okm"));

    [TestCaseSource(nameof(Pbkdf2Files))]
    public Task Pbkdf2Key(string file) => Check(
        file, (_, test) => IsPbkdf2Key(file, test), applies: (_, test) => Iterations(test) <= 100_000);

    [Test]
    [Explicit("Slow: the case of RFC 6070 with 16,777,216 iterations.")]
    [Category("Slow")]
    public Task Pbkdf2KeyWithManyIterations() => Check(
        "pbkdf2_hmacsha1", (_, test) => IsPbkdf2Key("pbkdf2_hmacsha1", test), applies: (_, test) => Iterations(test) > 100_000);

    [TestCaseSource(nameof(Pbes2Files))]
    public Task Pbes2Decryption(string file) => Check(file, (_, test) => {
        byte[] encrypted = EncryptedPrivateKeyInfo(file, test);
        return IsExpected(EncryptedPkcs8.Read(encrypted, PbePassword.FromBytes(Bytes(test, "password"))), test, "msg");
    });

    // The variants that this machine supports; the key sizes of a cipher have the same ones.
    private static IEnumerable<string> Variants(string family) => CipherAlgorithmRegistry
        .ByFamily(string.Format(CultureInfo.InvariantCulture, family, 128))
        .Where(cipher => cipher.SimdSupport is not null)
        .Select(cipher => cipher.Variant);

    private static bool IsTag(IMac mac, JsonElement group, JsonElement test)
    {
        byte[] tag = new byte[mac.MacSize];
        mac.Update(Bytes(test, "msg"));
        mac.Finalize(tag);
        return tag.AsSpan(0, group.GetProperty("tagSize").GetInt32() / 8).SequenceEqual(Bytes(test, "tag"));
    }

    private static bool IsPbkdf2Key(string file, JsonElement test) => IsExpected(
        Pbkdf2.DeriveKey(
            key => Hmac(file.Substring("pbkdf2_hmac".Length), key), Bytes(test, "password"), Bytes(test, "salt"),
            Iterations(test), test.GetProperty("dkLen").GetInt32()),
        test, "dk");

    private static int Iterations(JsonElement test) => test.GetProperty("iterationCount").GetInt32();

    private static IMac Hmac(string hash, byte[] key) => hash switch {
        "sha1" => new HmacSha1(key),
        "sha256" => new HmacSha256(key),
        "sha384" => new HmacSha384(key),
        "sha512" => new HmacSha512(key),
        "sha3_256" => new HmacSha3_256(key),
        "sha3_384" => new HmacSha3_384(key),
        "sha3_512" => new HmacSha3_512(key),
        _ => throw new NotSupportedException(hash)
    };

    private static SymmetricCipher CreateBlockCipher(string file, int keySize) => (file.Split('_')[0], keySize) switch {
        ("aes", 128) => Aes128.Create(),
        ("aes", 192) => Aes192.Create(),
        ("aes", 256) => Aes256.Create(),
        ("aria", 128) => Aria128.Create(),
        ("aria", 192) => Aria192.Create(),
        ("aria", 256) => Aria256.Create(),
        ("camellia", 128) => Camellia128.Create(),
        ("camellia", 192) => Camellia192.Create(),
        ("camellia", 256) => Camellia256.Create(),
        _ => throw new NotSupportedException($"{file} {keySize}")
    };

    // The name of a file is pbes2_hmac<hash>_aes_<key size>.
    private static byte[] EncryptedPrivateKeyInfo(string file, JsonElement test)
    {
        string[] name = file.Split('_');
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(PbeOids.Pbes2);
                using (writer.PushSequence())
                {
                    using (writer.PushSequence())
                    {
                        writer.WriteObjectIdentifier(PbeOids.Pbkdf2);
                        using (writer.PushSequence())
                        {
                            writer.WriteOctetString(Bytes(test, "salt"));
                            writer.WriteInteger(Iterations(test));
                            using (writer.PushSequence())
                            {
                                writer.WriteObjectIdentifier(name[1] switch {
                                    "hmacsha1" => PbeOids.HmacWithSha1,
                                    "hmacsha256" => PbeOids.HmacWithSha256,
                                    "hmacsha384" => PbeOids.HmacWithSha384,
                                    "hmacsha512" => PbeOids.HmacWithSha512,
                                    _ => throw new NotSupportedException(file)
                                });
                                writer.WriteNull();
                            }
                        }
                    }

                    using (writer.PushSequence())
                    {
                        writer.WriteObjectIdentifier(name[3] switch {
                            "128" => PbeOids.Aes128Cbc,
                            "192" => PbeOids.Aes192Cbc,
                            "256" => PbeOids.Aes256Cbc,
                            _ => throw new NotSupportedException(file)
                        });
                        writer.WriteOctetString(Bytes(test, "iv"));
                    }
                }
            }

            writer.WriteOctetString(Bytes(test, "ct"));
        }

        return writer.Encode();
    }
}

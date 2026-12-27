// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using Cryptography.Tests.Cipher;
using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.Cipher;
using CryptoHives.Foundation.Security.Cryptography.Hash;
using CryptoHives.Foundation.Security.Cryptography.Kdf;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using NUnit.Framework;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static Cryptography.Tests.AcvpFile;
using CH = CryptoHives.Foundation.Security.Cryptography;
using HashAlgorithm = System.Security.Cryptography.HashAlgorithm;

/// <summary>
/// The hash functions, ciphers, message authentication codes and key derivation functions with the vectors of the NIST ACVP server.
/// </summary>
/// <remarks>The library works on bytes, so cases with other bit lengths are skipped.</remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
internal class SymmetricAcvpTests
{
    private static readonly SimdSupport[] _aesTiers = [.. CipherAlgorithmRegistry.SimdTiers("AES-128-CBC")];

    private static readonly SimdSupport[] _gcmSivTiers = [.. CipherAlgorithmRegistry.SimdTiers("AES-128-GCM-SIV")];

    [Test]
    public async Task AsconHash()
    {
        foreach ((_, JsonElement test) in await AcvpFile.AsconHash256.Read((_, test) => IsWholeBytes(test, "len")).ConfigureAwait(false))
        {
            Assert.That(CH.Hash.AsconHash256.HashData(Message(test)), Is.EqualTo(Bytes(test, "md")), Id(test));
        }
    }

    [Test]
    public async Task AsconXof()
    {
        foreach ((_, JsonElement test) in await AcvpFile.AsconXof128.Read((_, test) => IsWholeBytes(test, "len")).ConfigureAwait(false))
        {
            int bits = Number(test, "outLen");
            using var xof = new AsconXof128((bits + 7) / 8);
            byte[] output = xof.ComputeHash(Message(test));
            KeepLowBits(output, bits);

            Assert.That(output, Is.EqualTo(Bytes(test, "md")), Id(test));
        }
    }

    // The library always creates and checks the whole tag, and has no option to mask the nonce with a second key.
    [Test]
    public async Task AsconAead()
    {
        foreach ((_, JsonElement test) in await AcvpFile.AsconAead128
            .Read((_, test) => IsWholeBytes(test, "payloadLen", "adLen")).ConfigureAwait(false))
        {
            byte[] nonce = Bytes(test, "nonce");
            byte[] mask = Bytes(test, "secondKey");
            for (int i = 0; i < mask.Length; i++) nonce[i] ^= mask[i];

            byte[] plaintext = Bytes(test, "pt");
            byte[] associatedData = Bytes(test, "ad");
            byte[] ciphertext = new byte[plaintext.Length];
            byte[] tag = new byte[16];
            using var cipher = CH.Cipher.AsconAead128.Create(Bytes(test, "key"));
            cipher.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);
            byte[] decrypted = new byte[plaintext.Length];

            Assert.That(ciphertext, Is.EqualTo(Bytes(test, "ct")), Id(test));
            Assert.That(cipher.Decrypt(nonce, ciphertext, tag, decrypted, associatedData), Is.True, Id(test));
            Assert.That(decrypted, Is.EqualTo(plaintext), Id(test));

            int tagBits = Number(test, "tagLen");
            byte[] truncated = tag.AsSpan(0, (tagBits + 7) / 8).ToArray();
            KeepLowBits(truncated, tagBits);
            Assert.That(truncated.AsSpan().SequenceEqual(Bytes(test, "tag")), Is.EqualTo(IsValid(test)), Id(test));
        }
    }

    [Test]
    public async Task CShake([Values(128, 256)] int strength)
    {
        foreach ((_, JsonElement test) in await CShakeFile(strength)
            .Read((group, test) => Text(group, "testType") == "AFT" && IsWholeBytes(test, "len")).ConfigureAwait(false))
        {
            byte[] output = CShake(
                strength, Message(test), Number(test, "outLen"),
                Encoding.ASCII.GetBytes(Text(test, "functionName")), Encoding.ASCII.GetBytes(Text(test, "customization")));

            Assert.That(output, Is.EqualTo(Bytes(test, "md")), Id(test));
        }
    }

    // The output length and the customization of each step come from the output of the step before.
    [Test]
    public async Task CShakeMonteCarlo([Values(128, 256)] int strength)
    {
        foreach ((JsonElement group, JsonElement test) in await CShakeFile(strength)
            .Read((group, _) => Text(group, "testType") == "MCT").ConfigureAwait(false))
        {
            int minimum = Number(group, "minOutLen");
            int maximum = Number(group, "maxOutLen");
            Assert.That(Number(group, "outLenIncrement"), Is.EqualTo(1));

            byte[] output = Bytes(test, "msg");
            int bits = maximum;
            byte[] customization = [];
            foreach (JsonElement result in test.GetProperty("resultsArray").EnumerateArray())
            {
                int outputBits = 0;
                for (int i = 0; i < 1000; i++)
                {
                    byte[] state = new byte[18];
                    output.AsSpan(0, Math.Min(output.Length, 16)).CopyTo(state);
                    outputBits = bits;
                    output = CShake(strength, state.AsSpan(0, 16).ToArray(), outputBits, [], customization);

                    ushort last = LastBits(output, outputBits);
                    BinaryPrimitives.WriteUInt16BigEndian(state.AsSpan(16), last);
                    bits = minimum + (last % (maximum - minimum + 1));
                    customization = Array.ConvertAll(state, value => (byte)('A' + (value % 26)));
                }

                Assert.That(outputBits, Is.EqualTo(Number(result, "outLen")));
                Assert.That(output, Is.EqualTo(Bytes(result, "md")));
            }
        }
    }

    // The library has no ParallelHash with arbitrary output length.
    [Test]
    public async Task ParallelHashDigest([Values(128, 256)] int strength)
    {
        AcvpFile file = strength == 128 ? ParallelHash128 : ParallelHash256;
        foreach ((_, JsonElement test) in await file.Read((group, test) =>
            Text(group, "testType") == "AFT" && !group.GetProperty("xof").GetBoolean() && IsWholeBytes(test, "len", "outLen"))
            .ConfigureAwait(false))
        {
            byte[] output = new byte[Number(test, "outLen") / 8];
            byte[] customization = Encoding.ASCII.GetBytes(Text(test, "customization"));
            if (strength == 128) ParallelHash.ComputeHash128(output, Message(test), Number(test, "blockSize"), customization);
            else ParallelHash.ComputeHash256(output, Message(test), Number(test, "blockSize"), customization);

            Assert.That(output, Is.EqualTo(Bytes(test, "md")), Id(test));
        }
    }

    // SP 800-108 uses the label as the customization. The KMAC files themselves have almost no case with whole bytes.
    [Test]
    public async Task Kmac([Values(128, 256)] int strength)
    {
        foreach ((_, JsonElement test) in await KmacKdf.Read((group, test) =>
            Text(group, "macMode") == $"KMAC-{strength}" && IsWholeBytes(test, "derivedKeyLength")).ConfigureAwait(false))
        {
            byte[] key = Bytes(test, "keyDerivationKey");
            byte[] label = Bytes(test, "label");
            int size = Number(test, "derivedKeyLength") / 8;
            using HashAlgorithm mac = strength == 128 ? new KMac128(key, size, label) : new KMac256(key, size, label);

            Assert.That(mac.ComputeHash(Bytes(test, "context")), Is.EqualTo(Bytes(test, "derivedKey")), Id(test));
        }
    }

    [Test]
    public async Task GcmSiv([ValueSource(nameof(_gcmSivTiers))] SimdSupport tier)
    {
        foreach ((JsonElement group, JsonElement test) in await AcvpFile.AesGcmSiv.Read().ConfigureAwait(false))
        {
            Assert.That(Number(group, "keyLen"), Is.EqualTo(128));
            using IAeadCipher cipher = AesGcmSiv128.Create(tier, Bytes(test, "key"));
            byte[] nonce = Bytes(test, "iv");
            byte[] associatedData = Bytes(test, "aad");
            byte[] combined = Bytes(test, "ct");
            byte[] ciphertext = combined.AsSpan(0, combined.Length - cipher.TagSizeBytes).ToArray();
            byte[] tag = combined.AsSpan(ciphertext.Length).ToArray();

            byte[] plaintext = new byte[ciphertext.Length];
            bool isValid = cipher.Decrypt(nonce, ciphertext, tag, plaintext, associatedData);
            Assert.That(isValid, Is.EqualTo(IsValid(test)), Id(test));
            if (!isValid) continue;

            byte[] encrypted = new byte[plaintext.Length];
            byte[] computedTag = new byte[tag.Length];
            cipher.Encrypt(nonce, plaintext, encrypted, computedTag, associatedData);

            Assert.That(plaintext, Is.EqualTo(Bytes(test, "pt")), Id(test));
            Assert.That(encrypted, Is.EqualTo(ciphertext), Id(test));
            Assert.That(computedTag, Is.EqualTo(tag), Id(test));
        }
    }

    // The library supports only nonces of 96 bits.
    [Test]
    public async Task Gmac()
    {
        foreach ((JsonElement group, JsonElement test) in await AcvpFile.AesGmac
            .Read((group, _) => Number(group, "ivLen") == 96).ConfigureAwait(false))
        {
            using var mac = new CH.Mac.AesGmac(Bytes(test, "key"));
            byte[] tag = mac.ComputeTag(Bytes(test, "iv"), Bytes(test, "aad"));

            bool isEqual = tag.AsSpan(0, Number(group, "tagLen") / 8).SequenceEqual(Bytes(test, "tag"));
            Assert.That(isEqual, Is.EqualTo(IsValid(test)), Id(test));
        }
    }

    [Test]
    public Task Ctr([Values(128, 192, 256)] int keySize, [ValueSource(nameof(_aesTiers))] SimdSupport tier)
        => Aes(AcvpFile.AesCtr, CipherMode.CTR, keySize, tier);

    [Test]
    public Task CiphertextStealing([Values(128, 192, 256)] int keySize, [ValueSource(nameof(_aesTiers))] SimdSupport tier)
        => Aes(AesCts, CipherMode.CTS, keySize, tier);

    // The secret is extended with the auxiliary secret t, which makes the key derivation hybrid.
    [Explicit("Slow: a large download.")]
    [Category("Slow")]
    [Test]
    public async Task HkdfKey([Values("SHA2-256", "SHA2-384", "SHA2-512", "SHA3-256", "SHA3-384", "SHA3-512")] string hash)
    {
        foreach ((JsonElement group, JsonElement test) in await AcvpFile.Hkdf
            .Read((group, _) => Text(Configuration(group), "hmacAlg") == hash).ConfigureAwait(false))
        {
            bool isMultiple = group.GetProperty("multiExpansion").GetBoolean();
            JsonElement parameter = test.GetProperty(isMultiple ? "kdfMultiExpansionParameter" : "kdfParameter");
            byte[] secret = [.. Bytes(parameter, "z"), .. Bytes(parameter, "t")];
            byte[] key = CH.Kdf.Hkdf.Extract(value => Hmac(hash, value), secret, Bytes(parameter, "salt"));

            bool isEqual;
            if (isMultiple)
            {
                isEqual = parameter.GetProperty("iterationParameters").EnumerateArray()
                    .Zip(test.GetProperty("dkms").EnumerateArray(), (iteration, expected) =>
                        IsKey(iteration, Bytes(iteration, "fixedInfo"), TestHelpers.FromHexString(expected.GetString()!)))
                    .ToList().TrueForAll(result => result);
            }
            else
            {
                Assert.That(Text(parameter, "fixedInfoPattern"), Is.EqualTo("uPartyInfo||vPartyInfo||l"));
                isEqual = IsKey(parameter, FixedInfo(test, parameter), Bytes(test, "dkm"));
            }

            Assert.That(isEqual, Is.EqualTo(IsValid(test)), Id(test));

            bool IsKey(JsonElement length, byte[] info, byte[] expected) => CH.Kdf.Hkdf
                .Expand(value => Hmac(hash, value), key, Number(length, "l") / 8, info).AsSpan().SequenceEqual(expected);
        }

        static JsonElement Configuration(JsonElement group)
            => group.TryGetProperty("kdfConfiguration", out JsonElement single) && single.ValueKind == JsonValueKind.Object
                ? single : group.GetProperty("kdfMultiExpansionConfiguration");
    }

    // The library has neither HMAC with SHA-224 nor this function with KMAC.
    [Test]
    public async Task ConcatKdfKey([Values("SHA2-224", "SHA2-512", "SHA3-512", "HMAC-SHA2-512", "HMAC-SHA3-512")] string function)
    {
        foreach ((JsonElement group, JsonElement test) in await AcvpFile.ConcatKdf
            .Read((group, _) => Text(group.GetProperty("kdfConfiguration"), "auxFunction") == function).ConfigureAwait(false))
        {
            JsonElement parameter = test.GetProperty("kdfParameter");
            Assert.That(Text(parameter, "fixedInfoPattern"), Is.EqualTo("t||uPartyInfo||vPartyInfo||l"));
            byte[] secret = Bytes(parameter, "z");
            byte[] info = [.. Bytes(parameter, "t"), .. FixedInfo(test, parameter)];
            int size = Number(parameter, "l") / 8;

            byte[] key;
            if (function.StartsWith("HMAC-", StringComparison.Ordinal))
            {
                key = CH.Kdf.ConcatKdf.DeriveKey(
                    value => Hmac(function.Substring("HMAC-".Length), value), secret, size, info, Bytes(parameter, "salt"));
            }
            else
            {
                using HashAlgorithm algorithm = function switch {
                    "SHA2-224" => SHA224.Create(),
                    "SHA2-512" => SHA512.Create(),
                    _ => SHA3_512.Create()
                };
                key = CH.Kdf.ConcatKdf.DeriveKey(algorithm, secret, size, info);
            }

            Assert.That(key.AsSpan().SequenceEqual(Bytes(test, "dkm")), Is.EqualTo(IsValid(test)), Id(test));
        }
    }

    private static async Task Aes(AcvpFile file, CipherMode mode, int keySize, SimdSupport tier)
    {
        foreach ((_, JsonElement test) in await file
            .Read((group, test) => Number(group, "keyLen") == keySize && IsWholeBytes(test, "payloadLen")).ConfigureAwait(false))
        {
            using SymmetricCipher aes = keySize switch {
                128 => Aes128.Create(tier),
                192 => Aes192.Create(tier),
                _ => Aes256.Create(tier),
            };
            aes.Mode = mode;
            aes.Padding = PaddingMode.None;
            aes.Key = Bytes(test, "key");
            aes.IV = Bytes(test, "iv");

            Assert.That(aes.Encrypt(Bytes(test, "pt")), Is.EqualTo(Bytes(test, "ct")), Id(test));
            Assert.That(aes.Decrypt(Bytes(test, "ct")), Is.EqualTo(Bytes(test, "pt")), Id(test));
        }
    }

    private static AcvpFile CShakeFile(int strength) => strength == 128 ? AcvpFile.CShake128 : AcvpFile.CShake256;

    // ACVP stores the bits of an incomplete last byte in the high positions, FIPS 202 has them in the low ones.
    private static byte[] CShake(int strength, byte[] message, int bits, byte[] functionName, byte[] customization)
    {
        int size = (bits + 7) / 8;
        using HashAlgorithm algorithm = strength == 128
            ? CH.Hash.CShake128.Create(size, functionName, customization)
            : CH.Hash.CShake256.Create(size, functionName, customization);
        byte[] output = algorithm.ComputeHash(message);
        output[size - 1] = (byte)((output[size - 1] << ((size * 8) - bits)) & 0xff);
        return output;
    }

    private static ushort LastBits(byte[] value, int bits)
    {
        int last = (value[^3] << 16) | (value[^2] << 8) | value[^1];
        return (ushort)((last >> ((value.Length * 8) - bits)) & 0xffff);
    }

    private static void KeepLowBits(byte[] value, int bits)
    {
        if (bits % 8 != 0) value[^1] &= (byte)((1 << (bits % 8)) - 1);
    }

    // An empty message is given as one zero byte.
    private static byte[] Message(JsonElement test) => Bytes(test, "msg").AsSpan(0, Number(test, "len") / 8).ToArray();

    private static byte[] FixedInfo(JsonElement test, JsonElement parameter)
    {
        JsonElement partyU = test.GetProperty("fixedInfoPartyU");
        JsonElement partyV = test.GetProperty("fixedInfoPartyV");
        byte[] length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, Number(parameter, "l"));
        return [
            .. Bytes(partyU, "partyId"), .. Bytes(partyU, "ephemeralData"),
            .. Bytes(partyV, "partyId"), .. Bytes(partyV, "ephemeralData"), .. length];
    }

    private static IMac Hmac(string hash, byte[] key) => hash switch {
        "SHA2-256" => new HmacSha256(key),
        "SHA2-384" => new HmacSha384(key),
        "SHA2-512" => new HmacSha512(key),
        "SHA3-256" => new HmacSha3_256(key),
        "SHA3-384" => new HmacSha3_384(key),
        "SHA3-512" => new HmacSha3_512(key),
        _ => throw new NotSupportedException(hash)
    };

    private static string Id(JsonElement test) => $"tcId {Number(test, "tcId")}";
}

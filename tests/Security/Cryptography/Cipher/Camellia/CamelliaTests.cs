// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Cipher.Camellia;

using CryptoHives.Foundation.Security.Cryptography.Cipher;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

/// <summary>
/// Tests for Camellia cipher using the test vectors of RFC 3713 and of the designers.
/// </summary>
/// <remarks>
/// Test vectors from RFC 3713, Appendix A, and from <c>t_camellia.txt</c> by NTT.
/// See: https://www.rfc-editor.org/rfc/rfc3713 and https://info.isl.ntt.co.jp/crypt/eng/camellia/technology/
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CamelliaTests
{
    private const string NttPageUrl = "https://info.isl.ntt.co.jp/crypt/eng/camellia/technology/";

    // The file has no license, so there is no mirror and build servers skip the test.
    private static readonly TestDownload _nttVectors = new(
        ("https://info.isl.ntt.co.jp/crypt/eng/camellia/dl/cryptrec/t_camellia.txt",
         "035c98319fa10e93f86f0fd2f1739c28b23d90d3cf15aa4e8b925b0513765b7e"));

    // ========================================================================
    // RFC 3713 Appendix A - 128-bit key
    // ========================================================================

    /// <summary>
    /// RFC 3713 Appendix A.1: Camellia-128 encryption.
    /// </summary>
    [Test]
    public void Rfc3713Camellia128Encrypt()
    {
        byte[] key = FromHex("0123456789abcdeffedcba9876543210");
        byte[] plaintext = FromHex("0123456789abcdeffedcba9876543210");
        byte[] expected = FromHex("67673138549669730857065648eabe43");

        using var cam = Camellia128.Create();
        cam.Mode = CipherMode.ECB;
        cam.Padding = PaddingMode.None;
        cam.Key = key;
        cam.IV = new byte[16];

        byte[] ciphertext = cam.Encrypt(plaintext);

        Assert.That(ciphertext, Is.EqualTo(expected));
    }

    /// <summary>
    /// RFC 3713 Appendix A.1: Camellia-128 decryption.
    /// </summary>
    [Test]
    public void Rfc3713Camellia128Decrypt()
    {
        byte[] key = FromHex("0123456789abcdeffedcba9876543210");
        byte[] ciphertext = FromHex("67673138549669730857065648eabe43");
        byte[] expected = FromHex("0123456789abcdeffedcba9876543210");

        using var cam = Camellia128.Create();
        cam.Mode = CipherMode.ECB;
        cam.Padding = PaddingMode.None;
        cam.Key = key;
        cam.IV = new byte[16];

        byte[] plaintext = cam.Decrypt(ciphertext);

        Assert.That(plaintext, Is.EqualTo(expected));
    }

    // ========================================================================
    // RFC 3713 Appendix A - 192-bit key
    // ========================================================================

    /// <summary>
    /// RFC 3713 Appendix A.2: Camellia-192 encryption.
    /// </summary>
    [Test]
    public void Rfc3713Camellia192Encrypt()
    {
        byte[] key = FromHex("0123456789abcdeffedcba98765432100011223344556677");
        byte[] plaintext = FromHex("0123456789abcdeffedcba9876543210");
        byte[] expected = FromHex("b4993401b3e996f84ee5cee7d79b09b9");

        using var cam = Camellia192.Create();
        cam.Mode = CipherMode.ECB;
        cam.Padding = PaddingMode.None;
        cam.Key = key;
        cam.IV = new byte[16];

        byte[] ciphertext = cam.Encrypt(plaintext);

        Assert.That(ciphertext, Is.EqualTo(expected));
    }

    /// <summary>
    /// RFC 3713 Appendix A.2: Camellia-192 decryption.
    /// </summary>
    [Test]
    public void Rfc3713Camellia192Decrypt()
    {
        byte[] key = FromHex("0123456789abcdeffedcba98765432100011223344556677");
        byte[] ciphertext = FromHex("b4993401b3e996f84ee5cee7d79b09b9");
        byte[] expected = FromHex("0123456789abcdeffedcba9876543210");

        using var cam = Camellia192.Create();
        cam.Mode = CipherMode.ECB;
        cam.Padding = PaddingMode.None;
        cam.Key = key;
        cam.IV = new byte[16];

        byte[] plaintext = cam.Decrypt(ciphertext);

        Assert.That(plaintext, Is.EqualTo(expected));
    }

    // ========================================================================
    // RFC 3713 Appendix A - 256-bit key
    // ========================================================================

    /// <summary>
    /// RFC 3713 Appendix A.3: Camellia-256 encryption.
    /// </summary>
    [Test]
    public void Rfc3713Camellia256Encrypt()
    {
        byte[] key = FromHex("0123456789abcdeffedcba987654321000112233445566778899aabbccddeeff");
        byte[] plaintext = FromHex("0123456789abcdeffedcba9876543210");
        byte[] expected = FromHex("9acc237dff16d76c20ef7c919e3a7509");

        using var cam = Camellia256.Create();
        cam.Mode = CipherMode.ECB;
        cam.Padding = PaddingMode.None;
        cam.Key = key;
        cam.IV = new byte[16];

        byte[] ciphertext = cam.Encrypt(plaintext);

        Assert.That(ciphertext, Is.EqualTo(expected));
    }

    /// <summary>
    /// RFC 3713 Appendix A.3: Camellia-256 decryption.
    /// </summary>
    [Test]
    public void Rfc3713Camellia256Decrypt()
    {
        byte[] key = FromHex("0123456789abcdeffedcba987654321000112233445566778899aabbccddeeff");
        byte[] ciphertext = FromHex("9acc237dff16d76c20ef7c919e3a7509");
        byte[] expected = FromHex("0123456789abcdeffedcba9876543210");

        using var cam = Camellia256.Create();
        cam.Mode = CipherMode.ECB;
        cam.Padding = PaddingMode.None;
        cam.Key = key;
        cam.IV = new byte[16];

        byte[] plaintext = cam.Decrypt(ciphertext);

        Assert.That(plaintext, Is.EqualTo(expected));
    }

    // ========================================================================
    // NTT test vectors
    // ========================================================================

    /// <summary>
    /// Encrypts and decrypts all blocks of the NTT file for one key size.
    /// </summary>
    [Test]
    public async Task NttVectors([Values(128, 192, 256)] int keySize)
    {
        List<(byte[] Key, byte[] Plaintext, byte[] Ciphertext)> vectors = await ReadNttVectors(keySize).ConfigureAwait(false);

        // 10 keys with 128 blocks each
        Assert.That(vectors, Has.Count.EqualTo(1280));
        foreach ((byte[] key, byte[] plaintext, byte[] ciphertext) in vectors)
        {
            using SymmetricCipher cam = CreateCamellia(keySize);
            cam.Mode = CipherMode.ECB;
            cam.Padding = PaddingMode.None;
            cam.Key = key;
            cam.IV = new byte[16];

            Assert.That(cam.Encrypt(plaintext), Is.EqualTo(ciphertext));
            Assert.That(cam.Decrypt(ciphertext), Is.EqualTo(plaintext));
        }
    }

    // ========================================================================
    // Round-trip tests
    // ========================================================================

    /// <summary>
    /// Verifies Camellia-128 ECB round-trip.
    /// </summary>
    [Test]
    public void RoundTripEcb128()
    {
        byte[] key = FromHex("0123456789abcdeffedcba9876543210");
        byte[] plaintext = FromHex("00112233445566778899aabbccddeeff");

        using var enc = Camellia128.Create();
        enc.Mode = CipherMode.ECB;
        enc.Padding = PaddingMode.None;
        enc.Key = key;
        enc.IV = new byte[16];
        byte[] ciphertext = enc.Encrypt(plaintext);

        using var dec = Camellia128.Create();
        dec.Mode = CipherMode.ECB;
        dec.Padding = PaddingMode.None;
        dec.Key = key;
        dec.IV = new byte[16];
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    /// <summary>
    /// Verifies Camellia-256 CBC round-trip with padding.
    /// </summary>
    [Test]
    public void RoundTripCbc256()
    {
        byte[] key = FromHex("0123456789abcdeffedcba987654321000112233445566778899aabbccddeeff");
        byte[] iv = FromHex("00112233445566778899aabbccddeeff");
        byte[] plaintext = FromHex(
            "0123456789abcdeffedcba98765432100011223344556677fedcba9876543210");

        using var enc = Camellia256.Create();
        enc.Mode = CipherMode.CBC;
        enc.Padding = PaddingMode.PKCS7;
        enc.Key = key;
        enc.IV = iv;
        byte[] ciphertext = enc.Encrypt(plaintext);

        using var dec = Camellia256.Create();
        dec.Mode = CipherMode.CBC;
        dec.Padding = PaddingMode.PKCS7;
        dec.Key = key;
        dec.IV = iv;
        byte[] decrypted = dec.Decrypt(ciphertext);

        Assert.That(decrypted, Is.EqualTo(plaintext));
    }

    /// <summary>
    /// Verifies Camellia-128 CTR round-trip with non-block-aligned data.
    /// </summary>
    [Test]
    public void RoundTripCtr128()
    {
        byte[] key = FromHex("0123456789abcdeffedcba9876543210");
        byte[] nonce = FromHex("fedcba98765432100123456789abcdef");
        byte[] plaintext = FromHex("0102030405060708090a0b0c0d0e0f101112131415");

        using var enc = Camellia128.Create();
        enc.Mode = CipherMode.CTR;
        enc.Padding = PaddingMode.None;
        enc.Key = key;
        enc.IV = nonce;
        byte[] ciphertext = enc.Encrypt(plaintext);

        using var dec = Camellia128.Create();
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
    /// Cross-validates Camellia-128 ECB encryption with BouncyCastle CamelliaEngine.
    /// </summary>
    [Test]
    public void CrossValidateWithBouncyCastle128()
    {
        byte[] key = FromHex("0123456789abcdeffedcba9876543210");
        byte[] plaintext = FromHex("0123456789abcdeffedcba9876543210");

        using var cam = Camellia128.Create();
        cam.Mode = CipherMode.ECB;
        cam.Padding = PaddingMode.None;
        cam.Key = key;
        cam.IV = new byte[16];
        byte[] managed = cam.Encrypt(plaintext);

        var bcEngine = new Org.BouncyCastle.Crypto.Engines.CamelliaEngine();
        bcEngine.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        byte[] bcOutput = new byte[16];
        bcEngine.ProcessBlock(plaintext, 0, bcOutput, 0);

        Assert.That(managed, Is.EqualTo(bcOutput), "Camellia-128 output mismatch with BouncyCastle");
    }

    /// <summary>
    /// Cross-validates Camellia-256 ECB encryption with BouncyCastle CamelliaEngine.
    /// </summary>
    [Test]
    public void CrossValidateWithBouncyCastle256()
    {
        byte[] key = FromHex("0123456789abcdeffedcba987654321000112233445566778899aabbccddeeff");
        byte[] plaintext = FromHex("0123456789abcdeffedcba9876543210");

        using var cam = Camellia256.Create();
        cam.Mode = CipherMode.ECB;
        cam.Padding = PaddingMode.None;
        cam.Key = key;
        cam.IV = new byte[16];
        byte[] managed = cam.Encrypt(plaintext);

        var bcEngine = new Org.BouncyCastle.Crypto.Engines.CamelliaEngine();
        bcEngine.Init(true, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
        byte[] bcOutput = new byte[16];
        bcEngine.ProcessBlock(plaintext, 0, bcOutput, 0);

        Assert.That(managed, Is.EqualTo(bcOutput), "Camellia-256 output mismatch with BouncyCastle");
    }

    // ========================================================================
    // Property tests
    // ========================================================================

    [Test]
    public void AlgorithmNameIsCamellia128()
    {
        using var cam = Camellia128.Create();
        Assert.That(cam.AlgorithmName, Is.EqualTo("Camellia-128"));
    }

    [Test]
    public void AlgorithmNameIsCamellia256()
    {
        using var cam = Camellia256.Create();
        Assert.That(cam.AlgorithmName, Is.EqualTo("Camellia-256"));
    }

    [Test]
    public void RejectsInvalidKeySize128()
    {
        using var cam = Camellia128.Create();
        Assert.Throws<System.Security.Cryptography.CryptographicException>(
            () => cam.Key = new byte[32]);
    }

    // ========================================================================
    // Helper
    // ========================================================================

    private static SymmetricCipher CreateCamellia(int keySize) => keySize switch {
        128 => Camellia128.Create(),
        192 => Camellia192.Create(),
        256 => Camellia256.Create(),
        _ => throw new ArgumentOutOfRangeException(nameof(keySize))
    };

    private static async Task<byte[]> DownloadNttVectors()
    {
        if (TestDownload.IsBuildServer) Assert.Ignore("The file of NTT is not downloaded on build servers.");

        try
        {
            return await _nttVectors.Get().ConfigureAwait(false);
        }
        catch (IgnoreException e)
        {
            Assert.Ignore(
                $"{e.Message}\nTo download the file by hand, open {NttPageUrl} in a browser, save t_camellia.txt from the "
                + $"section \"Test Vectors\" without changes, and name it {_nttVectors.LocalPath}");
            throw;
        }
    }

    private static async Task<List<(byte[] Key, byte[] Plaintext, byte[] Ciphertext)>> ReadNttVectors(int keySize)
    {
        string text = Encoding.ASCII.GetString(await DownloadNttVectors().ConfigureAwait(false));
        var vectors = new List<(byte[] Key, byte[] Plaintext, byte[] Ciphertext)>();
        byte[] key = [];
        byte[] plaintext = [];
        foreach (string line in text.Split('\n'))
        {
            // A line such as "P No.001 : 80 00 ..."; a key applies to all blocks up to the next key.
            int separator = line.IndexOf(':');
            if (separator < 0) continue;

            byte[] value = TestHelpers.FromHexString(line.Substring(separator + 1).Trim());
            switch (line[0])
            {
                case 'K':
                    key = value;
                    break;
                case 'P':
                    plaintext = value;
                    break;
                case 'C' when key.Length * 8 == keySize:
                    vectors.Add((key, plaintext, value));
                    break;
            }
        }

        return vectors;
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

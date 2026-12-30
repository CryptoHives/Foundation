// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.RSA;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Threading.Tasks;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;

/// <summary>
/// RSA signatures with PKCS#1 v1.5 and PSS, and the raw private-key operation, with the vectors of the NIST CAVP.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class RSACavpTests
{
    private static readonly ConcurrentDictionary<string, byte[][]> _keys = new();

    [Test]
    public async Task Pkcs1SignatureGeneration([Values(2048, 3072)] int bits, [Values("SHA224", "SHA256", "SHA384", "SHA512")] string hashName)
    {
        foreach (CavpVector vector in await SignatureVectors("SigGen15_186-3.txt", bits, hashName).ConfigureAwait(false))
        {
            var hashAlgorithm = new HashAlgorithmName(hashName);
            using RSAKeyParameters key = PrivateKey(vector);
            byte[] hash = CryptoHelper.HashData(hashAlgorithm, Value(vector, "Msg"));
            byte[] signature = Signature(vector);

            Assert.That(RSAPkcs1.Sign(hash, hashAlgorithm, key), Is.EqualTo(signature));
            Assert.That(RSAPkcs1.Verify(hash, signature, hashAlgorithm, key), Is.True);
        }
    }

    [Test]
    public async Task PssSignatureGeneration([Values(2048, 3072)] int bits, [Values("SHA224", "SHA256", "SHA384", "SHA512")] string hashName)
    {
        foreach (CavpVector vector in await SignatureVectors("SigGenPSS_186-3.txt", bits, hashName).ConfigureAwait(false))
        {
            var hashAlgorithm = new HashAlgorithmName(hashName);
            using RSAKeyParameters key = PrivateKey(vector);
            byte[] hash = CryptoHelper.HashData(hashAlgorithm, Value(vector, "Msg"));
            byte[] signature = Signature(vector);

            Assert.That(RSAPss.Verify(hash, signature, hashAlgorithm, key, SaltLength(vector)), Is.True);

            // Sign draws its own salt, so recover the encoded message of the vector and apply the private key to it.
            Assert.That(RSACore.PrivateOp(RSACore.PublicOp(signature, key), key), Is.EqualTo(signature));
        }
    }

    [Test]
    public async Task Pkcs1SignatureVerification(
        [Values(1024, 2048, 3072)] int bits, [Values("SHA1", "SHA224", "SHA256", "SHA384", "SHA512")] string hashName)
    {
        foreach (CavpVector vector in await SignatureVectors("SigVer15_186-3.rsp", bits, hashName).ConfigureAwait(false))
        {
            var hashAlgorithm = new HashAlgorithmName(hashName);
            using var key = new RSAKeyParameters(Value(vector, "n"), Exponent(vector));
            byte[] hash = CryptoHelper.HashData(hashAlgorithm, Value(vector, "Msg"));

            Assert.That(RSAPkcs1.Verify(hash, Signature(vector), hashAlgorithm, key), Is.EqualTo(IsPass(vector)), vector.Text("Result"));
        }
    }

    [Test]
    public async Task PssSignatureVerification(
        [Values(1024, 2048, 3072)] int bits, [Values("SHA1", "SHA224", "SHA256", "SHA384", "SHA512")] string hashName)
    {
        foreach (CavpVector vector in await SignatureVectors("SigVerPSS_186-3.rsp", bits, hashName).ConfigureAwait(false))
        {
            var hashAlgorithm = new HashAlgorithmName(hashName);
            using var key = new RSAKeyParameters(Value(vector, "n"), Exponent(vector));
            byte[] hash = CryptoHelper.HashData(hashAlgorithm, Value(vector, "Msg"));

            Assert.That(
                RSAPss.Verify(hash, Signature(vector), hashAlgorithm, key, SaltLength(vector)),
                Is.EqualTo(IsPass(vector)), vector.Text("Result"));
        }
    }

    [Test]
    public async Task DecryptionPrimitive([Values(1024, 2048)] int bits)
    {
        IReadOnlyList<CavpVector> vectors = await CavpArchive.RsaDecryptionPrimitive.Read("RSADPComponent800_56B.txt", "n").ConfigureAwait(false);
        CavpVector[] selected = [.. vectors.Where(v => v.Number("mod") == bits)];
        Assert.That(selected, Is.Not.Empty);

        foreach (CavpVector vector in selected)
        {
            using RSAKeyParameters key = PrivateKey(vector);
            byte[] ciphertext = ToBytes(ToInteger(vector, "c"));
            if (vector.Text("Result") == "Pass")
            {
                Assert.That(new BigInteger(ToLittleEndian(RSACore.PrivateOp(ciphertext, key))), Is.EqualTo(ToInteger(vector, "k")));
            }
            else
            {
                Assert.Throws<CryptographicException>(() => RSACore.PrivateOp(ciphertext, key));
            }
        }
    }

    private static async Task<CavpVector[]> SignatureVectors(string file, int bits, string hashName)
    {
        IReadOnlyList<CavpVector> vectors = await CavpArchive.Rsa.Read(file, "SHAAlg").ConfigureAwait(false);
        CavpVector[] selected = [.. vectors.Where(v => v.Number("mod") == bits && v.Text("SHAAlg") == hashName)];
        Assert.That(selected, Is.Not.Empty);
        return selected;
    }

    private static bool IsPass(CavpVector vector) => vector.Text("Result").StartsWith("P", StringComparison.Ordinal);

    // An empty salt is written as 00.
    private static int SaltLength(CavpVector vector) => vector.Text("SaltVal") == "00" ? 0 : vector.Bytes("SaltVal").Length;

    // Some files leave out leading zero digits.
    private static byte[] Value(CavpVector vector, string name, int digits = 0)
    {
        string text = vector.Text(name);
        return TestHelpers.FromHexString(text.PadLeft(Math.Max(digits, text.Length + (text.Length % 2)), '0'));
    }

    private static byte[] Signature(CavpVector vector) => Value(vector, "S", vector.Text("n").Length);

    private static byte[] Exponent(CavpVector vector) => ToBytes(ToInteger(vector, "e"));

    private static RSAKeyParameters PrivateKey(CavpVector vector)
    {
        byte[][] values = _keys.GetOrAdd(vector.Text("n"), _ => {
            BigInteger n = ToInteger(vector, "n");
            BigInteger e = ToInteger(vector, "e");
            BigInteger d = ToInteger(vector, "d");
            BigInteger p = FindFactor(n, e, d);
            BigInteger q = n / p;
            return Array.ConvertAll([n, e, d, p, q, d % (p - 1), d % (q - 1), BigInteger.ModPow(q, p - 2, p)], ToBytes);
        });

        return RSATestKey.Create(Array.ConvertAll(values, value => (byte[])value.Clone()));
    }

    /// <summary>
    /// Finds a prime factor of n from both exponents (NIST SP 800-56B Appendix C), since the files have no primes.
    /// </summary>
    private static BigInteger FindFactor(BigInteger n, BigInteger e, BigInteger d)
    {
        BigInteger odd = (e * d) - 1;
        int twos = 0;
        while (odd.IsEven)
        {
            odd >>= 1;
            twos++;
        }

        for (int g = 2; g < 100; g++)
        {
            BigInteger y = BigInteger.ModPow(g, odd, n);
            for (int i = 0; i < twos && !y.IsOne && y != n - 1; i++)
            {
                BigInteger x = BigInteger.ModPow(y, 2, n);
                if (x.IsOne) return BigInteger.GreatestCommonDivisor(y - 1, n);

                y = x;
            }
        }

        throw new ArgumentException("The exponents do not belong to the modulus.");
    }

    private static BigInteger ToInteger(CavpVector vector, string name) => new(ToLittleEndian(Value(vector, name)));

    // The additional zero byte keeps the number positive.
    private static byte[] ToLittleEndian(byte[] bigEndian)
    {
        byte[] result = new byte[bigEndian.Length + 1];
        bigEndian.CopyTo(result, 1);
        Array.Reverse(result);
        return result;
    }

    private static byte[] ToBytes(BigInteger value)
    {
        byte[] bytes = value.ToByteArray();
        Array.Reverse(bytes);
        return bytes.Length > 1 && bytes[0] == 0 ? bytes.AsSpan(1).ToArray() : bytes;
    }
}

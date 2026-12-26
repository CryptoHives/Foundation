// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.EC;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Utilities;
using CryptographicException = System.Security.Cryptography.CryptographicException;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ECDsaCipherTests
{
    [TestCase("nistP256", "P-256")]
    [TestCase("nistP384", "P-384")]
    [TestCase("nistP521", "P-521")]
    [TestCase("brainpoolP256r1", "brainpoolP256r1")]
    [TestCase("brainpoolP384r1", "brainpoolP384r1")]
    [TestCase("brainpoolP512r1", "brainpoolP512r1")]
    [TestCase("secp256k1", "secp256k1")]
    public void DeterministicSignatureMatchesBouncyCastle(string curveName, string referenceName)
    {
        using var cipher = new ECDsaCipher(curveName);
        int size = (cipher.KeySizeBits + 7) / 8;
        IDigest digest = cipher.KeySizeBits switch {
            256 => new Sha256Digest(),
            384 => new Sha384Digest(),
            _ => new Sha512Digest()
        };
        byte[] hash = new byte[digest.GetDigestSize()];
        for (int i = 0; i < hash.Length; i++) hash[i] = (byte)(0xFF - i);

        var domain = new ECDomainParameters(ECNamedCurveTable.GetByName(referenceName));
        var signer = new ECDsaSigner(new HMacDsaKCalculator(digest));
        signer.Init(true, new ECPrivateKeyParameters(new BigInteger(1, cipher.ExportPrivateKey()), domain));
        BigInteger[] expected = signer.GenerateSignature(hash);

        byte[] signature = cipher.SignHash(hash);

        Assert.That(
            signature,
            Is.EqualTo(Arrays.Concatenate(
                BigIntegers.AsUnsignedByteArray(size, expected[0]), BigIntegers.AsUnsignedByteArray(size, expected[1]))));
        Assert.That(cipher.VerifyHash(hash, signature), Is.True);
    }

    [Test]
    public void ImportRejectsInvalidKeyAndKeepsCurrentKey([Values("nistP256", "nistP521", "secp256k1")] string curveName)
    {
        using var source = new ECDsaCipher(curveName);
        using var other = new ECDsaCipher(curveName);
        using var cipher = new ECDsaCipher(curveName);
        var (currentX, _) = cipher.ExportPublicKey();
        byte[] d = source.ExportPrivateKey()!;
        var (x, y) = source.ExportPublicKey();
        byte[] offCurve = (byte[])y.Clone();
        offCurve[^1] ^= 1;

        Assert.Throws<CryptographicException>(() => cipher.ImportPublicKey(x, offCurve, curveName));
        Assert.Throws<CryptographicException>(() => cipher.ImportKey(d, x, offCurve, curveName));
        Assert.Throws<CryptographicException>(() => cipher.ImportKey(other.ExportPrivateKey()!, x, y, curveName));
        Assert.Throws<CryptographicException>(() => cipher.ImportKey(new byte[d.Length], x, y, curveName));
        Assert.Throws<CryptographicException>(() => cipher.ImportKey(ECDsaCipher.ResolveCurve(curveName).N, x, y, curveName));
        Assert.That(cipher.ExportPublicKey().x, Is.EqualTo(currentX));
        Assert.That(cipher.HasPrivateKey, Is.True);

        cipher.ImportKey(d, x, y, curveName);
        Assert.That(cipher.ExportPublicKey().x, Is.EqualTo(x));
    }
}

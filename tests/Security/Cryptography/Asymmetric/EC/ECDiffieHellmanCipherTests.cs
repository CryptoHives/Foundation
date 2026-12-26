// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.EC;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities;
using System.Security.Cryptography;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ECDiffieHellmanCipherTests
{
    [TestCase("nistP256", "P-256")]
    [TestCase("nistP384", "P-384")]
    [TestCase("nistP521", "P-521")]
    [TestCase("brainpoolP256r1", "brainpoolP256r1")]
    [TestCase("brainpoolP384r1", "brainpoolP384r1")]
    [TestCase("brainpoolP512r1", "brainpoolP512r1")]
    [TestCase("secp256k1", "secp256k1")]
    public void SharedSecretMatchesBouncyCastle(string curveName, string referenceName)
    {
        using var cipher = new ECDiffieHellmanCipher();
        cipher.GenerateKeyPair(curveName);
        (byte[] x, byte[] y) = cipher.ExportPublicKey();

        var domain = new ECDomainParameters(ECNamedCurveTable.GetByName(referenceName));
        var generator = new ECKeyPairGenerator();
        generator.Init(new ECKeyGenerationParameters(domain, new SecureRandom()));
        var other = generator.GenerateKeyPair();
        var otherPublic = ((ECPublicKeyParameters)other.Public).Q.Normalize();

        var agreement = new ECDHBasicAgreement();
        agreement.Init(other.Private);
        var publicKey = new ECPublicKeyParameters(domain.Curve.CreatePoint(new(1, x), new(1, y)), domain);
        byte[] expected = BigIntegers.AsUnsignedByteArray(agreement.GetFieldSize(), agreement.CalculateAgreement(publicKey));

        byte[] secret = cipher.DeriveSharedSecret(
            otherPublic.AffineXCoord.GetEncoded(), otherPublic.AffineYCoord.GetEncoded());

        Assert.That(secret, Is.EqualTo(expected));
    }

    [Test]
    public void PublicKeyNotOnTheCurveThrows()
    {
        using var cipher = new ECDiffieHellmanCipher();
        cipher.GenerateKeyPair("nistP256");
        byte[] one = new byte[32];
        one[31] = 1;

        Assert.Throws<CryptographicException>(() => cipher.DeriveSharedSecret(one, one));
    }

    [Test]
    public void MissingKeyThrows()
    {
        using var cipher = new ECDiffieHellmanCipher();

        Assert.Throws<CryptographicException>(() => cipher.ExportPublicKey());
        Assert.Throws<CryptographicException>(() => cipher.DeriveSharedSecret(new byte[32], new byte[32]));
    }
}

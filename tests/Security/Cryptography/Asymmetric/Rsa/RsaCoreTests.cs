// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.Rsa;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using Org.BouncyCastle.Math;
using System;
using System.Security.Cryptography;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class RsaCoreTests
{
    [Test]
    public void OperationsMatchModularExponentiation([Values(1024, 2048, 2049, 3072, 4096)] int bits)
    {
        byte[][] values = RsaTestKey.Values(bits);
        using RsaKeyParameters key = RsaTestKey.Create(bits);
        byte[] message = new byte[key.Modulus.Length];
        message[^1] = 0xFF;
        message[^2] = 0xAB;

        Assert.That(ToInteger(RsaCore.PublicOp(message, key)), Is.EqualTo(ToInteger(message).ModPow(ToInteger(values[1]), ToInteger(values[0]))));
        Assert.That(ToInteger(RsaCore.PrivateOp(message, key)), Is.EqualTo(ToInteger(message).ModPow(ToInteger(values[2]), ToInteger(values[0]))));
    }

    [TestCase(0)]
    [TestCase(1)]
    public void SmallestValuesMapToThemselves(byte value)
    {
        using RsaKeyParameters key = RsaTestKey.Create();
        byte[] message = new byte[key.Modulus.Length];
        message[^1] = value;

        Assert.That(RsaCore.PublicOp(message, key), Is.EqualTo(message));
        Assert.That(RsaCore.PrivateOp(message, key), Is.EqualTo(message));
    }

    [Test]
    public void PrimesInEitherOrderGiveTheSameResult([Values(2048, 2049)] int bits)
    {
        byte[][] v = RsaTestKey.Values(bits);
        byte[] coefficient = ToInteger(v[3]).ModInverse(ToInteger(v[4])).ToByteArrayUnsigned();
        using var swapped = new RsaKeyParameters(v[0], v[1], v[2], v[4], v[3], v[6], v[5], coefficient);
        using RsaKeyParameters key = RsaTestKey.Create(bits);
        byte[] message = [1, 2, 3];

        Assert.That(RsaCore.PrivateOp(message, swapped), Is.EqualTo(RsaCore.PrivateOp(message, key)));
    }

    /// <summary>A result that is wrong modulo one prime would reveal the factors of the modulus.</summary>
    [TestCase(3, TestName = "FaultInPrimePThrows")]
    [TestCase(4, TestName = "FaultInPrimeQThrows")]
    [TestCase(5, TestName = "FaultInExponentDpThrows")]
    [TestCase(6, TestName = "FaultInExponentDqThrows")]
    [TestCase(7, TestName = "FaultInCoefficientQInvThrows")]
    public void FaultInCrtThrows(int parameter)
    {
        byte[][] values = RsaTestKey.Values();

        // Bit 1 keeps a prime odd, as the Montgomery arithmetic needs.
        values[parameter][^1] ^= 2;
        using RsaKeyParameters key = RsaTestKey.Create(values);

        Assert.Throws<CryptographicException>(() => RsaCore.PrivateOp([1, 2, 3], key));
    }

    [Test]
    public void MessageNotBelowTheModulusThrows()
    {
        using RsaKeyParameters key = RsaTestKey.Create();

        Assert.Throws<ArgumentException>(() => RsaCore.PublicOp(key.Modulus, key));
        Assert.Throws<CryptographicException>(() => RsaCore.PrivateOp(key.Modulus, key));
    }

    [Test]
    public void PrivateOpWithoutPrivateKeyThrows()
    {
        using RsaKeyParameters key = RsaTestKey.Create();
        using RsaKeyParameters publicKey = key.ToPublicKey();

        Assert.Throws<ArgumentException>(() => RsaCore.PrivateOp([1], publicKey));
    }

    private static BigInteger ToInteger(byte[] value) => new(1, value);
}

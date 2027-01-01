// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.FiniteField;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Utilities;
using System;
using System.Linq;
using CryptographicException = System.Security.Cryptography.CryptographicException;

/// <summary>
/// Finite-field Diffie-Hellman with ffdhe3072, for which NIST has no vectors. <see cref="AsymmetricAcvpTests"/> runs the ones
/// for ffdhe2048 with the same code.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class FiniteFieldDiffieHellmanTests
{
    private const int KeySize = 384;
    private const int PrivateKeySize = 35;

    private static readonly FiniteFieldGroup Group = FiniteFieldGroup.Ffdhe3072;
    private static readonly DHParameters BouncyCastle = DHStandardGroups.rfc7919_ffdhe3072;

    [Test]
    public void SizesAreThoseOfOpcUa()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(Group.Name, Is.EqualTo("ffdhe3072"));
            Assert.That(Group.PrivateKeySizeInBits, Is.EqualTo(275));
            Assert.That(Group.PrivateKeySizeInBytes, Is.EqualTo(PrivateKeySize));
            Assert.That(Group.PublicKeySizeInBytes, Is.EqualTo(KeySize));
            Assert.That(Group.SecretAgreementSizeInBytes, Is.EqualTo(KeySize));
        }
    }

    [Test]
    [Repeat(5)]
    public void BouncyCastleAgrees()
    {
        using var alice = FiniteFieldDiffieHellman.GenerateKey(Group);
        using var bob = FiniteFieldDiffieHellman.GenerateKey(Group);

        var privateKey = new DHPrivateKeyParameters(new BigInteger(1, alice.ExportPrivateKey()), BouncyCastle);
        var publicKey = new DHPublicKeyParameters(new BigInteger(1, bob.ExportPublicKey()), BouncyCastle);
        var agreement = new DHBasicAgreement();
        agreement.Init(privateKey);
        byte[] secret = ToBytes(agreement.CalculateAgreement(publicKey));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(alice.ExportPublicKey(), Is.EqualTo(ToBytes(BouncyCastle.G.ModPow(privateKey.X, BouncyCastle.P))));
            Assert.That(alice.DeriveRawSecretAgreement(bob), Is.EqualTo(secret));
            Assert.That(bob.DeriveRawSecretAgreement(alice.ExportPublicKey()), Is.EqualTo(secret));
        }
    }

    [Test]
    [Repeat(5)]
    public void GeneratedPrivateKeysHaveTheFullSize()
    {
        using var key = FiniteFieldDiffieHellman.GenerateKey(Group);

        Assert.That(new BigInteger(1, key.ExportPrivateKey()).BitLength, Is.EqualTo(275));
    }

    [Test]
    public void SmallResultsArePaddedWithZeros()
    {
        using var key = FiniteFieldDiffieHellman.ImportPrivateKey(Group, Number(PrivateKeySize, 8));

        Assert.That(key.ExportPublicKey(), Is.EqualTo(Number(KeySize, 256)));
        Assert.That(key.DeriveRawSecretAgreement(Number(KeySize, 2)), Is.EqualTo(Number(KeySize, 256)));
    }

    [Test]
    public void PublicKeysOutOfRangeAreRejected()
    {
        using var key = FiniteFieldDiffieHellman.GenerateKey(Group);
        BigInteger p = BouncyCastle.P;

        foreach (byte[] invalid in new[] {
            Number(KeySize, 0),
            Number(KeySize, 1),
            ToBytes(p.Subtract(BigInteger.One)),
            ToBytes(p),
            ToBytes(p.Add(BigInteger.Two)),
            Enumerable.Repeat((byte)0xff, KeySize).ToArray() })
        {
            Assert.Throws<CryptographicException>(() => FiniteFieldDiffieHellman.ImportPublicKey(Group, invalid));
            Assert.Throws<CryptographicException>(() => key.DeriveRawSecretAgreement(invalid));
        }

        foreach (byte[] valid in new[] { Number(KeySize, 2), ToBytes(p.Subtract(BigInteger.Two)) })
        {
            using var other = FiniteFieldDiffieHellman.ImportPublicKey(Group, valid);
            Assert.That(other.ExportPublicKey(), Is.EqualTo(valid));
        }
    }

    [Test]
    public void PrivateKeysOutOfRangeAreRejected()
    {
        byte[] largest = Enumerable.Repeat((byte)0xff, PrivateKeySize).ToArray();
        largest[0] = 0x07;
        byte[] tooLarge = new byte[PrivateKeySize];
        tooLarge[0] = 0x08;

        using var key = FiniteFieldDiffieHellman.ImportPrivateKey(Group, largest);
        BigInteger expected = BouncyCastle.G.ModPow(new BigInteger(1, largest), BouncyCastle.P);

        Assert.That(key.ExportPublicKey(), Is.EqualTo(ToBytes(expected)));
        Assert.Throws<CryptographicException>(() => FiniteFieldDiffieHellman.ImportPrivateKey(Group, tooLarge));
        Assert.Throws<CryptographicException>(() => FiniteFieldDiffieHellman.ImportPrivateKey(Group, new byte[PrivateKeySize]));
    }

    [Test]
    public void PublicKeyHasNoPrivateOperations()
    {
        using var key = FiniteFieldDiffieHellman.GenerateKey(Group);
        using var publicKey = FiniteFieldDiffieHellman.ImportPublicKey(Group, key.ExportPublicKey());

        Assert.That(key.HasPrivateKey, Is.True);
        Assert.That(publicKey.HasPrivateKey, Is.False);
        Assert.Throws<CryptographicException>(() => publicKey.ExportPrivateKey());
        Assert.Throws<CryptographicException>(() => publicKey.DeriveRawSecretAgreement(key));
    }

    [Test]
    public void SpanOverloadsMatchTheArrayOverloads()
    {
        using var key = FiniteFieldDiffieHellman.GenerateKey(Group);
        using var other = FiniteFieldDiffieHellman.GenerateKey(Group);
        byte[] privateKey = new byte[PrivateKeySize];
        byte[] publicKey = new byte[KeySize];
        byte[] secret = new byte[KeySize];

        key.ExportPrivateKey(privateKey);
        key.ExportPublicKey(publicKey);
        key.DeriveRawSecretAgreement(other, secret);
        using var imported = FiniteFieldDiffieHellman.ImportPrivateKey(Group, privateKey);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(privateKey, Is.EqualTo(key.ExportPrivateKey()));
            Assert.That(publicKey, Is.EqualTo(key.ExportPublicKey()));
            Assert.That(secret, Is.EqualTo(other.DeriveRawSecretAgreement(key)));
            Assert.That(imported.ExportPublicKey(), Is.EqualTo(publicKey));
        }
    }

    [Test]
    public void WrongArgumentsAreRejected()
    {
        using var key = FiniteFieldDiffieHellman.GenerateKey(Group);
        byte[] publicKey = key.ExportPublicKey();

        foreach (int difference in new[] { -1, 1 })
        {
            Assert.Throws<ArgumentException>(() => FiniteFieldDiffieHellman.ImportPrivateKey(Group, new byte[PrivateKeySize + difference]));
            Assert.Throws<ArgumentException>(() => FiniteFieldDiffieHellman.ImportPublicKey(Group, new byte[KeySize + difference]));
            Assert.Throws<ArgumentException>(() => key.DeriveRawSecretAgreement(new byte[KeySize + difference]));
            Assert.Throws<ArgumentException>(() => key.DeriveRawSecretAgreement(publicKey, new byte[KeySize + difference]));
            Assert.Throws<ArgumentException>(() => key.ExportPrivateKey(new byte[PrivateKeySize + difference]));
            Assert.Throws<ArgumentException>(() => key.ExportPublicKey(new byte[KeySize + difference]));
        }

        Assert.Throws<ArgumentNullException>(() => FiniteFieldDiffieHellman.GenerateKey(null!));
        Assert.Throws<ArgumentNullException>(() => FiniteFieldDiffieHellman.ImportPrivateKey(null!, new byte[PrivateKeySize]));
        Assert.Throws<ArgumentNullException>(() => FiniteFieldDiffieHellman.ImportPrivateKey(Group, null!));
        Assert.Throws<ArgumentNullException>(() => FiniteFieldDiffieHellman.ImportPublicKey(null!, publicKey));
        Assert.Throws<ArgumentNullException>(() => FiniteFieldDiffieHellman.ImportPublicKey(Group, null!));
        Assert.Throws<ArgumentNullException>(() => key.DeriveRawSecretAgreement((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => key.DeriveRawSecretAgreement((FiniteFieldDiffieHellman)null!));
    }

    [Test]
    public void KeysOfDifferentGroupsAreRejected()
    {
        var sameSize = new FiniteFieldGroup("other", ToBytes(BouncyCastle.P), 275);
        using var key = FiniteFieldDiffieHellman.GenerateKey(Group);
        using var other = FiniteFieldDiffieHellman.GenerateKey(sameSize);

        Assert.Throws<ArgumentException>(() => key.DeriveRawSecretAgreement(other));
    }

    [Test]
    public void DisposedKeysAreRejected()
    {
        using var key = FiniteFieldDiffieHellman.GenerateKey(Group);
        var disposed = FiniteFieldDiffieHellman.GenerateKey(Group);
        disposed.Dispose();

        Assert.Throws<ObjectDisposedException>(() => disposed.ExportPrivateKey());
        Assert.Throws<ObjectDisposedException>(() => disposed.ExportPublicKey());
        Assert.Throws<ObjectDisposedException>(() => disposed.DeriveRawSecretAgreement(key));
        Assert.Throws<ObjectDisposedException>(() => key.DeriveRawSecretAgreement(disposed));
    }

    private static byte[] ToBytes(BigInteger value) => BigIntegers.AsUnsignedByteArray(KeySize, value);

    private static byte[] Number(int length, int value)
    {
        byte[] bytes = new byte[length];
        bytes[length - 2] = (byte)(value >> 8);
        bytes[length - 1] = (byte)(value & 0xff);
        return bytes;
    }
}

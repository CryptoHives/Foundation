// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462 && !LIB_NETSTANDARD2_0
namespace Cryptography.Tests.Asymmetric.EC;

using NUnit.Framework;
using System;
using System.Security.Cryptography;
using Managed = CryptoHives.Foundation.Security.Cryptography.Asymmetric;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ECDiffieHellmanTests
{
    [Test]
    [TestCase("nistP256")]
    [TestCase("nistP384")]
    [TestCase("nistP521")]
    public void SharedSecretAgreement(string curveName)
    {
        var curve = ECCurve.CreateFromFriendlyName(curveName);

        // Generate two key pairs using BCL
        using var alice = ECDiffieHellman.Create(curve);
        using var bob = ECDiffieHellman.Create(curve);

        var aliceParams = alice.ExportParameters(true);
        var bobParams = bob.ExportParameters(true);

        // Alice computes shared secret with Bob's public key
        using var aliceManaged = Managed.ECDiffieHellman.Create();
        aliceManaged.ImportParameters(aliceParams);
        byte[] aliceSecret = aliceManaged.DeriveRawSecretAgreement(bob.ExportParameters(false));

        // Bob computes shared secret with Alice's public key
        using var bobManaged = Managed.ECDiffieHellman.Create();
        bobManaged.ImportParameters(bobParams);
        byte[] bobSecret = bobManaged.DeriveRawSecretAgreement(alice.ExportParameters(false));

        // Both should derive the same shared secret
        Assert.That(aliceSecret, Is.EqualTo(bobSecret));
    }

    [TestCase("nistP256")]
    [TestCase("nistP384")]
    [TestCase("nistP521")]
    public void GeneratedKeyMatchesPlatformAgreement(string curveName)
    {
        var curve = ECCurve.CreateFromFriendlyName(curveName);
        using var managed = Managed.ECDiffieHellman.Create();
        managed.GenerateKey(curve);
        using var platform = ECDiffieHellman.Create(managed.ExportParameters(true));
        using var other = ECDiffieHellman.Create(curve);

        byte[] secret = managed.DeriveRawSecretAgreement(other.ExportParameters(false));

        using SHA256 sha = SHA256.Create();
        Assert.That(sha.ComputeHash(secret), Is.EqualTo(platform.DeriveKeyFromHash(other.PublicKey, HashAlgorithmName.SHA256)));
    }

    [Test]
    public void CreateReturnsManagedType()
    {
        using ECDiffieHellman created = Managed.ECDiffieHellman.Create();
        using ECDiffieHellman withCurve = Managed.ECDiffieHellman.Create(ECCurve.NamedCurves.nistP384);
        using ECDiffieHellman withKey = Managed.ECDiffieHellman.Create(withCurve.ExportParameters(true));

        Assert.That(created, Is.TypeOf<Managed.ECDiffieHellman>());
        Assert.That(withCurve, Is.TypeOf<Managed.ECDiffieHellman>());
        Assert.That(withKey, Is.TypeOf<Managed.ECDiffieHellman>());
        Assert.That(withKey.ExportParameters(true).D, Is.EqualTo(withCurve.ExportParameters(true).D));
    }

    [Test]
    public void DisposeDoesNotEraseImportedParameters()
    {
        using var platform = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        ECParameters parameters = platform.ExportParameters(true);
        byte[] expected = (byte[])parameters.D!.Clone();

        var managed = Managed.ECDiffieHellman.Create();
        managed.ImportParameters(parameters);
        managed.Dispose();

        Assert.That(parameters.D, Is.EqualTo(expected));
        Assert.Throws<ObjectDisposedException>(() => managed.ExportParameters(false));
    }

    [TestCase("nistP256", "SHA256")]
    [TestCase("nistP384", "SHA384")]
    [TestCase("nistP521", "SHA512")]
    public void DerivedKeysMatchPlatform(string curveName, string hashName)
    {
        var curve = ECCurve.CreateFromFriendlyName(curveName);
        var hash = new HashAlgorithmName(hashName);
        using var managed = Managed.ECDiffieHellman.Create(curve);
        using var platform = ECDiffieHellman.Create(managed.ExportParameters(true));
        using var other = ECDiffieHellman.Create(curve);
        ECDiffieHellmanPublicKey otherKey = other.PublicKey;
        byte[] prepend = [1, 2, 3];
        byte[] append = [4, 5];
        byte[] hmacKey = [6, 7, 8, 9];

        Assert.That(managed.DeriveKeyMaterial(otherKey), Is.EqualTo(platform.DeriveKeyMaterial(otherKey)));
        Assert.That(managed.DeriveKeyFromHash(otherKey, hash), Is.EqualTo(platform.DeriveKeyFromHash(otherKey, hash)));
        Assert.That(
            managed.DeriveKeyFromHash(otherKey, hash, prepend, append),
            Is.EqualTo(platform.DeriveKeyFromHash(otherKey, hash, prepend, append)));
        Assert.That(
            managed.DeriveKeyFromHmac(otherKey, hash, hmacKey, prepend, append),
            Is.EqualTo(platform.DeriveKeyFromHmac(otherKey, hash, hmacKey, prepend, append)));
        Assert.That(
            managed.DeriveKeyFromHmac(otherKey, hash, null),
            Is.EqualTo(platform.DeriveKeyFromHmac(otherKey, hash, null)));
    }

    [Test]
    public void ManagedKeysAgreeThroughPublicKey()
    {
        using ECDiffieHellman alice = Managed.ECDiffieHellman.Create();
        using ECDiffieHellman bob = Managed.ECDiffieHellman.Create();

        Assert.That(alice.DeriveKeyMaterial(bob.PublicKey), Is.EqualTo(bob.DeriveKeyMaterial(alice.PublicKey)));
    }

    [Test]
    public void DifferentCurvesThrow()
    {
        using var managed = Managed.ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var other = Managed.ECDiffieHellman.Create(ECCurve.NamedCurves.nistP384);

        Assert.Throws<ArgumentException>(() => managed.DeriveKeyMaterial(other.PublicKey));
    }

#if !NETFRAMEWORK
    [Test]
    public void PlatformAcceptsManagedPublicKey()
    {
        using var managed = Managed.ECDiffieHellman.Create();
        using var platform = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

        Assert.That(
            platform.DeriveKeyMaterial(managed.PublicKey), Is.EqualTo(managed.DeriveKeyMaterial(platform.PublicKey)));
    }

    [Test]
    [TestCase("nistP256")]
    [TestCase("nistP384")]
    public void CrossValidateWithBcl(string curveName)
    {
        var curve = ECCurve.CreateFromFriendlyName(curveName);

        using var alice = ECDiffieHellman.Create(curve);
        using var bob = ECDiffieHellman.Create(curve);

        var aliceParams = alice.ExportParameters(true);
        var bobPubParams = bob.ExportParameters(false);

        byte[] bclSecret = alice.DeriveRawSecretAgreement(bob.PublicKey);

        using var managed = Managed.ECDiffieHellman.Create();
        managed.ImportParameters(aliceParams);
        byte[] managedSecret = managed.DeriveRawSecretAgreement(bobPubParams);

        Assert.That(managedSecret, Is.EqualTo(bclSecret));
    }
#endif

    [Test]
    public void InvalidPublicKeyThrows()
    {
        using var alice = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var aliceParams = alice.ExportParameters(true);

        using var managed = Managed.ECDiffieHellman.Create();
        managed.ImportParameters(aliceParams);

        var badParams = new ECParameters {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint {
                X = new byte[32],
                Y = new byte[32]
            }
        };
        badParams.Q.X[31] = 1;
        badParams.Q.Y[31] = 1;

        Assert.Throws<CryptographicException>(() => managed.DeriveRawSecretAgreement(badParams));
    }
}
#endif

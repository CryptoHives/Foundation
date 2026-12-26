// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462
namespace Cryptography.Tests.Asymmetric.EC;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;

/// <summary>
/// Code for the in-box types, ported by its using directive only. Do not import System.Security.Cryptography here.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class NamespaceSwapTests
{
    [Test]
    public void ECDsaCodeCompilesAndUsesManagedType()
    {
        byte[] data = [1, 2, 3];
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        byte[] signature = key.SignData(data, HashAlgorithmName.SHA256);

        ECParameters parameters = key.ExportParameters(false);
        using ECDsa publicKey = ECDsa.Create(new ECParameters { Curve = parameters.Curve, Q = parameters.Q });
        using ECDsa copy = ECDsa.Create();
        copy.ImportParameters(key.ExportParameters(true));
        copy.GenerateKey(ECCurve.CreateFromFriendlyName("nistP384"));

        Assert.That(publicKey.VerifyData(data, signature, HashAlgorithmName.SHA256), Is.True);
        Assert.That(copy.KeySize, Is.EqualTo(384));
        Assert.That(key, Is.InstanceOf<System.Security.Cryptography.ECDsa>());
        Assert.That(key.GetType().Assembly, Is.EqualTo(typeof(ECCurve).Assembly));
    }

#if NET8_0_OR_GREATER && !LIB_NETSTANDARD
    [Test]
    public void DerSignatureFormatConverts()
    {
        byte[] data = [1, 2, 3];
        DSASignatureFormat format = DSASignatureFormat.Rfc3279DerSequence;
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        byte[] signature = key.SignData(data, HashAlgorithmName.SHA256, format);

        Assert.That(signature[0], Is.EqualTo(0x30));
        Assert.That(key.VerifyData(data, signature, HashAlgorithmName.SHA256, format), Is.True);
    }
#endif

#if !LIB_NETSTANDARD2_0
    [Test]
    public void ECDiffieHellmanCodeCompilesAndAgrees()
    {
        using ECDiffieHellman alice = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP521);
        using ECDiffieHellman bob = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP521);

        byte[] secret = alice.DeriveKeyFromHash(bob.PublicKey, HashAlgorithmName.SHA512);

        Assert.That(secret, Is.EqualTo(bob.DeriveKeyFromHash(alice.PublicKey, HashAlgorithmName.SHA512)));
        Assert.That(alice.GetType().Assembly, Is.EqualTo(typeof(ECCurve).Assembly));
    }
#endif

    [Test]
    public void NamedCurvesAreSupported()
    {
        ECCurve[] curves = [
            ECCurve.NamedCurves.nistP256, ECCurve.NamedCurves.nistP384, ECCurve.NamedCurves.nistP521,
            ECCurve.NamedCurves.brainpoolP256r1, ECCurve.NamedCurves.brainpoolP384r1, ECCurve.NamedCurves.brainpoolP512r1,
            ECCurve.NamedCurves.secp256k1];
        byte[] data = [1, 2, 3];

        foreach (ECCurve curve in curves)
        {
            using ECDsa key = ECDsa.Create(curve);

            Assert.That(key.VerifyData(data, key.SignData(data, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256), Is.True);
        }
    }

    [Test]
    public void HashAlgorithmNameConvertsAndCompares()
    {
        System.Security.Cryptography.HashAlgorithmName inBox = HashAlgorithmName.SHA384;
        HashAlgorithmName name = inBox;

        Assert.That(inBox, Is.EqualTo(System.Security.Cryptography.HashAlgorithmName.SHA384));
        Assert.That(name == HashAlgorithmName.SHA384, Is.True);
        Assert.That(name != HashAlgorithmName.SHA256, Is.True);
        Assert.That(name.ToString(), Is.EqualTo("SHA384"));
    }
}
#endif

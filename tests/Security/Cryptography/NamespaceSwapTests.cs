// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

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
    public void RSACodeCompilesAndUsesManagedType()
    {
        byte[] data = [1, 2, 3];
        using RSA key = RSA.Create(3072);
        byte[] signature = key.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        byte[] ciphertext = key.Encrypt(data, RSAEncryptionPadding.OaepSHA256);

        RSAParameters parameters = key.ExportParameters(false);
        using RSA publicKey = RSA.Create(new RSAParameters { Modulus = parameters.Modulus, Exponent = parameters.Exponent });
        using RSA copy = RSA.Create();
        copy.ImportParameters(key.ExportParameters(true));

        Assert.That(key.KeySize, Is.EqualTo(3072));
        Assert.That(parameters.Modulus, Has.Length.EqualTo(384));
        Assert.That(publicKey.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss), Is.True);
        Assert.That(publicKey.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), Is.False);
        Assert.That(copy.Decrypt(ciphertext, RSAEncryptionPadding.CreateOaep(HashAlgorithmName.SHA256)), Is.EqualTo(data));
        Assert.That(key, Is.InstanceOf<System.Security.Cryptography.RSA>());
        Assert.That(key.GetType().Assembly, Is.EqualTo(typeof(RSAParameters).Assembly));
    }

    [Test]
    public void RSAPaddingConvertsAndCompares()
    {
        System.Security.Cryptography.RSASignaturePadding inBox = RSASignaturePadding.Pss;
        RSASignaturePadding padding = inBox;
        RSAEncryptionPadding oaep = System.Security.Cryptography.RSAEncryptionPadding.OaepSHA384;

        Assert.That(inBox, Is.EqualTo(System.Security.Cryptography.RSASignaturePadding.Pss));
        Assert.That(padding == RSASignaturePadding.Pss, Is.True);
        Assert.That(padding != RSASignaturePadding.Pkcs1, Is.True);
        Assert.That(oaep == RSAEncryptionPadding.OaepSHA384, Is.True);
        Assert.That(oaep.OaepHashAlgorithm == HashAlgorithmName.SHA384, Is.True);
        Assert.That(oaep != RSAEncryptionPadding.OaepSHA256, Is.True);
        Assert.That(RSAEncryptionPadding.OaepSHA3_256 == RSAEncryptionPadding.CreateOaep(HashAlgorithmName.SHA3_256), Is.True);
    }

#if !NET462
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
#endif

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

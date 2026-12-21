// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.KeyFormats;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using NUnit.Framework;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using System.Collections.Generic;
using OS = System.Security.Cryptography;

/// <summary>
/// Tests the PKCS#12 key derivation function against BouncyCastle.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class Pkcs12KdfTests
{
    private const int Iterations = 1000;
    private static readonly byte[] Salt = [1, 2, 3, 4, 5, 6, 7, 8];

    /// <summary>Gets the supported hash algorithms with their BouncyCastle digests.</summary>
    public static IEnumerable<TestCaseData> Hashes()
    {
        yield return new TestCaseData(OS.HashAlgorithmName.SHA1, (IDigest)new Sha1Digest()).SetArgDisplayNames("SHA1");
        yield return new TestCaseData(OS.HashAlgorithmName.SHA256, (IDigest)new Sha256Digest()).SetArgDisplayNames("SHA256");
        yield return new TestCaseData(OS.HashAlgorithmName.SHA384, (IDigest)new Sha384Digest()).SetArgDisplayNames("SHA384");
        yield return new TestCaseData(OS.HashAlgorithmName.SHA512, (IDigest)new Sha512Digest()).SetArgDisplayNames("SHA512");
    }

    [TestCaseSource(nameof(Hashes))]
    public void DeriveKeyMatchesBouncyCastle(OS.HashAlgorithmName hash, IDigest digest)
    {
        char[] password = "password".ToCharArray();
        byte[] encoded = PbePassword.FromChars(password).ForPkcs12Kdf();

        var generator = new Pkcs12ParametersGenerator(digest);
        generator.Init(PbeParametersGenerator.Pkcs12PasswordToBytes(password), Salt, Iterations);
        var keyAndIv = (ParametersWithIV)generator.GenerateDerivedParameters("AES", 256, 128);
        byte[] expectedKey = ((KeyParameter)keyAndIv.Parameters).GetKey();
        byte[] expectedMac = ((KeyParameter)generator.GenerateDerivedMacParameters(1600)).GetKey();

        Assert.That(Derive(hash, encoded, Pkcs12Kdf.KeyMaterialId, expectedKey.Length), Is.EqualTo(expectedKey));
        Assert.That(Derive(hash, encoded, Pkcs12Kdf.IvMaterialId, 16), Is.EqualTo(keyAndIv.GetIV()));
        Assert.That(Derive(hash, encoded, Pkcs12Kdf.MacMaterialId, expectedMac.Length), Is.EqualTo(expectedMac));
    }

    [Test]
    public void UnsupportedHashThrows()
    {
        Assert.Throws<OS.CryptographicException>(() => Derive(OS.HashAlgorithmName.MD5, [0, 0], Pkcs12Kdf.MacMaterialId, 16));
    }

    private static byte[] Derive(OS.HashAlgorithmName hash, byte[] password, byte id, int length)
    {
        byte[] output = new byte[length];
        Pkcs12Kdf.DeriveKey(hash, password, Salt, Iterations, id, output);
        return output;
    }
}

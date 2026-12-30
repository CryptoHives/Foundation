// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using System;
using System.Text.Json;
using System.Threading.Tasks;
using static Cryptography.Tests.AcvpFile;
using CryptographicException = System.Security.Cryptography.CryptographicException;

/// <summary>
/// Deterministic ECDSA, X25519, X448, finite-field Diffie-Hellman and RSA with the vectors of the NIST ACVP server.
/// </summary>
/// <remarks>The tests of Ed25519 and Ed448 are in <see cref="Asymmetric.EC.EdDsaVectorTests"/>.</remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class AsymmetricAcvpTests
{
    // The library derives the nonce only with SHA-2. The groups with a conformance value randomize the message first.
    [Test]
    public async Task DeterministicECDsa(
        [Values("P-256", "P-384", "P-521")] string curveName,
        [Values("SHA2-256", "SHA2-384", "SHA2-512")] string hash)
    {
        WeierstrassCurve curve = ECDsaKey.ResolveCurve(curveName.Replace("P-", "nistP"));
        var hashAlgorithm = new HashAlgorithmName(hash.Replace("SHA2-", "SHA"));
        foreach ((JsonElement group, JsonElement test) in await ECDsaDeterministicSigGen.Read((group, _) =>
            Text(group, "curve") == curveName && Text(group, "hashAlg") == hash && Text(group, "conformance").Length == 0)
            .ConfigureAwait(false))
        {
            byte[] digest = CryptoHelper.HashData(hashAlgorithm, Bytes(test, "message"));
            (byte[] r, byte[] s) = ECDsaCore.Sign(digest, Bytes(group, "d"), curve, hashAlgorithm);

            Assert.That(r, Is.EqualTo(Bytes(test, "r")), Id(test));
            Assert.That(s, Is.EqualTo(Bytes(test, "s")), Id(test));
            Assert.That(ECDsaCore.Verify(digest, r, s, Bytes(group, "qx"), Bytes(group, "qy"), curve), Is.True, Id(test));
        }
    }

    [Test]
    public async Task XecdhKeyGeneration([Values("Curve25519", "Curve448")] string curveName)
    {
        foreach ((_, JsonElement test) in await XecdhKeyGen
            .Read((group, _) => Text(group, "curve") == curveName).ConfigureAwait(false))
        {
            Assert.That(PublicKey(curveName, Bytes(test, "privateKey")), Is.EqualTo(Bytes(test, "publicKey")), Id(test));
        }
    }

    [Test]
    public async Task XecdhKeyVerification([Values("Curve25519", "Curve448")] string curveName)
    {
        foreach ((_, JsonElement test) in await XecdhKeyVer
            .Read((group, _) => Text(group, "curve") == curveName).ConfigureAwait(false))
        {
            byte[] publicKey = Bytes(test, "publicKey");
            void Import()
            {
                using IDisposable key = curveName == "Curve448"
                    ? X448DiffieHellman.ImportPublicKey(publicKey) : X25519DiffieHellman.ImportPublicKey(publicKey);
            }

            if (IsValid(test)) Assert.DoesNotThrow(Import, Id(test));
            else Assert.That(Import, Throws.InstanceOf<ArgumentException>().Or.InstanceOf<CryptographicException>(), Id(test));
        }
    }

    [Test]
    public async Task XecdhSecret([Values("Curve25519", "Curve448")] string curveName)
    {
        foreach ((_, JsonElement test) in await XecdhSharedSecret
            .Read((group, _) => Text(group, "curve") == curveName).ConfigureAwait(false))
        {
            byte[] expected = Bytes(test, "z");

            Assert.That(PublicKey(curveName, Bytes(test, "privateIut")), Is.EqualTo(Bytes(test, "publicIut")), Id(test));
            Assert.That(Secret(curveName, Bytes(test, "privateIut"), Bytes(test, "publicServer")), Is.EqualTo(expected), Id(test));
            Assert.That(Secret(curveName, Bytes(test, "privateServer"), Bytes(test, "publicIut")), Is.EqualTo(expected), Id(test));
        }
    }

    // Only the 2048-bit groups are in the files. Their primes are used with the code of the public groups.
    [Test]
    public async Task FiniteFieldKeyPairs([Values("ffdhe2048", "MODP-2048")] string groupName)
    {
        foreach ((JsonElement group, JsonElement test) in await SafePrimesKeyVer
            .Read((group, _) => Text(group, "safePrimeGroup") == groupName).ConfigureAwait(false))
        {
            var parameters = new FiniteFieldGroup(groupName, Bytes(group.GetProperty("domainParameters"), "p"), 2047);
            using var key = FiniteFieldDiffieHellman.ImportPrivateKey(parameters, Bytes(test, "x"));

            Assert.That(key.ExportPublicKey().AsSpan().SequenceEqual(Bytes(test, "y")), Is.EqualTo(IsValid(test)), Id(test));
        }
    }

    // The scheme mqv1 is another key agreement. In the group FB the generator is not 2, so only the secret can be checked.
    [Test]
    public async Task FiniteFieldSecret([Values("ffdhe2048", "FB")] string groupName)
    {
        foreach ((JsonElement group, JsonElement test) in await FfcSharedSecret.Read((group, _) =>
            Text(group, "domainParameterGenerationMode") == groupName && Text(group, "scheme") == "dhEphem").ConfigureAwait(false))
        {
            var parameters = new FiniteFieldGroup(groupName, Bytes(group, "p"), groupName == "FB" ? Number(group, "domainParameterN") : 2047);
            using var own = FiniteFieldDiffieHellman.ImportPrivateKey(parameters, Bytes(test, "ephemeralPrivateIut"));
            using var server = FiniteFieldDiffieHellman.ImportPrivateKey(parameters, Bytes(test, "ephemeralPrivateServer"));
            byte[] secret = own.DeriveRawSecretAgreement(Bytes(test, "ephemeralPublicServer"));

            Assert.That(server.DeriveRawSecretAgreement(Bytes(test, "ephemeralPublicIut")), Is.EqualTo(secret), Id(test));
            Assert.That(secret, IsValid(test) ? Is.EqualTo(Bytes(test, "z")) : Is.Not.EqualTo(Bytes(test, "z")), Id(test));
            if (groupName != "FB") Assert.That(own.ExportPublicKey(), Is.EqualTo(Bytes(test, "ephemeralPublicIut")), Id(test));
        }
    }

    [Test]
    public async Task RsaPkcs1Verification([Values(2048, 3072, 4096)] int bits)
    {
        foreach ((JsonElement group, JsonElement test) in await RsaSigVer.Read((group, _) =>
            Text(group, "sigType") == "pkcs1v1.5" && Number(group, "modulo") == bits).ConfigureAwait(false))
        {
            Assert.That(Text(group, "hashAlg"), Is.EqualTo("SHA2-256"));
            using var key = new RSAKeyParameters(Bytes(group, "n"), Bytes(group, "e"));
            byte[] digest = CryptoHelper.HashData(HashAlgorithmName.SHA256, Bytes(test, "message"));

            Assert.That(
                RSAPkcs1.Verify(digest, Bytes(test, "signature"), HashAlgorithmName.SHA256, key),
                Is.EqualTo(IsValid(test)), $"{Id(test)}: {Text(test, "reason")}");
        }
    }

    // The library supports neither SHAKE as the hash nor as the mask function.
    [Test]
    public async Task RsaPssVerification()
    {
        foreach ((JsonElement group, JsonElement test) in await RsaSigVer.Read((group, _) =>
            Text(group, "sigType") == "pss" && Text(group, "hashAlg") == "SHA3-256" && Text(group, "maskFunction") == "mgf1")
            .ConfigureAwait(false))
        {
            using var key = new RSAKeyParameters(Bytes(group, "n"), Bytes(group, "e"));
            byte[] digest = CryptoHelper.HashData(HashAlgorithmName.SHA3_256, Bytes(test, "message"));

            Assert.That(
                RSAPss.Verify(digest, Bytes(test, "signature"), HashAlgorithmName.SHA3_256, key, Number(group, "saltLen")),
                Is.EqualTo(IsValid(test)), $"{Id(test)}: {Text(test, "reason")}");
        }
    }

    private static byte[] PublicKey(string curveName, byte[] privateKey)
    {
        if (curveName == "Curve448")
        {
            using X448DiffieHellman x448 = X448DiffieHellman.ImportPrivateKey(privateKey);
            return x448.ExportPublicKey();
        }

        using X25519DiffieHellman x25519 = X25519DiffieHellman.ImportPrivateKey(privateKey);
        return x25519.ExportPublicKey();
    }

    private static byte[] Secret(string curveName, byte[] privateKey, byte[] publicKey)
    {
        if (curveName == "Curve448")
        {
            using X448DiffieHellman x448 = X448DiffieHellman.ImportPrivateKey(privateKey);
            return x448.DeriveRawSecretAgreement(publicKey);
        }

        using X25519DiffieHellman x25519 = X25519DiffieHellman.ImportPrivateKey(privateKey);
        return x25519.DeriveRawSecretAgreement(publicKey);
    }

    private static string Id(JsonElement test) => $"tcId {Number(test, "tcId")}";
}

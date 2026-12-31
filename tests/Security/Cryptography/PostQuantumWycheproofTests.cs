// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using Cryptography.Tests.Dsa;
using CryptoHives.Foundation.Security.Cryptography.Dsa;
using CryptoHives.Foundation.Security.Cryptography.Kem;
using NUnit.Framework;
using System;
using System.Text.Json;
using System.Threading.Tasks;
using static Cryptography.Tests.WycheproofFile;

/// <summary>
/// ML-KEM and ML-DSA with the vectors of Project Wycheproof.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class PostQuantumWycheproofTests
{
    [Test]
    public Task MLKemDecapsulation([Values(512, 768, 1024)] int size) => Check($"mlkem_{size}", (_, test) => {
        using MLKem key = MLKem.ImportPrivateSeed(KemAlgorithm(size), Bytes(test, "seed"));
        return IsExpected(key.Decapsulate(Bytes(test, "c")), test, "K")
            && IsExpected(key.ExportEncapsulationKey(), test, "ek");
    });

    [Test]
    public Task MLKemExpandedKeyDecapsulation([Values(512, 768, 1024)] int size) => Check($"mlkem_{size}_semi_expanded_decaps", (_, test) => {
        using MLKem key = MLKem.ImportDecapsulationKey(KemAlgorithm(size), Bytes(test, "dk"));
        return IsExpected(key.Decapsulate(Bytes(test, "c")), test, "K");
    });

    [Test]
    public Task MLKemEncapsulation([Values(512, 768, 1024)] int size) => Check($"mlkem_{size}_encaps", (_, test) => {
        using IKem kem = size switch {
            512 => MLKem512.Create(),
            768 => MLKem768.Create(),
            _ => MLKem1024.Create()
        };
        byte[] ciphertext = new byte[kem.CiphertextSizeBytes];
        byte[] sharedSecret = new byte[kem.SharedSecretSizeBytes];
        kem.Encapsulate(Bytes(test, "ek"), Bytes(test, "m"), ciphertext, sharedSecret);
        return IsExpected(ciphertext, test, "c") && IsExpected(sharedSecret, test, "K");
    });

    [Test]
    public Task MLKemKeyGeneration([Values(512, 768, 1024)] int size) => Check($"mlkem_{size}_keygen_seed", (_, test) => {
        using MLKem key = MLKem.ImportPrivateSeed(KemAlgorithm(size), Bytes(test, "seed"));
        return IsExpected(key.ExportEncapsulationKey(), test, "ek") && IsExpected(key.ExportDecapsulationKey(), test, "dk");
    });

    // Some cases have only an external mu; MLDsaMuSigning runs all cases that have one.
    [Test]
    public Task MLDsaSigning([Values(44, 65, 87)] int size) => Check($"mldsa_{size}_sign_noseed", (group, test) => {
        using MLDsa key = MLDsa.ImportMLDsaPrivateKey(DsaAlgorithm(size), Bytes(group, "privateKey"));
        return IsExpected(key.ExportMLDsaPublicKey(), group, "publicKey") && IsExpected(Sign(key, size, test), test, "sig");
    }, applies: HasMessage);

    [Test]
    public Task MLDsaSeedSigning([Values(44, 65, 87)] int size) => Check($"mldsa_{size}_sign_seed", (group, test) => {
        using MLDsa key = MLDsa.ImportMLDsaPrivateSeed(DsaAlgorithm(size), Bytes(group, "privateSeed"));
        return IsExpected(key.ExportMLDsaPublicKey(), group, "publicKey") && IsExpected(Sign(key, size, test), test, "sig");
    }, applies: HasMessage);

    [Test]
    public Task MLDsaMuSigning([Values(44, 65, 87)] int size, [Values("noseed", "seed")] string keyFormat) => Check($"mldsa_{size}_sign_{keyFormat}", (group, test) => {
        using MLDsa key = keyFormat == "seed"
            ? MLDsa.ImportMLDsaPrivateSeed(DsaAlgorithm(size), Bytes(group, "privateSeed"))
            : MLDsa.ImportMLDsaPrivateKey(DsaAlgorithm(size), Bytes(group, "privateKey"));
        MLDsaParams parameters = PreHashTestUtil.MLDsaParamsFor($"ML-DSA-{size}");
        byte[] mu = Bytes(test, "mu");
        byte[] rnd = test.TryGetProperty("rnd", out _) ? Bytes(test, "rnd") : new byte[MLDsaParams.SignSeedBytes];
        byte[] signature = new byte[parameters.SignatureBytes];
        MLDsaCore.SignMu(parameters, key.ExportMLDsaPrivateKey(), mu, rnd, signature);
        return IsExpected(signature, test, "sig") && key.VerifyMu(mu, signature) && key.VerifyMu(mu, key.SignMu(mu));
    }, applies: (_, test) => test.TryGetProperty("mu", out _));

    [Test]
    public Task MLDsaVerification([Values(44, 65, 87)] int size) => Check($"mldsa_{size}_verify", (group, test) => {
        using MLDsa key = MLDsa.ImportMLDsaPublicKey(DsaAlgorithm(size), Bytes(group, "publicKey"));
        return key.VerifyData(Bytes(test, "msg"), Bytes(test, "sig"), Optional(test, "ctx"));
    });

    private static byte[] Sign(MLDsa key, int size, JsonElement test)
    {
        MLDsaParams parameters = PreHashTestUtil.MLDsaParamsFor($"ML-DSA-{size}");
        byte[] context = Optional(test, "ctx");
        byte[] message = Bytes(test, "msg");
        byte[] privateKey = key.ExportMLDsaPrivateKey();
        byte[] signature = new byte[parameters.SignatureBytes];
        if (test.TryGetProperty("rnd", out _))
        {
            byte[] prefix = new byte[2 + context.Length];
            MLDsaCore.BuildExternalPrefix(context, prefix);
            MLDsaCore.Sign(parameters, privateKey, prefix, message, Bytes(test, "rnd"), signature);
            return signature;
        }

        using IDsa dsa = size switch {
            44 => MLDsa44.Create(),
            65 => MLDsa65.Create(),
            _ => MLDsa87.Create()
        };
        dsa.SignDeterministic(privateKey, message, context, signature);
        return signature;
    }

    private static bool HasMessage(JsonElement group, JsonElement test) => test.TryGetProperty("msg", out _);

    private static byte[] Optional(JsonElement test, string name) => test.TryGetProperty(name, out _) ? Bytes(test, name) : [];

    private static MLKemAlgorithm KemAlgorithm(int size) => size switch {
        512 => MLKemAlgorithm.MLKem512,
        768 => MLKemAlgorithm.MLKem768,
        _ => MLKemAlgorithm.MLKem1024
    };

    private static MLDsaAlgorithm DsaAlgorithm(int size) => PreHashTestUtil.MLDsaAlgorithmFor($"ML-DSA-{size}");
}

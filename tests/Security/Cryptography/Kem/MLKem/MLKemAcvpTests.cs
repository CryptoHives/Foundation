// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Kem.MLKem;

using CryptoHives.Foundation.Security.Cryptography.Kem;
using NUnit.Framework;
using System;
using System.Threading.Tasks;
using OS = System.Security.Cryptography;

/// <summary>
/// Known-answer tests for ML-KEM (FIPS 203) using the official NIST ACVP test vectors.
/// </summary>
/// <remarks>
/// Each vector runs through both public surfaces where the API allows: the stateless
/// span-based <see cref="IKem"/>, and the key-holding <see cref="MLKem"/>. They share a core
/// but not a code path, so a defect in one need not be visible in the other.
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class MLKemAcvpTests
{
    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task KeyGen_MatchesAcvpVectors(string parameterSet)
    {
        using IKem kem = CreateKem(parameterSet);
        foreach (MLKemAcvpVectors.KeyGenCase v in await MLKemAcvpVectors.KeyGen(parameterSet).ConfigureAwait(false))
        {
            byte[] ek = new byte[kem.EncapsulationKeySizeBytes];
            byte[] dk = new byte[kem.DecapsulationKeySizeBytes];
            kem.GenerateKeyPair(Seed(v.D, v.Z), ek, dk);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ek, Is.EqualTo(FromHex(v.Ek)), $"{parameterSet} tcId {v.TcId}: encapsulation key mismatch.");
                Assert.That(dk, Is.EqualTo(FromHex(v.Dk)), $"{parameterSet} tcId {v.TcId}: decapsulation key mismatch.");
            }
        }
    }

    /// <remarks>
    /// <c>ImportPrivateSeed</c> is deterministic, so expanding an ACVP (d ‖ z) seed must reproduce
    /// the vector's keys exactly, and the seed must survive the round trip.
    /// </remarks>
    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task KeyGen_MatchesAcvpVectors_MLKemApi(string parameterSet)
    {
        foreach (MLKemAcvpVectors.KeyGenCase v in await MLKemAcvpVectors.KeyGen(parameterSet).ConfigureAwait(false))
        {
            byte[] seed = Seed(v.D, v.Z);
            using MLKem kem = MLKem.ImportPrivateSeed(Algorithm(parameterSet), seed);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(kem.ExportEncapsulationKey(), Is.EqualTo(FromHex(v.Ek)), $"{parameterSet} tcId {v.TcId}: encapsulation key mismatch.");
                Assert.That(kem.ExportDecapsulationKey(), Is.EqualTo(FromHex(v.Dk)), $"{parameterSet} tcId {v.TcId}: decapsulation key mismatch.");
                Assert.That(kem.ExportPrivateSeed(), Is.EqualTo(seed), $"{parameterSet} tcId {v.TcId}: private seed did not round-trip.");
            }
        }
    }

    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task Encaps_MatchesAcvpVectors(string parameterSet)
    {
        using IKem kem = CreateKem(parameterSet);
        foreach (MLKemAcvpVectors.EncapsCase v in await MLKemAcvpVectors.Encaps(parameterSet).ConfigureAwait(false))
        {
            byte[] ct = new byte[kem.CiphertextSizeBytes];
            byte[] ss = new byte[kem.SharedSecretSizeBytes];
            kem.Encapsulate(FromHex(v.Ek), FromHex(v.M), ct, ss);

            byte[] decapsulated = new byte[kem.SharedSecretSizeBytes];
            kem.Decapsulate(FromHex(v.Dk), ct, decapsulated);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ct, Is.EqualTo(FromHex(v.C)), $"{parameterSet} tcId {v.TcId}: ciphertext mismatch.");
                Assert.That(ss, Is.EqualTo(FromHex(v.K)), $"{parameterSet} tcId {v.TcId}: shared secret mismatch.");
                Assert.That(decapsulated, Is.EqualTo(FromHex(v.K)), $"{parameterSet} tcId {v.TcId}: decapsulated secret mismatch.");
            }
        }
    }

    /// <remarks>
    /// <c>MLKem.Encapsulate</c> samples its message internally, like the in-box type, so on this
    /// surface the vectors pin decapsulation only; <see cref="Encapsulate_RoundTripsThroughMLKemApi"/>
    /// covers the other direction.
    /// </remarks>
    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task Encaps_DecapsulatesThroughMLKemApi(string parameterSet)
    {
        foreach (MLKemAcvpVectors.EncapsCase v in await MLKemAcvpVectors.Encaps(parameterSet).ConfigureAwait(false))
        {
            using MLKem kem = MLKem.ImportDecapsulationKey(Algorithm(parameterSet), FromHex(v.Dk));

            Assert.That(kem.Decapsulate(FromHex(v.C)), Is.EqualTo(FromHex(v.K)), $"{parameterSet} tcId {v.TcId}: shared secret mismatch.");
        }
    }

    /// <remarks>
    /// For the modified ciphertexts the expected secret is the implicit-rejection output
    /// J(z ‖ c), so this checks the rejection path byte for byte.
    /// </remarks>
    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task Decaps_MatchesAcvpVectors(string parameterSet)
    {
        using IKem kem = CreateKem(parameterSet);
        foreach (MLKemAcvpVectors.DecapsCase v in await MLKemAcvpVectors.Decaps(parameterSet).ConfigureAwait(false))
        {
            byte[] ss = new byte[kem.SharedSecretSizeBytes];
            kem.Decapsulate(FromHex(v.Dk), FromHex(v.C), ss);

            Assert.That(ss, Is.EqualTo(FromHex(v.K)), $"{parameterSet} tcId {v.TcId} ({v.Reason}): shared secret mismatch.");
        }
    }

    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task Decaps_MatchesAcvpVectors_MLKemApi(string parameterSet)
    {
        foreach (MLKemAcvpVectors.DecapsCase v in await MLKemAcvpVectors.Decaps(parameterSet).ConfigureAwait(false))
        {
            using MLKem kem = MLKem.ImportDecapsulationKey(Algorithm(parameterSet), FromHex(v.Dk));

            Assert.That(kem.Decapsulate(FromHex(v.C)), Is.EqualTo(FromHex(v.K)), $"{parameterSet} tcId {v.TcId} ({v.Reason}): shared secret mismatch.");
        }
    }

    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task EncapsulationKeyCheck_MatchesAcvpVectors(string parameterSet)
    {
        using IKem kem = CreateKem(parameterSet);
        foreach (MLKemAcvpVectors.KeyCheckCase v in await MLKemAcvpVectors.EncapsulationKeyCheck(parameterSet).ConfigureAwait(false))
        {
            byte[] seed = new byte[32];
            byte[] ct = new byte[kem.CiphertextSizeBytes];
            byte[] ss = new byte[kem.SharedSecretSizeBytes];

            Assert.That(() => kem.Encapsulate(FromHex(v.Key), seed, ct, ss),
                v.Passed ? Throws.Nothing : Throws.InstanceOf<ArgumentException>(),
                $"{parameterSet} tcId {v.TcId} ({v.Reason}): the §7.2 modulus check must {(v.Passed ? "pass" : "fail")}.");
        }
    }

    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task EncapsulationKeyCheck_MatchesAcvpVectors_MLKemApi(string parameterSet)
    {
        MLKemAlgorithm algorithm = Algorithm(parameterSet);
        foreach (MLKemAcvpVectors.KeyCheckCase v in await MLKemAcvpVectors.EncapsulationKeyCheck(parameterSet).ConfigureAwait(false))
        {
            Assert.That(() => MLKem.ImportEncapsulationKey(algorithm, FromHex(v.Key)).Dispose(),
                v.Passed ? Throws.Nothing : Throws.InstanceOf<ArgumentException>().Or.InstanceOf<OS.CryptographicException>(),
                $"{parameterSet} tcId {v.TcId} ({v.Reason}): the import must {(v.Passed ? "succeed" : "fail")}.");
        }
    }

    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task DecapsulationKeyCheck_MatchesAcvpVectors(string parameterSet)
    {
        using IKem kem = CreateKem(parameterSet);
        foreach (MLKemAcvpVectors.KeyCheckCase v in await MLKemAcvpVectors.DecapsulationKeyCheck(parameterSet).ConfigureAwait(false))
        {
            byte[] ct = new byte[kem.CiphertextSizeBytes];
            byte[] ss = new byte[kem.SharedSecretSizeBytes];

            Assert.That(() => kem.Decapsulate(FromHex(v.Key), ct, ss),
                v.Passed ? Throws.Nothing : Throws.InstanceOf<ArgumentException>(),
                $"{parameterSet} tcId {v.TcId} ({v.Reason}): the §7.3 hash check must {(v.Passed ? "pass" : "fail")}.");
        }
    }

    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task DecapsulationKeyCheck_MatchesAcvpVectors_MLKemApi(string parameterSet)
    {
        MLKemAlgorithm algorithm = Algorithm(parameterSet);
        foreach (MLKemAcvpVectors.KeyCheckCase v in await MLKemAcvpVectors.DecapsulationKeyCheck(parameterSet).ConfigureAwait(false))
        {
            Assert.That(() => MLKem.ImportDecapsulationKey(algorithm, FromHex(v.Key)).Dispose(),
                v.Passed ? Throws.Nothing : Throws.InstanceOf<ArgumentException>().Or.InstanceOf<OS.CryptographicException>(),
                $"{parameterSet} tcId {v.TcId} ({v.Reason}): the import must {(v.Passed ? "succeed" : "fail")}.");
        }
    }

    /// <remarks>
    /// The ciphertext of <see cref="MLKem"/> is decapsulated by the stateless path with the
    /// vector's own key, so agreement means the specification's decapsulation accepts it.
    /// </remarks>
    [TestCaseSource(typeof(MLKemAcvpVectors), nameof(MLKemAcvpVectors.ParameterSets))]
    public async Task Encapsulate_RoundTripsThroughMLKemApi(string parameterSet)
    {
        using IKem receiver = CreateKem(parameterSet);
        foreach (MLKemAcvpVectors.EncapsCase v in await MLKemAcvpVectors.Encaps(parameterSet).ConfigureAwait(false))
        {
            using MLKem sender = MLKem.ImportEncapsulationKey(Algorithm(parameterSet), FromHex(v.Ek));
            sender.Encapsulate(out byte[] ciphertext, out byte[] sharedSecret);

            byte[] recovered = new byte[receiver.SharedSecretSizeBytes];
            receiver.Decapsulate(FromHex(v.Dk), ciphertext, recovered);

            Assert.That(recovered, Is.EqualTo(sharedSecret), $"{parameterSet} tcId {v.TcId}: round trip did not agree.");
        }
    }

    private static byte[] Seed(string dHex, string zHex)
    {
        byte[] seed = new byte[64];
        FromHex(dHex).CopyTo(seed, 0);
        FromHex(zHex).CopyTo(seed, 32);
        return seed;
    }

    private static MLKemAlgorithm Algorithm(string parameterSet) => parameterSet switch {
        "ML-KEM-512" => MLKemAlgorithm.MLKem512,
        "ML-KEM-768" => MLKemAlgorithm.MLKem768,
        "ML-KEM-1024" => MLKemAlgorithm.MLKem1024,
        _ => throw new ArgumentException($"Unknown parameter set: {parameterSet}", nameof(parameterSet)),
    };

    private static IKem CreateKem(string parameterSet) => parameterSet switch {
        "ML-KEM-512" => MLKem512.Create(),
        "ML-KEM-768" => MLKem768.Create(),
        "ML-KEM-1024" => MLKem1024.Create(),
        _ => throw new ArgumentException($"Unknown parameter set: {parameterSet}", nameof(parameterSet)),
    };

    private static byte[] FromHex(string hex) => MLKemAcvpVectors.FromHex(hex);
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Dsa.MLDsa;

using CryptoHives.Foundation.Security.Cryptography.Dsa;
using NUnit.Framework;
using System;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Known-answer tests for ML-DSA (FIPS 204) using official NIST ACVP test vectors.
/// </summary>
/// <remarks>
/// Each operation runs through the stateless <see cref="IDsa"/> interface and through the
/// key-holding <see cref="MLDsa"/> API that mirrors <c>System.Security.Cryptography.MLDsa</c>.
/// The one asymmetry is explained on <see cref="SigGen_AcvpSignaturesVerify_MLDsaApi"/>.
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class MLDsaAcvpTests
{
    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task KeyGen_MatchesAcvpVectors(string parameterSet)
    {
        using IDsa dsa = CreateDsa(parameterSet);
        foreach (MLDsaAcvpVectors.KeyGenCase v in await MLDsaAcvpVectors.KeyGen(parameterSet).ConfigureAwait(false))
        {
            byte[] pk = new byte[dsa.PublicKeySizeBytes];
            byte[] sk = new byte[dsa.SecretKeySizeBytes];
            dsa.GenerateKeyPair(FromHex(v.Seed), pk, sk);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(pk, Is.EqualTo(FromHex(v.Pk)), $"{parameterSet} tcId {v.TcId}: public key mismatch.");
                Assert.That(sk, Is.EqualTo(FromHex(v.Sk)), $"{parameterSet} tcId {v.TcId}: secret key mismatch.");
            }
        }
    }

    /// <remarks>
    /// The pairwise consistency test is skipped: it dominates the cost of expanding a seed, and
    /// <c>MLDsaApiTests</c> covers it.
    /// </remarks>
    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task KeyGen_MatchesAcvpVectors_MLDsaApi(string parameterSet)
    {
        foreach (MLDsaAcvpVectors.KeyGenCase v in await MLDsaAcvpVectors.KeyGen(parameterSet).ConfigureAwait(false))
        {
            using var dsa = MLDsa.ImportMLDsaPrivateSeed(
                AlgorithmFor(parameterSet), FromHex(v.Seed), pairwiseConsistencyTest: false);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dsa.ExportMLDsaPublicKey(), Is.EqualTo(FromHex(v.Pk)), $"{parameterSet} tcId {v.TcId}: public key mismatch.");
                Assert.That(dsa.ExportMLDsaPrivateKey(), Is.EqualTo(FromHex(v.Sk)), $"{parameterSet} tcId {v.TcId}: private key mismatch.");
                Assert.That(dsa.ExportMLDsaPrivateSeed(), Is.EqualTo(FromHex(v.Seed)), $"{parameterSet} tcId {v.TcId}: the seed must survive the round trip.");
            }
        }
    }

    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigGenDeterministic_MatchesAcvpVectors(string parameterSet)
    {
        using IDsa dsa = CreateDsa(parameterSet);
        foreach (AcvpSigGenCase v in (await MLDsaAcvpVectors.SigGen(parameterSet).ConfigureAwait(false)).Where(c => c.Deterministic))
        {
            byte[] signature = new byte[dsa.SignatureSizeBytes];
            dsa.SignDeterministic(FromHex(v.Sk), FromHex(v.Message), FromHex(v.Context), signature);

            Assert.That(signature, Is.EqualTo(FromHex(v.Signature)), $"{parameterSet} tcId {v.TcId}: signature mismatch.");
        }
    }

    /// <remarks>Signs through the internal interface, so that the ACVP randomness can be injected.</remarks>
    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigGenHedged_MatchesAcvpVectors(string parameterSet)
    {
        MLDsaParams p = ParamsFor(parameterSet);
        foreach (AcvpSigGenCase v in (await MLDsaAcvpVectors.SigGen(parameterSet).ConfigureAwait(false)).Where(c => !c.Deterministic))
        {
            byte[] context = FromHex(v.Context);
            byte[] prefix = new byte[2 + context.Length];
            MLDsaCore.BuildExternalPrefix(context, prefix);

            byte[] signature = new byte[p.SignatureBytes];
            MLDsaCore.Sign(p, FromHex(v.Sk), prefix, FromHex(v.Message), FromHex(v.Randomness), signature);

            Assert.That(signature, Is.EqualTo(FromHex(v.Signature)), $"{parameterSet} tcId {v.TcId}: signature mismatch.");
        }
    }

    /// <remarks>
    /// <see cref="MLDsa"/> signs hedged only, like the in-box type, so it cannot reproduce an ACVP
    /// signature; it verifies it, and its own signature, over a key imported in expanded form.
    /// </remarks>
    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigGen_AcvpSignaturesVerify_MLDsaApi(string parameterSet)
    {
        foreach (AcvpSigGenCase v in await MLDsaAcvpVectors.SigGen(parameterSet).ConfigureAwait(false))
        {
            byte[] message = FromHex(v.Message);
            byte[] context = FromHex(v.Context);
            using var dsa = MLDsa.ImportMLDsaPrivateKey(AlgorithmFor(parameterSet), FromHex(v.Sk));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dsa.VerifyData(message, FromHex(v.Signature), context), Is.True,
                    $"{parameterSet} tcId {v.TcId}: the ACVP signature must verify.");
                Assert.That(dsa.VerifyData(message, dsa.SignData(message, context), context), Is.True,
                    $"{parameterSet} tcId {v.TcId}: freshly signed data must verify.");
            }
        }
    }

    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigVer_MatchesAcvpVectors(string parameterSet)
    {
        using IDsa dsa = CreateDsa(parameterSet);
        foreach (AcvpSigVerCase v in await MLDsaAcvpVectors.SigVer(parameterSet).ConfigureAwait(false))
        {
            bool valid = dsa.Verify(FromHex(v.Pk), FromHex(v.Message), FromHex(v.Context), FromHex(v.Signature));

            Assert.That(valid, Is.EqualTo(v.Passed), $"{parameterSet} tcId {v.TcId} ({v.Reason}): verification result mismatch.");
        }
    }

    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigVer_MatchesAcvpVectors_MLDsaApi(string parameterSet)
    {
        foreach (AcvpSigVerCase v in await MLDsaAcvpVectors.SigVer(parameterSet).ConfigureAwait(false))
        {
            using var verifier = MLDsa.ImportMLDsaPublicKey(AlgorithmFor(parameterSet), FromHex(v.Pk));

            bool valid = verifier.VerifyData(FromHex(v.Message), FromHex(v.Signature), FromHex(v.Context));

            Assert.That(valid, Is.EqualTo(v.Passed), $"{parameterSet} tcId {v.TcId} ({v.Reason}): verification result mismatch.");
        }
    }

    /// <remarks>The signature is made with the internal interface, so that the ACVP randomness can be injected.</remarks>
    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigGenExternalMu_MatchesAcvpVectors(string parameterSet)
    {
        MLDsaParams p = ParamsFor(parameterSet);
        foreach (AcvpSigGenCase v in await MLDsaAcvpVectors.SigGenMu(parameterSet).ConfigureAwait(false))
        {
            byte[] mu = FromHex(v.Mu);
            byte[] rnd = v.Deterministic ? new byte[MLDsaParams.SignSeedBytes] : FromHex(v.Randomness);
            byte[] signature = new byte[p.SignatureBytes];
            MLDsaCore.SignMu(p, FromHex(v.Sk), mu, rnd, signature);
            using var dsa = MLDsa.ImportMLDsaPrivateKey(AlgorithmFor(parameterSet), FromHex(v.Sk));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(signature, Is.EqualTo(FromHex(v.Signature)), $"{parameterSet} tcId {v.TcId}: signature mismatch.");
                Assert.That(dsa.VerifyMu(mu, signature), Is.True, $"{parameterSet} tcId {v.TcId}: the ACVP signature must verify.");
                Assert.That(dsa.VerifyMu(mu, dsa.SignMu(mu)), Is.True, $"{parameterSet} tcId {v.TcId}: a fresh signature must verify.");
            }
        }
    }

    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigVerExternalMu_MatchesAcvpVectors(string parameterSet)
    {
        foreach (AcvpSigVerCase v in await MLDsaAcvpVectors.SigVerMu(parameterSet).ConfigureAwait(false))
        {
            using var verifier = MLDsa.ImportMLDsaPublicKey(AlgorithmFor(parameterSet), FromHex(v.Pk));

            bool valid = verifier.VerifyMu(FromHex(v.Mu), FromHex(v.Signature));

            Assert.That(valid, Is.EqualTo(v.Passed), $"{parameterSet} tcId {v.TcId} ({v.Reason}): verification result mismatch.");
        }
    }

    private static IDsa CreateDsa(string parameterSet) => parameterSet switch {
        "ML-DSA-44" => MLDsa44.Create(),
        "ML-DSA-65" => MLDsa65.Create(),
        "ML-DSA-87" => MLDsa87.Create(),
        _ => throw new ArgumentException($"Unknown parameter set: {parameterSet}", nameof(parameterSet)),
    };

    private static MLDsaAlgorithm AlgorithmFor(string parameterSet) => PreHashTestUtil.MLDsaAlgorithmFor(parameterSet);

    private static MLDsaParams ParamsFor(string parameterSet) => PreHashTestUtil.MLDsaParamsFor(parameterSet);

    private static byte[] FromHex(string hex) => MLDsaAcvpVectors.FromHex(hex);
}

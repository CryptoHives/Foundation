// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Dsa.SlhDsa;

using CryptoHives.Foundation.Security.Cryptography.Dsa;
using NUnit.Framework;
using System;
using System.Linq;
using System.Threading.Tasks;
using CH = CryptoHives.Foundation.Security.Cryptography.Dsa;

/// <summary>
/// Known-answer tests for SLH-DSA (FIPS 205) using official NIST ACVP test vectors.
/// </summary>
/// <remarks>
/// Each operation runs through the internal <see cref="SlhDsaCore"/> for byte-exactness and
/// through the key-holding <see cref="CH.SlhDsa"/> API that mirrors
/// <c>System.Security.Cryptography.SlhDsa</c>. <see cref="SlhDsaAcvpVectors"/> says which cases run.
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class SlhDsaAcvpTests
{
    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.KeyGenCases))]
    public async Task KeyGen_MatchesAcvpVectors(string parameterSet)
    {
        SlhDsaParams p = ParamsFor(parameterSet);
        foreach (SlhDsaAcvpVectors.KeyGenCase v in await SlhDsaAcvpVectors.KeyGen(parameterSet).ConfigureAwait(false))
        {
            byte[] pk = new byte[p.PublicKeyBytes];
            byte[] sk = new byte[p.SecretKeyBytes];
            SlhDsaCore.KeyGenFromSeeds(p, FromHex(v.SkSeed), FromHex(v.SkPrf), FromHex(v.PkSeed), pk, sk);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(pk, Is.EqualTo(FromHex(v.Pk)), $"{parameterSet} tcId {v.TcId}: public key mismatch.");
                Assert.That(sk, Is.EqualTo(FromHex(v.Sk)), $"{parameterSet} tcId {v.TcId}: private key mismatch.");
            }
        }
    }

    /// <remarks>
    /// SLH-DSA imports no seed, so this checks that an imported private key exposes its public
    /// key and that both export unchanged.
    /// </remarks>
    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.KeyGenCases))]
    public async Task KeyGen_MatchesAcvpVectors_SlhDsaApi(string parameterSet)
    {
        foreach (SlhDsaAcvpVectors.KeyGenCase v in await SlhDsaAcvpVectors.KeyGen(parameterSet).ConfigureAwait(false))
        {
            using var dsa = CH.SlhDsa.ImportSlhDsaPrivateKey(AlgorithmFor(parameterSet), FromHex(v.Sk));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dsa.ExportSlhDsaPublicKey(), Is.EqualTo(FromHex(v.Pk)), $"{parameterSet} tcId {v.TcId}: public key mismatch.");
                Assert.That(dsa.ExportSlhDsaPrivateKey(), Is.EqualTo(FromHex(v.Sk)), $"{parameterSet} tcId {v.TcId}: private key must survive the round trip.");
            }
        }
    }

    /// <remarks>Deterministic signing uses opt_rand = PK.seed, at offset 2n of the private key.</remarks>
    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.Cases))]
    public async Task SigGenDeterministic_MatchesAcvpVectors(string parameterSet, bool all)
    {
        SlhDsaParams p = ParamsFor(parameterSet);
        foreach (AcvpSigGenCase v in (await SlhDsaAcvpVectors.SigGen(parameterSet, all).ConfigureAwait(false)).Where(c => c.Deterministic))
        {
            byte[] sk = FromHex(v.Sk);
            byte[] signature = new byte[p.SignatureBytes];
            SlhDsaCore.Sign(p, sk, Prefix(v.Context), FromHex(v.Message), sk.AsSpan(2 * p.N, p.N), signature);

            Assert.That(signature, Is.EqualTo(FromHex(v.Signature)), $"{parameterSet} tcId {v.TcId}: signature mismatch.");
        }
    }

    /// <remarks>Signs through the internal interface, so that the ACVP opt_rand can be injected.</remarks>
    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.Cases))]
    public async Task SigGenHedged_MatchesAcvpVectors(string parameterSet, bool all)
    {
        SlhDsaParams p = ParamsFor(parameterSet);
        foreach (AcvpSigGenCase v in (await SlhDsaAcvpVectors.SigGen(parameterSet, all).ConfigureAwait(false)).Where(c => !c.Deterministic))
        {
            byte[] signature = new byte[p.SignatureBytes];
            SlhDsaCore.Sign(p, FromHex(v.Sk), Prefix(v.Context), FromHex(v.Message), FromHex(v.Randomness), signature);

            Assert.That(signature, Is.EqualTo(FromHex(v.Signature)), $"{parameterSet} tcId {v.TcId}: signature mismatch.");
        }
    }

    /// <remarks>
    /// <see cref="CH.SlhDsa"/> signs hedged only, like the in-box type, so it cannot reproduce an
    /// ACVP signature; it verifies it.
    /// </remarks>
    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.Cases))]
    public async Task SigGen_AcvpSignaturesVerify_SlhDsaApi(string parameterSet, bool all)
    {
        foreach (AcvpSigGenCase v in await SlhDsaAcvpVectors.SigGen(parameterSet, all).ConfigureAwait(false))
        {
            using var dsa = CH.SlhDsa.ImportSlhDsaPrivateKey(AlgorithmFor(parameterSet), FromHex(v.Sk));

            Assert.That(dsa.VerifyData(FromHex(v.Message), FromHex(v.Signature), FromHex(v.Context)), Is.True,
                $"{parameterSet} tcId {v.TcId}: the ACVP signature must verify.");
        }
    }

    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.Cases))]
    public async Task SigVer_MatchesAcvpVectors(string parameterSet, bool all)
    {
        SlhDsaParams p = ParamsFor(parameterSet);
        foreach (AcvpSigVerCase v in await SlhDsaAcvpVectors.SigVer(parameterSet, all).ConfigureAwait(false))
        {
            // The core takes the signature as it is; the public API checks the length.
            byte[] signature = FromHex(v.Signature);
            bool valid = signature.Length == p.SignatureBytes
                && SlhDsaCore.Verify(p, FromHex(v.Pk), Prefix(v.Context), FromHex(v.Message), signature);

            Assert.That(valid, Is.EqualTo(v.Passed), $"{parameterSet} tcId {v.TcId} ({v.Reason}): verification result mismatch.");
        }
    }

    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.Cases))]
    public async Task SigVer_MatchesAcvpVectors_SlhDsaApi(string parameterSet, bool all)
    {
        foreach (AcvpSigVerCase v in await SlhDsaAcvpVectors.SigVer(parameterSet, all).ConfigureAwait(false))
        {
            using var verifier = CH.SlhDsa.ImportSlhDsaPublicKey(AlgorithmFor(parameterSet), FromHex(v.Pk));

            bool valid = verifier.VerifyData(FromHex(v.Message), FromHex(v.Signature), FromHex(v.Context));

            Assert.That(valid, Is.EqualTo(v.Passed), $"{parameterSet} tcId {v.TcId} ({v.Reason}): verification result mismatch.");
        }
    }

    private static byte[] Prefix(string contextHex)
    {
        byte[] context = FromHex(contextHex);
        byte[] prefix = new byte[2 + context.Length];
        MLDsaCore.BuildExternalPrefix(context, prefix);
        return prefix;
    }

    private static SlhDsaAlgorithm AlgorithmFor(string parameterSet) => PreHashTestUtil.SlhDsaAlgorithmFor(parameterSet);

    private static SlhDsaParams ParamsFor(string parameterSet) => PreHashTestUtil.SlhDsaParamsFor(parameterSet);

    private static byte[] FromHex(string hex) => SlhDsaAcvpVectors.FromHex(hex);
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Dsa.SlhDsa;

using CryptoHives.Foundation.Security.Cryptography.Dsa;
using NUnit.Framework;
using System;
using System.Threading.Tasks;
using CH = CryptoHives.Foundation.Security.Cryptography.Dsa;

/// <summary>
/// Known-answer tests for HashSLH-DSA (FIPS 205 §10.2) using official NIST ACVP test vectors.
/// </summary>
/// <remarks>
/// The digest PH(M) is computed from the vector's message with this library's own hash
/// functions, so a wrong OID table entry or SHAKE output length fails here too.
/// <see cref="SlhDsaAcvpVectors"/> says which cases run.
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class SlhDsaPreHashAcvpTests
{
    /// <remarks>
    /// Signs through the internal interface: deterministic signing uses opt_rand = PK.seed, at
    /// offset 2n of the private key, and hedged signing gets the ACVP opt_rand injected.
    /// </remarks>
    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.Cases))]
    public async Task SigGenPreHash_MatchesAcvpVectors(string parameterSet, bool all)
    {
        SlhDsaParams p = PreHashTestUtil.SlhDsaParamsFor(parameterSet);
        foreach (AcvpSigGenCase v in await SlhDsaAcvpVectors.SigGen(parameterSet, all, preHash: true).ConfigureAwait(false))
        {
            (byte[] digest, string oid) = PreHashTestUtil.ComputeDigest(v.HashAlg, FromHex(v.Message));

            byte[] prefix = new byte[PreHash.MaxPrefixBytes];
            int prefixLength = PreHash.BuildPrefix(FromHex(v.Context), oid, prefix);

            byte[] sk = FromHex(v.Sk);
            byte[] optRand = v.Deterministic ? sk.AsSpan(2 * p.N, p.N).ToArray() : FromHex(v.Randomness);
            byte[] signature = new byte[p.SignatureBytes];
            SlhDsaCore.Sign(p, sk, prefix.AsSpan(0, prefixLength), digest, optRand, signature);

            Assert.That(signature, Is.EqualTo(FromHex(v.Signature)),
                $"{parameterSet} tcId {v.TcId} (PH = {v.HashAlg}): signature mismatch.");
        }
    }

    /// <remarks>
    /// <see cref="CH.SlhDsa"/> signs hedged only, so it verifies the ACVP signature; signing again
    /// would add to the cost of the 's' sets and cover nothing new.
    /// </remarks>
    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.Cases))]
    public async Task SigGenPreHash_AcvpSignaturesVerify_SlhDsaApi(string parameterSet, bool all)
    {
        foreach (AcvpSigGenCase v in await SlhDsaAcvpVectors.SigGen(parameterSet, all, preHash: true).ConfigureAwait(false))
        {
            using var dsa = CH.SlhDsa.ImportSlhDsaPrivateKey(PreHashTestUtil.SlhDsaAlgorithmFor(parameterSet), FromHex(v.Sk));

            (byte[] digest, string oid) = PreHashTestUtil.ComputeDigest(v.HashAlg, FromHex(v.Message));

            Assert.That(dsa.VerifyPreHash(digest, FromHex(v.Signature), oid, FromHex(v.Context)), Is.True,
                $"{parameterSet} tcId {v.TcId} (PH = {v.HashAlg}): the ACVP signature must verify.");
        }
    }

    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.Cases))]
    public async Task SigVerPreHash_MatchesAcvpVectors(string parameterSet, bool all)
    {
        SlhDsaParams p = PreHashTestUtil.SlhDsaParamsFor(parameterSet);
        foreach (AcvpSigVerCase v in await SlhDsaAcvpVectors.SigVer(parameterSet, all, preHash: true).ConfigureAwait(false))
        {
            (byte[] digest, string oid) = PreHashTestUtil.ComputeDigest(v.HashAlg, FromHex(v.Message));

            byte[] prefix = new byte[PreHash.MaxPrefixBytes];
            int prefixLength = PreHash.BuildPrefix(FromHex(v.Context), oid, prefix);

            // The core takes the signature as it is; the public API checks the length.
            byte[] signature = FromHex(v.Signature);
            bool valid = signature.Length == p.SignatureBytes
                && SlhDsaCore.Verify(p, FromHex(v.Pk), prefix.AsSpan(0, prefixLength), digest, signature);

            Assert.That(valid, Is.EqualTo(v.Passed),
                $"{parameterSet} tcId {v.TcId} (PH = {v.HashAlg}, {v.Reason}): verification result mismatch.");
        }
    }

    [TestCaseSource(typeof(SlhDsaAcvpVectors), nameof(SlhDsaAcvpVectors.Cases))]
    public async Task SigVerPreHash_MatchesAcvpVectors_SlhDsaApi(string parameterSet, bool all)
    {
        foreach (AcvpSigVerCase v in await SlhDsaAcvpVectors.SigVer(parameterSet, all, preHash: true).ConfigureAwait(false))
        {
            using var dsa = CH.SlhDsa.ImportSlhDsaPublicKey(PreHashTestUtil.SlhDsaAlgorithmFor(parameterSet), FromHex(v.Pk));

            (byte[] digest, string oid) = PreHashTestUtil.ComputeDigest(v.HashAlg, FromHex(v.Message));
            bool valid = dsa.VerifyPreHash(digest, FromHex(v.Signature), oid, FromHex(v.Context));

            Assert.That(valid, Is.EqualTo(v.Passed),
                $"{parameterSet} tcId {v.TcId} (PH = {v.HashAlg}, {v.Reason}): verification result mismatch.");
        }
    }

    private static byte[] FromHex(string hex) => PreHashTestUtil.FromHex(hex);
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Dsa.MLDsa;

using CryptoHives.Foundation.Security.Cryptography.Dsa;
using NUnit.Framework;
using System;
using System.Threading.Tasks;
using CH = CryptoHives.Foundation.Security.Cryptography.Dsa;

/// <summary>
/// Known-answer tests for HashML-DSA (FIPS 204 §5.4) using official NIST ACVP test vectors.
/// </summary>
/// <remarks>
/// The digest PH(M) is computed from the vector's message with this library's own hash
/// functions, so a wrong OID table entry or SHAKE output length fails here too.
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class MLDsaPreHashAcvpTests
{
    /// <remarks>
    /// Signs through the internal interface: deterministic signing has zero randomness, hedged
    /// signing gets the ACVP randomness injected.
    /// </remarks>
    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigGenPreHash_MatchesAcvpVectors(string parameterSet)
    {
        MLDsaParams p = PreHashTestUtil.MLDsaParamsFor(parameterSet);
        foreach (AcvpSigGenCase v in await MLDsaAcvpVectors.SigGen(parameterSet, preHash: true).ConfigureAwait(false))
        {
            (byte[] digest, string oid) = PreHashTestUtil.ComputeDigest(v.HashAlg, FromHex(v.Message));

            byte[] prefix = new byte[PreHash.MaxPrefixBytes];
            int prefixLength = PreHash.BuildPrefix(FromHex(v.Context), oid, prefix);

            byte[] rnd = v.Deterministic ? new byte[MLDsaParams.SignSeedBytes] : FromHex(v.Randomness);
            byte[] signature = new byte[p.SignatureBytes];
            MLDsaCore.Sign(p, FromHex(v.Sk), prefix.AsSpan(0, prefixLength), digest, rnd, signature);

            Assert.That(signature, Is.EqualTo(FromHex(v.Signature)),
                $"{parameterSet} tcId {v.TcId} (PH = {v.HashAlg}): signature mismatch.");
        }
    }

    /// <remarks>
    /// <see cref="CH.MLDsa"/> signs hedged only, so it verifies the ACVP signature and round-trips
    /// its own.
    /// </remarks>
    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigGenPreHash_AcvpSignaturesVerify_MLDsaApi(string parameterSet)
    {
        foreach (AcvpSigGenCase v in await MLDsaAcvpVectors.SigGen(parameterSet, preHash: true).ConfigureAwait(false))
        {
            using var dsa = CH.MLDsa.ImportMLDsaPrivateKey(PreHashTestUtil.MLDsaAlgorithmFor(parameterSet), FromHex(v.Sk));

            (byte[] digest, string oid) = PreHashTestUtil.ComputeDigest(v.HashAlg, FromHex(v.Message));
            byte[] context = FromHex(v.Context);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dsa.VerifyPreHash(digest, FromHex(v.Signature), oid, context), Is.True,
                    $"{parameterSet} tcId {v.TcId} (PH = {v.HashAlg}): the ACVP signature must verify.");
                Assert.That(dsa.VerifyPreHash(digest, dsa.SignPreHash(digest, oid, context), oid, context), Is.True,
                    $"{parameterSet} tcId {v.TcId} (PH = {v.HashAlg}): our own signature must verify.");
            }
        }
    }

    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigVerPreHash_MatchesAcvpVectors(string parameterSet)
    {
        MLDsaParams p = PreHashTestUtil.MLDsaParamsFor(parameterSet);
        foreach (AcvpSigVerCase v in await MLDsaAcvpVectors.SigVer(parameterSet, preHash: true).ConfigureAwait(false))
        {
            (byte[] digest, string oid) = PreHashTestUtil.ComputeDigest(v.HashAlg, FromHex(v.Message));

            byte[] prefix = new byte[PreHash.MaxPrefixBytes];
            int prefixLength = PreHash.BuildPrefix(FromHex(v.Context), oid, prefix);

            // The core takes the signature as it is; the public API checks the length.
            byte[] signature = FromHex(v.Signature);
            bool valid = signature.Length == p.SignatureBytes
                && MLDsaCore.Verify(p, FromHex(v.Pk), prefix.AsSpan(0, prefixLength), digest, signature);

            Assert.That(valid, Is.EqualTo(v.Passed),
                $"{parameterSet} tcId {v.TcId} (PH = {v.HashAlg}, {v.Reason}): verification result mismatch.");
        }
    }

    [TestCaseSource(typeof(MLDsaAcvpVectors), nameof(MLDsaAcvpVectors.ParameterSets))]
    public async Task SigVerPreHash_MatchesAcvpVectors_MLDsaApi(string parameterSet)
    {
        foreach (AcvpSigVerCase v in await MLDsaAcvpVectors.SigVer(parameterSet, preHash: true).ConfigureAwait(false))
        {
            using var dsa = CH.MLDsa.ImportMLDsaPublicKey(PreHashTestUtil.MLDsaAlgorithmFor(parameterSet), FromHex(v.Pk));

            (byte[] digest, string oid) = PreHashTestUtil.ComputeDigest(v.HashAlg, FromHex(v.Message));
            bool valid = dsa.VerifyPreHash(digest, FromHex(v.Signature), oid, FromHex(v.Context));

            Assert.That(valid, Is.EqualTo(v.Passed),
                $"{parameterSet} tcId {v.TcId} (PH = {v.HashAlg}, {v.Reason}): verification result mismatch.");
        }
    }

    private static byte[] FromHex(string hex) => PreHashTestUtil.FromHex(hex);
}

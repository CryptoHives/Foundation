// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Dsa.SlhDsa;

using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// Reads the NIST ACVP conformance vectors for SLH-DSA (FIPS 205) and HashSLH-DSA (FIPS 205 §10.2).
/// </summary>
/// <remarks>
/// A test runs a sample of the cases of an 'f' parameter set by default; it still covers every
/// signing mode, every pre-hash function and every reason a signature is rejected. All cases of a
/// parameter set, and every case of an 's' set, are explicit and <c>Slow</c>.
/// </remarks>
internal static class SlhDsaAcvpVectors
{
    // The order in which the pre-hash sample gives each parameter set its pre-hash function.
    private static readonly string[] _preHashFunctions = [
        "SHA2-224", "SHA2-256", "SHA2-384", "SHA2-512", "SHA2-512/224", "SHA2-512/256",
        "SHA3-224", "SHA3-256", "SHA3-384", "SHA3-512", "SHAKE-128", "SHAKE-256"];

    // Their reasons span both hash families, both speeds, all security categories and the SHA-512 split.
    private static readonly string[] _everyReason =
        ["SLH-DSA-SHA2-128f", "SLH-DSA-SHAKE-128f", "SLH-DSA-SHA2-192s", "SLH-DSA-SHAKE-256f"];

    private static readonly string[] _everyPreHashReason = ["SLH-DSA-SHA2-128f", "SLH-DSA-SHAKE-256f"];

    private static readonly string[] _parameterSets = [
        "SLH-DSA-SHA2-128s", "SLH-DSA-SHAKE-128s", "SLH-DSA-SHA2-128f", "SLH-DSA-SHAKE-128f",
        "SLH-DSA-SHA2-192s", "SLH-DSA-SHAKE-192s", "SLH-DSA-SHA2-192f", "SLH-DSA-SHAKE-192f",
        "SLH-DSA-SHA2-256s", "SLH-DSA-SHAKE-256s", "SLH-DSA-SHA2-256f", "SLH-DSA-SHAKE-256f"];

    private static readonly string[] _sortedParameterSets = [.. _parameterSets.OrderBy(s => s, StringComparer.Ordinal)];

    /// <summary>
    /// Gets the test cases: a parameter set, and whether to run all of its vectors or a sample.
    /// </summary>
    public static IEnumerable<TestCaseData> Cases
    {
        get
        {
            foreach (string parameterSet in _parameterSets)
            {
                if (parameterSet[^1] == 'f')
                {
                    yield return new TestCaseData(parameterSet, false).SetArgDisplayNames(parameterSet, "sample");
                }

                yield return new TestCaseData(parameterSet, true).SetArgDisplayNames(parameterSet, "all")
                    .SetCategory("Slow").Explicit("Slow: every case of a parameter set.");
            }
        }
    }

    /// <summary>
    /// Gets the test cases of key generation, which runs all vectors: the parameter sets.
    /// </summary>
    public static IEnumerable<TestCaseData> KeyGenCases
    {
        get
        {
            foreach (string parameterSet in _parameterSets)
            {
                var data = new TestCaseData(parameterSet);
                yield return parameterSet[^1] == 'f' ? data : data.SetCategory("Slow").Explicit("Slow: an 's' parameter set.");
            }
        }
    }

    /// <summary>
    /// Reads the key generation cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <returns>The cases.</returns>
    public static Task<List<KeyGenCase>> KeyGen(string parameterSet) => AcvpFile.SlhDsaKeyGen.Read(
        parameterSet, AcvpFile.Tests, (_, t) => new KeyGenCase(
            t.GetProperty("tcId").GetInt32(), AcvpFile.Text(t, "skSeed"), AcvpFile.Text(t, "skPrf"),
            AcvpFile.Text(t, "pkSeed"), AcvpFile.Text(t, "pk"), AcvpFile.Text(t, "sk")));

    /// <summary>
    /// Reads the signature generation cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <param name="all">Whether to read all cases rather than the sample.</param>
    /// <param name="preHash">Whether to read the HashSLH-DSA cases instead of the pure ones.</param>
    /// <returns>The cases.</returns>
    /// <remarks>
    /// The sample signs once in each mode; with pre-hashing, under a function chosen by the
    /// parameter set, so that the twelve sets use all twelve functions.
    /// </remarks>
    public static Task<List<AcvpSigGenCase>> SigGen(string parameterSet, bool all, bool preHash = false) => AcvpFile.SlhDsaSigGen.Read(
        parameterSet,
        g => !IsExternal(g, preHash) ? [] : all ? AcvpFile.Tests(g)
            : AcvpFile.Tests(g).Where(t => !preHash || AcvpFile.Text(t, "hashAlg") == PreHashFunction(parameterSet)).Take(1),
        (g, t) => AcvpSigGenCase.Read(g, t, "additionalRandomness"));

    /// <summary>
    /// Reads the signature verification cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <param name="all">Whether to read all cases rather than the sample.</param>
    /// <param name="preHash">Whether to read the HashSLH-DSA cases instead of the pure ones.</param>
    /// <returns>The cases.</returns>
    /// <remarks>
    /// The sample verifies one valid signature, and on a few parameter sets one signature for
    /// each reason of rejection.
    /// </remarks>
    public static Task<List<AcvpSigVerCase>> SigVer(string parameterSet, bool all, bool preHash = false) => AcvpFile.SlhDsaSigVer.Read(
        parameterSet,
        g => !IsExternal(g, preHash) ? [] : all ? AcvpFile.Tests(g) : SigVerSample(g, parameterSet, preHash),
        (_, t) => AcvpSigVerCase.Read(t));

    /// <summary>
    /// Converts a hexadecimal string to bytes.
    /// </summary>
    /// <param name="hex">The hexadecimal string.</param>
    /// <returns>The decoded bytes.</returns>
    public static byte[] FromHex(string hex) => PreHashTestUtil.FromHex(hex);

    private static bool IsExternal(JsonElement group, bool preHash) => AcvpFile.IsExternal(group, preHash ? "preHash" : "pure");

    private static string PreHashFunction(string parameterSet)
        => _preHashFunctions[Array.IndexOf(_sortedParameterSets, parameterSet) % _preHashFunctions.Length];

    private static IEnumerable<JsonElement> SigVerSample(JsonElement group, string parameterSet, bool preHash)
    {
        bool everyReason = Array.IndexOf(preHash ? _everyPreHashReason : _everyReason, parameterSet) >= 0;
        bool valid = false;
        var reasons = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement test in AcvpFile.Tests(group))
        {
            if (test.GetProperty("testPassed").GetBoolean())
            {
                if (valid) continue;
                valid = true;
                yield return test;
            }
            else if (everyReason && reasons.Add(AcvpFile.Text(test, "reason")))
            {
                yield return test;
            }
        }
    }

    /// <summary>A key generation case.</summary>
    internal sealed class KeyGenCase(int tcId, string skSeed, string skPrf, string pkSeed, string pk, string sk)
    {
        /// <summary>The ACVP test case id.</summary>
        public int TcId { get; } = tcId;

        /// <summary>SK.seed.</summary>
        public string SkSeed { get; } = skSeed;

        /// <summary>SK.prf.</summary>
        public string SkPrf { get; } = skPrf;

        /// <summary>PK.seed.</summary>
        public string PkSeed { get; } = pkSeed;

        /// <summary>The expected public key.</summary>
        public string Pk { get; } = pk;

        /// <summary>The expected private key.</summary>
        public string Sk { get; } = sk;
    }
}

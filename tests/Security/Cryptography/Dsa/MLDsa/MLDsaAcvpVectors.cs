// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Dsa.MLDsa;

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// Reads the NIST ACVP conformance vectors for ML-DSA (FIPS 204) and HashML-DSA (FIPS 204 §5.4).
/// </summary>
/// <remarks>
/// All cases of the external interface, and the ones with an external μ, which is what the library implements.
/// </remarks>
internal static class MLDsaAcvpVectors
{
    /// <summary>
    /// Gets the ACVP names of the parameter sets.
    /// </summary>
    public static string[] ParameterSets { get; } = ["ML-DSA-44", "ML-DSA-65", "ML-DSA-87"];

    /// <summary>
    /// Reads the key generation cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <returns>The cases.</returns>
    public static Task<List<KeyGenCase>> KeyGen(string parameterSet) => AcvpFile.MLDsaKeyGen.Read(
        parameterSet, AcvpFile.Tests, (_, t) => new KeyGenCase(
            t.GetProperty("tcId").GetInt32(), AcvpFile.Text(t, "seed"), AcvpFile.Text(t, "pk"), AcvpFile.Text(t, "sk")));

    /// <summary>
    /// Reads the signature generation cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <param name="preHash">Whether to read the HashML-DSA cases instead of the pure ones.</param>
    /// <returns>The cases.</returns>
    public static Task<List<AcvpSigGenCase>> SigGen(string parameterSet, bool preHash = false) => AcvpFile.MLDsaSigGen.Read(
        parameterSet, g => External(g, preHash), (g, t) => AcvpSigGenCase.Read(g, t, "rnd"));

    /// <summary>
    /// Reads the signature verification cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <param name="preHash">Whether to read the HashML-DSA cases instead of the pure ones.</param>
    /// <returns>The cases.</returns>
    public static Task<List<AcvpSigVerCase>> SigVer(string parameterSet, bool preHash = false) => AcvpFile.MLDsaSigVer.Read(
        parameterSet, g => External(g, preHash), (_, t) => AcvpSigVerCase.Read(t));

    /// <summary>
    /// Reads the signature generation cases with an external μ of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <returns>The cases.</returns>
    public static Task<List<AcvpSigGenCase>> SigGenMu(string parameterSet) => AcvpFile.MLDsaSigGen.Read(
        parameterSet, ExternalMu, (g, t) => AcvpSigGenCase.Read(g, t, "rnd"));

    /// <summary>
    /// Reads the signature verification cases with an external μ of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <returns>The cases.</returns>
    public static Task<List<AcvpSigVerCase>> SigVerMu(string parameterSet) => AcvpFile.MLDsaSigVer.Read(
        parameterSet, ExternalMu, (_, t) => AcvpSigVerCase.Read(t));

    /// <summary>
    /// Converts a hexadecimal string to bytes.
    /// </summary>
    /// <param name="hex">The hexadecimal string.</param>
    /// <returns>The decoded bytes.</returns>
    public static byte[] FromHex(string hex) => PreHashTestUtil.FromHex(hex);

    private static IEnumerable<JsonElement> External(JsonElement group, bool preHash)
        => AcvpFile.IsExternal(group, preHash ? "preHash" : "pure") ? AcvpFile.Tests(group) : Enumerable.Empty<JsonElement>();

    private static IEnumerable<JsonElement> ExternalMu(JsonElement group)
        => AcvpFile.HasExternalMu(group) ? AcvpFile.Tests(group) : Enumerable.Empty<JsonElement>();

    /// <summary>A key generation case.</summary>
    internal sealed class KeyGenCase(int tcId, string seed, string pk, string sk)
    {
        /// <summary>The ACVP test case id.</summary>
        public int TcId { get; } = tcId;

        /// <summary>The seed.</summary>
        public string Seed { get; } = seed;

        /// <summary>The expected public key.</summary>
        public string Pk { get; } = pk;

        /// <summary>The expected private key.</summary>
        public string Sk { get; } = sk;
    }
}

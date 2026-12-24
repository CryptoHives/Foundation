// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Kem.MLKem;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// Reads the NIST ACVP conformance vectors for ML-KEM (FIPS 203), all of them.
/// </summary>
internal static class MLKemAcvpVectors
{
    /// <summary>
    /// Gets the ACVP names of the parameter sets.
    /// </summary>
    public static string[] ParameterSets { get; } = ["ML-KEM-512", "ML-KEM-768", "ML-KEM-1024"];

    /// <summary>
    /// Reads the key generation cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <returns>The cases.</returns>
    public static Task<List<KeyGenCase>> KeyGen(string parameterSet) => AcvpFile.MLKemKeyGen.Read(
        parameterSet, AcvpFile.Tests, (_, t) => new KeyGenCase(
            TcId(t), AcvpFile.Text(t, "d"), AcvpFile.Text(t, "z"), AcvpFile.Text(t, "ek"), AcvpFile.Text(t, "dk")));

    /// <summary>
    /// Reads the encapsulation cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <returns>The cases.</returns>
    public static Task<List<EncapsCase>> Encaps(string parameterSet) => AcvpFile.MLKemEncapDecap.Read(
        parameterSet, g => Function(g, "encapsulation"), (_, t) => new EncapsCase(
            TcId(t), AcvpFile.Text(t, "ek"), AcvpFile.Text(t, "dk"), AcvpFile.Text(t, "m"),
            AcvpFile.Text(t, "c"), AcvpFile.Text(t, "k")));

    /// <summary>
    /// Reads the decapsulation cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <returns>The cases.</returns>
    public static Task<List<DecapsCase>> Decaps(string parameterSet) => AcvpFile.MLKemEncapDecap.Read(
        parameterSet, g => Function(g, "decapsulation"), (_, t) => new DecapsCase(
            TcId(t), AcvpFile.Text(t, "reason"), AcvpFile.Text(t, "dk"), AcvpFile.Text(t, "c"), AcvpFile.Text(t, "k")));

    /// <summary>
    /// Reads the encapsulation key check cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <returns>The cases, each with the encapsulation key.</returns>
    public static Task<List<KeyCheckCase>> EncapsulationKeyCheck(string parameterSet) => AcvpFile.MLKemEncapDecap.Read(
        parameterSet, g => Function(g, "encapsulationKeyCheck"), (_, t) => KeyCheck(t, "ek"));

    /// <summary>
    /// Reads the decapsulation key check cases of a parameter set.
    /// </summary>
    /// <param name="parameterSet">The ACVP name of the parameter set.</param>
    /// <returns>The cases, each with the decapsulation key.</returns>
    public static Task<List<KeyCheckCase>> DecapsulationKeyCheck(string parameterSet) => AcvpFile.MLKemEncapDecap.Read(
        parameterSet, g => Function(g, "decapsulationKeyCheck"), (_, t) => KeyCheck(t, "dk"));

    /// <summary>
    /// Converts a hexadecimal string to bytes.
    /// </summary>
    /// <param name="hex">The hexadecimal string.</param>
    /// <returns>The decoded bytes.</returns>
    public static byte[] FromHex(string hex)
    {
        byte[] bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        }

        return bytes;
    }

    private static IEnumerable<JsonElement> Function(JsonElement group, string function)
        => AcvpFile.Text(group, "function") == function ? AcvpFile.Tests(group) : Enumerable.Empty<JsonElement>();

    private static int TcId(JsonElement test) => test.GetProperty("tcId").GetInt32();

    private static KeyCheckCase KeyCheck(JsonElement test, string key) => new(
        TcId(test), test.GetProperty("testPassed").GetBoolean(), AcvpFile.Text(test, "reason"), AcvpFile.Text(test, key));

    /// <summary>A key generation case.</summary>
    internal sealed class KeyGenCase(int tcId, string d, string z, string ek, string dk)
    {
        /// <summary>The ACVP test case id.</summary>
        public int TcId { get; } = tcId;

        /// <summary>The d half of the seed.</summary>
        public string D { get; } = d;

        /// <summary>The z half of the seed.</summary>
        public string Z { get; } = z;

        /// <summary>The expected encapsulation key.</summary>
        public string Ek { get; } = ek;

        /// <summary>The expected decapsulation key.</summary>
        public string Dk { get; } = dk;
    }

    /// <summary>An encapsulation case.</summary>
    internal sealed class EncapsCase(int tcId, string ek, string dk, string m, string c, string k)
    {
        /// <summary>The ACVP test case id.</summary>
        public int TcId { get; } = tcId;

        /// <summary>The encapsulation key.</summary>
        public string Ek { get; } = ek;

        /// <summary>The matching decapsulation key.</summary>
        public string Dk { get; } = dk;

        /// <summary>The encapsulation message.</summary>
        public string M { get; } = m;

        /// <summary>The expected ciphertext.</summary>
        public string C { get; } = c;

        /// <summary>The expected shared secret.</summary>
        public string K { get; } = k;
    }

    /// <summary>A decapsulation case.</summary>
    internal sealed class DecapsCase(int tcId, string reason, string dk, string c, string k)
    {
        /// <summary>The ACVP test case id.</summary>
        public int TcId { get; } = tcId;

        /// <summary>What the case tests.</summary>
        public string Reason { get; } = reason;

        /// <summary>The decapsulation key.</summary>
        public string Dk { get; } = dk;

        /// <summary>The ciphertext.</summary>
        public string C { get; } = c;

        /// <summary>The expected shared secret.</summary>
        public string K { get; } = k;
    }

    /// <summary>A key check case.</summary>
    internal sealed class KeyCheckCase(int tcId, bool passed, string reason, string key)
    {
        /// <summary>The ACVP test case id.</summary>
        public int TcId { get; } = tcId;

        /// <summary>Whether the key is valid.</summary>
        public bool Passed { get; } = passed;

        /// <summary>What the case tests.</summary>
        public string Reason { get; } = reason;

        /// <summary>The key.</summary>
        public string Key { get; } = key;
    }
}

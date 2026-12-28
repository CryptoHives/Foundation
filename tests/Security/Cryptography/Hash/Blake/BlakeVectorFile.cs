// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Hash.Blake;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// The official vector files of BLAKE2 and BLAKE3, downloaded on first use.
/// </summary>
internal static class BlakeVectorFile
{
    private const string Blake2Sha256 = "5031ac14800798ae15cee79c04d65e326a575f2c968c7e2846a79bd07a1c0e61";
    private const string Blake3Sha256 = "dcb91ea8accc77e6d6e632af7cdc1a99a9f3ae78cf648da595c7d064db32f624";

    // GitHub refuses some downloads when many jobs run, so each file has a second source.
    private static readonly TestDownload _blake2 = new(
        ("https://raw.githubusercontent.com/BLAKE2/BLAKE2/ed1974ea83433eba7b2d95c5dcd9ac33cb847913/testvectors/blake2-kat.json", Blake2Sha256),
        ("https://cdn.jsdelivr.net/gh/BLAKE2/BLAKE2@ed1974ea83433eba7b2d95c5dcd9ac33cb847913/testvectors/blake2-kat.json", Blake2Sha256));

    private static readonly TestDownload _blake3 = new(
        ("https://raw.githubusercontent.com/BLAKE3-team/BLAKE3/1.8.9/test_vectors/test_vectors.json", Blake3Sha256),
        ("https://cdn.jsdelivr.net/gh/BLAKE3-team/BLAKE3@1.8.9/test_vectors/test_vectors.json", Blake3Sha256));

    /// <summary>
    /// Reads the cases of one BLAKE2 variant.
    /// </summary>
    /// <param name="name">The variant, for example <c>blake2b</c>.</param>
    /// <param name="isKeyed">Whether to read the cases with a key or those without.</param>
    /// <returns>The key, the message and the hash of each case.</returns>
    public static async Task<List<(byte[] Key, byte[] Message, byte[] Hash)>> Blake2(string name, bool isKeyed)
    {
        using JsonDocument document = JsonDocument.Parse(await _blake2.Get().ConfigureAwait(false));
        var cases = new List<(byte[] Key, byte[] Message, byte[] Hash)>();
        foreach (JsonElement element in document.RootElement.EnumerateArray())
        {
            byte[] key = Bytes(element, "key");
            if (element.GetProperty("hash").GetString() != name || (key.Length > 0) != isKeyed) continue;

            cases.Add((key, Bytes(element, "in"), Bytes(element, "out")));
        }

        return cases.Count > 0 ? cases : throw new InvalidDataException($"No case for {name}.");
    }

    /// <summary>
    /// Reads the BLAKE3 cases of one mode.
    /// </summary>
    /// <param name="mode">The name of the output: <c>hash</c>, <c>keyed_hash</c> or <c>derive_key</c>.</param>
    /// <returns>The key and the context string of the file, and the input length and the extended output of each case.</returns>
    public static async Task<(byte[] Key, string Context, List<(int Length, byte[] Output)> Cases)> Blake3(string mode)
    {
        using JsonDocument document = JsonDocument.Parse(await _blake3.Get().ConfigureAwait(false));
        JsonElement root = document.RootElement;
        return (
            Encoding.ASCII.GetBytes(root.GetProperty("key").GetString()!),
            root.GetProperty("context_string").GetString()!,
            [.. root.GetProperty("cases").EnumerateArray().Select(element => (element.GetProperty("input_len").GetInt32(), Bytes(element, mode)))]);
    }

    private static byte[] Bytes(JsonElement element, string name) => TestHelpers.FromHexString(element.GetProperty(name).GetString()!);
}

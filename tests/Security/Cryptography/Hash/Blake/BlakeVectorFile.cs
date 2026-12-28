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
    private static readonly TestDownload _archive = new((
        "https://github.com/CryptoHives/Foundation/releases/download/blake-archive-1/blake-testvectors.zip",
        "9969f229f75800dcfa9da21a7ed0eeb34c25616a6a04bca7a1a29b024a386e43"));

    /// <summary>
    /// Reads the cases of one BLAKE2 variant.
    /// </summary>
    /// <param name="name">The variant, for example <c>blake2b</c>.</param>
    /// <param name="isKeyed">Whether to read the cases with a key or those without.</param>
    /// <returns>The key, the message and the hash of each case.</returns>
    public static async Task<List<(byte[] Key, byte[] Message, byte[] Hash)>> Blake2(string name, bool isKeyed)
    {
        using JsonDocument document = JsonDocument.Parse(await _archive.GetZipEntry("BLAKE2/testvectors/blake2-kat.json").ConfigureAwait(false));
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
        using JsonDocument document = JsonDocument.Parse(await _archive.GetZipEntry("BLAKE3/test_vectors/test_vectors.json").ConfigureAwait(false));
        JsonElement root = document.RootElement;
        return (
            Encoding.ASCII.GetBytes(root.GetProperty("key").GetString()!),
            root.GetProperty("context_string").GetString()!,
            [.. root.GetProperty("cases").EnumerateArray().Select(element => (element.GetProperty("input_len").GetInt32(), Bytes(element, mode)))]);
    }

    private static byte[] Bytes(JsonElement element, string name) => TestHelpers.FromHexString(element.GetProperty(name).GetString()!);
}

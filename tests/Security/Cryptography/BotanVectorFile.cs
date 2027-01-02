// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

/// <summary>
/// The vector files of the Botan library, downloaded on first use.
/// </summary>
/// <remarks>Most vectors were generated and are not official, so they compare with another implementation.</remarks>
internal static class BotanVectorFile
{
    private const string MirrorUrl = "https://github.com/CryptoHives/Foundation/releases/download/botan-archive-1/";
    private const string SourceUrl =
        "https://raw.githubusercontent.com/randombit/botan/1d7dc2e2e029a144c28eba0206cd468e677db2e9/src/tests/data/";

    private static readonly Dictionary<string, TestDownload> _files = new[] {
        File("mac", "hmac", "3e7e8730b1bd26e266f03a3db1658f90dc2a915ee281634aba09c1fde506b3df"),
        File("hash", "keccak", "3814e962291181cec732b79992ba04af4e7e7fdc7ef6c98f85560cae252b39f2"),
        File("block", "kuznyechik", "7616f5da3300d02cb00a479a5da63858a8d1a38aefd327bf11e521bf06741bb8"),
        File("hash", "md5", "fb507f6f79b2a4350afbe6e84ec6bfda3296ef0f308dfc43d234a754ac49759e"),
        File("pbkdf", "pkcs12_kdf", "7ae2b73cec1a8386ce3775cf3ce542dfb554a9af60adc2b6e4c5eff71862f557"),
        File("mac", "poly1305", "1bb03b2b0476b9c088a347e458d503bd0cebc2cdfb733499a6bded50ffcc9dff"),
        File("hash", "ripemd160", "4e96f655dcee4bac9c0e458be294dd187236b9b3edb05b0b6277bbef6032296c"),
        File("hash", "sm3", "9403cafd14e520585cb7114779733bc03f4029f517a2c224c5dda5e24e00ae7e"),
        File("block", "sm4", "1887f3926d427bc021b31c6a9b0628d0c0618a07aacb20bae32ec7c4316099e5"),
        File("hash", "streebog", "de93301dbde4d7a260f7ab6ca6c41ef8bb24c00cb2fce87ef8e4b95c15250708"),
        File("hash", "whirlpool", "c205011b1f0c489d06e9976798976eff3c4d01534b617cdb7399de6b7cef8f41"),
    }.ToDictionary(file => file.Name, file => file.Download);

    /// <summary>
    /// Reads the vectors of one algorithm.
    /// </summary>
    /// <param name="name">The name of the file without extension.</param>
    /// <param name="algorithm">The name of the algorithm in the file.</param>
    /// <param name="last">The last value of every vector.</param>
    /// <returns>At least one vector.</returns>
    /// <exception cref="InvalidDataException">The file has no vector for the algorithm.</exception>
    public static async Task<IReadOnlyList<CavpVector>> Read(string name, string algorithm, string last = "Out")
    {
        string text = Encoding.UTF8.GetString(await _files[name].Get().ConfigureAwait(false));
        var vectors = new List<CavpVector>();
        var values = new Dictionary<string, string>();
        bool isSelected = false;
        foreach (string line in text.Split('\n').Select(line => line.Trim()))
        {
            if (line.StartsWith("[", StringComparison.Ordinal)) isSelected = line == $"[{algorithm}]";

            int separator = line.IndexOf('=');
            if (!isSelected || separator < 0 || line[0] == '#') continue;

            string key = line.Substring(0, separator).Trim();
            values[key] = line.Substring(separator + 1).Trim();
            if (key == last) vectors.Add(new CavpVector(new Dictionary<string, string>(values)));
        }

        return vectors.Count > 0 ? vectors : throw new InvalidDataException($"{name} has no vector for {algorithm}.");
    }

    private static (string Name, TestDownload Download) File(string folder, string name, string sha256) =>
        (name, new TestDownload(($"{MirrorUrl}{name}.vec", sha256), ($"{SourceUrl}{folder}/{name}.vec", sha256)));
}

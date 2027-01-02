// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Hash.Regional;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

/// <summary>
/// The LSH vector files of Crypto++, downloaded on first use.
/// </summary>
/// <remarks>The vectors were generated and are not official, so they compare with another implementation.</remarks>
internal sealed class LshVectorFile
{
    private const string MirrorUrl = "https://github.com/CryptoHives/Foundation/releases/download/lsh-archive-1/";
    private const string SourceUrl = "https://raw.githubusercontent.com/weidai11/cryptopp/CRYPTOPP_8_9_0/TestVectors/";

    private readonly TestDownload _download;

    private LshVectorFile(string name, string sha256) => _download = new TestDownload(
        (MirrorUrl + name, sha256),
        (SourceUrl + name, sha256));

    /// <summary>LSH-256 with 224 and 256 bits, named <c>LSH-224</c> and <c>LSH-256</c>.</summary>
    public static LshVectorFile Lsh256 { get; } =
        new("lsh256.txt", "e4726c1cb7cc1a72638b4a28a913273e3331702a317866f31580ff4cc2b3ee47");

    /// <summary>LSH-512 with 384 and 512 bits, named <c>LSH-384</c> and <c>LSH-512</c>.</summary>
    public static LshVectorFile Lsh512 { get; } =
        new("lsh512.txt", "007da3e86c4319eacd98252139a4b970bc0e9a3c2fb5723bd2a56facc7dd1860");

    /// <summary>LSH-512 with 256 bits, named <c>LSH-512-256</c>.</summary>
    public static LshVectorFile Lsh512With256Bits { get; } =
        new("lsh512_256.txt", "ef394eaf3cb94585a18ddd2bf4da922ab6fc89f71eea24104372f95c0d76349c");

    /// <summary>
    /// Reads the cases of one algorithm.
    /// </summary>
    /// <param name="name">The name of the algorithm in the file.</param>
    /// <returns>The message and the digest of each case.</returns>
    /// <exception cref="InvalidDataException">The file has no case for the algorithm.</exception>
    public async Task<List<(byte[] Message, byte[] Digest)>> Read(string name)
    {
        string text = Encoding.ASCII.GetString(await _download.Get().ConfigureAwait(false));
        var cases = new List<(byte[] Message, byte[] Digest)>();
        string algorithm = "";
        byte[] message = [];
        foreach (string line in text.Split('\n'))
        {
            int separator = line.IndexOf(':');
            if (separator < 0) continue;

            string value = line.Substring(separator + 1).Trim();
            switch (line.Substring(0, separator))
            {
                case "Name":
                    algorithm = value;
                    break;
                case "Message":
                    message = ParseMessage(value);
                    break;
                case "Digest" when algorithm == name:
                    cases.Add((message, TestHelpers.FromHexString(value)));
                    break;
            }
        }

        return cases.Count > 0 ? cases : throw new InvalidDataException($"No case for {name}.");
    }

    private static byte[] ParseMessage(string value)
    {
        if (!value.StartsWith("r", StringComparison.Ordinal)) return TestHelpers.FromHexString(value);

        // "r128 00" is the byte 00, repeated 128 times.
        string[] parts = value.Substring(1).Split(' ');
        byte[] message = new byte[int.Parse(parts[0], CultureInfo.InvariantCulture)];
        message.AsSpan().Fill(byte.Parse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        return message;
    }
}

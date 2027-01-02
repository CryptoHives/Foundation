// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

/// <summary>
/// Vector files of the Korean cryptographic module validation program (KCMVP), downloaded on first use from KISA.
/// </summary>
/// <remarks>
/// The files have no license, so there is no mirror and build servers skip the tests. If the download fails, the
/// message of the skipped test says how to get the archive by hand.
/// </remarks>
internal sealed class KisaArchive
{
    private const string PageUrl = "https://seed.kisa.or.kr/kisa/kcmvp/EgovVerification.do";
    private const string KisaUrl = "https://seed.kisa.or.kr/async/MultiFile/download.do?FS_KEYNO=";
    private const string CopyUrl =
        "https://raw.githubusercontent.com/RyuaNerin/go-krypto/03fec1d1e1711ec949a6db4e04a8cd47eeaaf9cc/internal/cavp/testdata/";

    private readonly string _row;
    private readonly TestDownload _download;
    private readonly Dictionary<string, TestDownload> _copies;

    private KisaArchive(string row, string id, string sha256, string name, Dictionary<string, string> copies)
    {
        _row = row;
        _download = new TestDownload(name + ".zip", (KisaUrl + id, sha256));
        _copies = copies.ToDictionary(
            copy => copy.Key, copy => new TestDownload(($"{CopyUrl}{name}/{copy.Key}.txt.gz", copy.Value)));
    }

    /// <summary>ARIA in all modes.</summary>
    public static KisaArchive Aria { get; } = new("ARIA", "FS_0000000186", "530f1247691735ce5cf4efda397737fb9a63555f06ea7dd681a31bb89e85a26c",
        "01. ARIA", new()
        {
            ["ARIA-128_(ECB)_KAT"] = "9cf9c82fca7c7a3785473690047cfd6058e75b54ebf6a6d3886f7cd052032519",
            ["ARIA-192_(ECB)_KAT"] = "033870bead8f7f87b094742b6e289795258486fe4c49007f204a1712d9907d40",
            ["ARIA-256_(ECB)_KAT"] = "e6c9cffd855a0b38534409bd614437b6308c24b9879b6d82c5622933fe65b10d",
            ["CCM_ARIA-128_DV"] = "f54282984d9d9cd2c07d727b069f00f0a539a7e66bf8d13442380bf197b3ee06",
            ["CCM_ARIA-128_GE"] = "742f5dfc1eedc3d106e438ba2af2f5e1e46daf89fdddf021fcc1ba5a902d6646",
        });

    /// <summary>SEED in all modes.</summary>
    public static KisaArchive Seed { get; } = new("SEED", "FS_0000000187", "3c3a5e1d33d39de5eceecf550b52b15a276486c9a5c15a6899e993f19252833e",
        "02. SEED", new()
        {
            ["SEED-128_(ECB)_KAT"] = "e03258e5ece026a03d4478c0ed28150db6dff836c2fa8c8c384d38b99199fcc8",
        });

    /// <summary>LSH of whole bytes.</summary>
    public static KisaArchive Lsh { get; } = new("LSH", "FS_0000000190", "713c1026ea82456fc106321efb2b133e2ab814628a71f3b8111cd7ecf9e7feea",
        "06. LSH", new()
        {
            ["LSH-256-224_(Byte)_SMT"] = "c3661bd368b7ecb72da0e88f116042de72ae4a22fc89c6f7815fe68275714093",
            ["LSH-256-256_(Byte)_SMT"] = "2f00bcaa6714393864de786f61341f8fe40f585f2128ad7158867cebfc306ad7",
            ["LSH-512-224_(Byte)_SMT"] = "412d181fffc7fd7c03dd7208d7c65ff8a4a6c82e0ae560b928812cc200acacb1",
            ["LSH-512-256_(Byte)_SMT"] = "40e5073f5ca24ec4fd8ee183ff6d7dd828c45bee7251e278b7130ad7f1a6b220",
            ["LSH-512-384_(Byte)_SMT"] = "d868bbff8763fd2f877db3f626caeae975e35dd03fe4cfe64da7ffb0af742b87",
            ["LSH-512-512_(Byte)_SMT"] = "65fc2f7a1c86f40a41873a76b5dc4cdd9b91a6979db96193271b42c8206887ff",
        });

    /// <summary>HMAC with LSH, SHA-2 and SHA-3.</summary>
    public static KisaArchive Hmac { get; } = new("HMAC", "FS_0000000195", "21deca89e52de992e5df8dc8183dadc11828f8e0d5101d25e900c8aee7bd3599",
        "08. HMAC", new()
        {
            ["HMAC_LSH-256-256_KAT"] = "3de4c8864fa107d9209c26e51126095c54c930596b190bb9e305a79b084525b0",
            ["HMAC_LSH-512-512_KAT"] = "053e99896b2066997d7792904d65ba103c2eac7825dd944d562d967266a8c2e5",
            ["HMAC_SHA-256_KAT"] = "fbaba63173c6cc90a08141c7ac8a89aa64ada696a95890dc751523e6afe510a3",
        });

    /// <summary>
    /// Reads the vectors of one file. If KISA cannot be reached, the copy in go-krypto is used for the files it has.
    /// </summary>
    /// <param name="name">The file name without extension.</param>
    /// <param name="marker">The value that every vector has.</param>
    /// <returns>At least one vector.</returns>
    /// <exception cref="InvalidDataException">The file is missing, has another hash or has no vectors.</exception>
    public async Task<IReadOnlyList<CavpVector>> Read(string name, string marker = "COUNT")
    {
        if (TestDownload.IsBuildServer) Assert.Ignore("The files of KISA are not downloaded on build servers.");

        byte[] content;
        try
        {
            content = await Load(name).ConfigureAwait(false);
        }
        catch (IgnoreException e)
        {
            Assert.Ignore(
                $"{e.Message}\nTo download the archive by hand, open {PageUrl} in a browser, press the right one of the two "
                + $"DOWNLOAD buttons (테스트벡터, test vectors) in the row {_row}, and save the file as {_download.LocalPath}");
            throw;
        }

        List<CavpVector> vectors = CavpArchive.Parse(Encoding.ASCII.GetString(content).Split('\n'), marker);
        return vectors.Count > 0 ? vectors : throw new InvalidDataException($"{name} has no vectors.");
    }

    private async Task<byte[]> Load(string name)
    {
        try
        {
            return await _download.GetZipEntry(name + ".txt").ConfigureAwait(false);
        }
        catch (IgnoreException) when (_copies.ContainsKey(name))
        {
            return Decompress(await _copies[name].Get().ConfigureAwait(false));
        }
    }

    private static byte[] Decompress(byte[] content)
    {
        using var source = new GZipStream(new MemoryStream(content, writable: false), CompressionMode.Decompress);
        using var target = new MemoryStream();
        source.CopyTo(target);
        return target.ToArray();
    }
}

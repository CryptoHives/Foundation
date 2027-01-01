// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Response files of the NIST Cryptographic Algorithm Validation Program, downloaded on first use.
/// </summary>
internal sealed class CavpArchive
{
    private const string MirrorUrl = "https://github.com/CryptoHives/Foundation/releases/download/cavp-archive-1/";
    private const string NistUrl =
        "https://csrc.nist.gov/CSRC/media/Projects/Cryptographic-Algorithm-Validation-Program/documents/";

    private readonly TestDownload _download;

    private CavpArchive(string path, string sha256, string? mirrorSha256 = null) => _download = new TestDownload(
        (MirrorUrl + Path.GetFileName(path), mirrorSha256 ?? sha256),
        (NistUrl + path, sha256));

    /// <summary>Known answers for AES in the ECB, CBC, CFB and OFB modes.</summary>
    /// <remarks>The mirrored file lacks a product list with contact details, so it has its own hash.</remarks>
    public static CavpArchive AesKnownAnswers { get; } =
        new("aes/KAT_AES.zip",
            "a203b16c9246b2ebae31dee5de21a606be80cf78ceabaca37150236fa098eb60",
            "f34930f88383f057c41dfe3782baf83b0d9207259dbb22587660a6252588ab0d");

    /// <summary>Messages of several blocks for AES in the ECB, CBC, CFB and OFB modes.</summary>
    public static CavpArchive AesMultiBlock { get; } =
        new("aes/aesmmt.zip", "12d1616f7a713e807714055973f04efc402f46a14e3d81869717c7ace4ecbaf0");

    /// <summary>Monte Carlo runs for AES in the ECB, CBC, CFB and OFB modes.</summary>
    public static CavpArchive AesMonteCarlo { get; } =
        new("aes/aesmct.zip", "6a2a72c00b1daacb9a7d20ab92617d322fa1c5dee493968660990e3f4571426b");

    /// <summary>AES-GCM.</summary>
    public static CavpArchive AesGcm { get; } =
        new("mac/gcmtestvectors.zip", "f9fc479e134cde2980b3bb7cddbcb567b2cd96fd753835243ed067699f26a023");

    /// <summary>CMAC with AES and TripleDES.</summary>
    public static CavpArchive Cmac { get; } =
        new("mac/cmactestvectors.zip", "bdda4edade394c9a2ae74d9cd0921caa120c911a5e735e37abf39d0d5f062be1");

    /// <summary>HMAC with SHA-1 and SHA-2.</summary>
    public static CavpArchive Hmac { get; } =
        new("mac/hmactestvectors.zip", "418c3837d38f249d6668146bd0090db24dd3c02d2e6797e3de33860a387ae4bd");

    /// <summary>SHA-1 and SHA-2 of whole bytes.</summary>
    public static CavpArchive Sha { get; } =
        new("shs/shabytetestvectors.zip", "929ef80b7b3418aca026643f6f248815913b60e01741a44bba9e118067f4c9b8");

    /// <summary>SHA-3 of whole bytes.</summary>
    public static CavpArchive Sha3 { get; } =
        new("sha3/sha-3bytetestvectors.zip", "cd07701af2e47f5cc889d642528b4bf11f8b6eb55797c7307a96828ed8d8fc8c");

    /// <summary>SHAKE of whole bytes.</summary>
    public static CavpArchive Shake { get; } =
        new("sha3/shakebytetestvectors.zip", "debfebc3157b3ceea002b84ca38476420389a3bf7e97dc5f53ea4689a16de4c7");

    /// <summary>Known answers for TripleDES in the ECB, CBC, CFB and OFB modes.</summary>
    public static CavpArchive TripleDesKnownAnswers { get; } =
        new("des/KAT_TDES.zip", "19d8841f84ae3415350b069a4768bd416c05a0533ee43e905ab099adb8ccb374");

    /// <summary>Messages of several blocks for TripleDES in the ECB, CBC, CFB and OFB modes.</summary>
    public static CavpArchive TripleDesMultiBlock { get; } =
        new("des/TDESMMT.zip", "04db93728ebf994330b0ba4555d397f8f03c29fd8547d9d586219fabe00e8c78");

    /// <summary>AES-CCM.</summary>
    public static CavpArchive AesCcm { get; } =
        new("mac/ccmtestvectors.zip", "0e3c96761bd8f1a0b4dfe666146c32f7d367a49968375ff091b8da9ecaa673aa");

    /// <summary>AES key wrap with and without padding.</summary>
    public static CavpArchive AesKeyWrap { get; } =
        new("mac/kwtestvectors.zip", "04a4a82e4de65bca505125295003f9c75a5a815afda046dc83661b8b580dfdf3");

    /// <summary>KBKDF in counter mode.</summary>
    public static CavpArchive KbkdfCounter { get; } =
        new("KBKDF800-108/CounterMode.zip", "7252501f27bf108be6eb8f1c8451879a1883dce14853aec48cf23613d62b58d0");

    /// <summary>Monte Carlo runs for TripleDES in the ECB, CBC, CFB and OFB modes.</summary>
    public static CavpArchive TripleDesMonteCarlo { get; } =
        new("des/tdesmct.zip", "c7d13bd6a2fefed4dbfff802eb178807c4f4d2a71ebdffffc805280c97cc4534");

    /// <summary>RSA signatures and key generation of FIPS 186-3.</summary>
    public static CavpArchive Rsa { get; } =
        new("dss/186-3rsatestvectors.zip", "8405aeb3572a4f98ed4b1a3ccb3f2f49e725462dd28ec4759d6a15d88855d19c");

    /// <summary>The RSA decryption primitive of SP 800-56B.</summary>
    public static CavpArchive RsaDecryptionPrimitive { get; } =
        new("components/RSADPtestvectors.zip", "a58801fc970f2a172894a47eea5eff309c0c22ed0bd6112beeef832bc46f13e5");

    /// <summary>ECDSA signatures, key pairs and public-key validation of FIPS 186-4.</summary>
    public static CavpArchive Ecdsa { get; } =
        new("dss/186-4ecdsatestvectors.zip", "fe47cc92b4cee418236125c9ffbcd9bb01c8c34e74a4ba195d954bcb72824752");

    /// <summary>The ECDH primitive with cofactor of SP 800-56A.</summary>
    public static CavpArchive Ecdh { get; } =
        new("components/ecccdhtestvectors.zip", "5fff092551f2d72e89a3d9362711878708f9a14b502f0dfae819649105b0ea39");

    /// <summary>
    /// Reads the vectors of one response file.
    /// </summary>
    /// <param name="name">The file name without folder; without extension for a <c>.rsp</c> file.</param>
    /// <param name="marker">The value that every vector has. Without it the lines are values of the vectors that follow.</param>
    /// <returns>At least one vector.</returns>
    /// <exception cref="InvalidDataException">The file is missing or has no vectors.</exception>
    public async Task<IReadOnlyList<CavpVector>> Read(string name, string marker = "count")
    {
        string fileName = Path.HasExtension(name) ? name : name + ".rsp";
        byte[] archive = await _download.Get().ConfigureAwait(false);
        using var zip = new ZipArchive(new MemoryStream(archive, writable: false), ZipArchiveMode.Read);
        ZipArchiveEntry entry = zip.Entries.SingleOrDefault(e => e.Name == fileName)
            ?? throw new InvalidDataException($"The archive has no file {fileName}.");

        using var reader = new StreamReader(entry.Open());
        List<CavpVector> vectors = Parse(reader.ReadToEnd().Split('\n'), marker);
        return vectors.Count > 0 ? vectors : throw new InvalidDataException($"{fileName} has no vectors.");
    }

    /// <summary>
    /// Parses the lines of a file in the format of the response files.
    /// </summary>
    /// <param name="lines">The lines of the file.</param>
    /// <param name="marker">The value that every vector has.</param>
    /// <returns>The vectors in the order of the file.</returns>
    internal static List<CavpVector> Parse(string[] lines, string marker)
    {
        // In a file with marked vectors, a group of lines without the marker holds values of the vectors that
        // follow it, such as a key that several vectors share.
        bool isMarked = lines.Any(line => IsMarker(line.Trim()));

        var vectors = new List<CavpVector>();
        var shared = new Dictionary<string, string>();
        var section = new Dictionary<string, string>();
        var group = new List<string>();
        bool inSectionHeader = false;
        bool sectionSeen = false;

        foreach (string text in lines)
        {
            string line = text.Trim();
            if (line.Length == 0 || line[0] is '#' or '[') EndGroup();
            if (line.Length == 0 || line[0] == '#') continue;

            if (line[0] == '[')
            {
                if (!inSectionHeader) section = new Dictionary<string, string>(shared);
                inSectionHeader = true;
                sectionSeen = true;
                foreach (string value in line.Trim('[', ']').Split(',')) Add(section, value);
                continue;
            }

            inSectionHeader = false;
            group.Add(line);
        }

        EndGroup();
        return vectors;

        void EndGroup()
        {
            if (group.Count == 0) return;

            if (isMarked && !group.Any(IsMarker))
            {
                foreach (string line in group)
                {
                    Add(section, line);
                    if (!sectionSeen) Add(shared, line);
                }
            }
            else
            {
                var values = new Dictionary<string, string>(section);
                foreach (string line in group) Add(values, line);
                vectors.Add(new CavpVector(values));
            }

            group.Clear();
        }

        bool IsMarker(string line) => line.StartsWith(marker, StringComparison.OrdinalIgnoreCase)
            && line.Substring(marker.Length).TrimStart().StartsWith("=", StringComparison.Ordinal);
    }

    private static void Add(Dictionary<string, string> values, string text)
    {
        string line = text.Trim();
        int separator = line.IndexOf('=');
        string name = separator < 0 ? line : line.Substring(0, separator).Trim();
        values[name] = separator < 0 ? "" : line.Substring(separator + 1).Trim();
    }
}

/// <summary>
/// One vector of a response file, with the values of its section.
/// </summary>
/// <param name="values">The values by their name.</param>
internal sealed class CavpVector(IReadOnlyDictionary<string, string> values)
{
    /// <summary>Gets whether the vector has a value, or a line without a value such as <c>FAIL</c>.</summary>
    /// <param name="name">The name as in the file.</param>
    public bool Has(string name) => values.ContainsKey(name);

    /// <summary>Gets a value as text.</summary>
    /// <param name="name">The name as in the file.</param>
    public string Text(string name) => values[name];

    /// <summary>Gets a decimal number.</summary>
    /// <param name="name">The name as in the file.</param>
    public int Number(string name) => int.Parse(values[name], System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Gets a hexadecimal value.</summary>
    /// <param name="name">The name as in the file.</param>
    public byte[] Bytes(string name) => TestHelpers.FromHexString(values[name]);

    /// <summary>Gets the first bytes of a hexadecimal value, because an empty message is written as 00.</summary>
    /// <param name="name">The name as in the file.</param>
    /// <param name="length">The length in bytes.</param>
    public byte[] Bytes(string name, int length) => Bytes(name).AsSpan(0, length).ToArray();
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

/// <summary>
/// The known answer tests of the Ascon designers, downloaded on first use.
/// </summary>
internal sealed class AsconVectorFile
{
    private const string MirrorUrl = "https://github.com/CryptoHives/Foundation/releases/download/ascon-archive-1/";
    private const string SourceUrl = "https://raw.githubusercontent.com/ascon/ascon-c/446347f21b209f3921c65ece70027c366cbe1693/";

    private readonly TestDownload _download;

    private AsconVectorFile(string path, string sha256) => _download = new TestDownload(
        (MirrorUrl + Path.GetFileName(path), sha256),
        (SourceUrl + path, sha256));

    /// <summary>Ascon-AEAD128, with the tag at the end of the ciphertext.</summary>
    public static AsconVectorFile Aead128 { get; } =
        new("crypto_aead/asconaead128/LWC_AEAD_KAT_128_128.txt",
            "bbbc34692fe05e5fda0a3b025585622ab3e3747495e5e3655b29aae8c2a4bd33");

    /// <summary>Ascon-Hash256.</summary>
    public static AsconVectorFile Hash256 { get; } =
        new("crypto_hash/asconhash256/LWC_HASH_KAT_128_256.txt",
            "b7d6fbc51362f0d62bc7e57b21f3e83242983434a7c92320a4956d915749df17");

    /// <summary>Ascon-XOF128 with an output of 64 bytes.</summary>
    public static AsconVectorFile Xof128 { get; } =
        new("crypto_hash/asconxof128/LWC_XOF_KAT_128_512.txt",
            "d7f5a23f37fc969896e48246700bc859fa324f2d309164043361376068e30852");

    /// <summary>
    /// Reads the vectors of the file.
    /// </summary>
    /// <returns>At least one vector.</returns>
    /// <exception cref="InvalidDataException">The file has no vectors.</exception>
    public async Task<IReadOnlyList<CavpVector>> Read()
    {
        string text = Encoding.ASCII.GetString(await _download.Get().ConfigureAwait(false));
        List<CavpVector> vectors = CavpArchive.Parse(text.Split('\n'), "Count");
        return vectors.Count > 0 ? vectors : throw new InvalidDataException("The file has no vectors.");
    }
}

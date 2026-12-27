// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// The vector files of Project Wycheproof at one commit, in a single archive that is downloaded on first use.
/// </summary>
internal static class WycheproofFile
{
    private static readonly TestDownload _archive = new((
        "https://github.com/CryptoHives/Foundation/releases/download/wycheproof-archive-1/wycheproof-testvectors_v1.zip",
        "84b861a306a88eb8d0f4ab680a374229371a47f7e04d8822e0a295ab1450a54c"));

    private static readonly string[] _slowSizes = ["384r1", "512r1", "521r1", "_3072", "_4096", "_8192"];

    private static readonly string[] _names = [
        "ecdh_brainpoolP256r1",
        "ecdh_brainpoolP384r1",
        "ecdh_brainpoolP512r1",
        "ecdh_secp256k1",
        "ecdh_secp256r1",
        "ecdh_secp384r1",
        "ecdh_secp521r1",
        "ecdsa_brainpoolP256r1_sha256_p1363",
        "ecdsa_brainpoolP256r1_sha256",
        "ecdsa_brainpoolP256r1_sha3_256",
        "ecdsa_brainpoolP384r1_sha384_p1363",
        "ecdsa_brainpoolP384r1_sha384",
        "ecdsa_brainpoolP384r1_sha3_384",
        "ecdsa_brainpoolP512r1_sha3_512",
        "ecdsa_brainpoolP512r1_sha512_p1363",
        "ecdsa_brainpoolP512r1_sha512",
        "ecdsa_secp256k1_sha256_p1363",
        "ecdsa_secp256k1_sha256",
        "ecdsa_secp256k1_sha3_256",
        "ecdsa_secp256k1_sha3_512",
        "ecdsa_secp256k1_sha512_p1363",
        "ecdsa_secp256k1_sha512",
        "ecdsa_secp256r1_sha256_p1363",
        "ecdsa_secp256r1_sha256",
        "ecdsa_secp256r1_sha3_256",
        "ecdsa_secp256r1_sha3_512",
        "ecdsa_secp256r1_sha512_p1363",
        "ecdsa_secp256r1_sha512",
        "ecdsa_secp384r1_sha256",
        "ecdsa_secp384r1_sha384_p1363",
        "ecdsa_secp384r1_sha384",
        "ecdsa_secp384r1_sha3_384",
        "ecdsa_secp384r1_sha3_512",
        "ecdsa_secp384r1_sha512_p1363",
        "ecdsa_secp384r1_sha512",
        "ecdsa_secp521r1_sha3_512",
        "ecdsa_secp521r1_sha512_p1363",
        "ecdsa_secp521r1_sha512",
        "ed25519",
        "ed448",
        "rsa_oaep_2048_sha1_mgf1sha1",
        "rsa_oaep_2048_sha256_mgf1sha256",
        "rsa_oaep_2048_sha384_mgf1sha384",
        "rsa_oaep_2048_sha512_mgf1sha512",
        "rsa_oaep_3072_sha256_mgf1sha256",
        "rsa_oaep_3072_sha512_mgf1sha512",
        "rsa_oaep_4096_sha256_mgf1sha256",
        "rsa_oaep_4096_sha512_mgf1sha512",
        "rsa_pkcs1_2048",
        "rsa_pkcs1_3072",
        "rsa_pkcs1_4096",
        "rsa_pss_2048_sha1_mgf1_20",
        "rsa_pss_2048_sha256_mgf1_0",
        "rsa_pss_2048_sha256_mgf1_32",
        "rsa_pss_2048_sha384_mgf1_48",
        "rsa_pss_3072_sha256_mgf1_32",
        "rsa_pss_4096_sha256_mgf1_32",
        "rsa_pss_4096_sha384_mgf1_48",
        "rsa_pss_4096_sha512_mgf1_32",
        "rsa_pss_4096_sha512_mgf1_64",
        "rsa_signature_2048_sha256",
        "rsa_signature_2048_sha384",
        "rsa_signature_2048_sha512",
        "rsa_signature_3072_sha256",
        "rsa_signature_3072_sha384",
        "rsa_signature_3072_sha512",
        "rsa_signature_4096_sha256",
        "rsa_signature_4096_sha384",
        "rsa_signature_4096_sha512",
        "rsa_signature_8192_sha256",
        "x25519_asn",
        "x25519",
        "x448_asn",
        "x448",
    ];

    /// <summary>
    /// Gets the files whose name starts with the given text as test cases. The large key sizes are slow.
    /// </summary>
    /// <param name="prefix">The start of the name.</param>
    /// <returns>One case for each file, with the name as its argument.</returns>
    public static IEnumerable<TestCaseData> Cases(string prefix)
    {
        foreach (string name in _names.Where(name => name.StartsWith(prefix, StringComparison.Ordinal)))
        {
            var data = new TestCaseData(name);
            yield return _slowSizes.Any(size => name.Contains(size))
                ? data.SetCategory("Slow").Explicit("Slow: a large key size.") : data;
        }
    }

    /// <summary>
    /// Reads all cases of a file.
    /// </summary>
    /// <param name="name">The file name without <c>_test.json</c>.</param>
    /// <returns>The cases, each with its group.</returns>
    /// <exception cref="InvalidDataException">The archive has no such file.</exception>
    public static async Task<List<(JsonElement Group, JsonElement Test)>> Read(string name)
    {
        byte[] archive = await _archive.Get().ConfigureAwait(false);
        using var zip = new ZipArchive(new MemoryStream(archive, writable: false), ZipArchiveMode.Read);
        ZipArchiveEntry entry = zip.GetEntry($"testvectors_v1/{name}_test.json")
            ?? throw new InvalidDataException($"The archive has no file {name}_test.json.");

        using Stream content = entry.Open();
        return [.. JsonDocument.Parse(content).RootElement.GetProperty("testGroups").EnumerateArray()
            .SelectMany(group => group.GetProperty("tests").EnumerateArray().Select(test => (group, test)))];
    }
}

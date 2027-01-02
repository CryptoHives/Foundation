// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#pragma warning disable CA1050 // Declare types in namespaces

using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CryptographicException = System.Security.Cryptography.CryptographicException;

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
        "aes_cbc_pkcs5",
        "aes_ccm",
        "aes_cmac",
        "aes_gcm",
        "aes_gcm_siv",
        "aes_gmac",
        "aes_kwp",
        "aes_wrap",
        "aria_cbc_pkcs5",
        "aria_ccm",
        "aria_gcm",
        "ascon_sp800_232_aead128",
        "camellia_cbc_pkcs5",
        "camellia_ccm",
        "chacha20_counter",
        "chacha20_poly1305",
        "ecdh_brainpoolP256r1",
        "ecdh_brainpoolP384r1",
        "ecdh_brainpoolP512r1",
        "ecdh_secp256k1",
        "ecdh_secp256r1",
        "ecdh_secp384r1",
        "ecdh_secp521r1",
        "ecdsa_brainpoolP256r1_sha256",
        "ecdsa_brainpoolP256r1_sha256_p1363",
        "ecdsa_brainpoolP256r1_sha3_256",
        "ecdsa_brainpoolP384r1_sha384",
        "ecdsa_brainpoolP384r1_sha384_p1363",
        "ecdsa_brainpoolP384r1_sha3_384",
        "ecdsa_brainpoolP512r1_sha3_512",
        "ecdsa_brainpoolP512r1_sha512",
        "ecdsa_brainpoolP512r1_sha512_p1363",
        "ecdsa_secp256k1_sha256",
        "ecdsa_secp256k1_sha256_p1363",
        "ecdsa_secp256k1_sha3_256",
        "ecdsa_secp256k1_sha3_512",
        "ecdsa_secp256k1_sha512",
        "ecdsa_secp256k1_sha512_p1363",
        "ecdsa_secp256r1_sha256",
        "ecdsa_secp256r1_sha256_p1363",
        "ecdsa_secp256r1_sha3_256",
        "ecdsa_secp256r1_sha3_512",
        "ecdsa_secp256r1_sha512",
        "ecdsa_secp256r1_sha512_p1363",
        "ecdsa_secp384r1_sha256",
        "ecdsa_secp384r1_sha384",
        "ecdsa_secp384r1_sha384_p1363",
        "ecdsa_secp384r1_sha3_384",
        "ecdsa_secp384r1_sha3_512",
        "ecdsa_secp384r1_sha512",
        "ecdsa_secp384r1_sha512_p1363",
        "ecdsa_secp521r1_sha3_512",
        "ecdsa_secp521r1_sha512",
        "ecdsa_secp521r1_sha512_p1363",
        "ed25519",
        "ed448",
        "hkdf_sha1",
        "hkdf_sha256",
        "hkdf_sha384",
        "hkdf_sha512",
        "hmac_sha1",
        "hmac_sha256",
        "hmac_sha384",
        "hmac_sha3_256",
        "hmac_sha3_384",
        "hmac_sha3_512",
        "hmac_sha512",
        "kmac128_no_customization",
        "kmac256_no_customization",
        "mldsa_44_sign_noseed",
        "mldsa_44_sign_seed",
        "mldsa_44_verify",
        "mldsa_65_sign_noseed",
        "mldsa_65_sign_seed",
        "mldsa_65_verify",
        "mldsa_87_sign_noseed",
        "mldsa_87_sign_seed",
        "mldsa_87_verify",
        "mlkem_1024",
        "mlkem_1024_encaps",
        "mlkem_1024_keygen_seed",
        "mlkem_1024_semi_expanded_decaps",
        "mlkem_512",
        "mlkem_512_encaps",
        "mlkem_512_keygen_seed",
        "mlkem_512_semi_expanded_decaps",
        "mlkem_768",
        "mlkem_768_encaps",
        "mlkem_768_keygen_seed",
        "mlkem_768_semi_expanded_decaps",
        "pbes2_hmacsha1_aes_128",
        "pbes2_hmacsha1_aes_192",
        "pbes2_hmacsha1_aes_256",
        "pbes2_hmacsha256_aes_128",
        "pbes2_hmacsha256_aes_192",
        "pbes2_hmacsha256_aes_256",
        "pbes2_hmacsha384_aes_128",
        "pbes2_hmacsha384_aes_192",
        "pbes2_hmacsha384_aes_256",
        "pbes2_hmacsha512_aes_128",
        "pbes2_hmacsha512_aes_192",
        "pbes2_hmacsha512_aes_256",
        "pbkdf2_hmacsha1",
        "pbkdf2_hmacsha256",
        "pbkdf2_hmacsha384",
        "pbkdf2_hmacsha512",
        "rsa_oaep_2048_sha1_mgf1sha1",
        "rsa_oaep_2048_sha256_mgf1sha256",
        "rsa_oaep_2048_sha384_mgf1sha384",
        "rsa_oaep_2048_sha512_mgf1sha512",
        "rsa_oaep_3072_sha256_mgf1sha256",
        "rsa_oaep_3072_sha512_mgf1sha512",
        "rsa_oaep_4096_sha256_mgf1sha256",
        "rsa_oaep_4096_sha512_mgf1sha512",
        "rsa_pkcs1_1024_sig_gen",
        "rsa_pkcs1_1536_sig_gen",
        "rsa_pkcs1_2048",
        "rsa_pkcs1_2048_sig_gen",
        "rsa_pkcs1_3072",
        "rsa_pkcs1_3072_sig_gen",
        "rsa_pkcs1_4096",
        "rsa_pkcs1_4096_sig_gen",
        "rsa_pss_2048_sha1_mgf1_20",
        "rsa_pss_2048_sha256_mgf1_0",
        "rsa_pss_2048_sha256_mgf1_32",
        "rsa_pss_2048_sha384_mgf1_48",
        "rsa_pss_3072_sha256_mgf1_32",
        "rsa_pss_4096_sha256_mgf1_32",
        "rsa_pss_4096_sha384_mgf1_48",
        "rsa_pss_4096_sha512_mgf1_32",
        "rsa_pss_4096_sha512_mgf1_64",
        "rsa_signature_2048_sha224",
        "rsa_signature_2048_sha256",
        "rsa_signature_2048_sha384",
        "rsa_signature_2048_sha3_256",
        "rsa_signature_2048_sha3_384",
        "rsa_signature_2048_sha3_512",
        "rsa_signature_2048_sha512",
        "rsa_signature_3072_sha256",
        "rsa_signature_3072_sha384",
        "rsa_signature_3072_sha3_256",
        "rsa_signature_3072_sha3_384",
        "rsa_signature_3072_sha3_512",
        "rsa_signature_3072_sha512",
        "rsa_signature_4096_sha256",
        "rsa_signature_4096_sha384",
        "rsa_signature_4096_sha512",
        "rsa_signature_8192_sha256",
        "rsa_signature_8192_sha384",
        "rsa_signature_8192_sha512",
        "seed_gcm",
        "sm4_ccm",
        "sm4_gcm",
        "x25519",
        "x25519_asn",
        "x448",
        "x448_asn",
        "xchacha20_poly1305",
    ];

    /// <summary>
    /// Gets the files whose name starts with the given text as test cases. The large key sizes are slow.
    /// </summary>
    /// <param name="prefix">The start of the name.</param>
    /// <returns>One case for each file, with the name as its argument.</returns>
    public static IEnumerable<TestCaseData> Cases(string prefix)
        => CasesOf([.. _names.Where(name => name.StartsWith(prefix, StringComparison.Ordinal))]);

    /// <summary>
    /// Gets the given files as test cases. The large key sizes are slow.
    /// </summary>
    /// <param name="names">The file names without <c>_test.json</c>.</param>
    /// <returns>One case for each file, with the name as its argument.</returns>
    public static IEnumerable<TestCaseData> CasesOf(params string[] names)
    {
        foreach (string name in names)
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
        => [.. (await ReadGroups(name).ConfigureAwait(false))
            .SelectMany(group => group.GetProperty("tests").EnumerateArray().Select(test => (group, test)))];

    /// <summary>
    /// Reads the groups of a file. The cases of a group use the same key.
    /// </summary>
    /// <param name="name">The file name without <c>_test.json</c>.</param>
    /// <returns>The groups.</returns>
    /// <exception cref="InvalidDataException">The archive has no such file.</exception>
    public static async Task<List<JsonElement>> ReadGroups(string name)
    {
        byte[] content = await _archive.GetZipEntry($"testvectors_v1/{name}_test.json").ConfigureAwait(false);
        return [.. JsonDocument.Parse(content).RootElement.GetProperty("testGroups").EnumerateArray()];
    }

    /// <summary>
    /// Runs the cases of a file and compares each decision with the expected result.
    /// </summary>
    /// <param name="file">The file name without <c>_test.json</c>.</param>
    /// <param name="isAccepted">Runs one case; an exception for invalid or unsupported input counts as a rejection.</param>
    /// <param name="rejected">The flags of <c>acceptable</c> cases that the library rejects.</param>
    /// <param name="accepted">The flags of <c>invalid</c> cases that the library accepts.</param>
    /// <param name="undecided">The flags of cases whose decision depends on the platform.</param>
    /// <param name="applies">Selects the cases that the library supports; all of them by default.</param>
    /// <returns>A task that completes when all cases are checked.</returns>
    public static async Task Check(
        string file,
        Func<JsonElement, JsonElement, bool> isAccepted,
        string[]? rejected = null,
        string[]? accepted = null,
        string[]? undecided = null,
        Func<JsonElement, JsonElement, bool>? applies = null)
    {
        int count = 0;
        foreach ((JsonElement group, JsonElement test) in await Read(file).ConfigureAwait(false))
        {
            if (applies?.Invoke(group, test) == false) continue;

            string[] flags = test.TryGetProperty("flags", out JsonElement names)
                ? [.. names.EnumerateArray().Select(flag => flag.GetString()!)] : [];
            bool expected = Text(test, "result") switch {
                "valid" => true,
                "acceptable" => !HasAny(rejected),
                _ => HasAny(accepted)
            };

            bool actual;
            try
            {
                actual = isAccepted(group, test);
            }
            catch (Exception e) when (e is CryptographicException or ArgumentException or NotSupportedException)
            {
                actual = false;
            }

            count++;
            if (HasAny(undecided)) continue;

            Assert.That(actual, Is.EqualTo(expected), $"{file} {Describe(test)} [{string.Join(", ", flags)}]");

            bool HasAny(string[]? names) => names is not null && flags.Intersect(names).Any();
        }

        Assert.That(count, Is.Positive);
    }

    /// <summary>
    /// Asserts that a result is the one in the file, so that a wrong result does not pass as an expected rejection.
    /// </summary>
    /// <remarks>
    /// An invalid case without a value is not compared.
    /// </remarks>
    /// <param name="actual">The result.</param>
    /// <param name="element">The case, or the group if the value is there.</param>
    /// <param name="name">The name of the expected value.</param>
    /// <returns>Always <see langword="true"/>.</returns>
    public static bool IsExpected(byte[] actual, JsonElement element, string name)
    {
        bool hasValue = element.TryGetProperty(name, out JsonElement value) && value.GetString() is { Length: > 0 };
        if (!hasValue && element.TryGetProperty("result", out JsonElement result) && result.GetString() == "invalid") return true;

        Assert.That(actual, Is.EqualTo(Bytes(element, name)), $"{name} of {Describe(element)}");
        return true;
    }

    /// <summary>
    /// Reads a string.
    /// </summary>
    /// <param name="element">The object to read from.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value.</returns>
    public static string Text(JsonElement element, string name) => element.GetProperty(name).GetString()!;

    /// <summary>
    /// Reads a hexadecimal string.
    /// </summary>
    /// <param name="element">The object to read from.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The decoded bytes.</returns>
    public static byte[] Bytes(JsonElement element, string name) => TestHelpers.FromHexString(Text(element, name));

    private static string Describe(JsonElement element)
        => (element.TryGetProperty("tcId", out JsonElement id) ? $"{id}" : "group")
            + (element.TryGetProperty("comment", out JsonElement comment) ? $": {comment}" : string.Empty);
}

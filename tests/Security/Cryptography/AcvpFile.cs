// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// A vector file of the NIST ACVP server, release v1.1.0.44, downloaded on first use.
/// </summary>
/// <remarks>The mirrored copy is compressed with gzip, so it has its own hash.</remarks>
internal sealed class AcvpFile
{
    private const string MirrorUrl = "https://github.com/CryptoHives/Foundation/releases/download/acvp-archive-2/";
    private const string NistUrl = "https://raw.githubusercontent.com/usnistgov/ACVP-Server/v1.1.0.44/gen-val/json-files/";

    private readonly TestDownload _download;
    private readonly object _lock = new();
    private JsonElement? _testGroups;

    private AcvpFile(string name, string sha256, string mirrorSha256) => _download = new TestDownload(
        (MirrorUrl + name + ".json.gz", mirrorSha256),
        (NistUrl + name + "/internalProjection.json", sha256));

    /// <summary>ML-KEM key generation.</summary>
    public static AcvpFile MLKemKeyGen { get; } = new("ML-KEM-keyGen-FIPS203",
        "1708c2d54d17a53577cd56694c002ef7a6687baaf05d567a077fee770a56d713",
        "d2894b0a3b1ce177c939796f87988cc8faaa7c1fd84d62b23c3ee171d5b13203");

    /// <summary>ML-KEM encapsulation, decapsulation and the key checks.</summary>
    public static AcvpFile MLKemEncapDecap { get; } = new("ML-KEM-encapDecap-FIPS203",
        "42d4cf0816c9998fd43259ffd28773944be096a94dff2140346fa3f6de75f055",
        "31ca9b6d3b6070b4b4d25889fb68d335be558fe74b2f244507ffd9e0197b4932");

    /// <summary>ML-DSA key generation.</summary>
    public static AcvpFile MLDsaKeyGen { get; } = new("ML-DSA-keyGen-FIPS204",
        "d4f2771fcb883f8cb77503b6e10416b0e2d4f7c20f5cd4998fa387a3b8ac9c8c",
        "b2107bee361f2f2ca6de4c73426a4381b8ff288572a3c07d2c13d387e4fb5f04");

    /// <summary>ML-DSA signature generation.</summary>
    public static AcvpFile MLDsaSigGen { get; } = new("ML-DSA-sigGen-FIPS204",
        "ba88872cab864233a00a440bd8702fc6592ab28c46f556d608c82e36a6b0d3b6",
        "2ad03fd886bf8867bfa3d690a0dc726877b9fa10b94831419d208dc7947151cb");

    /// <summary>ML-DSA signature verification.</summary>
    public static AcvpFile MLDsaSigVer { get; } = new("ML-DSA-sigVer-FIPS204",
        "4854f7925098fab1a5d934ad9d18c7173588257fded326749977630d5fe9173a",
        "aff7c2ae09dac69334ff4855c5222176a6edf6c474a4bec612febe0a1a6bf72b");

    /// <summary>SLH-DSA key generation.</summary>
    public static AcvpFile SlhDsaKeyGen { get; } = new("SLH-DSA-keyGen-FIPS205",
        "37e3005b8c9592ea602157e46eb7d9cd17d95455b9c5fc0c1a1a4726609c8592",
        "d171cc1da34574f52e45022d0bebaef513701493c6a9d81ab7c4fc514f7a1deb");

    /// <summary>SLH-DSA signature generation.</summary>
    public static AcvpFile SlhDsaSigGen { get; } = new("SLH-DSA-sigGen-FIPS205",
        "88ebee9d9aa95a38cd4ecf6c0bb63668782c3af9a931acbcd6364f86e6693347",
        "abaa1a55c7e7207af4c9b0203a84d8fca28a972947b1e770c6d24ddc4f0532ce");

    /// <summary>SLH-DSA signature verification.</summary>
    public static AcvpFile SlhDsaSigVer { get; } = new("SLH-DSA-sigVer-FIPS205",
        "fc63f0985992bad1e68d24a74b3eec2b82199b4a94b06ba7195b61c44ec092d0",
        "d514e658c1fc2aeb097081d0e00eb1fd1059fb9d247485e4c21b8fee1c2aa398");

    /// <summary>Ed25519 and Ed448 key generation.</summary>
    public static AcvpFile EdDsaKeyGen { get; } = new("EDDSA-KeyGen-1.0",
        "8847fbe4a18c980dab179c5dce182ebd0f9f990f409fa359665a8e67bee33fea",
        "401265a904e2b9106d117c8273c2963a4f1729a41f4aeefbd1460fc0821edeea");

    /// <summary>Ed25519 and Ed448 public-key validation.</summary>
    public static AcvpFile EdDsaKeyVer { get; } = new("EDDSA-KeyVer-1.0",
        "46bc373003ed7c5ee2780587ea7518ea6952b0be1cb467f8632163debf591fc8",
        "9fe301960928cb4a154925730e605207113082fda7a00fef29ff0302d5beba4e");

    /// <summary>Ed25519 and Ed448 signature generation.</summary>
    public static AcvpFile EdDsaSigGen { get; } = new("EDDSA-SigGen-1.0",
        "794d58fb39f08de4f852d63cb98b95c39bcc38ea42c7d42d09e92c15dadd5d81",
        "0bd8cc9666ad8364783a734cbd800ec42c60ecb7b693bd17a00760b102d74474");

    /// <summary>Ed25519 and Ed448 signature verification.</summary>
    public static AcvpFile EdDsaSigVer { get; } = new("EDDSA-SigVer-1.0",
        "8556b9c48ef7ff209a9f866ed83e3c3881cfdd3c4c1ee1abe2602da69c1e97b0",
        "3217c22838966a0d4551274ced1fc7425b98b57d1016300f66547e1f0259758b");

    /// <summary>Ascon-AEAD128.</summary>
    public static AcvpFile AsconAead128 { get; } = new("Ascon-AEAD128-SP800-232",
        "0c5baffbab9000cd2329c1a2670f4d480e4e184c52e49f9c785f9baebeb15b1b",
        "e57a6c1ea07e35de1dbfb9d91d2c088653d43a9920ce59bbe39cbf0d37a7de1a");

    /// <summary>Ascon-Hash256.</summary>
    public static AcvpFile AsconHash256 { get; } = new("Ascon-Hash256-SP800-232",
        "643274a80f256c517c2fbb34fca4eda13b6526d48f6f9387ad22ae6a515d0136",
        "1843da533a70458f96e6bfbbb372e81b40c2f4a187301ac7491b2ef4f70f9f6b");

    /// <summary>Ascon-XOF128.</summary>
    public static AcvpFile AsconXof128 { get; } = new("Ascon-XOF128-SP800-232",
        "66efeb34ae67c8ea01ef2fade03d9c61c3fc46a4a5c0a75cb5bb11627e66a983",
        "c9360d2c80ad15b36206cc6db8ec6003c00cf97b256facc0c9973e0a2cb4316f");

    /// <summary>cSHAKE128.</summary>
    public static AcvpFile CShake128 { get; } = new("cSHAKE-128-1.0",
        "a5fc118dce746aa678a44db39e47609af8f95e087e8c9b49f2cfe6fe2c3120ad",
        "59d743d48b012ae76f9a7a26c98b2a58ce42b08e86d1ddd7cd66511ffc7e8f5d");

    /// <summary>cSHAKE256.</summary>
    public static AcvpFile CShake256 { get; } = new("cSHAKE-256-1.0",
        "a9c56eb3d40221b5515a42acc04d8c2adac6cf03846ad5b3a8bb7ec37790d24d",
        "8747fdfd9be64b8eebc8973e6d3e63447e68e7b93c71c09b8b4806c9d52fe8e6");

    /// <summary>ParallelHash128.</summary>
    public static AcvpFile ParallelHash128 { get; } = new("ParallelHash-128-1.0",
        "500bc2b62f897622c6f15b12da737e92e67b14cdbf605895da0b0967b5e7d6b5",
        "354add05db8eae9a0d2d279ffc7ec947494dd4e1fa604a8df6fa661909ec4e86");

    /// <summary>ParallelHash256.</summary>
    public static AcvpFile ParallelHash256 { get; } = new("ParallelHash-256-1.0",
        "b920dab55ffaccbde2b251c56d92d0ef5cd160b597b00bd70a2003ff9ab708ff",
        "4495bf32af59d020946c737f3f19b49fb9c2c55eb2d6bc4e95ab20e3ed4beb87");

    /// <summary>AES-GCM-SIV.</summary>
    public static AcvpFile AesGcmSiv { get; } = new("ACVP-AES-GCM-SIV-1.0",
        "a355e8dd185700f046a802511af5928fd9f04ffd792cab77ab60122a946036cd",
        "5beb571153321dbeecfcfda7301eface6c432d6e2d3017de9c332ea16747ac81");

    /// <summary>AES-GMAC.</summary>
    public static AcvpFile AesGmac { get; } = new("ACVP-AES-GMAC-1.0",
        "cf8dc167c74179468f0a428d6f235fba6957bb50c0a65d46ec7c50a38b86b200",
        "14e3a68fd4724b8a7392f39585245d29dd4c0b84c92923a71c9c07eec0fb5c90");

    /// <summary>AES in counter mode.</summary>
    public static AcvpFile AesCtr { get; } = new("ACVP-AES-CTR-1.0",
        "22cd3bb1666cc14231e5435a2f0c163e83c70a65ba353284828975a983a46a59",
        "6ead1283ab5a117a22edfcc21c9ead5a4de517e8571a8442fbdba94e39837c0c");

    /// <summary>AES-CBC with ciphertext stealing, variant CS3.</summary>
    public static AcvpFile AesCts { get; } = new("ACVP-AES-CBC-CS3-1.0",
        "48cd561f349e090d1cfa7ad98e5d8c4661f284fe17c0eac68b658b6157488041",
        "4ac3ea61b833f90762c7a7e282b94988a0100a8463e09f8b88e8545dd7ccf9c0");

    /// <summary>HKDF.</summary>
    public static AcvpFile Hkdf { get; } = new("KDA-HKDF-Sp800-56Cr2",
        "8a31c66049aa816d93f7e200898a4bb484c0814ce5bc2bc9e7249c86e79ded50",
        "57f4f209e439085276e506d0a51e248f3234b914c43f95cca6c5b73a4723bc70");

    /// <summary>The one-step key derivation, also called Concat KDF.</summary>
    public static AcvpFile ConcatKdf { get; } = new("KDA-OneStep-Sp800-56Cr2",
        "0b4a11017ba5e181c3c3dcc2e4f5a5c0080beb4ab8ef59c06179327ebd50e6ce",
        "d89683f8d4711b49bba78ef0459c3f339015fb3e8fda5314af94ca38ff867969");

    /// <summary>Key derivation with KMAC.</summary>
    public static AcvpFile KmacKdf { get; } = new("KDF-KMAC-Sp800-108r1",
        "45468ada2624b8d047ded175db496e8cb4d2e86982083f6ebc22a0dc0ab79384",
        "18a4fa97b638b482e342f0162c67cde81422bf78a5051cbb7e12e5ef1615acb7");

    /// <summary>Deterministic ECDSA signature generation.</summary>
    public static AcvpFile ECDsaDeterministicSigGen { get; } = new("DetECDSA-SigGen-FIPS186-5",
        "161813f3e67428d2ec656ef63a179efa95cf649d321fa7f7ae9333c8f57cc59e",
        "37334b5d9b39e06854c2dadc17304bd66f6f1ec91aa20b0b17f074e616ce45f3");

    /// <summary>X25519 and X448 shared secrets.</summary>
    public static AcvpFile XecdhSharedSecret { get; } = new("XECDH-SSC-RFC7748",
        "8cb5804c341c48caada3a2d37da13b7a37ff2930a77efa9afd2736e708debd37",
        "ea793698e8e0bc0e15c176304c095e232d8e276de7920e5300ab59b8e0be1c0f");

    /// <summary>X25519 and X448 key generation.</summary>
    public static AcvpFile XecdhKeyGen { get; } = new("XECDH-keyGen-RFC7748",
        "c01625bbb98b6aeba3eb5c2191fc271ade7c47ad5bf6780232d3c864603cd9b7",
        "25ec847f7c3d2327aba9ce9a1fdd8089cfd37684970bf8f6955c3f5777650183");

    /// <summary>X25519 and X448 public-key validation.</summary>
    public static AcvpFile XecdhKeyVer { get; } = new("XECDH-keyVer-RFC7748",
        "be3e627065ed879028096adf53d05c68718bc3e438ab17de0b059c0ed9f9f7df",
        "2620f1488a46ce34373dce641015358aad79ccf570c0b6f6f4e7824ee3e869b6");

    /// <summary>Finite-field Diffie-Hellman shared secrets.</summary>
    public static AcvpFile FfcSharedSecret { get; } = new("KAS-FFC-SSC-Sp800-56Ar3",
        "08d69d526dcabec046bc6df38304c0648ee1dca575ea5986b69636d94756c06d",
        "fce69aa4dd773bfdd9ccbf490f43005a67d2d4ba403dd34ab6ce1fab4db6759d");

    /// <summary>Key pairs of groups with safe primes.</summary>
    public static AcvpFile SafePrimesKeyVer { get; } = new("safePrimes-keyVer-1.0",
        "2fd6d105483d2897a54c88587bffc69316e9fb4d5c9f58679ce29d8f73e73d3e",
        "b8f5294c90bf2ba2834234b9a01550454c3b947127f57ea8797aa1b316131613");

    /// <summary>RSA signature verification.</summary>
    public static AcvpFile RsaSigVer { get; } = new("RSA-SigVer-FIPS186-5",
        "86088be5f46b3b10794357495c6d914af4a4c03b97bd3d185482f2d47d338578",
        "6db9495077235028e59dac3debcfece208e4dd0f39e811e7b273105678382abf");

    /// <summary>
    /// Reads the cases that the library supports.
    /// </summary>
    /// <param name="applies">Selects the cases.</param>
    /// <returns>The cases with their groups, at least one.</returns>
    /// <exception cref="InvalidDataException">No case was selected.</exception>
    public async Task<List<(JsonElement Group, JsonElement Test)>> Read(Func<JsonElement, JsonElement, bool>? applies = null)
    {
        JsonElement testGroups = await TestGroups().ConfigureAwait(false);
        var cases = new List<(JsonElement Group, JsonElement Test)>();
        foreach (JsonElement group in testGroups.EnumerateArray())
        {
            foreach (JsonElement test in Tests(group))
            {
                if (applies is null || applies(group, test)) cases.Add((group, test));
            }
        }

        return cases.Count > 0 ? cases : throw new InvalidDataException("No ACVP case was selected.");
    }

    /// <summary>
    /// Reads the cases of one parameter set.
    /// </summary>
    /// <typeparam name="T">The type of a case.</typeparam>
    /// <param name="parameterSet">The ACVP name of the parameter set, or of the curve.</param>
    /// <param name="select">Selects the cases to run from a test group, which may be none.</param>
    /// <param name="create">Creates a case from its group and its test.</param>
    /// <returns>The cases, at least one.</returns>
    /// <exception cref="InvalidDataException">No case was selected.</exception>
    public async Task<List<T>> Read<T>(
        string parameterSet,
        Func<JsonElement, IEnumerable<JsonElement>> select,
        Func<JsonElement, JsonElement, T> create)
    {
        JsonElement testGroups = await TestGroups().ConfigureAwait(false);
        var cases = new List<T>();
        foreach (JsonElement group in testGroups.EnumerateArray())
        {
            if (Text(group, "parameterSet") != parameterSet && Text(group, "curve") != parameterSet) continue;

            foreach (JsonElement test in select(group))
            {
                cases.Add(create(group, test));
            }
        }

        return cases.Count > 0 ? cases : throw new InvalidDataException($"No ACVP case was selected for {parameterSet}.");
    }

    /// <summary>
    /// Gets the tests of a group.
    /// </summary>
    /// <param name="group">The test group.</param>
    /// <returns>The tests.</returns>
    public static IEnumerable<JsonElement> Tests(JsonElement group) => group.GetProperty("tests").EnumerateArray();

    /// <summary>
    /// Gets whether a signature group uses the external interface with the given kind of message.
    /// </summary>
    /// <param name="group">The test group.</param>
    /// <param name="preHash"><c>pure</c> or <c>preHash</c>.</param>
    /// <returns><see langword="true"/> for an external group of that kind that signs no external μ.</returns>
    public static bool IsExternal(JsonElement group, string preHash)
        => Text(group, "signatureInterface") == "external"
            && Text(group, "preHash") == preHash
            && !HasExternalMu(group);

    /// <summary>
    /// Gets whether an ML-DSA signature group has an external μ instead of a message.
    /// </summary>
    /// <param name="group">The test group.</param>
    /// <returns><see langword="true"/> for a group with an external μ.</returns>
    public static bool HasExternalMu(JsonElement group)
        => group.TryGetProperty("externalMu", out JsonElement externalMu) && externalMu.GetBoolean();

    /// <summary>
    /// Reads a string property; ACVP leaves out the properties that do not apply.
    /// </summary>
    /// <param name="element">The object to read from.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value, or an empty string when it is absent.</returns>
    public static string Text(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement value) ? value.GetString() ?? string.Empty : string.Empty;

    /// <summary>
    /// Reads a hexadecimal string.
    /// </summary>
    /// <param name="element">The object to read from.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The decoded bytes, or an empty array when the property is absent.</returns>
    public static byte[] Bytes(JsonElement element, string name) => TestHelpers.FromHexString(Text(element, name));

    /// <summary>
    /// Reads a number.
    /// </summary>
    /// <param name="element">The object to read from.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value.</returns>
    public static int Number(JsonElement element, string name) => element.GetProperty(name).GetInt32();

    /// <summary>
    /// Gets whether all given lengths, which ACVP counts in bits, are whole bytes.
    /// </summary>
    /// <param name="test">The case.</param>
    /// <param name="names">The property names of the lengths.</param>
    /// <returns><see langword="true"/> if each length is a multiple of eight.</returns>
    public static bool IsWholeBytes(JsonElement test, params string[] names) => Array.TrueForAll(names, name => Number(test, name) % 8 == 0);

    /// <summary>
    /// Gets whether a case must pass. Cases that do not say so must.
    /// </summary>
    /// <param name="test">The case.</param>
    /// <returns>The expected result.</returns>
    public static bool IsValid(JsonElement test) => !test.TryGetProperty("testPassed", out JsonElement passed) || passed.GetBoolean();

    private async Task<JsonElement> TestGroups()
    {
        byte[] content = await _download.Get().ConfigureAwait(false);
        lock (_lock)
        {
            return _testGroups ??= JsonDocument.Parse(Decompress(content)).RootElement.GetProperty("testGroups");
        }
    }

    private static byte[] Decompress(byte[] content)
    {
        if (content.Length < 2 || content[0] != 0x1f || content[1] != 0x8b) return content;

        using var output = new MemoryStream();
        using (var gzip = new GZipStream(new MemoryStream(content), CompressionMode.Decompress))
        {
            gzip.CopyTo(output);
        }

        return output.ToArray();
    }
}

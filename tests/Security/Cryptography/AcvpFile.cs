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
/// <remarks>The mirrored copies are compressed with gzip, so they have their own hashes.</remarks>
internal sealed class AcvpFile
{
    private const string MirrorUrl = "https://github.com/CryptoHives/Foundation/releases/download/acvp-archive-1/";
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
        "f0882d5d80172435e1733de585802d6ec23bca420c53d437165cd5cc9c1745e2");

    /// <summary>ML-KEM encapsulation, decapsulation and the key checks.</summary>
    public static AcvpFile MLKemEncapDecap { get; } = new("ML-KEM-encapDecap-FIPS203",
        "42d4cf0816c9998fd43259ffd28773944be096a94dff2140346fa3f6de75f055",
        "aa48e31f91a9dd807e09689e82f090efefe813f9684aa88412cf80b7004a74d8");

    /// <summary>ML-DSA key generation.</summary>
    public static AcvpFile MLDsaKeyGen { get; } = new("ML-DSA-keyGen-FIPS204",
        "d4f2771fcb883f8cb77503b6e10416b0e2d4f7c20f5cd4998fa387a3b8ac9c8c",
        "84a170d60860404ded73cdc427524d4637173a8f36bd5de4d19f840f25aa5de2");

    /// <summary>ML-DSA signature generation.</summary>
    public static AcvpFile MLDsaSigGen { get; } = new("ML-DSA-sigGen-FIPS204",
        "ba88872cab864233a00a440bd8702fc6592ab28c46f556d608c82e36a6b0d3b6",
        "8982861992d19c9e2019732a096e4c0810348eec82e6ea2a2f5f8750bc25fe58");

    /// <summary>ML-DSA signature verification.</summary>
    public static AcvpFile MLDsaSigVer { get; } = new("ML-DSA-sigVer-FIPS204",
        "4854f7925098fab1a5d934ad9d18c7173588257fded326749977630d5fe9173a",
        "276faa14f88c10f9f08563b49af835904680c66918ceb7c61edf7f1f2095b68b");

    /// <summary>SLH-DSA key generation.</summary>
    public static AcvpFile SlhDsaKeyGen { get; } = new("SLH-DSA-keyGen-FIPS205",
        "37e3005b8c9592ea602157e46eb7d9cd17d95455b9c5fc0c1a1a4726609c8592",
        "6b2abaad68efc60314656a2ffae9e18175023923f6cf6bb53c001333ad4564c3");

    /// <summary>SLH-DSA signature generation.</summary>
    public static AcvpFile SlhDsaSigGen { get; } = new("SLH-DSA-sigGen-FIPS205",
        "88ebee9d9aa95a38cd4ecf6c0bb63668782c3af9a931acbcd6364f86e6693347",
        "70e625206b73e824780812f30fb1054e186d49039f1408e8dc3fe650d8de55cc");

    /// <summary>SLH-DSA signature verification.</summary>
    public static AcvpFile SlhDsaSigVer { get; } = new("SLH-DSA-sigVer-FIPS205",
        "fc63f0985992bad1e68d24a74b3eec2b82199b4a94b06ba7195b61c44ec092d0",
        "9fac738f2b8e730fcf7f061346c581306299114539e73af870e8e4e167ccb690");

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
            && !(group.TryGetProperty("externalMu", out JsonElement externalMu) && externalMu.GetBoolean());

    /// <summary>
    /// Reads a string property; ACVP leaves out the properties that do not apply.
    /// </summary>
    /// <param name="element">The object to read from.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value, or an empty string when it is absent.</returns>
    public static string Text(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement value) ? value.GetString() ?? string.Empty : string.Empty;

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

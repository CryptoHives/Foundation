// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// The vector files of Project Wycheproof at one commit, downloaded on first use.
/// </summary>
internal static class WycheproofFile
{
    private const string Url = "https://raw.githubusercontent.com/C2SP/wycheproof/cb2308fa39a7451e03405ef4796d62dc9924d82d/testvectors_v1/";

    private static readonly string[] _slowSizes = ["384r1", "512r1", "521r1", "_3072", "_4096", "_8192"];

    private static readonly Dictionary<string, string> _hashes = new() {
        ["ecdh_brainpoolP256r1"] = "8502c0259d85813d93cba5a664245b2d5ad1cdd3480a77337f3b377b8d63ccf4",
        ["ecdh_brainpoolP384r1"] = "f32542f287664e337e1cc516e879de201ac023b6759a0d0637a4b687e96fd04f",
        ["ecdh_brainpoolP512r1"] = "5f9d2c37b0d8daeca751f8e6467620ad1ad2bb789a6438a51a87f4830cf0f46f",
        ["ecdh_secp256k1"] = "049fa2be70e9db836a043aba6132b53cd97de4c0de5277bca6d65a2770075cae",
        ["ecdh_secp256r1"] = "cdb8bd5d1206fddb6618c69ffa18f303b4752caba321d348d4aacae3f20cbec4",
        ["ecdh_secp384r1"] = "25a9c41573dbea97c5b4be2dd00369fa68dc37ac8f41807d8e16226d188ec6a7",
        ["ecdh_secp521r1"] = "b5e379919833afa94ef6cb7e085367408a5ea63cf486ad008ad36ef9be4bebf0",
        ["ecdsa_brainpoolP256r1_sha256_p1363"] = "beddd2f5367292929411830de16995dd8afd9a14e811a3d9f8a041d024c6fe35",
        ["ecdsa_brainpoolP256r1_sha256"] = "0c1bb62a715cf20a0de88d5e81d05dbd8d0b439e4e8edd88d2229e98961583d4",
        ["ecdsa_brainpoolP256r1_sha3_256"] = "4fd24fdb64c0a0b306c81ddc603f2a267d88f70e9fa315b4660bc1eaf835d786",
        ["ecdsa_brainpoolP384r1_sha384_p1363"] = "d3a1c429a56c4e26daf10a7db148653edb2588076b506839d73e254272aca7e0",
        ["ecdsa_brainpoolP384r1_sha384"] = "b7338b35a71d3269abde4c2548ea6f95dff17f80ba5f34c20f9821da37963694",
        ["ecdsa_brainpoolP384r1_sha3_384"] = "e2f47ad8dc17e5b818edfb1c13360bc9d913695f318b0509718fa03306a100d9",
        ["ecdsa_brainpoolP512r1_sha3_512"] = "16d498ffd8bafb9af52fbea21ecda5d3475f6ca6abade4d6b4dafe7655b2750a",
        ["ecdsa_brainpoolP512r1_sha512_p1363"] = "9c552f2695c1313bbff42235ded2de173fa622024b2d794d66bdd7e440d0f496",
        ["ecdsa_brainpoolP512r1_sha512"] = "4977b4e1effc815adb4d9cbeeb7d3d5896bda5078b29deda5a7d03c2e750d02b",
        ["ecdsa_secp256k1_sha256_p1363"] = "7a339efc7134fb2495cd32afdbd692e0f86427d3c24e9073f6a7d858bb8788d2",
        ["ecdsa_secp256k1_sha256"] = "43db761c0a2eae71fb0755d355d5130e28ce64a5b07846cf27e7072082597a81",
        ["ecdsa_secp256k1_sha3_256"] = "4748f02694d2391576cf28c8cb3d13149739b5602eeb079deae4577e111afbc1",
        ["ecdsa_secp256k1_sha3_512"] = "d1760ce172483843ab4003e8fd78e16e6fc003cdf7190f1fe7d34dba1842c05c",
        ["ecdsa_secp256k1_sha512_p1363"] = "7e12bee4519587d2b31fe7a03a617fad771f352b505edb41d063c35a4023dbc7",
        ["ecdsa_secp256k1_sha512"] = "b614f432e4110bcdd3d792180a195e5ba33da7704db3d1298d42312cc64acd40",
        ["ecdsa_secp256r1_sha256_p1363"] = "c60de693930e386c3a5472d08081623ef8504decc54b38ac01ec6b2a2575c986",
        ["ecdsa_secp256r1_sha256"] = "182db4f3e230f6f9fa9f800d2a614dede30284b8e8438bbfe1171905402e9332",
        ["ecdsa_secp256r1_sha3_256"] = "8e88fe7c0c33d103392e0cdadb928b9299393e3262d324d185c79a4682dfe289",
        ["ecdsa_secp256r1_sha3_512"] = "1bf94ad0ada25f64523fa55bfd5bd9a3b1bb9fd4c9154553e6aa8f6f8c735ec6",
        ["ecdsa_secp256r1_sha512_p1363"] = "95c41daca2101540641cc13ccab128d67ad665eaf8349896434e1e6a0c5c68fc",
        ["ecdsa_secp256r1_sha512"] = "8e940baad7c6172c58c8f354b10366d307be43a3cb82a5880cb46686c3e8f858",
        ["ecdsa_secp384r1_sha256"] = "660c948e5433279ecdf966e8a1386b69ecec618efc1ff00269e85aa9dc84f0a6",
        ["ecdsa_secp384r1_sha384_p1363"] = "e27344bf6daae75fa19663620883809f91c79fc4b4420eff9eae8036b34476be",
        ["ecdsa_secp384r1_sha384"] = "8a5b3ae1760975143414811f13588c24d951d9d8c904195087ba327591dfe9cc",
        ["ecdsa_secp384r1_sha3_384"] = "4f0de3f8591ca70913996585f4699e96b909ab69f50cb6af70c20697ce4f8e64",
        ["ecdsa_secp384r1_sha3_512"] = "52ed6a0138408346a5886fe9135700d3e76407308fa9ef685fa4e28d1c343446",
        ["ecdsa_secp384r1_sha512_p1363"] = "d994c43b997760ce51c4bbae4a974bf9f9c61db2c4b0e454c3999179de7aae46",
        ["ecdsa_secp384r1_sha512"] = "f44bae32e419fc75c5b5af751cff4e35145cfbcc24944e378d5f30889d310513",
        ["ecdsa_secp521r1_sha3_512"] = "723321d83c00c3558fa248c8fd1e0303fecc033fc840c3c37fc293568da1fa41",
        ["ecdsa_secp521r1_sha512_p1363"] = "d294cbe0485dff0a2c53f6b363103ddb81c444e7e5ee44df56549ea92b873840",
        ["ecdsa_secp521r1_sha512"] = "0fa3bb09a2319242253028b53d555fb8ec2081d891271321205cdaeabb3eef3e",
        ["ed25519"] = "ea80ffebac085e21cb9d3e903e7fa2b448d96702da5b31f061d0b83b430b74b3",
        ["ed448"] = "3b3c7995853deb2fbbb49fba0fd292f314dc081f9154bd33252f294ca211289a",
        ["rsa_oaep_2048_sha1_mgf1sha1"] = "2c7b3694cd9265eb88ddb586ca29aefcea02938bde772e19a71a4fa601fc71c5",
        ["rsa_oaep_2048_sha256_mgf1sha256"] = "83dce701e3d8640ac56e6d7bf37a5a8f9bd6a336e1e932a1e9bfe4ba9c5ea3a9",
        ["rsa_oaep_2048_sha384_mgf1sha384"] = "b789151c90035789b5760f3c3bc3cb2338604b482362a31b22a0fdedce73b21c",
        ["rsa_oaep_2048_sha512_mgf1sha512"] = "37aa37a21910b59fcca10c29ffc726ff2f437938455457314d30587c1ebeee86",
        ["rsa_oaep_3072_sha256_mgf1sha256"] = "c8122302f522bfd539650c71c4aa966bd1f89acb50c6f4c190030fdb9b2684a4",
        ["rsa_oaep_3072_sha512_mgf1sha512"] = "ddef1a4ad4be281f49a8be85ed11adbe69a03d667530cc7638739d5c7f519fc9",
        ["rsa_oaep_4096_sha256_mgf1sha256"] = "e0eb85bcd6d66a85941ee3d98e44f7d1ffb0cf870ba6550e1ed3bec4174c60a9",
        ["rsa_oaep_4096_sha512_mgf1sha512"] = "5b5a83d2071b8aeb4aa8463adb8150bb0422ee1c461e4ab33f7e3dd63c79c0d6",
        ["rsa_pkcs1_2048"] = "28466c4390f1f8943754a990ba36397ebbac628117d91b57f87e1ba200b932f3",
        ["rsa_pkcs1_3072"] = "c85a9f9d431789e1b9243bdc7d71bf0160ee5a5b40be2e1ada892b98e21eb4ab",
        ["rsa_pkcs1_4096"] = "80046c2964ff551e054cdd5bb7c1d2c3758b1a0225b1a5b3bd6ace8ee0a7219b",
        ["rsa_pss_2048_sha1_mgf1_20"] = "96d13ecdc356a24aec01dcbef7c5a15458b78373283113c294a60f8ddf717b29",
        ["rsa_pss_2048_sha256_mgf1_0"] = "b22a8d9a2e7e47f681d0ff1d1a55455daaf325d989c64ad005f848bd50b9b4c0",
        ["rsa_pss_2048_sha256_mgf1_32"] = "7f6efafc160f4816b96cbf1c12188a31051d7e3f001e27505d9edb5f2a0e325c",
        ["rsa_pss_2048_sha384_mgf1_48"] = "66d464778b0b2f683a1d1a20e94f77e9472b8cc393b45f423fa08a48e677063c",
        ["rsa_pss_3072_sha256_mgf1_32"] = "cca48433e6d1accb57f65b3396c4f4dd93c776467101c3f0948e74c283fd4749",
        ["rsa_pss_4096_sha256_mgf1_32"] = "e627cbf5139a01e0a446c4fe15911f6268224fdd3ef4a1eb714b3942b5686410",
        ["rsa_pss_4096_sha384_mgf1_48"] = "d632649a7630f7c267eda576714ca11cf0ff068d6622f576b8701f923c112577",
        ["rsa_pss_4096_sha512_mgf1_32"] = "af1e1c1c593edf91be3e9880927231d57f9df082f2d8caec2a61d9874ade101f",
        ["rsa_pss_4096_sha512_mgf1_64"] = "c93ceaa56a190c9fd4707441c5c6a75839f108202d88aec891697f9623042547",
        ["rsa_signature_2048_sha256"] = "94a917b01ff50fb874cfc05bf29b4af44868d944a6558201cf18380da93fb393",
        ["rsa_signature_2048_sha384"] = "c571c105d261c0ff588a2888a529f152563fb3b77894b7620d4e4f8f934f2c1d",
        ["rsa_signature_2048_sha512"] = "16ea24b039905d054bdb6004f5fd179374e150b7b6d73a7ba654b6d00eab12ef",
        ["rsa_signature_3072_sha256"] = "0f5f18cabfaad3e2792e82f7e9882f8999049b456714de924b8a5e202f61ca43",
        ["rsa_signature_3072_sha384"] = "73499ee649d8fb703b3f0f455fa36f7682fde677c590a736958ebce05ab27dae",
        ["rsa_signature_3072_sha512"] = "09aa3336fdb7be216180ce944ca7b2a052e1de38c210435c19506327d4a36ebd",
        ["rsa_signature_4096_sha256"] = "957aca128e30bd02c8982f8ca482d6521d16683f4bbc3f193cdfd4c8f04bc667",
        ["rsa_signature_4096_sha384"] = "bc26f16b9fc9a90628864d3d1111ef48a4bd00b9d4870bfab88ff326e309e073",
        ["rsa_signature_4096_sha512"] = "9d6e67b1eb0d7040db411835238efd20e9302399a258bdff82de3f38e0f2855a",
        ["rsa_signature_8192_sha256"] = "86df4075b4ce5954726abfa00cc19ebe8b608d6d99094d5e123d6a3a86568bd9",
        ["x25519_asn"] = "810a65ec0fc0c0f46bf6bf26b71675d01f5409dbfac781ad0ea9273d5d08d660",
        ["x25519"] = "35c3f5231cf25cc640b524d403461deee9e49441d5d915a3a25b2c8ff5adbe7d",
        ["x448_asn"] = "8990d57f222f3fb68c34ac4a52dc89e8eba100724e15a6821bab626e2f7e6be5",
        ["x448"] = "0f8f7199dbd47d1805cb9b13dfb29c207406bc786827bfd9ba7b73374b830fe5",
    };

    /// <summary>
    /// Gets the files whose name starts with the given text as test cases. The large key sizes are slow.
    /// </summary>
    /// <param name="prefix">The start of the name.</param>
    /// <returns>One case for each file, with the name as its argument.</returns>
    public static IEnumerable<TestCaseData> Cases(string prefix)
    {
        foreach (string name in _hashes.Keys.Where(name => name.StartsWith(prefix, StringComparison.Ordinal)))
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
    public static async Task<List<(JsonElement Group, JsonElement Test)>> Read(string name)
    {
        byte[] content = await new TestDownload((Url + name + "_test.json", _hashes[name])).Get().ConfigureAwait(false);
        return [.. JsonDocument.Parse(content).RootElement.GetProperty("testGroups").EnumerateArray()
            .SelectMany(group => group.GetProperty("tests").EnumerateArray().Select(test => (group, test)))];
    }
}

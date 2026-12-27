// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CryptographicException = System.Security.Cryptography.CryptographicException;

/// <summary>
/// The vector files of Project Wycheproof at one commit, downloaded on first use.
/// </summary>
internal static class WycheproofFile
{
    private const string Url = "https://raw.githubusercontent.com/C2SP/wycheproof/cb2308fa39a7451e03405ef4796d62dc9924d82d/testvectors_v1/";

    private static readonly string[] _slowSizes = ["384r1", "512r1", "521r1", "_3072", "_4096", "_8192"];

    private static readonly Dictionary<string, string> _hashes = new() {
        ["aes_cbc_pkcs5"] = "e45234427e10cf91f27324e52afe8c00906f294dbae061535e2ae13dd300a46a",
        ["aes_ccm"] = "e713a981df1f261098245f4a1031a34a611df93e0d83f4a6a2c1a13e9ba62d7b",
        ["aes_cmac"] = "c1b441008b5355d8070c50e2533f9c1230759015268c3770ea4b0d6d19f8f134",
        ["aes_gcm"] = "985e5ecc172e181eaf49e89508b9470dcf478002eb7e8559c707eb42dc97dfe7",
        ["aes_gcm_siv"] = "d96e4f8c0db1a5e3b395907120f9d417d599507e7a08a1f60babff09ae276a8d",
        ["aes_gmac"] = "e2f98488d4d3a38ec5f72b5cf75b85ed393d6763a4c1828c090c81a79534aab6",
        ["aes_kwp"] = "e89624734deeba8bb937acba5381a5cb137c7050bf8bfd0bd70bd8438170b436",
        ["aes_wrap"] = "2fdb3661fd8823d1ec50e03886b24066415018975677dff83d83e77f5a51562d",
        ["aria_cbc_pkcs5"] = "9d72bd9e5884acfbcd2e905fd7a81a2c542c38a65f4bd3910f77c1dcc27cf714",
        ["aria_ccm"] = "2428869f2b2e72e8cc55b8aced4869532d388b10ad88433e31f673303869fbaa",
        ["aria_gcm"] = "c96817c86b2a6b4042783d30afb1072089e35a16f870190d33ae50735b2fc3a4",
        ["ascon_sp800_232_aead128"] = "45605555aaf2fa9f35cc90dcbe3544c5c6d404918dac0e2e5b97170a42fa328b",
        ["camellia_cbc_pkcs5"] = "6cc19e584fef532d70bfd0dd0a7cc7a564ca4c8d73d3904690bb29958f46193e",
        ["camellia_ccm"] = "a64662586820a5b14735f8effa3e4d5a926a8f769b6f969105e68c446654f981",
        ["chacha20_counter"] = "9d6f49de8bbcd75f97c41911f8132a44b8b968fcf50129ee7fada261b6f75f01",
        ["chacha20_poly1305"] = "fe61d25f90e1bde4461d00eafe61049e5f29bd999f36b766df9cda90906ad53d",
        ["ecdh_brainpoolP256r1"] = "8502c0259d85813d93cba5a664245b2d5ad1cdd3480a77337f3b377b8d63ccf4",
        ["ecdh_brainpoolP384r1"] = "f32542f287664e337e1cc516e879de201ac023b6759a0d0637a4b687e96fd04f",
        ["ecdh_brainpoolP512r1"] = "5f9d2c37b0d8daeca751f8e6467620ad1ad2bb789a6438a51a87f4830cf0f46f",
        ["ecdh_secp256k1"] = "049fa2be70e9db836a043aba6132b53cd97de4c0de5277bca6d65a2770075cae",
        ["ecdh_secp256r1"] = "cdb8bd5d1206fddb6618c69ffa18f303b4752caba321d348d4aacae3f20cbec4",
        ["ecdh_secp384r1"] = "25a9c41573dbea97c5b4be2dd00369fa68dc37ac8f41807d8e16226d188ec6a7",
        ["ecdh_secp521r1"] = "b5e379919833afa94ef6cb7e085367408a5ea63cf486ad008ad36ef9be4bebf0",
        ["ecdsa_brainpoolP256r1_sha256"] = "0c1bb62a715cf20a0de88d5e81d05dbd8d0b439e4e8edd88d2229e98961583d4",
        ["ecdsa_brainpoolP256r1_sha256_p1363"] = "beddd2f5367292929411830de16995dd8afd9a14e811a3d9f8a041d024c6fe35",
        ["ecdsa_brainpoolP256r1_sha3_256"] = "4fd24fdb64c0a0b306c81ddc603f2a267d88f70e9fa315b4660bc1eaf835d786",
        ["ecdsa_brainpoolP384r1_sha384"] = "b7338b35a71d3269abde4c2548ea6f95dff17f80ba5f34c20f9821da37963694",
        ["ecdsa_brainpoolP384r1_sha384_p1363"] = "d3a1c429a56c4e26daf10a7db148653edb2588076b506839d73e254272aca7e0",
        ["ecdsa_brainpoolP384r1_sha3_384"] = "e2f47ad8dc17e5b818edfb1c13360bc9d913695f318b0509718fa03306a100d9",
        ["ecdsa_brainpoolP512r1_sha3_512"] = "16d498ffd8bafb9af52fbea21ecda5d3475f6ca6abade4d6b4dafe7655b2750a",
        ["ecdsa_brainpoolP512r1_sha512"] = "4977b4e1effc815adb4d9cbeeb7d3d5896bda5078b29deda5a7d03c2e750d02b",
        ["ecdsa_brainpoolP512r1_sha512_p1363"] = "9c552f2695c1313bbff42235ded2de173fa622024b2d794d66bdd7e440d0f496",
        ["ecdsa_secp256k1_sha256"] = "43db761c0a2eae71fb0755d355d5130e28ce64a5b07846cf27e7072082597a81",
        ["ecdsa_secp256k1_sha256_p1363"] = "7a339efc7134fb2495cd32afdbd692e0f86427d3c24e9073f6a7d858bb8788d2",
        ["ecdsa_secp256k1_sha3_256"] = "4748f02694d2391576cf28c8cb3d13149739b5602eeb079deae4577e111afbc1",
        ["ecdsa_secp256k1_sha3_512"] = "d1760ce172483843ab4003e8fd78e16e6fc003cdf7190f1fe7d34dba1842c05c",
        ["ecdsa_secp256k1_sha512"] = "b614f432e4110bcdd3d792180a195e5ba33da7704db3d1298d42312cc64acd40",
        ["ecdsa_secp256k1_sha512_p1363"] = "7e12bee4519587d2b31fe7a03a617fad771f352b505edb41d063c35a4023dbc7",
        ["ecdsa_secp256r1_sha256"] = "182db4f3e230f6f9fa9f800d2a614dede30284b8e8438bbfe1171905402e9332",
        ["ecdsa_secp256r1_sha256_p1363"] = "c60de693930e386c3a5472d08081623ef8504decc54b38ac01ec6b2a2575c986",
        ["ecdsa_secp256r1_sha3_256"] = "8e88fe7c0c33d103392e0cdadb928b9299393e3262d324d185c79a4682dfe289",
        ["ecdsa_secp256r1_sha3_512"] = "1bf94ad0ada25f64523fa55bfd5bd9a3b1bb9fd4c9154553e6aa8f6f8c735ec6",
        ["ecdsa_secp256r1_sha512"] = "8e940baad7c6172c58c8f354b10366d307be43a3cb82a5880cb46686c3e8f858",
        ["ecdsa_secp256r1_sha512_p1363"] = "95c41daca2101540641cc13ccab128d67ad665eaf8349896434e1e6a0c5c68fc",
        ["ecdsa_secp384r1_sha256"] = "660c948e5433279ecdf966e8a1386b69ecec618efc1ff00269e85aa9dc84f0a6",
        ["ecdsa_secp384r1_sha384"] = "8a5b3ae1760975143414811f13588c24d951d9d8c904195087ba327591dfe9cc",
        ["ecdsa_secp384r1_sha384_p1363"] = "e27344bf6daae75fa19663620883809f91c79fc4b4420eff9eae8036b34476be",
        ["ecdsa_secp384r1_sha3_384"] = "4f0de3f8591ca70913996585f4699e96b909ab69f50cb6af70c20697ce4f8e64",
        ["ecdsa_secp384r1_sha3_512"] = "52ed6a0138408346a5886fe9135700d3e76407308fa9ef685fa4e28d1c343446",
        ["ecdsa_secp384r1_sha512"] = "f44bae32e419fc75c5b5af751cff4e35145cfbcc24944e378d5f30889d310513",
        ["ecdsa_secp384r1_sha512_p1363"] = "d994c43b997760ce51c4bbae4a974bf9f9c61db2c4b0e454c3999179de7aae46",
        ["ecdsa_secp521r1_sha3_512"] = "723321d83c00c3558fa248c8fd1e0303fecc033fc840c3c37fc293568da1fa41",
        ["ecdsa_secp521r1_sha512"] = "0fa3bb09a2319242253028b53d555fb8ec2081d891271321205cdaeabb3eef3e",
        ["ecdsa_secp521r1_sha512_p1363"] = "d294cbe0485dff0a2c53f6b363103ddb81c444e7e5ee44df56549ea92b873840",
        ["ed25519"] = "ea80ffebac085e21cb9d3e903e7fa2b448d96702da5b31f061d0b83b430b74b3",
        ["ed448"] = "3b3c7995853deb2fbbb49fba0fd292f314dc081f9154bd33252f294ca211289a",
        ["hkdf_sha1"] = "f157dae1e46582db5d13d2e9133e4e3334f3151b2f95eff421f11aa7a548a930",
        ["hkdf_sha256"] = "bb2b462a38b251cb52a2aede706d6d4b62b26864f4e80c95497507ddb07c5f1e",
        ["hkdf_sha384"] = "69ff6ea3657bb9c1b8cdffbbb4e7832353d08fd15c0d9997b03f7a6b180e3678",
        ["hkdf_sha512"] = "bb9a21f4e86041caf5d7792b030349f8ff289087f195b2fbc0fc0afc39deca6f",
        ["hmac_sha1"] = "b521c6180a862247986392d3cb49b511fc7fe790e75bee236f84e36ca290c7c0",
        ["hmac_sha256"] = "2d201cfa61d1bf95e6f5d07d96634b4a348b31e8eaa277ad7c8d09677b7a743f",
        ["hmac_sha384"] = "28b9776e979dd755d852ca471043ea6cedce8b15f7a28abdf6ea9efd982b43c0",
        ["hmac_sha3_256"] = "8f1bad7c725c0f6325ea975ddd661f51663862823cd07084b230efe0f6a0ed6b",
        ["hmac_sha3_384"] = "66423781ae4aa991b8b457b7736659604fffd46688001ca749f444da18f06728",
        ["hmac_sha3_512"] = "60cd4c3be286a9c6ce49d93ce6901762e3cd0ebbfc4f08ccfd5f2b595c641860",
        ["hmac_sha512"] = "b6c90477bdb4a6fc8ee3d1f7b2c0b69a8dfffab34718abaa6cabd71cc2ba1207",
        ["kmac128_no_customization"] = "9482c88537dd71fe94048bffc479ce37398bc53299617d54a3d90dda07d293fa",
        ["kmac256_no_customization"] = "950b9e8f64bd4e614aa3d825f0cd0570ec33c6cdfc81cbd043c429265149a671",
        ["mldsa_44_sign_noseed"] = "82191a3caf22c00a2c0686ca7e29dbf45b91b6d1c361bdd5687fb228d423d442",
        ["mldsa_44_sign_seed"] = "cc12df1c6c7dd5591195151ed2ae98708bf5de2df24bb06dc00b031f7c60b8cd",
        ["mldsa_44_verify"] = "f70759c95146ff3057ae9708438f6e8d25ba822e3af11d2e87bb20d9a9c39d0e",
        ["mldsa_65_sign_noseed"] = "a83aa58a50bad259d34e0ad626e7eacd095ee7ae80d9717c4cbe1c765edd7223",
        ["mldsa_65_sign_seed"] = "e26b2bb9ab8d45ed570ba6828c7e40b6fa3e1545bb8bc2c449c77531760133e0",
        ["mldsa_65_verify"] = "1ca235f61928421a173a171780beb00264ae9155dc33c52a11e1766cc7979034",
        ["mldsa_87_sign_noseed"] = "911e90bfc5a40e1ebed21580c079bb5e7233e6bd87a35fa285af5870ecfb79ad",
        ["mldsa_87_sign_seed"] = "6e801c2916fee64e71cd845928513726cdbfe688ef41be4544e472e4d8742c8e",
        ["mldsa_87_verify"] = "54adffe10f6dad7941ffd97f77ad4e5c85cb3a54d44cf5ce1c95cb1757b9ba14",
        ["mlkem_1024"] = "17c5b764d78c05522f1980fcb41d82add573f11de5d13004ae0b83bf46d9c43a",
        ["mlkem_1024_encaps"] = "da41e8daf57e40a6b334a722e3f56067817352f5583fdb2434da1a2cd611358e",
        ["mlkem_1024_keygen_seed"] = "cd9241bf5d65a78e005866ea2c660615c17f50caa9afc2b96fd1573cc65617b5",
        ["mlkem_1024_semi_expanded_decaps"] = "a4a7c88152df3d8d4b3f33aad584167dfaff67195cfde08aac4b981030b4d05c",
        ["mlkem_512"] = "18bc5455d5bf8226b3ab1d1deb51f3ed7c44b3d90039eb25416d40fa77e76f20",
        ["mlkem_512_encaps"] = "85a69664f2e8243f5085f01fb22f9635b100b16a8935cf2b2ac94c127511a20c",
        ["mlkem_512_keygen_seed"] = "877ae6f5550d0e802086e5812bdbd23c16afa31cd3bff9669cd9661d3fbf2d85",
        ["mlkem_512_semi_expanded_decaps"] = "bb90c7997dc3695e52882608b7c79675a012c031dd50dc08e76c4775a762ad14",
        ["mlkem_768"] = "c59c067ae794c343df575dd90f6f7458f51881b11a22d6e9d8677c8d9ee21e90",
        ["mlkem_768_encaps"] = "9d4381f94c40853bba430245b94968b7390d9175aacd9f1ae4e250a71c78b713",
        ["mlkem_768_keygen_seed"] = "fde5abe284396f4cb3c4610b90d680f0b57782e94c3365c97aee59e24881ebe4",
        ["mlkem_768_semi_expanded_decaps"] = "e4438ab7d4dd7b6ace7165e45aeed4403082f981f86300c8369f69d3d071060a",
        ["pbes2_hmacsha1_aes_128"] = "245c5b2b95adecd59b464578d4eff9c03bb97e4108f57871e939484779c32a34",
        ["pbes2_hmacsha1_aes_192"] = "fe4b9bd0e692b978525848ce453b4de793f6d3121c21490f3ab93fd919f9feaf",
        ["pbes2_hmacsha1_aes_256"] = "d896e50e027768b3e59e8aebb1cc8356135948d0a7a79f3896b044a26bcc39cf",
        ["pbes2_hmacsha256_aes_128"] = "a8ace4d7194f292a98f21b733ed7b16936cc30aeae6a5c31591b41bcc7f0d22a",
        ["pbes2_hmacsha256_aes_192"] = "640dfa854aa7a05de11a30b4e1cf9d854dad79b33857c464d38db979fe41d8f5",
        ["pbes2_hmacsha256_aes_256"] = "f15f26e2e98a8c17f9ccf14d4cbb1f2db8c55975736dfd6f50ba4bad69778987",
        ["pbes2_hmacsha384_aes_128"] = "da9f9853141cd0b8c8a55eef93a498ed824a7bf8d31c10850cf8c0fd2c888270",
        ["pbes2_hmacsha384_aes_192"] = "333e663a03cd0d7acf7409220d3396c5d74e008d4e1510dd431834787dc71325",
        ["pbes2_hmacsha384_aes_256"] = "d6f04dd76eda574c3e0c27b6d029b82b6c147d1f657635a07f2abf4e1574eb38",
        ["pbes2_hmacsha512_aes_128"] = "dd1fdb2ddc7549de43c8103e95548ba1ca6967a109004d6bc6d8ad87ebe3f660",
        ["pbes2_hmacsha512_aes_192"] = "6de1b30e131113d4e41a049ffa69ddc2c8c919ae4ff27c768a7dc239e83409e4",
        ["pbes2_hmacsha512_aes_256"] = "fdc4a3d2e0f358304e766797a68abf3f57061928dfb99a5a8b520cb050410356",
        ["pbkdf2_hmacsha1"] = "5ef5307e119bd118da50ad276426ed3baade2d093e93b643a1d70be0bf0b861a",
        ["pbkdf2_hmacsha256"] = "1bf37af2cefe40c829ee9ecebb3505bb6424be8824bc97aa3e1c2076e860d192",
        ["pbkdf2_hmacsha384"] = "892613e78d38f1b81df77f1321a59a9fbf6d5c5d1c702126b9f709d7fd242483",
        ["pbkdf2_hmacsha512"] = "6a764a448b7a283478340d58f5dc20455524e8589a935fb0d66fb851e997b1c8",
        ["rsa_oaep_2048_sha1_mgf1sha1"] = "2c7b3694cd9265eb88ddb586ca29aefcea02938bde772e19a71a4fa601fc71c5",
        ["rsa_oaep_2048_sha256_mgf1sha256"] = "83dce701e3d8640ac56e6d7bf37a5a8f9bd6a336e1e932a1e9bfe4ba9c5ea3a9",
        ["rsa_oaep_2048_sha384_mgf1sha384"] = "b789151c90035789b5760f3c3bc3cb2338604b482362a31b22a0fdedce73b21c",
        ["rsa_oaep_2048_sha512_mgf1sha512"] = "37aa37a21910b59fcca10c29ffc726ff2f437938455457314d30587c1ebeee86",
        ["rsa_oaep_3072_sha256_mgf1sha256"] = "c8122302f522bfd539650c71c4aa966bd1f89acb50c6f4c190030fdb9b2684a4",
        ["rsa_oaep_3072_sha512_mgf1sha512"] = "ddef1a4ad4be281f49a8be85ed11adbe69a03d667530cc7638739d5c7f519fc9",
        ["rsa_oaep_4096_sha256_mgf1sha256"] = "e0eb85bcd6d66a85941ee3d98e44f7d1ffb0cf870ba6550e1ed3bec4174c60a9",
        ["rsa_oaep_4096_sha512_mgf1sha512"] = "5b5a83d2071b8aeb4aa8463adb8150bb0422ee1c461e4ab33f7e3dd63c79c0d6",
        ["rsa_pkcs1_1024_sig_gen"] = "d29bb1d43016e8932937554291e997dc509455373b0d3cfe89ebffaee80ec9cd",
        ["rsa_pkcs1_1536_sig_gen"] = "251da3f00f11cba07f8e89c94363e25ea16ef4b35aaa270063e4f763c283a8bd",
        ["rsa_pkcs1_2048"] = "28466c4390f1f8943754a990ba36397ebbac628117d91b57f87e1ba200b932f3",
        ["rsa_pkcs1_2048_sig_gen"] = "587b3d27d3429f2118cb02818da4d08eb3f36f50c747939eb550fae4337ccbf0",
        ["rsa_pkcs1_3072"] = "c85a9f9d431789e1b9243bdc7d71bf0160ee5a5b40be2e1ada892b98e21eb4ab",
        ["rsa_pkcs1_3072_sig_gen"] = "45153219d486fd135d35aa968a957a0c015c7829e8dc59bea5f87e6c30912677",
        ["rsa_pkcs1_4096"] = "80046c2964ff551e054cdd5bb7c1d2c3758b1a0225b1a5b3bd6ace8ee0a7219b",
        ["rsa_pkcs1_4096_sig_gen"] = "f13eadbec6c45291cb33e6b2fa0a0c2b862d0bd2eaec29f930d3b78067cd48c7",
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
        ["rsa_signature_8192_sha384"] = "382c2795790021798099bc8e94d0f078ef1f78787f5c7a87aaa25b5556efacff",
        ["rsa_signature_8192_sha512"] = "c9e5463742d192b5ff1108538841d4d302fd799604a051d09db5f496f2f851f7",
        ["seed_gcm"] = "6429d5706d642fbf82b3183095aa723a0dfcf02d62564c62eb34479304b737f7",
        ["sm4_ccm"] = "5fcfe25c71da0837a1e570cbf864410d46f9d4fcfcf90553ff80fba6bdbf20fe",
        ["sm4_gcm"] = "425295e9974806b4a0635fb17c653757a049c4e5877596f991b7b371ceca0640",
        ["x25519"] = "35c3f5231cf25cc640b524d403461deee9e49441d5d915a3a25b2c8ff5adbe7d",
        ["x25519_asn"] = "810a65ec0fc0c0f46bf6bf26b71675d01f5409dbfac781ad0ea9273d5d08d660",
        ["x448"] = "0f8f7199dbd47d1805cb9b13dfb29c207406bc786827bfd9ba7b73374b830fe5",
        ["x448_asn"] = "8990d57f222f3fb68c34ac4a52dc89e8eba100724e15a6821bab626e2f7e6be5",
        ["xchacha20_poly1305"] = "a79de072571b90eb40c3a63ce0c7f75dcb4b62323c8870228e1f61dcc61d63a9",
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

    /// <summary>
    /// Runs the cases of a file and compares each decision with the expected result.
    /// </summary>
    /// <param name="file">The file name without <c>_test.json</c>.</param>
    /// <param name="isAccepted">Runs one case; an exception for invalid input counts as a rejection.</param>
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
            catch (Exception e) when (e is CryptographicException or ArgumentException)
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

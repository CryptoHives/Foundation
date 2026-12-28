// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.EC;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Ed25519 = CryptoHives.Foundation.Security.Cryptography.Asymmetric.Ed25519;

/// <summary>
/// Ed25519 and Ed448 with the vectors of RFC 8032 section 7, of the NIST ACVP server and of C2SP/CCTV.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class EdDsaVectorTests
{
    private static readonly TestDownload _cctv = new((
        "https://github.com/CryptoHives/Foundation/releases/download/cctv-archive-1/cctv-testvectors.zip",
        "91db8e8964b5b83c3b8533a02db151560c25bf9866637cad808845a47e274af7"));

    [TestCase(
        "9d61b19deffd5a60ba844af492ec2cc44449c5697b326919703bac031cae7f60",
        "d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a",
        "",
        "e5564300c360ac729086e2cc806e828a84877f1eb8e5d974d873e065224901555fb8821590a33bacc61e39701cf9b46bd25b" +
        "f5f0595bbe24655141438e7a100b")]
    [TestCase(
        "4ccd089b28ff96da9db6c346ec114e0f5b8a319f35aba624da8cf6ed4fb8a6fb",
        "3d4017c3e843895a92b70aa74d1b7ebc9c982ccf2ec4968cc0cd55f12af4660c",
        "72",
        "92a009a9f0d4cab8720e820b5f642540a2b27b5416503f8fb3762223ebdb69da085ac1e43e15996e458f3613d0f11d8c387b" +
        "2eaeb4302aeeb00d291612bb0c00")]
    [TestCase(
        "c5aa8df43f9f837bedb7442f31dcb7b166d38535076f094b85ce3a2e0b4458f7",
        "fc51cd8e6218a1a38da47ed00230f0580816ed13ba3303ac5deb911548908025",
        "af82",
        "6291d657deec24024827e69c3abe01a30ce548a284743a445e3680d7db5ac3ac18ff9b538d16f290ae67f760984dc6594a7c" +
        "15e9716ed28dc027beceea1ec40a")]
    [TestCase(
        "833fe62409237b9d62ec77587520911e9a759cec1d19755b7da901b96dca3d42",
        "ec172b93ad5e563bf4932c70e1245034c35467ef2efd4d64ebf819683467e2bf",
        "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d" +
        "4423643ce80e2a9ac94fa54ca49f",
        "dc2a4459e7369633a52b1bf277839a00201009a3efbf3ecb69bea2186c26b58909351fc9ac90b3ecfdfbc7c66431e0303dca" +
        "179c138ac17ad9bef1177331a704")]
    public void Ed25519_Rfc8032(string privateKey, string publicKey, string message, string signature)
    {
        byte[] data = TestHelpers.FromHexString(message);
        using Ed25519 key = Ed25519.ImportPrivateKey(TestHelpers.FromHexString(privateKey));

        Assert.That(key.ExportPublicKey(), Is.EqualTo(TestHelpers.FromHexString(publicKey)));
        Assert.That(key.SignData(data), Is.EqualTo(TestHelpers.FromHexString(signature)));
        Assert.That(key.VerifyData(data, TestHelpers.FromHexString(signature)), Is.True);
    }

    [TestCase(
        "6c82a562cb808d10d632be89c8513ebf6c929f34ddfa8c9f63c9960ef6e348a3528c8a3fcc2f044e39a3fc5b94492f8f032e" +
        "7549a20098f95b",
        "5fd7449b59b461fd2ce787ec616ad46a1da1342485a70e1f8a0ea75d80e96778edf124769b46c7061bd6783df1e50f6cd1fa" +
        "1abeafe8256180",
        "",
        "533a37f6bbe457251f023c0d88f976ae2dfb504a843e34d2074fd823d41a591f2b233f034f628281f2fd7a22ddd47d7828c5" +
        "9bd0a21bfd3980ff0d2028d4b18a9df63e006c5d1c2d345b925d8dc00b4104852db99ac5c7cdda8530a113a0f4dbb61149f0" +
        "5a7363268c71d95808ff2e652600")]
    [TestCase(
        "c4eab05d357007c632f3dbb48489924d552b08fe0c353a0d4a1f00acda2c463afbea67c5e8d2877c5e3bc397a659949ef802" +
        "1e954e0a12274e",
        "43ba28f430cdff456ae531545f7ecd0ac834a55d9358c0372bfa0c6c6798c0866aea01eb00742802b8438ea4cb82169c2351" +
        "60627b4c3a9480",
        "03",
        "26b8f91727bd62897af15e41eb43c377efb9c610d48f2335cb0bd0087810f4352541b143c4b981b7e18f62de8ccdf633fc1b" +
        "f037ab7cd779805e0dbcc0aae1cbcee1afb2e027df36bc04dcecbf154336c19f0af7e0a6472905e799f1953d2a0ff3348ab2" +
        "1aa4adafd1d234441cf807c03a00")]
    [TestCase(
        "cd23d24f714274e744343237b93290f511f6425f98e64459ff203e8985083ffdf60500553abc0e05cd02184bdb89c4ccd67e" +
        "187951267eb328",
        "dcea9e78f35a1bf3499a831b10b86c90aac01cd84b67a0109b55a36e9328b1e365fce161d71ce7131a543ea4cb5f7e9f1d8b" +
        "00696447001400",
        "0c3e544074ec63b0265e0c",
        "1f0a8888ce25e8d458a21130879b840a9089d999aaba039eaf3e3afa090a09d389dba82c4ff2ae8ac5cdfb7c55e94d5d961a" +
        "29fe0109941e00b8dbdeea6d3b051068df7254c0cdc129cbe62db2dc957dbb47b51fd3f213fb8698f064774250a5028961c9" +
        "bf8ffd973fe5d5c206492b140e00")]
    [TestCase(
        "258cdd4ada32ed9c9ff54e63756ae582fb8fab2ac721f2c8e676a72768513d939f63dddb55609133f29adf86ec9929dccb52" +
        "c1c5fd2ff7e21b",
        "3ba16da0c6f2cc1f30187740756f5e798d6bc5fc015d7c63cc9510ee3fd44adc24d8e968b6e46e6f94d19b945361726bd75e" +
        "149ef09817f580",
        "64a65f3cdedcdd66811e2915",
        "7eeeab7c4e50fb799b418ee5e3197ff6bf15d43a14c34389b59dd1a7b1b85b4ae90438aca634bea45e3a2695f1270f07fdcd" +
        "f7c62b8efeaf00b45c2c96ba457eb1a8bf075a3db28e5c24f6b923ed4ad747c3c9e03c7079efb87cb110d3a99861e72003cb" +
        "ae6d6b8b827e4e6c143064ff3c00")]
    [TestCase(
        "7ef4e84544236752fbb56b8f31a23a10e42814f5f55ca037cdcc11c64c9a3b2949c1bb60700314611732a6c2fea98eebc026" +
        "6a11a93970100e",
        "b3da079b0aa493a5772029f0467baebee5a8112d9d3a22532361da294f7bb3815c5dc59e176b4d9f381ca0938e13c6c07b17" +
        "4be65dfa578e80",
        "64a65f3cdedcdd66811e2915e7",
        "6a12066f55331b6c22acd5d5bfc5d71228fbda80ae8dec26bdd306743c5027cb4890810c162c027468675ecf645a83176c0d" +
        "7323a2ccde2d80efe5a1268e8aca1d6fbc194d3f77c44986eb4ab4177919ad8bec33eb47bbb5fc6e28196fd1caf56b4e7e0b" +
        "a5519234d047155ac727a1053100")]
    [TestCase(
        "d65df341ad13e008567688baedda8e9dcdc17dc024974ea5b4227b6530e339bff21f99e68ca6968f3cca6dfe0fb9f4fab4fa" +
        "135d5542ea3f01",
        "df9705f58edbab802c7f8363cfe5560ab1c6132c20a9f1dd163483a26f8ac53a39d6808bf4a1dfbd261b099bb03b3fb50906" +
        "cb28bd8a081f00",
        "bd0f6a3747cd561bdddf4640a332461a4a30a12a434cd0bf40d766d9c6d458e5512204a30c17d1f50b5079631f64eb311218" +
        "2da3005835461113718d1a5ef944",
        "554bc2480860b49eab8532d2a533b7d578ef473eeb58c98bb2d0e1ce488a98b18dfde9b9b90775e67f47d4a1c3482058efc9" +
        "f40d2ca033a0801b63d45b3b722ef552bad3b4ccb667da350192b61c508cf7b6b5adadc2c8d9a446ef003fb05cba5f30e88e" +
        "36ec2703b349ca229c2670833900")]
    [TestCase(
        "2ec5fe3c17045abdb136a5e6a913e32ab75ae68b53d2fc149b77e504132d37569b7e766ba74a19bd6162343a21c8590aa9ce" +
        "bca9014c636df5",
        "79756f014dcfe2079f5dd9e718be4171e2ef2486a08f25186f6bff43a9936b9bfe12402b08ae65798a3d81e22e9ec80e7690" +
        "862ef3d4ed3a00",
        "15777532b0bdd0d1389f636c5f6b9ba734c90af572877e2d272dd078aa1e567cfa80e12928bb542330e8409f3174504107ec" +
        "d5efac61ae7504dabe2a602ede89e5cca6257a7c77e27a702b3ae39fc769fc54f2395ae6a1178cab4738e543072fc1c177fe" +
        "71e92e25bf03e4ecb72f47b64d0465aaea4c7fad372536c8ba516a6039c3c2a39f0e4d832be432dfa9a706a6e5c7e19f3979" +
        "64ca4258002f7c0541b590316dbc5622b6b2a6fe7a4abffd96105eca76ea7b98816af0748c10df048ce012d901015a51f189" +
        "f3888145c03650aa23ce894c3bd889e030d565071c59f409a9981b51878fd6fc110624dcbcde0bf7a69ccce38fabdf86f3be" +
        "f6044819de11",
        "c650ddbb0601c19ca11439e1640dd931f43c518ea5bea70d3dcde5f4191fe53f00cf966546b72bcc7d58be2b9badef287439" +
        "54e3a44a23f880e8d4f1cfce2d7a61452d26da05896f0a50da66a239a8a188b6d825b3305ad77b73fbac0836ecc60987fd08" +
        "527c1a8e80d5823e65cafe2a3d00")]
    public void Ed448_Rfc8032(string privateKey, string publicKey, string message, string signature)
    {
        byte[] data = TestHelpers.FromHexString(message);
        using Ed448 key = Ed448.ImportPrivateKey(TestHelpers.FromHexString(privateKey));

        Assert.That(key.ExportPublicKey(), Is.EqualTo(TestHelpers.FromHexString(publicKey)));
        Assert.That(key.SignData(data), Is.EqualTo(TestHelpers.FromHexString(signature)));
        Assert.That(key.VerifyData(data, TestHelpers.FromHexString(signature)), Is.True);
    }

    [Test]
    public async Task Acvp_KeyGeneration([Values("ED-25519", "ED-448")] string curveName)
    {
        foreach ((_, JsonElement test) in await Vectors(AcvpFile.EdDsaKeyGen, curveName).ConfigureAwait(false))
        {
            Assert.That(PublicKey(curveName, Bytes(test, "d")), Is.EqualTo(Bytes(test, "q")));
        }
    }

    [Test]
    public async Task Acvp_KeyVerification([Values("ED-25519", "ED-448")] string curveName)
    {
        foreach ((_, JsonElement test) in await Vectors(AcvpFile.EdDsaKeyVer, curveName).ConfigureAwait(false))
        {
            byte[] publicKey = Bytes(test, "q");
            void Import()
            {
                using IDisposable key = curveName == "ED-448" ? Ed448.ImportPublicKey(publicKey) : Ed25519.ImportPublicKey(publicKey);
            }

            if (test.GetProperty("testPassed").GetBoolean()) Assert.DoesNotThrow(Import);
            else Assert.Throws<CryptographicException>(Import, AcvpFile.Text(test, "reason"));
        }
    }

    [Test]
    public async Task Acvp_SignatureGeneration([Values("ED-25519", "ED-448")] string curveName)
    {
        foreach ((JsonElement group, JsonElement test) in await Vectors(AcvpFile.EdDsaSigGen, curveName).ConfigureAwait(false))
        {
            byte[] message = Bytes(test, "message");
            byte[] context = Bytes(test, "context");
            byte[] signature = Bytes(test, "signature");

            Assert.That(Sign(curveName, Bytes(group, "d"), message, context), Is.EqualTo(signature));
            Assert.That(Verify(curveName, Bytes(group, "q"), message, context, signature), Is.True);
        }
    }

    [Test]
    public async Task Acvp_SignatureVerification([Values("ED-25519", "ED-448")] string curveName)
    {
        foreach ((_, JsonElement test) in await Vectors(AcvpFile.EdDsaSigVer, curveName).ConfigureAwait(false))
        {
            bool isValid = Verify(curveName, Bytes(test, "q"), Bytes(test, "message"), Bytes(test, "context"), Bytes(test, "signature"));

            Assert.That(isValid, Is.EqualTo(test.GetProperty("testPassed").GetBoolean()), AcvpFile.Text(test, "reason"));
        }
    }

    // RFC 8032 leaves these results open. Without the cofactor in the equation a low-order residue remains and fails.
    [Test]
    public async Task Cctv_Ed25519EdgeCases()
    {
        string[] rejected = ["low_order_residue", "non_canonical_A", "non_canonical_R"];
        using JsonDocument document = JsonDocument.Parse(await _cctv.GetZipEntry("ed25519/ed25519vectors.json").ConfigureAwait(false));
        Assert.That(document.RootElement.GetArrayLength(), Is.Positive);

        foreach (JsonElement test in document.RootElement.EnumerateArray())
        {
            JsonElement names = test.GetProperty("flags");
            string[] flags = names.ValueKind == JsonValueKind.Array ? [.. names.EnumerateArray().Select(flag => flag.GetString()!)] : [];
            byte[] message = Encoding.UTF8.GetBytes(AcvpFile.Text(test, "msg"));

            Assert.That(
                Verify("ED-25519", Bytes(test, "key"), message, [], Bytes(test, "sig")),
                Is.EqualTo(!flags.Intersect(rejected).Any()), $"{test.GetProperty("number")} [{string.Join(", ", flags)}]");
        }
    }

    // The vectors with pre-hash are for Ed25519ph and Ed448ph, which the library does not have.
    private static Task<List<(JsonElement Group, JsonElement Test)>> Vectors(AcvpFile file, string curveName) => file.Read(
        curveName,
        group => group.TryGetProperty("preHash", out JsonElement preHash) && preHash.GetBoolean()
            ? Enumerable.Empty<JsonElement>() : AcvpFile.Tests(group),
        (group, test) => (group, test));

    private static byte[] Bytes(JsonElement element, string name) => AcvpFile.Bytes(element, name);

    private static byte[] PublicKey(string curveName, byte[] privateKey)
    {
        if (curveName == "ED-448")
        {
            using Ed448 ed448 = Ed448.ImportPrivateKey(privateKey);
            return ed448.ExportPublicKey();
        }

        using Ed25519 ed25519 = Ed25519.ImportPrivateKey(privateKey);
        return ed25519.ExportPublicKey();
    }

    private static byte[] Sign(string curveName, byte[] privateKey, byte[] message, byte[] context)
    {
        if (curveName == "ED-448")
        {
            using Ed448 ed448 = Ed448.ImportPrivateKey(privateKey);
            return ed448.SignData(message, context);
        }

        Assert.That(context, Is.Empty);
        using Ed25519 ed25519 = Ed25519.ImportPrivateKey(privateKey);
        return ed25519.SignData(message);
    }

    // A changed key may not be a point, so this uses the core, which does not throw then.
    private static bool Verify(string curveName, byte[] publicKey, byte[] message, byte[] context, byte[] signature) =>
        EdDsaCore.Verify(curveName == "ED-448" ? EdwardsCurve.Ed448 : EdwardsCurve.Ed25519, publicKey, context, message, signature);
}

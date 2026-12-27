// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CryptographicException = System.Security.Cryptography.CryptographicException;

/// <summary>
/// The asymmetric algorithms with the vectors of Project Wycheproof, which are made to find known implementation mistakes.
/// </summary>
/// <remarks>
/// A case marked <c>acceptable</c> must be accepted, unless the test names one of its flags as rejected or undecided.
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class AsymmetricWycheproofTests
{
    private static IEnumerable<TestCaseData> EcdsaP1363Files => WycheproofFile.Cases("ecdsa_").Where(IsP1363);

    private static IEnumerable<TestCaseData> RsaPkcs1SignatureFiles => WycheproofFile.Cases("rsa_signature_");

    private static IEnumerable<TestCaseData> RsaPssFiles => WycheproofFile.Cases("rsa_pss_");

    private static IEnumerable<TestCaseData> RsaPkcs1EncryptionFiles => WycheproofFile.Cases("rsa_pkcs1_");

    private static IEnumerable<TestCaseData> RsaOaepFiles => WycheproofFile.Cases("rsa_oaep_");

    // RFC 7748 section 6 allows to reject a shared secret of zeros.
    [TestCase("x25519")]
    [TestCase("x25519_asn", Explicit = true, Reason = "Slow: the same secrets with encoded keys.", Category = "Slow")]
    public Task X25519(string file) => Check(file, (_, test) => {
        bool isDer = file.EndsWith("_asn", StringComparison.Ordinal);
        byte[] privateKey = Bytes(test, "private");
        byte[] publicKey = Bytes(test, "public");
        using X25519DiffieHellman key = isDer
            ? X25519DiffieHellman.ImportPkcs8PrivateKey(privateKey) : X25519DiffieHellman.ImportPrivateKey(privateKey);
        using X25519DiffieHellman other = isDer
            ? X25519DiffieHellman.ImportSubjectPublicKeyInfo(publicKey) : X25519DiffieHellman.ImportPublicKey(publicKey);
        return IsExpected(key.DeriveRawSecretAgreement(other), test, "shared");
    }, rejected: ["ZeroSharedSecret"]);

    [TestCase("x448")]
    [TestCase("x448_asn", Explicit = true, Reason = "Slow: the same secrets with encoded keys.", Category = "Slow")]
    public Task X448(string file) => Check(file, (_, test) => {
        bool isDer = file.EndsWith("_asn", StringComparison.Ordinal);
        byte[] privateKey = Bytes(test, "private");
        byte[] publicKey = Bytes(test, "public");
        using X448DiffieHellman key = isDer
            ? X448DiffieHellman.ImportPkcs8PrivateKey(privateKey) : X448DiffieHellman.ImportPrivateKey(privateKey);
        using X448DiffieHellman other = isDer
            ? X448DiffieHellman.ImportSubjectPublicKeyInfo(publicKey) : X448DiffieHellman.ImportPublicKey(publicKey);
        return IsExpected(key.DeriveRawSecretAgreement(other), test, "shared");
    }, rejected: ["ZeroSharedSecret"]);

    [Test]
    public Task Ed25519Verification() => Check("ed25519", (group, test) => {
        using Ed25519 key = Ed25519.ImportSubjectPublicKeyInfo(Bytes(group, "publicKeyDer"));
        return key.VerifyData(Bytes(test, "msg"), Bytes(test, "sig"));
    });

    [Test]
    public Task Ed448Verification() => Check("ed448", (group, test) => {
        using Ed448 key = Ed448.ImportSubjectPublicKeyInfo(Bytes(group, "publicKeyDer"));
        return key.VerifyData(Bytes(test, "msg"), Bytes(test, "sig"));
    });

    [TestCaseSource(nameof(EcdsaP1363Files))]
    public Task ECDsaVerification(string file) => Check(file, (group, test) => {
        JsonElement publicKey = group.GetProperty("publicKey");
        using var key = new ECDsaKey();
        key.ImportPublicKey(Integer(publicKey, "wx"), Integer(publicKey, "wy"), Text(publicKey, "curve"));
        return key.VerifyHash(CryptoHelper.HashData(Hash(group, "sha"), Bytes(test, "msg")), Bytes(test, "sig"));
    });

    // The library does not accept a DigestInfo without the NULL parameters.
    [TestCaseSource(nameof(RsaPkcs1SignatureFiles))]
    public Task RsaPkcs1Verification(string file) => Check(file, (group, test) => {
        HashAlgorithmName sha = Hash(group, "sha");
        using RSAKeyParameters key = PublicKey(group);
        return RSAPkcs1.Verify(CryptoHelper.HashData(sha, Bytes(test, "msg")), Bytes(test, "sig"), sha, key);
    }, rejected: ["MissingNull"]);

    [TestCaseSource(nameof(RsaPssFiles))]
    public Task RsaPssVerification(string file) => Check(file, (group, test) => {
        HashAlgorithmName sha = Hash(group, "sha");
        Assert.That(Text(group, "mgfSha"), Is.EqualTo(Text(group, "sha")));
        using RSAKeyParameters key = PublicKey(group);
        return RSAPss.Verify(
            CryptoHelper.HashData(sha, Bytes(test, "msg")), Bytes(test, "sig"), sha, key, group.GetProperty("sLen").GetInt32());
    });

    [TestCaseSource(nameof(RsaPkcs1EncryptionFiles))]
    public Task RsaPkcs1Decryption(string file) => Check(file, (group, test) => {
        using RSAKeyParameters key = PrivateKey(group);
        return IsExpected(RSAPkcs1.Decrypt(Bytes(test, "ct"), key), test, "msg");
    });

    // The library has no parameter for a label.
    [TestCaseSource(nameof(RsaOaepFiles))]
    public Task RsaOaepDecryption(string file) => Check(file, (group, test) => {
        Assert.That(Text(group, "mgfSha"), Is.EqualTo(Text(group, "sha")));
        using RSAKeyParameters key = PrivateKey(group);
        return IsExpected(RSAOaep.Decrypt(Bytes(test, "ct"), key, Hash(group, "sha")), test, "msg");
    }, applies: test => Text(test, "label").Length == 0);

#if NET8_0_OR_GREATER && !LIB_NETSTANDARD
    private static IEnumerable<TestCaseData> EcdsaDerFiles => WycheproofFile.Cases("ecdsa_").Where(data => !IsP1363(data));

    private static IEnumerable<TestCaseData> EcdhFiles => WycheproofFile.Cases("ecdh_");

    // The in-box base class converts the DER signature, and accepts an integer without its leading zero.
    [TestCaseSource(nameof(EcdsaDerFiles))]
    public Task ECDsaVerificationDer(string file) => Check(file, (group, test) => {
        using ECDsa key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Bytes(group, "publicKeyDer"), out _);
        return key.VerifyData(Bytes(test, "msg"), Bytes(test, "sig"), Hash(group, "sha"), DSASignatureFormat.Rfc3279DerSequence);
    }, accepted: ["MissingZero"]);

    // The library reads only uncompressed points and named curves. How strict the DER reader is depends on the .NET version.
    [TestCaseSource(nameof(EcdhFiles))]
    public Task ECDiffieHellmanSecret(string file) => Check(file, (group, test) => {
        string curveName = Text(group, "curve");
        byte[] publicKey = Bytes(test, "public");
        byte[] value = Integer(test, "private");
        byte[] privateKey = new byte[ECDsaKey.ResolveCurve(curveName).FieldSize];
        value.CopyTo(privateKey, privateKey.Length - value.Length);

        using ECDiffieHellman other = ECDiffieHellman.Create();
        other.ImportSubjectPublicKeyInfo(publicKey, out int bytesRead);
        if (bytesRead != publicKey.Length) return false;

        using ECDiffieHellman key = ECDiffieHellman.Create(new ECParameters { Curve = Curve(curveName), D = privateKey });
        return IsExpected(key.DeriveRawSecretAgreement(other.PublicKey), test, "shared");
    }, rejected: ["CompressedPublic", "UnnamedCurve"], undecided: ["InvalidAsn"]);

    private static ECCurve Curve(string name) => ECCurve.CreateFromFriendlyName(name switch {
        "secp256r1" => "nistP256",
        "secp384r1" => "nistP384",
        "secp521r1" => "nistP521",
        _ => name
    });
#endif

    private static bool IsP1363(TestCaseData data) => ((string)data.Arguments[0]!).EndsWith("_p1363", StringComparison.Ordinal);

    private static async Task Check(
        string file,
        Func<JsonElement, JsonElement, bool> isAccepted,
        string[]? rejected = null,
        string[]? accepted = null,
        string[]? undecided = null,
        Func<JsonElement, bool>? applies = null)
    {
        int count = 0;
        foreach ((JsonElement group, JsonElement test) in await WycheproofFile.Read(file).ConfigureAwait(false))
        {
            if (applies?.Invoke(test) == false) continue;

            string[] flags = [.. test.GetProperty("flags").EnumerateArray().Select(flag => flag.GetString()!)];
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

            Assert.That(actual, Is.EqualTo(expected),
                $"{file} {test.GetProperty("tcId")}: {Text(test, "comment")} [{string.Join(", ", flags)}]");

            bool HasAny(string[]? names) => names is not null && flags.Intersect(names).Any();
        }

        Assert.That(count, Is.Positive);
    }

    // A wrong result must not pass as the expected rejection of an invalid case.
    private static bool IsExpected(byte[] actual, JsonElement test, string name)
    {
        Assert.That(actual, Is.EqualTo(Bytes(test, name)), $"{test.GetProperty("tcId")}: {Text(test, "comment")}");
        return true;
    }

    private static RSAKeyParameters PublicKey(JsonElement group)
    {
        JsonElement key = group.GetProperty("publicKey");
        return new RSAKeyParameters(Integer(key, "modulus"), Integer(key, "publicExponent"));
    }

    private static RSAKeyParameters PrivateKey(JsonElement group)
    {
        JsonElement key = group.GetProperty("privateKey");
        return new RSAKeyParameters(
            Integer(key, "modulus"), Integer(key, "publicExponent"), Integer(key, "privateExponent"),
            Integer(key, "prime1"), Integer(key, "prime2"),
            Integer(key, "exponent1"), Integer(key, "exponent2"), Integer(key, "coefficient"));
    }

    private static HashAlgorithmName Hash(JsonElement element, string name)
    {
        string sha = Text(element, name);
        return new HashAlgorithmName(sha.StartsWith("SHA3-", StringComparison.Ordinal) ? sha : sha.Replace("-", string.Empty));
    }

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString()!;

    private static byte[] Bytes(JsonElement element, string name) => TestHelpers.FromHexString(Text(element, name));

    // The files write integers with a sign byte.
    private static byte[] Integer(JsonElement element, string name) => [.. Bytes(element, name).SkipWhile(value => value == 0)];
}

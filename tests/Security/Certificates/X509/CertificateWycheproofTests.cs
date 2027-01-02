// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using static WycheproofFile;
using CryptographicException = System.Security.Cryptography.CryptographicException;

/// <summary>
/// The keys and signatures of certificates with the vectors of Project Wycheproof.
/// </summary>
/// <remarks>
/// A case marked <c>acceptable</c> must be accepted, unless the test names one of its flags as rejected.
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CertificateWycheproofTests
{
    private static IEnumerable<TestCaseData> RsaPkcs1Files => Cases("rsa_signature_");

    private static IEnumerable<TestCaseData> RsaPssFiles => Cases("rsa_pss_").Concat(CasesOf(
        "rsa_pss_2048_sha1_mgf1_20_params",
        "rsa_pss_2048_sha256_mgf1_0_params",
        "rsa_pss_2048_sha256_mgf1_32_params",
        "rsa_pss_3072_sha256_mgf1_32_params",
        "rsa_pss_4096_sha512_mgf1_32_params",
        "rsa_pss_4096_sha512_mgf1_64_params",
        "rsa_pss_misc",
        "rsa_pss_misc_params"));

    private static IEnumerable<TestCaseData> ECDsaFiles =>
        Cases("ecdsa_").Where(data => !((string)data.Arguments[0]!).EndsWith("_p1363", StringComparison.Ordinal));

    private static IEnumerable<TestCaseData> KeyAgreementFiles => CasesOf(
        "ecdh_secp256r1_pem", "ecdh_secp384r1_pem", "ecdh_secp521r1_pem", "x25519_asn", "x25519_pem", "x448_asn", "x448_pem");

    private static IEnumerable<TestCaseData> PrivateKeyFiles => CasesOf(
        "rsa_pkcs1_2048", "rsa_pkcs1_3072", "rsa_pkcs1_4096", "mldsa_44_sign_seed", "mldsa_65_sign_seed", "mldsa_87_sign_seed");

    private static IEnumerable<TestCaseData> RsaSigningFiles => CasesOf(
        "rsa_pkcs1_2048_sig_gen", "rsa_pkcs1_3072_sig_gen", "rsa_pkcs1_4096_sig_gen");

    // The library does not accept a DigestInfo without the NULL parameters.
    [TestCaseSource(nameof(RsaPkcs1Files))]
    public Task RsaPkcs1Signatures(string file) => Check(file, (group, test) => IsValid(group, test, GetRsaPkcs1(group)), rejected: ["MissingNull"]);

    [TestCaseSource(nameof(RsaPssFiles))]
    public Task RsaPssSignatures(string file) => Check(
        file, (group, test) => IsValid(group, test, GetRsaPss(group)), applies: (group, _) => HasOneHash(group));

    [TestCase("rsa_pss_2048_sha512_mgf1sha256_32_params")]
    [TestCase("rsa_pss_misc_params")]
    public async Task RsaPssKeysWithTwoHashesAreRejected(string file)
    {
        List<JsonElement> groups = [.. (await ReadGroups(file).ConfigureAwait(false)).Where(group => !HasOneHash(group))];

        Assert.That(groups, Is.Not.Empty);
        foreach (JsonElement group in groups)
        {
            byte[] publicKey = Bytes(group, "publicKeyDer");
            Assert.That(() => CertificatePublicKey.FromSubjectPublicKeyInfo(publicKey), Throws.InstanceOf<CryptographicException>());
        }
    }

    [TestCaseSource(nameof(ECDsaFiles))]
    public Task ECDsaSignatures(string file) => Check(file, (group, test) => IsValid(group, test, GetECDsa(group)));

    // Certificates sign without a context.
    [TestCase("ed25519")]
    [TestCase("ed448")]
    [TestCase("mldsa_44_verify")]
    [TestCase("mldsa_65_verify")]
    [TestCase("mldsa_87_verify")]
    public Task SignaturesWithoutHash(string file) => Check(
        file,
        (group, test) => IsValid(group, test),
        applies: (_, test) => !test.TryGetProperty("ctx", out JsonElement context) || context.GetString()!.Length == 0);

    // The library reads only uncompressed points on named curves, and DER.
    [TestCaseSource(nameof(KeyAgreementFiles))]
    public Task KeyAgreementKeys(string file) => Check(file, (_, test) => {
        bool isPem = file.EndsWith("_pem", StringComparison.Ordinal);
        CertificatePublicKey publicKey = isPem
            ? CertificatePublicKey.FromPem(Text(test, "public")) : CertificatePublicKey.FromSubjectPublicKeyInfo(Bytes(test, "public"));
        using CertificateKey privateKey = isPem
            ? CertificateKey.ImportFromPem(Text(test, "private")) : CertificateKey.ImportPkcs8PrivateKey(Bytes(test, "private"));
        return publicKey.Algorithm == privateKey.PublicKey.Algorithm && publicKey.Curve == privateKey.PublicKey.Curve;
    }, rejected: ["InvalidPem", "CompressedPoint", "UnnamedCurve"]);

    [TestCaseSource(nameof(PrivateKeyFiles))]
    public async Task PrivateKeysAreExportedUnchanged(string file)
    {
        int count = 0;
        foreach (JsonElement group in await ReadGroups(file).ConfigureAwait(false))
        {
            if (!group.TryGetProperty("privateKeyPkcs8", out _)) continue;

            count++;
            byte[] encoded = Bytes(group, "privateKeyPkcs8");
            JsonElement flags = group.GetProperty("tests")[0].GetProperty("flags");
            if (flags.EnumerateArray().Any(flag => flag.GetString() == "IncorrectPrivateKeyLength"))
            {
                Assert.That(() => CertificateKey.ImportPkcs8PrivateKey(encoded), Throws.InstanceOf<CryptographicException>());
                continue;
            }

            using CertificateKey key = CertificateKey.ImportPkcs8PrivateKey(encoded);
            Assert.That(key.ExportPkcs8PrivateKey(), Is.EqualTo(encoded));

            if (!group.TryGetProperty("privateKeyPem", out JsonElement pem)) continue;

            using CertificateKey fromPem = CertificateKey.ImportFromPem(pem.GetString());
            Assert.That(fromPem.PublicKey, Is.EqualTo(key.PublicKey));
        }

        Assert.That(count, Is.Positive);
    }

    // The keys with a small public exponent have primes of different sizes, which the library does not accept.
    // SHA-1 needs CertificateKey.CreateLegacy, and SHA-224 is only verified.
    [TestCaseSource(nameof(RsaSigningFiles))]
    public Task RsaPkcs1Signing(string file) => Check(file, (group, test) => {
        using CertificateKey key = CertificateKey.ImportPkcs8PrivateKey(Bytes(group, "privateKeyPkcs8"));
        Assert.That(key.PublicKey.SubjectPublicKeyInfo.ToArray(), Is.EqualTo(Bytes(group, "keyDer")));
        return IsExpected(key.SignData(Bytes(test, "msg"), GetRsaPkcs1(group)), test, "sig");
    }, rejected: ["SmallPublicKey", "WeakHash"], applies: (group, _) => Text(group, "sha") != "SHA-224");

    private static bool IsValid(JsonElement group, JsonElement test, CertificateSignatureAlgorithm? algorithm = null)
    {
        CertificatePublicKey key = CertificatePublicKey.FromSubjectPublicKeyInfo(Bytes(group, "publicKeyDer"));
        return key.VerifyData(Bytes(test, "msg"), Bytes(test, "sig"), algorithm ?? CertificateSignatureAlgorithm.GetDefault(key)!);
    }

    private static bool HasOneHash(JsonElement group) => Text(group, "sha") == Text(group, "mgfSha");

    private static CertificateSignatureAlgorithm GetRsaPkcs1(JsonElement group) => Decode(Text(group, "sha") switch {
        "SHA-1" => KnownOids.Sha1WithRsa,
        "SHA-224" => KnownOids.Sha224WithRsa,
        "SHA-256" => KnownOids.Sha256WithRsa,
        "SHA-384" => KnownOids.Sha384WithRsa,
        "SHA-512" => KnownOids.Sha512WithRsa,
        "SHA3-256" => KnownOids.Sha3_256WithRsa,
        "SHA3-384" => KnownOids.Sha3_384WithRsa,
        "SHA3-512" => KnownOids.Sha3_512WithRsa,
        string name => throw new NotSupportedException(name)
    }, X509DerEncoding.Null);

    private static CertificateSignatureAlgorithm GetRsaPss(JsonElement group)
    {
        string hash = Text(group, "sha") switch {
            "SHA-1" => "1.3.14.3.2.26",
            "SHA-224" => "2.16.840.1.101.3.4.2.4",
            "SHA-256" => "2.16.840.1.101.3.4.2.1",
            "SHA-384" => "2.16.840.1.101.3.4.2.2",
            "SHA-512" => "2.16.840.1.101.3.4.2.3",
            string name => throw new NotSupportedException(name)
        };
        return Decode(KnownOids.RsaPss, CertificatePublicKeyTests.EncodePss(hash, hash, group.GetProperty("sLen").GetInt32(), writeNull: true));
    }

    private static CertificateSignatureAlgorithm GetECDsa(JsonElement group) => Decode(Text(group, "sha") switch {
        "SHA-256" => KnownOids.ECDsaWithSha256,
        "SHA-384" => KnownOids.ECDsaWithSha384,
        "SHA-512" => KnownOids.ECDsaWithSha512,
        "SHA3-256" => KnownOids.ECDsaWithSha3_256,
        "SHA3-384" => KnownOids.ECDsaWithSha3_384,
        "SHA3-512" => KnownOids.ECDsaWithSha3_512,
        string name => throw new NotSupportedException(name)
    }, []);

    private static CertificateSignatureAlgorithm Decode(ReadOnlySpan<byte> oid, ReadOnlySpan<byte> parameters) =>
        CertificateSignatureAlgorithm.Decode(X509DerEncoding.EncodeAlgorithmIdentifier(oid, parameters));
}

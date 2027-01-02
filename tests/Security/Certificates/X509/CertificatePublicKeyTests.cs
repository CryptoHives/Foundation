// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Certificates.X509;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;
using RSA = System.Security.Cryptography.RSA;
using RSASignaturePadding = System.Security.Cryptography.RSASignaturePadding;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CertificatePublicKeyTests
{
    private const string OidP256 = "1.2.840.10045.3.1.7";
    private const string OidSha256 = "2.16.840.1.101.3.4.2.1";
    private const string OidSha384 = "2.16.840.1.101.3.4.2.2";

    private static readonly byte[] _null = [5, 0];
    private static readonly byte[] _p256 = [4, .. WeierstrassCurve.P256.Gx, .. WeierstrassCurve.P256.Gy];
    private static readonly byte[] _rsa = EncodeRsaKey([0x81, .. new byte[126], 1], [1, 0, 1]);

    private static IEnumerable<TestCaseData> ValidKeys()
    {
        yield return new TestCaseData(Encode(KnownOids.RsaEncryption, _null, _rsa), CertificateKeyAlgorithm.Rsa, true);
        yield return new TestCaseData(Encode(KnownOids.RsaPss, [], _rsa), CertificateKeyAlgorithm.RsaPss, true);
        yield return new TestCaseData(Encode(KnownOids.RsaPss, EncodePss(OidSha256, OidSha256, 32, true), _rsa), CertificateKeyAlgorithm.RsaPss, true);
        yield return new TestCaseData(Encode(KnownOids.ECPublicKey, EncodeOid(OidP256), _p256), CertificateKeyAlgorithm.ECDsa, true);
        yield return new TestCaseData(Encode(KnownOids.Ed25519, [], new byte[32]), CertificateKeyAlgorithm.Ed25519, true);
        yield return new TestCaseData(Encode(KnownOids.Ed448, [], new byte[57]), CertificateKeyAlgorithm.Ed448, true);
        yield return new TestCaseData(Encode(KnownOids.X25519, [], new byte[32]), CertificateKeyAlgorithm.X25519, false);
        yield return new TestCaseData(Encode(KnownOids.X448, [], new byte[56]), CertificateKeyAlgorithm.X448, false);
    }

    [TestCaseSource(nameof(ValidKeys))]
    public void ValidKeysAreRead(byte[] encoded, CertificateKeyAlgorithm algorithm, bool canVerify)
    {
        CertificatePublicKey key = CertificatePublicKey.FromSubjectPublicKeyInfo(encoded);
        string pem = PemHelper.Encode(encoded, "PUBLIC KEY");

        Assert.That(key.Algorithm, Is.EqualTo(algorithm));
        Assert.That(key.CanVerify, Is.EqualTo(canVerify));
        Assert.That(key.SubjectPublicKeyInfo.ToArray(), Is.EqualTo(encoded));
        Assert.That(CertificatePublicKey.FromPem(pem.AsSpan()), Is.EqualTo(key));
    }

    [Test]
    public void Ed25519KeysMatchRfc8410()
    {
        // RFC 8410 sections 10.1 and 10.3
        const string pem =
            "-----BEGIN PUBLIC KEY-----\n" +
            "MCowBQYDK2VwAyEAGb9ECWmEzf6FQbrBZ9w7lshQhqowtrbLDFw4rXAxZuE=\n" +
            "-----END PUBLIC KEY-----";
        byte[] seed = Org.BouncyCastle.Utilities.Encoders.Hex.Decode("D4EE72DBF913584AD5B6D8F1F769F8AD3AFE7C28CBF1D4FBE097A88F44755842");
        using CertificateKey key = CertificateKey.CreateEd25519(seed);

        Assert.That(key.PublicKey, Is.EqualTo(CertificatePublicKey.FromPem(pem)));
    }

    private static IEnumerable<TestCaseData> InvalidKeys()
    {
        byte[] offCurve = (byte[])_p256.Clone();
        offCurve[^1] ^= 1;
        byte[] nullCurve = Encode(KnownOids.ECPublicKey, _null, _p256);

        yield return Case("RSA without parameters", Encode(KnownOids.RsaEncryption, [], _rsa));
        yield return Case("RSA with even modulus", Encode(KnownOids.RsaEncryption, _null, EncodeRsaKey([0x81, .. new byte[127]], [1, 0, 1])));
        yield return Case("RSA with exponent 1", Encode(KnownOids.RsaEncryption, _null, EncodeRsaKey([0x81, .. new byte[126], 1], [1])));
        yield return Case("RSA for PSS with NULL", Encode(KnownOids.RsaPss, _null, _rsa));
        yield return Case("RSA for PSS with two hashes", Encode(KnownOids.RsaPss, EncodePss(OidSha256, OidSha384, 32, false), _rsa));
        yield return Case("EC without curve", Encode(KnownOids.ECPublicKey, [], _p256));
        yield return Case("EC with implicit curve", nullCurve);
        yield return Case("EC point off the curve", Encode(KnownOids.ECPublicKey, EncodeOid(OidP256), offCurve));
        yield return Case("EC point of the wrong length", Encode(KnownOids.ECPublicKey, EncodeOid(OidP256), [.. _p256, 0]));
        yield return Case("Ed25519 with parameters", Encode(KnownOids.Ed25519, _null, new byte[32]));
        yield return Case("Ed25519 of the wrong length", Encode(KnownOids.Ed25519, [], new byte[33]));
        yield return Case("ML-KEM out of range", Encode(
            ObjectIdentifier.FromString("2.16.840.1.101.3.4.4.1").Content, [], Enumerable.Repeat((byte)0xFF, 800).ToArray()));
        yield return Case("trailing data", [.. Encode(KnownOids.Ed25519, [], new byte[32]), 5, 0]);

        static TestCaseData Case(string name, byte[] encoded) => new TestCaseData(encoded).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(InvalidKeys))]
    public void InvalidKeysAreRejected(byte[] encoded) =>
        Assert.Throws<CryptographicException>(() => CertificatePublicKey.FromSubjectPublicKeyInfo(encoded));

    [Test]
    public void UnsupportedKeysAreReported()
    {
        byte[] compressed = [3, .. WeierstrassCurve.P256.Gx];

        AssertNotSupported(Encode(ObjectIdentifier.FromString("1.3.6.1.4.1.99999.1").Content, [], new byte[32]));
        AssertNotSupported(Encode(KnownOids.ECPublicKey, EncodeOid("1.3.132.0.1"), _p256));
        AssertNotSupported(Encode(KnownOids.ECPublicKey, EncodeOid(OidP256), compressed));
        AssertNotSupported(Encode(KnownOids.RsaEncryption, _null, EncodeRsaKey([0x81, .. new byte[2048], 1], [1, 0, 1])));
        AssertNotSupported(Encode(KnownOids.RsaEncryption, _null, EncodeRsaKey([0x0F], [3])));

        static void AssertNotSupported(byte[] encoded) =>
            Assert.Throws<NotSupportedException>(() => CertificatePublicKey.FromSubjectPublicKeyInfo(encoded));
    }

    [Test]
    public void MalformedInputThrowsDocumentedExceptions()
    {
        foreach (byte[] encoded in ValidKeys().Select(c => (byte[])c.Arguments[0]!))
        {
            ParserTests.AssertMalformedInputIsHandled(encoded, der => {
                try
                {
                    CertificatePublicKey key = CertificatePublicKey.FromSubjectPublicKeyInfo(der);
                    foreach (CertificateSignatureAlgorithm algorithm in new[] {
                        CertificateSignatureAlgorithm.RsaPkcs1Sha256, CertificateSignatureAlgorithm.RsaPssSha256,
                        CertificateSignatureAlgorithm.ECDsaSha256, CertificateSignatureAlgorithm.Ed25519, CertificateSignatureAlgorithm.Ed448 })
                    {
                        if (key.CanVerify && der.Length < 100) key.VerifyData(der, new byte[64], algorithm);
                    }
                }
                catch (NotSupportedException)
                {
                }
            });
        }
    }

    [Test]
    public void AlgorithmEncodingsMatchTheRfcs()
    {
        Assert.That(
            CertificateSignatureAlgorithm.RsaPkcs1Sha256.EncodedAlgorithmIdentifier.ToArray(),
            Is.EqualTo(EncodeAlgorithm("1.2.840.113549.1.1.11", _null)));
        Assert.That(
            CertificateSignatureAlgorithm.ECDsaSha384.EncodedAlgorithmIdentifier.ToArray(),
            Is.EqualTo(EncodeAlgorithm("1.2.840.10045.4.3.3", [])));
        Assert.That(
            CertificateSignatureAlgorithm.RsaPkcs1Sha3_256.EncodedAlgorithmIdentifier.ToArray(),
            Is.EqualTo(EncodeAlgorithm("2.16.840.1.101.3.4.3.14", _null)));
        Assert.That(
            CertificateSignatureAlgorithm.ECDsaSha3_512.EncodedAlgorithmIdentifier.ToArray(),
            Is.EqualTo(EncodeAlgorithm("2.16.840.1.101.3.4.3.12", [])));
        Assert.That(
            CertificateSignatureAlgorithm.RsaPssSha3_384.EncodedAlgorithmIdentifier.ToArray(),
            Is.EqualTo(EncodeAlgorithm("1.2.840.113549.1.1.10", EncodePss("2.16.840.1.101.3.4.2.9", "2.16.840.1.101.3.4.2.9", 48, false))));
        Assert.That(
            CertificateSignatureAlgorithm.Ed25519.EncodedAlgorithmIdentifier.ToArray(), Is.EqualTo(EncodeAlgorithm("1.3.101.112", [])));
        Assert.That(
            CertificateSignatureAlgorithm.RsaPssSha256.EncodedAlgorithmIdentifier.ToArray(),
            Is.EqualTo(EncodeAlgorithm("1.2.840.113549.1.1.10", EncodePss("2.16.840.1.101.3.4.2.1", "2.16.840.1.101.3.4.2.1", 32, false))));
    }

    [Test]
    public void PssParametersAreRead()
    {
        CertificateSignatureAlgorithm defaults = Decode([0x30, 0]);
        Assert.That(defaults.HashAlgorithm, Is.EqualTo(HashAlgorithmName.SHA1));
        Assert.That(defaults.SaltLength, Is.EqualTo(20));
        Assert.That(defaults.RsaPadding, Is.EqualTo(RSASignaturePadding.Pss));

        CertificateSignatureAlgorithm absentNull = Decode(EncodePss("2.16.840.1.101.3.4.2.2", "2.16.840.1.101.3.4.2.2", 10, false, trailer: 1));
        Assert.That(absentNull.HashAlgorithm, Is.EqualTo(HashAlgorithmName.SHA384));
        Assert.That(absentNull.SaltLength, Is.EqualTo(10));

        AssertRejected([]);
        AssertRejected(_null);
        AssertRejected(EncodePss("2.16.840.1.101.3.4.2.2", "2.16.840.1.101.3.4.2.1", 48, true));
        AssertRejected(EncodePss("2.16.840.1.101.3.4.2.1", "2.16.840.1.101.3.4.2.1", 32, true, trailer: 2));
        AssertRejected(EncodePss("2.16.840.1.101.3.4.2.1", "2.16.840.1.101.3.4.2.1", -1, true));
        AssertRejected(EncodePss("2.16.840.1.101.3.4.2.1", "2.16.840.1.101.3.4.2.1", int.MaxValue, true));

        AssertRejected(EncodePss("1.2.3", "1.2.3", 32, true));

        static void AssertRejected(byte[] parameters) => Assert.Throws<CryptographicException>(() => Decode(parameters));
        static CertificateSignatureAlgorithm Decode(byte[] parameters) =>
            CertificateSignatureAlgorithm.Decode(EncodeAlgorithm("1.2.840.113549.1.1.10", parameters));
    }

    [TestCase(OidSha256, 31, false)]
    [TestCase(OidSha256, 32, true)]
    [TestCase(OidSha256, 40, true)]
    [TestCase(OidSha384, 48, false)]
    public void PssKeyLimitsHashAndSalt(string hash, int saltLength, bool isAllowed)
    {
        using RSA rsa = TestKey.ImportRsa("RSA");
        using CertificateKey key = CertificateKey.Create(rsa);
        using CertificateKey limited = CertificateKey.CreateRsaPss(rsa, CertificateSignatureAlgorithm.RsaPssSha256);
        using CertificateKey pss = CertificateKey.CreateRsaPss(rsa);
        byte[] data = [1, 2, 3];
        var signer = new PssSigner(
            new RsaEngine(), hash == OidSha256 ? new Sha256Digest() : new Sha384Digest(), saltLength);
        signer.Init(true, PrivateKeyFactory.CreateKey(key.ExportPkcs8PrivateKey()));
        signer.BlockUpdate(data, 0, data.Length);
        byte[] signature = signer.GenerateSignature();
        CertificateSignatureAlgorithm algorithm = CertificateSignatureAlgorithm.Decode(
            EncodeAlgorithm("1.2.840.113549.1.1.10", EncodePss(hash, hash, saltLength, false)));

        Assert.That(key.PublicKey.VerifyData(data, signature, algorithm), Is.True);
        Assert.That(pss.PublicKey.VerifyData(data, signature, algorithm), Is.True);
        Assert.That(limited.PublicKey.VerifyData(data, signature, algorithm), Is.EqualTo(isAllowed));
    }

    [Test]
    public void PssKeyRejectsPkcs1Signatures()
    {
        using var rsa = new TestKey("RSA");
        using var pss = new TestKey("RSA-PSS");
        byte[] data = [1];
        byte[] signature = rsa.Key.SignData(data, CertificateSignatureAlgorithm.RsaPkcs1Sha256);

        Assert.That(rsa.Key.PublicKey.VerifyData(data, signature, CertificateSignatureAlgorithm.RsaPkcs1Sha256), Is.True);
        Assert.That(pss.Key.PublicKey.VerifyData(data, signature, CertificateSignatureAlgorithm.RsaPkcs1Sha256), Is.False);
    }

    [Test]
    public void AlgorithmParametersAreChecked()
    {
        Assert.That(
            CertificateSignatureAlgorithm.Decode(EncodeAlgorithm("1.2.840.113549.1.1.11", [])).HashAlgorithm,
            Is.EqualTo(HashAlgorithmName.SHA256));
        Assert.That(CertificateSignatureAlgorithm.Decode(EncodeAlgorithm("1.2.3", _null)).HashAlgorithm, Is.Null);

        foreach (string oid in new[] { "1.2.840.10045.4.3.1", "1.2.840.10045.4.3.2", "2.16.840.1.101.3.4.3.10", "1.3.101.112", "2.16.840.1.101.3.4.3.17", "2.16.840.1.101.3.4.3.20" })
            Assert.Throws<CryptographicException>(() => CertificateSignatureAlgorithm.Decode(EncodeAlgorithm(oid, _null)), oid);

        Assert.Throws<CryptographicException>(
            () => CertificateSignatureAlgorithm.Decode(EncodeAlgorithm("1.2.840.113549.1.1.11", [0x30, 0])));
    }

    [Test]
    public void AlgorithmsAreCompared()
    {
        CertificateSignatureAlgorithm algorithm = CertificateSignatureAlgorithm.RsaPkcs1Sha256;
        CertificateSignatureAlgorithm same = CertificateSignatureAlgorithm.Decode(algorithm.EncodedAlgorithmIdentifier.Span);

        Assert.That(same.Equals((object)algorithm), Is.True);
        Assert.That(same.GetHashCode(), Is.EqualTo(algorithm.GetHashCode()));
        Assert.That(same.Equals(CertificateSignatureAlgorithm.RsaPkcs1Sha384), Is.False);
        Assert.That(same.ToString(), Is.EqualTo("1.2.840.113549.1.1.11"));
        Assert.That(same.RsaPadding, Is.EqualTo(RSASignaturePadding.Pkcs1));
        Assert.That(CertificateSignatureAlgorithm.ECDsaSha256.RsaPadding, Is.Null);
        Assert.That(same.Equals(null), Is.False);
        Assert.Throws<ArgumentNullException>(() => CertificateSignatureAlgorithm.ForMLDsa(null!));
        Assert.Throws<ArgumentNullException>(() => CertificateSignatureAlgorithm.ForSlhDsa(null!));
    }

    [Test]
    public void UnusableAlgorithmVerifiesNothing()
    {
        using CertificateKey key = CertificateKey.CreateEd25519(new byte[32]);
        using CertificateKey same = CertificateKey.CreateEd25519(new byte[32]);
        byte[] data = [1];

        Assert.That(CertificateSignatureAlgorithm.TryDecode(new byte[] { 0x30, 1 }), Is.Null);
        Assert.That(
            key.PublicKey.VerifyData(data, key.SignData(data), CertificateSignatureAlgorithm.Decode(EncodeAlgorithm("1.2.3", []))), Is.False);
        Assert.That(key.PublicKey.Equals((object)same.PublicKey), Is.True);
        Assert.That(key.PublicKey.Equals(null), Is.False);
    }

    private static byte[] Encode(ReadOnlySpan<byte> oid, byte[] parameters, byte[] keyBits)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.PushSequence();
        writer.WriteEncodedValue(X509DerEncoding.EncodeAlgorithmIdentifier(oid, parameters));
        writer.WriteBitString(keyBits);
        writer.PopSequence();
        return writer.Encode();
    }

    private static byte[] EncodeRsaKey(byte[] modulus, byte[] exponent)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.PushSequence();
        writer.WriteIntegerUnsigned(modulus);
        writer.WriteIntegerUnsigned(exponent);
        writer.PopSequence();
        return writer.Encode();
    }

    private static byte[] EncodeOid(string oid)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.WriteObjectIdentifier(oid);
        return writer.Encode();
    }

    private static byte[] EncodeAlgorithm(string oid, byte[] parameters)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.PushSequence();
        writer.WriteObjectIdentifier(oid);
        if (parameters.Length > 0) writer.WriteEncodedValue(parameters);
        writer.PopSequence();
        return writer.Encode();
    }

    internal static byte[] EncodePss(string hash, string maskHash, int saltLength, bool writeNull, int? trailer = null)
    {
        byte[] parameters = writeNull ? _null : [];
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.PushSequence();
        WriteField(0, w => w.WriteEncodedValue(EncodeAlgorithm(hash, parameters)));
        WriteField(1, w => w.WriteEncodedValue(EncodeAlgorithm("1.2.840.113549.1.1.8", EncodeAlgorithm(maskHash, parameters))));
        WriteField(2, w => w.WriteInteger(saltLength));
        if (trailer is not null) WriteField(3, w => w.WriteInteger(trailer.Value));
        writer.PopSequence();
        return writer.Encode();

        void WriteField(int number, Action<AsnWriter> write)
        {
            var tag = new Asn1Tag(TagClass.ContextSpecific, number, isConstructed: true);
            writer.PushSequence(tag);
            write(writer);
            writer.PopSequence(tag);
        }
    }
}

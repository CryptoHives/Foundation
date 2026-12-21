// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.KeyFormats;

using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using NUnit.Framework;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using OS = System.Security.Cryptography;

/// <summary>
/// Tests algorithm parameters in SubjectPublicKeyInfo and PKCS#8 with RSA and EC keys from BouncyCastle.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class AlgorithmParametersTests
{
    private const string RsaOid = "1.2.840.113549.1.1.1";
    private const string EcOid = "1.2.840.10045.2.1";

    private static readonly PbeOptions Pbe = new(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 2048);

    /// <summary>Gets keys with their algorithm OID and encoded parameters.</summary>
    public static IEnumerable<TestCaseData> Keys()
    {
        var rsa = new RsaKeyPairGenerator();
        rsa.Init(new RsaKeyGenerationParameters(BigInteger.ValueOf(65537), new SecureRandom(), 2048, 64));
        yield return new TestCaseData(rsa.GenerateKeyPair(), RsaOid, new byte[] { 5, 0 }).SetArgDisplayNames("RSA");

        var ec = new ECKeyPairGenerator();
        ec.Init(new ECKeyGenerationParameters(X9ObjectIdentifiers.Prime256v1, new SecureRandom()));
        yield return new TestCaseData(ec.GenerateKeyPair(), EcOid, EncodeOid("1.2.840.10045.3.1.7")).SetArgDisplayNames("P-256");

        ec.Init(new ECKeyGenerationParameters(SecObjectIdentifiers.SecP521r1, new SecureRandom()));
        yield return new TestCaseData(ec.GenerateKeyPair(), EcOid, EncodeOid("1.3.132.0.35")).SetArgDisplayNames("P-521");
    }

    [TestCaseSource(nameof(Keys))]
    public void SpkiMatchesBouncyCastle(AsymmetricCipherKeyPair pair, string oid, byte[] parameters)
    {
        byte[] expected = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(pair.Public).GetDerEncoded();

        byte[] publicKey = Spki.Read(expected, out string readOid, out byte[] readParameters);

        Assert.That(readOid, Is.EqualTo(oid));
        Assert.That(readParameters, Is.EqualTo(parameters));
        Assert.That(Spki.Write(oid, publicKey, parameters), Is.EqualTo(expected));
        Assert.Throws<OS.CryptographicException>(() => Spki.Read(expected, out _));
    }

    [TestCaseSource(nameof(Keys))]
    public void Pkcs8MatchesBouncyCastle(AsymmetricCipherKeyPair pair, string oid, byte[] parameters)
    {
        byte[] expected = PrivateKeyInfoFactory.CreatePrivateKeyInfo(pair.Private).GetDerEncoded();

        byte[] privateKey = Pkcs8.Read(expected, out string readOid, out byte[] readParameters).ToArray();

        Assert.That(readOid, Is.EqualTo(oid));
        Assert.That(readParameters, Is.EqualTo(parameters));
        Assert.That(Pkcs8.Write(oid, privateKey, parameters), Is.EqualTo(expected));
        Assert.Throws<OS.CryptographicException>(() => Pkcs8.Read(expected, out _));
    }

    [TestCaseSource(nameof(Keys))]
    public void BouncyCastleDecryptsEncryptedPkcs8(AsymmetricCipherKeyPair pair, string oid, byte[] parameters)
    {
        byte[] pkcs8 = PrivateKeyInfoFactory.CreatePrivateKeyInfo(pair.Private).GetDerEncoded();
        char[] password = ['p', 'w'];

        byte[] encrypted = EncryptedPkcs8.Write(pkcs8, PbePassword.FromChars(password), Pbe);

        var info = EncryptedPrivateKeyInfo.GetInstance(encrypted);
        Assert.That(PrivateKeyInfoFactory.CreatePrivateKeyInfo(password, info).GetDerEncoded(), Is.EqualTo(pkcs8));

        byte[] decrypted = EncryptedPkcs8.Read(encrypted, PbePassword.FromChars(password));
        Pkcs8.Read(decrypted, out string readOid, out byte[] readParameters);
        Assert.That(readOid, Is.EqualTo(oid));
        Assert.That(readParameters, Is.EqualTo(parameters));
    }

    [Test]
    public void AbsentParametersReadAsEmpty()
    {
        byte[] key = [1, 2, 3];

        Assert.That(Spki.Read(Spki.Write("1.3.101.112", key), out _, out byte[] parameters), Is.EqualTo(key));
        Assert.That(parameters, Is.Empty);
        Assert.That(Pkcs8.Read(Pkcs8.Write("1.3.101.112", key), out _, out parameters).ToArray(), Is.EqualTo(key));
        Assert.That(parameters, Is.Empty);
    }

    [Test]
    public void SecondParameterIsRejected()
    {
        byte[] spki = Encode(isPrivate: false);
        byte[] pkcs8 = Encode(isPrivate: true);

        Assert.Throws<OS.CryptographicException>(() => Spki.Read(spki, out _, out _));
        Assert.Throws<OS.CryptographicException>(() => Pkcs8.Read(pkcs8, out _, out _));

        static byte[] Encode(bool isPrivate)
        {
            var writer = new AsnWriter(AsnEncodingRules.DER);
            using (writer.PushSequence())
            {
                if (isPrivate) writer.WriteInteger(0);
                using (writer.PushSequence())
                {
                    writer.WriteObjectIdentifier(RsaOid);
                    writer.WriteNull();
                    writer.WriteNull();
                }

                if (isPrivate) writer.WriteOctetString([1]);
                else writer.WriteBitString([1]);
            }

            return writer.Encode();
        }
    }

    [Test]
    public void WritingMalformedParametersThrows()
    {
        Assert.Throws<ArgumentException>(() => Spki.Write(RsaOid, [1], [5]));
        Assert.Throws<ArgumentException>(() => Pkcs8.Write(RsaOid, [1], [5, 0, 5, 0]));
    }

    private static byte[] EncodeOid(string oid)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.WriteObjectIdentifier(oid);
        return writer.Encode();
    }
}

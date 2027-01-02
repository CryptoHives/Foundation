// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using NUnit.Framework;
using System;
using System.Formats.Asn1;
using System.Linq;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ObjectIdentifierTests
{
    [Test]
    public void KnownOidsMatchDottedForms()
    {
        Assert.Multiple(() => {
            AssertMatches("2.5.4.3", KnownOids.CommonName);
            AssertMatches("2.5.4.5", KnownOids.SerialNumber);
            AssertMatches("2.5.4.6", KnownOids.Country);
            AssertMatches("2.5.4.7", KnownOids.Locality);
            AssertMatches("2.5.4.8", KnownOids.StateOrProvince);
            AssertMatches("2.5.4.9", KnownOids.Street);
            AssertMatches("2.5.4.10", KnownOids.Organization);
            AssertMatches("2.5.4.11", KnownOids.OrganizationalUnit);
            AssertMatches("0.9.2342.19200300.100.1.1", KnownOids.UserId);
            AssertMatches("0.9.2342.19200300.100.1.25", KnownOids.DomainComponent);
            AssertMatches("1.2.840.113549.1.9.1", KnownOids.EmailAddress);
            AssertMatches("2.5.4.4", KnownOids.Surname);
            AssertMatches("2.5.4.15", KnownOids.BusinessCategory);
            AssertMatches("2.5.4.42", KnownOids.GivenName);
            AssertMatches("2.5.4.65", KnownOids.Pseudonym);
            AssertMatches("2.5.4.97", KnownOids.OrganizationIdentifier);
            AssertMatches("1.3.6.1.4.1.311.60.2.1.1", KnownOids.JurisdictionLocality);
            AssertMatches("1.3.6.1.4.1.311.60.2.1.2", KnownOids.JurisdictionStateOrProvince);
            AssertMatches("1.3.6.1.4.1.311.60.2.1.3", KnownOids.JurisdictionCountry);
            AssertMatches("1.3.6.1.4.1.311.20.2.3", KnownOids.UserPrincipalName);
            AssertMatches("2.5.29.21", KnownOids.CrlReason);
            AssertMatches("1.2.840.113549.1.1.1", KnownOids.RsaEncryption);
            AssertMatches("1.2.840.10045.2.1", KnownOids.ECPublicKey);
            AssertMatches("1.3.101.110", KnownOids.X25519);
            AssertMatches("1.3.101.111", KnownOids.X448);
            AssertMatches("1.3.101.112", KnownOids.Ed25519);
            AssertMatches("1.3.101.113", KnownOids.Ed448);
            AssertMatches("1.2.840.10045.3.1.7", KnownOids.P256);
            AssertMatches("1.3.132.0.34", KnownOids.P384);
            AssertMatches("1.3.132.0.35", KnownOids.P521);
            AssertMatches("1.3.132.0.10", KnownOids.Secp256k1);
            AssertMatches("1.3.36.3.3.2.8.1.1.7", KnownOids.BrainpoolP256r1);
            AssertMatches("1.3.36.3.3.2.8.1.1.11", KnownOids.BrainpoolP384r1);
            AssertMatches("1.3.36.3.3.2.8.1.1.13", KnownOids.BrainpoolP512r1);
            AssertMatches("1.2.840.113549.1.1.5", KnownOids.Sha1WithRsa);
            AssertMatches("1.2.840.113549.1.1.14", KnownOids.Sha224WithRsa);
            AssertMatches("1.2.840.113549.1.1.11", KnownOids.Sha256WithRsa);
            AssertMatches("1.2.840.113549.1.1.12", KnownOids.Sha384WithRsa);
            AssertMatches("1.2.840.113549.1.1.13", KnownOids.Sha512WithRsa);
            AssertMatches("2.16.840.1.101.3.4.3.14", KnownOids.Sha3_256WithRsa);
            AssertMatches("2.16.840.1.101.3.4.3.15", KnownOids.Sha3_384WithRsa);
            AssertMatches("2.16.840.1.101.3.4.3.16", KnownOids.Sha3_512WithRsa);
            AssertMatches("1.2.840.113549.1.1.10", KnownOids.RsaPss);
            AssertMatches("1.2.840.113549.1.1.8", KnownOids.Mgf1);
            AssertMatches("1.2.840.10045.4.1", KnownOids.ECDsaWithSha1);
            AssertMatches("1.2.840.10045.4.3.1", KnownOids.ECDsaWithSha224);
            AssertMatches("1.2.840.10045.4.3.2", KnownOids.ECDsaWithSha256);
            AssertMatches("1.2.840.10045.4.3.3", KnownOids.ECDsaWithSha384);
            AssertMatches("1.2.840.10045.4.3.4", KnownOids.ECDsaWithSha512);
            AssertMatches("2.16.840.1.101.3.4.3.10", KnownOids.ECDsaWithSha3_256);
            AssertMatches("2.16.840.1.101.3.4.3.11", KnownOids.ECDsaWithSha3_384);
            AssertMatches("2.16.840.1.101.3.4.3.12", KnownOids.ECDsaWithSha3_512);
            AssertMatches("1.3.14.3.2.26", KnownOids.Sha1);
            AssertMatches("2.16.840.1.101.3.4.2.4", KnownOids.Sha224);
            AssertMatches("2.16.840.1.101.3.4.2.1", KnownOids.Sha256);
            AssertMatches("2.16.840.1.101.3.4.2.2", KnownOids.Sha384);
            AssertMatches("2.16.840.1.101.3.4.2.3", KnownOids.Sha512);
            AssertMatches("2.16.840.1.101.3.4.2.8", KnownOids.Sha3_256);
            AssertMatches("2.16.840.1.101.3.4.2.9", KnownOids.Sha3_384);
            AssertMatches("2.16.840.1.101.3.4.2.10", KnownOids.Sha3_512);
        });

        static void AssertMatches(string oid, ReadOnlySpan<byte> content) =>
            Assert.That(content.ToArray(), Is.EqualTo(ObjectIdentifier.FromString(oid).Content.ToArray()), oid);
    }

    [Test]
    public void PqcOidsMatchKeyFormats()
    {
        foreach (string oid in typeof(PqcKeyOids).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!))
        {
            ReadOnlySpan<byte> content = ObjectIdentifier.FromString(oid).Content;
            string?[] found = [PqcOids.GetMLKem(content)?.Name, PqcOids.GetMLDsa(content)?.Name, PqcOids.GetSlhDsa(content)?.Name];
            string?[] expected = [PqcKeyOids.MLKemNameFor(oid), PqcKeyOids.MLDsaNameFor(oid), PqcKeyOids.SlhDsaNameFor(oid)];

            Assert.That(found, Is.EqualTo(expected), oid);
            Assert.That(found.Count(n => n is not null), Is.EqualTo(1), oid);
        }
    }

    [TestCase("2.5.4.3")]
    [TestCase("2.999")]
    [TestCase("2.25.329800735698586629295641978511506172918")]
    public void RoundTrips(string oid)
    {
        ObjectIdentifier parsed = ObjectIdentifier.FromString(oid);
        var writer = new AsnWriter(AsnEncodingRules.DER);
        parsed.WriteTo(writer);

        Assert.That(parsed.ToString(), Is.EqualTo(oid));
        Assert.That(AsnDecoder.ReadObjectIdentifier(writer.Encode(), AsnEncodingRules.DER, out _), Is.EqualTo(oid));
    }

    [TestCase(new byte[] { 6, 0 })]
    [TestCase(new byte[] { 6, 1, 0x80 })]
    [TestCase(new byte[] { 6, 2, 0x55, 0x84 })]
    [TestCase(new byte[] { 6, 3, 0x55, 0x80, 0x01 })]
    [TestCase(new byte[] { 6, 3, 0x55, 0x04 })]
    [TestCase(new byte[] { 5, 0 })]
    public void MalformedIsRejected(byte[] encoded) =>
        Assert.Throws<AsnContentException>(() => ObjectIdentifier.Read(new AsnReader(encoded, AsnEncodingRules.DER)));

    [Test]
    public void AcceptedEncodingsConvertToStrings()
    {
        for (int length = 1; length < 300; length++)
        {
            byte[] encoded = EncodeSingleArc(length);
            ObjectIdentifier parsed;
            try
            {
                parsed = ObjectIdentifier.Read(new AsnReader(encoded, AsnEncodingRules.DER));
            }
            catch (AsnContentException)
            {
                Assert.That(length, Is.GreaterThan(16));
                continue;
            }

            Assert.That(parsed.ToString(), Is.Not.Empty);
        }

        static byte[] EncodeSingleArc(int length)
        {
            byte[] content = new byte[length];
            for (int i = 0; i < length - 1; i++) content[i] = 0xFF;
            content[length - 1] = 0x7F;

            // An OCTET STRING has the same length encoding.
            var writer = new AsnWriter(AsnEncodingRules.DER);
            writer.WriteOctetString(content);
            byte[] encoded = writer.Encode();
            encoded[0] = 6;
            return encoded;
        }
    }
}

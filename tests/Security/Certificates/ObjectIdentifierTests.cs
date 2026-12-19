// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric;

using CryptoHives.Foundation.Security.Certificates;
using NUnit.Framework;
using System;
using System.Formats.Asn1;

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
            AssertMatches("1.3.6.1.4.1.311.20.2.3", KnownOids.UserPrincipalName);
            AssertMatches("2.5.29.21", KnownOids.CrlReason);
        });

        static void AssertMatches(string oid, ReadOnlySpan<byte> content) =>
            Assert.That(content.ToArray(), Is.EqualTo(ObjectIdentifier.FromString(oid).Content.ToArray()), oid);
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

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using Org.BouncyCastle.Asn1;
using System;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using BC = Org.BouncyCastle.Asn1.X509;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class X509GeneralNameTests
{
    /// <summary>Gets our names with the same name from BouncyCastle.</summary>
    public static IEnumerable<TestCaseData> Names()
    {
        yield return Case(X509GeneralName.FromEmail("a@example.com"), new BC.GeneralName(BC.GeneralName.Rfc822Name, "a@example.com"));
        yield return Case(X509GeneralName.FromDnsName("*.example.com"), new BC.GeneralName(BC.GeneralName.DnsName, "*.example.com"));
        yield return Case(X509GeneralName.FromUri("https://example.com/a"), new BC.GeneralName(BC.GeneralName.UniformResourceIdentifier, "https://example.com/a"));
        yield return Case(X509GeneralName.FromIPAddress(IPAddress.Parse("192.0.2.1")), new BC.GeneralName(BC.GeneralName.IPAddress, "192.0.2.1"));
        yield return Case(X509GeneralName.FromIPAddress(IPAddress.Parse("2001:db8::1")), new BC.GeneralName(BC.GeneralName.IPAddress, "2001:db8::1"));
        yield return Case(X509GeneralName.FromRegisteredId("1.2.3.4"), new BC.GeneralName(BC.GeneralName.RegisteredID, "1.2.3.4"));
        yield return Case(
            X509GeneralName.FromDirectoryName(X509Name.FromString("CN=a,O=b")),
            new BC.GeneralName(BC.X509Name.GetInstance(Asn1Object.FromByteArray(X509Name.FromString("CN=a,O=b").Encoded.ToArray()))));
        yield return Case(
            X509GeneralName.FromUserPrincipalName("user@example.com"),
            new BC.GeneralName(BC.GeneralName.OtherName, new BC.OtherName(
                new DerObjectIdentifier(X509GeneralName.OidUserPrincipalName), new DerUtf8String("user@example.com"))));

        static TestCaseData Case(X509GeneralName ours, BC.GeneralName theirs) =>
            new TestCaseData(ours, theirs.GetEncoded(Asn1Encodable.Der)).SetArgDisplayNames(ours.ToString());
    }

    [TestCaseSource(nameof(Names))]
    public void EncodingMatchesBouncyCastle(X509GeneralName name, byte[] expected)
    {
        X509GeneralName decoded = X509GeneralName.Decode(expected);

        Assert.That(name.Encoded.ToArray(), Is.EqualTo(expected));
        Assert.That(decoded, Is.EqualTo(name));
        Assert.That(decoded.GetHashCode(), Is.EqualTo(name.GetHashCode()));
        Assert.That(decoded.ToString(), Is.EqualTo(name.ToString()));
    }

    [Test]
    public void DecodedValuesAreAvailable()
    {
        X509GeneralName upn = X509GeneralName.FromUserPrincipalName("user@example.com");

        Assert.That(upn.Type, Is.EqualTo(X509GeneralNameType.OtherName));
        Assert.That(upn.Text, Is.EqualTo("user@example.com"));
        Assert.That(upn.Oid, Is.EqualTo(X509GeneralName.OidUserPrincipalName));
        Assert.That(X509GeneralName.FromOtherName("1.2.3", [5, 0]).OtherNameValue.ToArray(), Is.EqualTo(new byte[] { 5, 0 }));
        Assert.That(X509GeneralName.FromRegisteredId("1.2.3").Oid, Is.EqualTo("1.2.3"));
        Assert.That(X509GeneralName.FromIPAddress(IPAddress.Loopback).IPAddress, Is.EqualTo(IPAddress.Loopback));
        Assert.That(X509GeneralName.FromDirectoryName(X509Name.Empty).DirectoryName, Is.EqualTo(X509Name.Empty));
    }

    [TestCase(new byte[] { 0xA3, 2, 0x30, 0 }, X509GeneralNameType.X400Address)]
    [TestCase(new byte[] { 0xA5, 5, 0xA1, 3, 0x0C, 1, 0x61 }, X509GeneralNameType.EdiPartyName)]
    public void UninterpretedNamesKeepTheirBytes(byte[] encoded, X509GeneralNameType type)
    {
        X509GeneralName name = X509GeneralName.Decode(encoded);

        Assert.That(name.Type, Is.EqualTo(type));
        Assert.That(name.Encoded.ToArray(), Is.EqualTo(encoded));
    }

    [Test]
    public void DnsNamesIgnoreCase()
    {
        X509GeneralName name = X509GeneralName.FromDnsName("Example.com");

        Assert.That(name, Is.EqualTo(X509GeneralName.FromDnsName("example.COM")));
        Assert.That(name, Is.Not.EqualTo(X509GeneralName.FromEmail("Example.com")));
        Assert.That(name.Equals((object)X509GeneralName.FromDnsName("example.com")), Is.True);
        Assert.That(name.Equals((object)"example.com"), Is.False);
        Assert.That(name.Equals(null), Is.False);
    }

    [Test]
    public void InvalidInputIsRejected()
    {
        Assert.Throws<ArgumentException>(() => X509GeneralName.FromDnsName(""));
        Assert.Throws<ArgumentException>(() => X509GeneralName.FromDnsName(" "));
        Assert.Throws<ArgumentException>(() => X509GeneralName.FromUri("/relative"));
        Assert.Throws<ArgumentException>(() => X509GeneralName.FromRegisteredId("1.x"));
        Assert.Throws<ArgumentException>(() => X509GeneralName.FromOtherName("1.2.3", [5]));

        Assert.Throws<ArgumentException>(() => X509GeneralName.FromUri("1a:b"));
        Assert.Throws<ArgumentException>(() => X509GeneralName.FromUri("a_b:c"));
        Assert.DoesNotThrow(() => X509GeneralName.FromUri("A1+-.b:c"));
        Assert.Throws<ArgumentException>(() => X509GeneralName.FromUserPrincipalName(""));
        Assert.Throws<ArgumentNullException>(() => X509GeneralName.FromUserPrincipalName(null!));
        Assert.Throws<ArgumentNullException>(() => X509GeneralName.FromIPAddress(null!));
        Assert.Throws<ArgumentNullException>(() => X509GeneralName.FromDirectoryName(null!));
        Assert.Throws<ArgumentNullException>(() => X509GeneralName.FromRegisteredId(null!));
        Assert.Throws<ArgumentNullException>(() => X509GeneralName.FromOtherName(null!, [5, 0]));

        ArgumentException? e = Assert.Throws<ArgumentException>(() => X509GeneralName.FromDnsName("b\u00FCcher.example"));
        Assert.That(e!.Message, Does.Contain("A-label"));
    }

    [TestCase(new byte[0])]
    [TestCase(new byte[] { 0x0C, 1, 0x61 })]
    [TestCase(new byte[] { 0x89, 1, 0x61 })]
    [TestCase(new byte[] { 0x82, 2, 0x61 })]
    [TestCase(new byte[] { 0x82, 1, 0x80 })]
    [TestCase(new byte[] { 0x82, 1, 0x61, 0 })]
    [TestCase(new byte[] { 0x87, 3, 1, 2, 3 })]
    [TestCase(new byte[] { 0x88, 1, 0x80 })]
    [TestCase(new byte[] { 0xA4, 0 })]
    [TestCase(new byte[] { 0xA4, 4, 0x30, 0, 5, 0 })]
    [TestCase(new byte[] { 0x84, 2, 0x30, 0 })]
    [TestCase(new byte[] { 0xA0, 3, 6, 1, 0x2A })]
    public void MalformedEncodingIsRejected(byte[] encoded) =>
        Assert.Throws<CryptographicException>(() => X509GeneralName.Decode(encoded));
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using System;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;
using RSA = System.Security.Cryptography.RSA;
using RSASignaturePadding = System.Security.Cryptography.RSASignaturePadding;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class X509NameTests
{
    // The first seven are the examples of RFC 4514 section 4.
    [TestCase("UID=jsmith,DC=example,DC=net", null)]
    [TestCase("OU=Sales+CN=J.  Smith,DC=example,DC=net", null)]
    [TestCase("CN=James \\\"Jim\\\" Smith\\, III,DC=example,DC=net", null)]
    [TestCase("CN=Before\\0dAfter,DC=example,DC=net", null)]
    [TestCase("1.3.6.1.4.1.1466.0=#04024869", null)]
    [TestCase("CN=Lu\\C4\\8Di\\C4\\87", "CN=Lu\u010Di\u0107")]
    [TestCase("", null)]
    [TestCase("  ", "")]
    [TestCase("CN=example.com, O=Example Inc , C=US", "CN=example.com,O=Example Inc,C=US")]
    [TestCase("cn = a + ou = b", "CN=a+OU=b")]
    [TestCase("O=\"Example, Inc; \\\"A\\\" \" , C=US", "O=Example\\, Inc\\; \\\"A\\\"\\ ,C=US")]
    [TestCase("CN=\\ a\\20 ", "CN=\\ a\\ ")]
    [TestCase("CN=\\#a#", "CN=\\#a#")]
    [TestCase("CN=#0c0161", "CN=a")]
    [TestCase("CN=#0402abcd", "CN=#0402abcd")]
    [TestCase("2.5.4.3=a", "CN=a")]
    [TestCase("2.5.4.12=Smith", "2.5.4.12=#0c05536d697468")]
    [TestCase("CN=", null)]
    [TestCase("STREET=1 Main St,L=X,ST=Y,E=a@b.c,SERIALNUMBER=12", null)]
    [TestCase("jurisdictionC=US,jurisdictionST=Delaware,jurisdictionL=Dover,businessCategory=Private Organization", null)]
    [TestCase("SN=Doe,givenName=Jo,pseudonym=jd,organizationIdentifier=VATDE-123", null)]
    public void StringFormRoundTrips(string text, string? expected)
    {
        X509Name name = X509Name.FromString(text);
        string formatted = name.ToString();

        Assert.That(formatted, Is.EqualTo(expected ?? text));
        Assert.That(X509Name.FromString(formatted), Is.EqualTo(name));
        Assert.That(X509Name.ParseDer(name.Encoded.Span).ToString(), Is.EqualTo(formatted));
    }

    [TestCase("CN")]
    [TestCase("CN=a,")]
    [TestCase(",CN=a")]
    [TestCase("=a")]
    [TestCase("XX=a")]
    [TestCase("1.=a")]
    [TestCase("CN=a;b")]
    [TestCase("CN=a\"b\"")]
    [TestCase("CN=\"a")]
    [TestCase("CN=\"a\"b")]
    [TestCase("CN=a\\")]
    [TestCase("CN=a\\x")]
    [TestCase("CN=a\\4")]
    [TestCase("CN=\\ff")]
    [TestCase("CN=#")]
    [TestCase("CN=#0")]
    [TestCase("CN=#0c0261")]
    [TestCase("CN=#0c01ff")]
    [TestCase("CN=#0c0161x")]
    [TestCase("C=\u00DC")]
    [TestCase("DC=\u00FC")]
    public void MalformedStringIsRejected(string text) =>
        Assert.That(() => X509Name.FromString(text), Throws.InstanceOf<ArgumentException>());

    // An attribute argument cannot hold a lone surrogate.
    [Test]
    public void LoneSurrogateIsRejected() =>
        Assert.That(() => X509Name.FromString("CN=\uD800"), Throws.InstanceOf<ArgumentException>());

    [Test]
    public void NewValuesUseExpectedStringTypes()
    {
        X509Name name = X509Name.FromString("CN=a,DC=b,E=c,C=US,SERIALNUMBER=1,jurisdictionC=US");

        var tags = name.RelativeNames.Select(r => r[0]).ToDictionary(a => a.Oid, a => (UniversalTagNumber)a.EncodedValue.Span[0]);

        Assert.That(tags[X509Name.OidCN], Is.EqualTo(UniversalTagNumber.UTF8String));
        Assert.That(tags[X509Name.OidDC], Is.EqualTo(UniversalTagNumber.IA5String));
        Assert.That(tags[X509Name.OidE], Is.EqualTo(UniversalTagNumber.IA5String));
        Assert.That(tags[X509Name.OidC], Is.EqualTo(UniversalTagNumber.PrintableString));
        Assert.That(tags[X509Name.OidSerialNumber], Is.EqualTo(UniversalTagNumber.PrintableString));
        Assert.That(tags[X509Name.OidJurisdictionCountry], Is.EqualTo(UniversalTagNumber.PrintableString));
    }

    [Test]
    public void MultiValuedRelativeNameIsSorted()
    {
        X509Name name = X509Name.FromString("OU=Sales+CN=J,DC=net");

        Assert.That(name.RelativeNames, Has.Count.EqualTo(2));
        Assert.That(name.RelativeNames[0].Single().Value, Is.EqualTo("net"));
        Assert.That(name.RelativeNames[1].Select(a => a.Value), Is.EqualTo(new[] { "J", "Sales" }));
        Assert.That(name.Encoded.ToArray(), Is.EqualTo(X509Name.FromString("CN=J+OU=Sales,DC=net").Encoded.ToArray()));
    }

    [Test]
    public void FromAttributesTakesValuesLiterally()
    {
        X509Name name = X509Name.FromAttributes((X509Name.OidC, "US"), (X509Name.OidCN, "a,O=b"));

        Assert.That(name.ToString(), Is.EqualTo("CN=a\\,O=b,C=US"));
        Assert.Throws<ArgumentException>(() => X509Name.FromAttributes(("x", "a")));
        Assert.Throws<ArgumentNullException>(() => X509Name.FromAttributes(null!));
        Assert.Throws<ArgumentNullException>(() => X509Name.FromAttributes((null!, "a")));
        Assert.Throws<ArgumentNullException>(() => X509Name.FromAttributes((X509Name.OidCN, null!)));
    }

    [TestCase("CN=Example  Inc,C=US", "cn=\" example inc \",C=us", true)]
    [TestCase("CN=#130161", "CN=a", true)]
    [TestCase("CN=#130161+OU=#0c0162", "OU=#130162+CN=#0c0161", true)]
    [TestCase("CN=a,OU=b", "OU=b,CN=a", false)]
    [TestCase("CN=a+OU=b", "CN=a,OU=b", false)]
    [TestCase("CN=a+OU=b", "CN=a+OU=c", false)]
    [TestCase("CN=a+OU=b,C=US", "CN=a,C=US", false)]
    [TestCase("CN=ab", "CN=a b", false)]
    [TestCase("CN=a", "O=a", false)]
    [TestCase("CN=#040161", "CN=a", false)]
    [TestCase("CN=#040161", "CN=#040162", false)]
    public void EqualityIgnoresCaseSpaceAndStringType(string first, string second, bool expected)
    {
        X509Name x = X509Name.FromString(first);
        X509Name y = X509Name.FromString(second);

        Assert.That(x.Equals(y), Is.EqualTo(expected));
        Assert.That(y.Equals(x), Is.EqualTo(expected));
        if (expected) Assert.That(x.GetHashCode(), Is.EqualTo(y.GetHashCode()));
        Assert.That(x.Equals((object)y), Is.EqualTo(expected));
        Assert.That(x.Equals(null), Is.False);
    }

    [Test]
    public void EmptyNameIsValid()
    {
        Assert.That(X509Name.ParseDer([0x30, 0]), Is.EqualTo(X509Name.Empty));
        Assert.That(X509Name.Empty.RelativeNames, Is.Empty);
        Assert.That(X509Name.Empty.ToString(), Is.Empty);
    }

    [TestCase(new byte[0])]
    [TestCase(new byte[] { 0x31, 0 })]
    [TestCase(new byte[] { 0x30, 0, 0 })]
    [TestCase(new byte[] { 0x30, 2, 0x31, 0 })]
    [TestCase(new byte[] { 0x30, 11, 0x31, 9, 0x30, 7, 6, 3, 0x55, 4, 3, 5, 1 })]
    [TestCase(new byte[] { 0x30, 12, 0x31, 10, 0x30, 8, 6, 3, 0x55, 4, 3, 12, 1, 0xFF })]
    public void MalformedEncodingIsRejected(byte[] encoded) =>
        Assert.Throws<CryptographicException>(() => X509Name.ParseDer(encoded));

    [Test]
    public void PlatformNamesKeepTheirEncoding()
    {
        byte[] encoded = new X500DistinguishedName("CN=\"Example, Inc\", O=Test, C=US").RawData;

        X509Name name = X509Name.ParseDer(encoded);

        Assert.That(name.Encoded.ToArray(), Is.EqualTo(encoded));
        Assert.That(name, Is.EqualTo(X509Name.FromString("CN=Example\\, Inc,O=Test,C=US")));
    }

#if !NET462
    [Test]
    public void LeafOfPlatformCaChainsInPlatform()
    {
        using RSA caRsa = RSA.Create(2048);
        var caName = new X500DistinguishedName(EncodePrintableName("Platform CA"));
        var request = new CertificateRequest(caName, caRsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension(true, false, 0, true));
        using X509Certificate2 platformCa = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        CryptoHives.Foundation.Security.Certificates.X509.X509Certificate ca = X509CertificateParser.ParseDer(platformCa.RawData);
        using CertificateKey caKey = CertificateKey.Create(caRsa);
        using var leafKey = new TestKey("P-256");
        byte[] leafDer = X509CertificateBuilder.ForSubject("CN=leaf").ValidFor(days: 1)
            .WithKey(leafKey.Key.PublicKey).IssueFrom(ca.WithKey(caKey)).ExportDer();

#if NET9_0_OR_GREATER
        using X509Certificate2 platformLeaf = X509CertificateLoader.LoadCertificate(leafDer);
#else
        using var platformLeaf = new X509Certificate2(leafDer);
#endif
        using var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority;
        chain.ChainPolicy.ExtraStore.Add(platformCa);

        Assert.That(platformLeaf.IssuerName.RawData, Is.EqualTo(caName.RawData));
        Assert.That(chain.Build(platformLeaf), Is.True);
        Assert.That(chain.ChainElements, Has.Count.EqualTo(2));
    }
#endif

#if !NET462
    // We write UTF8String, so this shows whether the issuer name is copied.
    private static byte[] EncodePrintableName(string commonName)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        using (writer.PushSetOf())
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(X509Name.OidCN);
            writer.WriteCharacterString(UniversalTagNumber.PrintableString, commonName);
        }

        return writer.Encode();
    }
#endif
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using Bc = Org.BouncyCastle.Asn1.X509;

/// <summary>
/// Tests for host names (RFC 9525 §6) and name constraints (RFC 5280 §4.2.1.10).
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class NameMatchingTests
{
    private static readonly string[] _unusableHosts =
        ["", ".", "a..example", ".example.com", "*.example.com", "a b", "127.1", "1.2.3", "192.0.2.256", "0192.0.2.1", "example.com:443", "https://example.com", "[2001:db8::1", "a\0.example"];

    /// <summary>Gets a name of a certificate, a host and whether they match.</summary>
    public static IEnumerable<TestCaseData> Hosts()
    {
        yield return Case("DnsName:example.com", "example.com", true);
        yield return Case("DnsName:Example.COM", "eXample.com", true);
        yield return Case("DnsName:example.com", "example.com.", true);
        yield return Case("DnsName:example.com", "www.example.com", false);
        yield return Case("DnsName:www.example.com", "example.com", false);
        yield return Case("DnsName:localhost", "localhost", true);
        yield return Case("DnsName:a_b.example.com", "a_b.example.com", true);
        yield return Case("DnsName:xn--mnchen-3ya.example", "münchen.example", true);
        yield return Case("DnsName:xn--mnchen-3ya.example", "MÜNCHEN.example", true);
        yield return Case("DnsName:*.example.com", "www.example.com", true);
        yield return Case("DnsName:*.example.com", "xn--mnchen-3ya.example.com", true);
        yield return Case("DnsName:*.example.com", "example.com", false);
        yield return Case("DnsName:*.example.com", "a.b.example.com", false);
        yield return Case("DnsName:*.example.com", "com", false);
        yield return Case("DnsName:w*.example.com", "www.example.com", false);
        yield return Case("DnsName:www.*.com", "www.example.com", false);
        yield return Case("DnsName:*.*.com", "www.example.com", false);
        yield return Case("DnsName:*", "localhost", false);
        yield return Case("DnsName:example.com.", "example.com", false);
        yield return Case("DnsName:192.0.2.1", "192.0.2.1", false);
        yield return Case("DnsName:*.0.2.1", "192.0.2.1", false);
        yield return Case("IPAddress:192.0.2.1", "192.0.2.1", true);
        yield return Case("IPAddress:192.0.2.1", "192.0.2.2", false);
        yield return Case("IPAddress:2001:db8::1", "2001:DB8:0::1", true);
        yield return Case("IPAddress:2001:db8::1", "[2001:db8::1]", true);
        yield return Case("IPAddress:192.0.2.1", "::ffff:192.0.2.1", false);
        yield return Case("Uri:https://example.com", "example.com", false);
        yield return Case("Email:a@example.com", "example.com", false);

        static TestCaseData Case(string name, string host, bool isMatch) => new TestCaseData(name, host, isMatch).SetArgDisplayNames(name, host);
    }

    /// <summary>Gets a permitted or excluded constraint, a name, and whether the name matches the constraint.</summary>
    public static IEnumerable<TestCaseData> Constraints()
    {
        yield return Case("DnsName:example.com", "DnsName:example.com", true);
        yield return Case("DnsName:example.com", "DnsName:WWW.a.Example.com", true);
        yield return Case("DnsName:example.com", "DnsName:badexample.com", false);
        yield return Case("DnsName:example.com", "DnsName:com", false);
        yield return Case("DnsName:", "DnsName:example.com", true);
        yield return Case("Email:root@example.com", "Email:root@EXAMPLE.com", true);
        yield return Case("Email:root@example.com", "Email:Root@example.com", false);
        yield return Case("Email:example.com", "Email:a@example.com", true);
        yield return Case("Email:example.com", "Email:a@mail.example.com", false);
        yield return Case("Email:.example.com", "Email:a@mail.example.com", true);
        yield return Case("Email:.example.com", "Email:a@example.com", false);
        yield return Case("Uri:host.example.com", "Uri:https://user@host.example.com:8080/a?b#c", true);
        yield return Case("Uri:host.example.com", "Uri:https://host.example.com@evil.example/", false);
        yield return Case("Uri:host.example.com", "Uri:https://a.host.example.com", false);
        yield return Case("Uri:.example.com", "Uri:opc.tcp://my.host.example.com/x", true);
        yield return Case("Uri:.example.com", "Uri:https://example.com", false);
        yield return Case("IPAddress:10.1.0.0/16", "IPAddress:10.1.255.1", true);
        yield return Case("IPAddress:10.1.0.0/16", "IPAddress:10.2.0.1", false);
        yield return Case("IPAddress:2001:db8::/33", "IPAddress:2001:db8:7fff::1", true);
        yield return Case("IPAddress:2001:db8::/33", "IPAddress:2001:db8:8000::1", false);
        yield return Case("DirectoryName:O=Example,C=DE", "DirectoryName:CN=a,O=EXAMPLE,C=de", true);
        yield return Case("DirectoryName:O=Example,C=DE", "DirectoryName:O=Example,C=DE", true);
        yield return Case("DirectoryName:O=Example,C=DE", "DirectoryName:C=DE", false);
        yield return Case("DirectoryName:O=Example,C=DE", "DirectoryName:CN=a,O=Example,ST=BY,C=DE", false);

        static TestCaseData Case(string constraint, string name, bool isMatch) =>
            new TestCaseData(constraint, name, isMatch).SetArgDisplayNames(constraint, name);
    }

    [TestCaseSource(nameof(Hosts))]
    public void HostnameMatches(string name, string host, bool isMatch)
    {
        X509Certificate certificate = Issue("CN=other", new X509SubjectAlternativeNameExtension([X509GeneralName.FromDnsName("x.example"), CreateName(name)]));

        Assert.That(certificate.MatchesHostname(host), Is.EqualTo(isMatch));
    }

    [Test]
    public void WildcardsCanBeTurnedOff()
    {
        X509Certificate certificate = Issue("CN=a", new X509SubjectAlternativeNameExtension([X509GeneralName.FromDnsName("*.example.com")]));

        Assert.That(certificate.MatchesHostname("www.example.com", allowWildcards: false), Is.False);
    }

    [Test]
    public void CommonNameIsNotUsed() => Assert.That(Issue("CN=example.com").MatchesHostname("example.com"), Is.False);

    [TestCaseSource(nameof(_unusableHosts))]
    public void UnusableHostIsRejected(string host)
    {
        Assert.Throws<ArgumentException>(() => Issue("CN=a").MatchesHostname(host));
    }

    [Test]
    public void NullHostAndMalformedNamesAreRejected()
    {
        X509Certificate malformed = Issue("CN=a", new X509Extension(X509SubjectAlternativeNameExtension.ExtensionOid, [0x30, 0x00], critical: false));

        Assert.Throws<ArgumentNullException>(() => malformed.MatchesHostname(null!));
        Assert.Throws<CryptographicException>(() => malformed.MatchesHostname("example.com"));
    }

#if NET8_0_OR_GREATER
    /// <summary>Gets the hosts that .NET compares in the same way. It does not accept brackets, underscores and international names,
    /// but a dot at the end of a name in the certificate.</summary>
    public static IEnumerable<TestCaseData> PlatformHosts() => Hosts().Where(test => {
        string host = (string)test.Arguments[1]!;
        return host.All(c => c <= 0x7F && c is not ('[' or '_')) && !((string)test.Arguments[0]!).EndsWith('.');
    });

    [TestCaseSource(nameof(PlatformHosts))]
    public void HostnameMatchesLikePlatform(string name, string host, bool isMatch)
    {
        X509Certificate certificate = Issue("CN=other", new X509SubjectAlternativeNameExtension([X509GeneralName.FromDnsName("x.example"), CreateName(name)]));
        using var platform = LoadPlatform(certificate);

        Assert.That(platform.MatchesHostname(host, allowCommonName: false), Is.EqualTo(isMatch));
    }
#endif

    [TestCaseSource(nameof(Constraints))]
    public void ConstraintMatches(string constraint, string name, bool isMatch)
    {
        Assert.That(Check(name, permitted: [constraint]), Is.EqualTo(isMatch ? NameConstraintResult.Allowed : NameConstraintResult.Forbidden));
        Assert.That(Check(name, excluded: [constraint]), Is.EqualTo(isMatch ? NameConstraintResult.Forbidden : NameConstraintResult.Allowed));
    }

    /// <summary>Gets the constraints that BouncyCastle compares in the same way. It ignores the case before the @ of an e-mail address
    /// and does not support an empty DNS name.</summary>
    public static IEnumerable<TestCaseData> BouncyCastleConstraints() =>
        Constraints().Where(test => test.Arguments[0] is not "DnsName:" && test.Arguments[1] is not "Email:Root@example.com");

    [TestCaseSource(nameof(BouncyCastleConstraints))]
    public void ConstraintMatchesLikeBouncyCastle(string constraint, string name, bool isMatch)
    {
        var subtree = new Bc.GeneralSubtree(GetConstraintBase(constraint));
        var validator = new Org.BouncyCastle.Pkix.PkixNameConstraintValidator();
        validator.AddExcludedSubtree(subtree);

        bool isExcluded = false;
        try
        {
            validator.CheckExcludedName(Bc.GeneralName.GetInstance(Org.BouncyCastle.Asn1.Asn1Object.FromByteArray(CreateName(name).Encoded.ToArray())));
        }
        catch (Org.BouncyCastle.Pkix.PkixNameConstraintValidatorException)
        {
            isExcluded = true;
        }

        Assert.That(isExcluded, Is.EqualTo(isMatch));
    }

    [TestCase("*.example.com", "example.com", true, true)]
    [TestCase("*.example.com", ".example.com", true, true)]
    [TestCase("*.a.example.com", ".example.com", true, true)]
    [TestCase("*.example.com", "a.example.com", false, true)]
    [TestCase("*.example.com", ".a.example.com", false, false)]
    [TestCase("*.example.com", "b.a.example.com", false, false)]
    [TestCase("*.com", "example.com", false, true)]
    [TestCase("example.com", ".example.com", false, false)]
    public void WildcardStandsForAllItsNames(string name, string constraint, bool isPermitted, bool isExcluded)
    {
        Assert.That(Check("DnsName:" + name, permitted: ["DnsName:" + constraint]) == NameConstraintResult.Allowed, Is.EqualTo(isPermitted));
        Assert.That(Check("DnsName:" + name, excluded: ["DnsName:" + constraint]) == NameConstraintResult.Forbidden, Is.EqualTo(isExcluded));
    }

    [TestCase("Uri:urn:example:a", "Uri:.example.com")]
    [TestCase("Uri:https://192.0.2.1/", "Uri:.example.com")]
    [TestCase("Uri:https://[2001:db8::1]/", "Uri:.example.com")]
    [TestCase("Uri:https://a%2eexample.com/", "Uri:.example.com")]
    [TestCase("Uri:https://evil.example\\.example.com/", "Uri:.example.com")]
    [TestCase("DnsName:a..example.com", "DnsName:example.org")]
    [TestCase("DnsName:a*.example.com", "DnsName:example.org")]
    [TestCase("DnsName:example.com", "DnsName:example..org")]
    [TestCase("DnsName:example.com", "DnsName:.")]
    [TestCase("Email:example.com", "Email:example.org")]
    [TestCase("Email:a@[192.0.2.1]", "Email:example.org")]
    [TestCase("Email:\"root\"@example.com", "Email:root@example.com")]
    [TestCase("Email:a@example.com", "Email:@example.org")]
    [TestCase("Email:a@example.com", "Email:a@.example.org")]
    [TestCase("RegisteredId:1.2.3", "RegisteredId:1.2.4")]
    [TestCase("OtherName:1.2.3", "OtherName:1.2.4")]
    [TestCase("OtherName:1.3.6.1.5.5.7.8.9", "Email:example.org")]
    public void UnclearNameIsForbidden(string name, string constraint)
    {
        Assert.That(Check(name, permitted: [constraint]), Is.EqualTo(NameConstraintResult.Forbidden));
        Assert.That(Check(name, excluded: [constraint]), Is.EqualTo(NameConstraintResult.Forbidden));
        Assert.That(Check(name, permitted: ["IPAddress:10.0.0.0/8"]), Is.EqualTo(NameConstraintResult.Allowed));
    }

    [Test]
    public void ExcludedNameIsForbiddenAlthoughPermitted()
    {
        string[] permitted = ["DnsName:example.com", "DnsName:example.org"];
        string[] excluded = ["DnsName:a.example.com"];

        Assert.That(Check("DnsName:b.example.com", permitted, excluded), Is.EqualTo(NameConstraintResult.Allowed));
        Assert.That(Check("DnsName:example.org", permitted, excluded), Is.EqualTo(NameConstraintResult.Allowed));
        Assert.That(Check("DnsName:a.example.com", permitted, excluded), Is.EqualTo(NameConstraintResult.Forbidden));
    }

    [Test]
    public void ConstraintsOfEveryAuthorityApply()
    {
        var checker = new NameConstraintChecker(new ValidationLimits());
        checker.Add(new X509NameConstraintsExtension([X509NameConstraint.FromDnsName("example.com")]));
        checker.Add(new X509NameConstraintsExtension([X509NameConstraint.FromDnsName("a.example.com"), X509NameConstraint.FromDnsName("example.org")]));

        Assert.That(checker.Check(X509Name.Empty, [X509GeneralName.FromDnsName("x.a.example.com")]), Is.EqualTo(NameConstraintResult.Allowed));
        Assert.That(checker.Check(X509Name.Empty, [X509GeneralName.FromDnsName("b.example.com")]), Is.EqualTo(NameConstraintResult.Forbidden));
        Assert.That(checker.Check(X509Name.Empty, [X509GeneralName.FromDnsName("example.org")]), Is.EqualTo(NameConstraintResult.Forbidden));
    }

    [Test]
    public void SubjectIsChecked()
    {
        var checker = new NameConstraintChecker(new ValidationLimits());
        checker.Add(new X509NameConstraintsExtension(
            [X509NameConstraint.FromDirectoryName(X509Name.FromString("O=Example")), X509NameConstraint.FromEmail("example.com")]));
        X509GeneralName[] alternativeNames = [X509GeneralName.FromEmail("a@example.com")];

        Assert.That(checker.Check(X509Name.Empty, null), Is.EqualTo(NameConstraintResult.Allowed));
        Assert.That(checker.Check(X509Name.FromString("CN=a,O=Example"), null), Is.EqualTo(NameConstraintResult.Allowed));
        Assert.That(checker.Check(X509Name.FromString("CN=a,O=Other"), alternativeNames), Is.EqualTo(NameConstraintResult.Forbidden));

        // The address in the subject only counts without alternative names.
        X509Name other = X509Name.FromAttributes((X509Name.OidO, "Example"), (X509Name.OidE, "a@example.org"));
        Assert.That(checker.Check(other, null), Is.EqualTo(NameConstraintResult.Forbidden));
        Assert.That(checker.Check(other, alternativeNames), Is.EqualTo(NameConstraintResult.Allowed));
    }

    [Test]
    public void ComparisonsAreLimited()
    {
        var checker = new NameConstraintChecker(new ValidationLimits());
        checker.Add(new X509NameConstraintsExtension(null, Enumerable.Range(0, 1000).Select(i => X509NameConstraint.FromDnsName($"a{i}.example")).ToArray()));
        X509GeneralName[] names = [.. Enumerable.Range(0, 1000).Select(i => X509GeneralName.FromDnsName($"b{i}.example"))];

        Assert.That(checker.Check(X509Name.Empty, names), Is.EqualTo(NameConstraintResult.LimitExceeded));
    }

    private static NameConstraintResult Check(string name, string[]? permitted = null, string[]? excluded = null)
    {
        var checker = new NameConstraintChecker(new ValidationLimits());
        checker.Add(new X509NameConstraintsExtension(permitted?.Select(CreateConstraint), excluded?.Select(CreateConstraint)));
        return checker.Check(X509Name.Empty, [CreateName(name)]);
    }

    private static X509GeneralName CreateName(string name)
    {
        (string type, string value) = Split(name);
        return type switch {
            "DnsName" => X509GeneralName.FromDnsName(value),
            "Email" => X509GeneralName.FromEmail(value),
            "Uri" => X509GeneralName.FromUri(value),
            "IPAddress" => X509GeneralName.FromIPAddress(IPAddress.Parse(value)),
            "RegisteredId" => X509GeneralName.FromRegisteredId(value),
            "OtherName" => X509GeneralName.FromOtherName(value, [5, 0]),
            _ => X509GeneralName.FromDirectoryName(X509Name.FromString(value))
        };
    }

    private static X509NameConstraint CreateConstraint(string constraint)
    {
        (string type, string value) = Split(constraint);
        switch (type)
        {
            case "DnsName":
                return X509NameConstraint.FromDnsName(value);
            case "Email":
                return X509NameConstraint.FromEmail(value);
            case "Uri":
                return X509NameConstraint.FromUriHost(value);
            case "IPAddress":
                string[] parts = value.Split('/');
                return X509NameConstraint.FromIPNetwork(IPAddress.Parse(parts[0]), int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
            case "DirectoryName":
                return X509NameConstraint.FromDirectoryName(X509Name.FromString(value));
            default:
                var writer = new System.Formats.Asn1.AsnWriter(System.Formats.Asn1.AsnEncodingRules.DER);
                using (writer.PushSequence())
                {
                    writer.WriteEncodedValue(CreateName(constraint).Encoded.Span);
                }

                return X509NameConstraint.Read(new System.Formats.Asn1.AsnReader(writer.Encode(), System.Formats.Asn1.AsnEncodingRules.DER));
        }
    }

    private static Bc.GeneralName GetConstraintBase(string constraint) =>
        Bc.GeneralName.GetInstance(Org.BouncyCastle.Asn1.Asn1Object.FromByteArray(CreateConstraint(constraint).Encoded.ToArray()));

    private static (string Type, string Value) Split(string name)
    {
        int separator = name.IndexOf(':');
        return (name.Substring(0, separator), name.Substring(separator + 1));
    }

    private static X509Certificate Issue(string subject, params X509Extension[] extensions)
    {
        using var key = new TestKey("Ed25519");
        using var issuerKey = new TestKey("P-256");
        CertificateWithKey issuer = X509CertificateBuilder.ForSubject("CN=CA").ValidFor(days: 1).AsAuthority().SelfSign(issuerKey.Key);
        return UncheckedCertificate.Issue(subject, key.Key, issuer, [new X509SubjectKeyIdentifierExtension(new byte[] { 1 }), .. extensions]);
    }

#if NET8_0_OR_GREATER
    private static System.Security.Cryptography.X509Certificates.X509Certificate2 LoadPlatform(X509Certificate certificate) =>
#if NET9_0_OR_GREATER
        System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadCertificate(certificate.ExportDer());
#else
        new(certificate.ExportDer());
#endif
#endif
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#pragma warning disable CS0618 // The members of .NET that allocate are tested too
#pragma warning disable SYSLIB0057 // The replacement does not exist on all targets
#pragma warning disable IL2026, IL2075, IL2090, IL3050 // The tests are not trimmed or compiled ahead of time

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using Org.BouncyCastle.Asn1;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using Bc = Org.BouncyCastle.Asn1.X509;
using Platform = System.Security.Cryptography.X509Certificates;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ExtensionTests
{
    private static readonly DateTimeOffset _time = new(2031, 2, 3, 4, 5, 6, 789, TimeSpan.Zero);
    private static readonly DateTimeOffset _wholeSeconds = new(2031, 2, 3, 4, 5, 6, TimeSpan.Zero);
    private static readonly X509GeneralName _uri = X509GeneralName.FromUri("http://example.com/a");
    private static readonly X509GeneralName _directory = X509GeneralName.FromDirectoryName(X509Name.FromString("CN=CA,C=US"));
    private static readonly X509GeneralName[] _names = [X509GeneralName.FromDnsName("example.com"), _directory];

    private static readonly Bc.GeneralName _bcUri = new(Bc.GeneralName.UniformResourceIdentifier, "http://example.com/a");
    private static readonly Bc.GeneralName _bcDirectory = new(Bc.GeneralName.DirectoryName, Asn1Object.FromByteArray(_directory.DirectoryName!.Encoded.ToArray()));
    private static readonly Bc.GeneralNames _bcNames = new([new Bc.GeneralName(Bc.GeneralName.DnsName, "example.com"), _bcDirectory]);
    private static readonly Bc.CrlDistPoint _bcPoints = new([
        new(new Bc.DistributionPointName(new Bc.GeneralNames(_bcUri)), null, null),
        new(new Bc.DistributionPointName(new Bc.GeneralNames(_bcUri)), new Bc.ReasonFlags(Bc.ReasonFlags.KeyCompromise | Bc.ReasonFlags.AACompromise), new Bc.GeneralNames(_bcDirectory))
    ]);

    private static readonly X509DistributionPoint[] _points =
    [
        X509DistributionPoint.FromUri("http://example.com/a"),
        new([_uri], CrlReasons.KeyCompromise | CrlReasons.AaCompromise, [_directory])
    ];

    private static readonly X509AccessDescription[] _descriptions =
    [
        new(X509AccessDescription.OidOcsp, _uri),
        new(X509AccessDescription.OidCaIssuers, _directory)
    ];

    private static readonly Bc.AuthorityInformationAccess _bcDescriptions = new([
        new(new DerObjectIdentifier(X509AccessDescription.OidOcsp), _bcUri),
        new(new DerObjectIdentifier(X509AccessDescription.OidCaIssuers), _bcDirectory)
    ]);

    private static readonly byte[] _timestampList = EncodeTimestampList();

    private static IEnumerable<TestCaseData> Examples()
    {
        yield return Case(X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier([1, 2, 3]), "30058003010203");
        yield return Case(new X509SubjectKeyIdentifierExtension([1, 2, 3]), "0403010203");
        yield return Case(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign), "03020106", critical: true);
        yield return Case(
            new X509KeyUsageExtension(X509KeyUsageFlags.KeyAgreement | X509KeyUsageFlags.DecipherOnly), "0303070880", critical: true, name: "X509KeyUsageExtension 2");
        yield return Case(
            new X509PrivateKeyUsagePeriodExtension(_time, _time),
            "3022" + "800F32303331303230333034303530365A" + "810F32303331303230333034303530365A");
        yield return Case(
            new X509CertificatePoliciesExtension([
                new("1.2.3", X509PolicyQualifier.FromCpsUri("http://example.com/a"), X509PolicyQualifier.FromUserNotice("Notice")),
                new(X509PolicyInformation.OidAnyPolicy)
            ]),
            new Bc.CertificatePolicies([
                new(new DerObjectIdentifier("1.2.3"), new DerSequence(
                    new Bc.PolicyQualifierInfo("http://example.com/a"),
                    new Bc.PolicyQualifierInfo(Bc.PolicyQualifierID.IdQtUnotice, new DerSequence(new DerUtf8String("Notice"))))),
                new(new DerObjectIdentifier("2.5.29.32.0"))
            ]));
        yield return Case(
            new X509PolicyMappingsExtension([new("1.2.3", "1.2.4")]),
            new Bc.PolicyMappings(new Dictionary<string, string> { ["1.2.3"] = "1.2.4" }), critical: true);
        yield return Case(new X509SubjectAlternativeNameExtension(_names), _bcNames);
        yield return Case(new X509SubjectAlternativeNameExtension(_names, critical: true), _bcNames, critical: true, name: "Critical SAN");
        yield return Case(new X509IssuerAlternativeNameExtension(_names), _bcNames);
        yield return Case(X509BasicConstraintsExtension.CreateForCertificateAuthority(3), new Bc.BasicConstraints(3), critical: true);
        yield return Case(X509BasicConstraintsExtension.CreateForEndEntity(critical: true), new Bc.BasicConstraints(false), critical: true, name: "End entity");
        yield return Case(
            new X509NameConstraintsExtension(
                [X509NameConstraint.FromDnsName("example.com"), X509NameConstraint.FromIPNetwork(IPAddress.Parse("10.1.128.0"), 17)],
                [X509NameConstraint.FromDirectoryName(_directory.DirectoryName!), X509NameConstraint.FromUriHost(".example.com"), X509NameConstraint.FromEmail("")]),
            new Bc.NameConstraints(
                Bc.GeneralSubtrees.GetInstance(new DerSequence(Subtree(Bc.GeneralName.DnsName, "example.com"), Subtree(Bc.GeneralName.IPAddress, "10.1.128.0/17"))),
                Bc.GeneralSubtrees.GetInstance(new DerSequence(
                    new Bc.GeneralSubtree(_bcDirectory),
                    Subtree(Bc.GeneralName.UniformResourceIdentifier, ".example.com"),
                    Subtree(Bc.GeneralName.Rfc822Name, "")))),
            critical: true);
        yield return Case(new X509PolicyConstraintsExtension(0, 2), "3006800100810102", critical: true);
        yield return Case(new X509InhibitAnyPolicyExtension(2), "020102", critical: true);
        yield return Case(
            new X509EnhancedKeyUsageExtension([X509EnhancedKeyUsageExtension.OidServerAuthentication, X509EnhancedKeyUsageExtension.OidAnyExtendedKeyUsage]),
            new Bc.ExtendedKeyUsage(Bc.KeyPurposeID.id_kp_serverAuth, Bc.KeyPurposeID.AnyExtendedKeyUsage));
        yield return Case(new X509CrlDistributionPointsExtension(_points), _bcPoints);
        yield return Case(new X509FreshestCrlExtension(_points), _bcPoints);
        yield return Case(new X509AuthorityInformationAccessExtension(_descriptions), _bcDescriptions);
        yield return Case(new X509SubjectInformationAccessExtension(_descriptions), _bcDescriptions);
        yield return Case(new X509TlsFeatureExtension([X509TlsFeatureExtension.StatusRequest, 17]), "3006020105020111");
        yield return Case(new X509OcspNoCheckExtension(), "0500");
        yield return Case(new X509NoRevocationAvailableExtension(), "0500");
        yield return Case(new X509PrecertificatePoisonExtension(), "0500", critical: true);
        yield return Case(new X509SignedCertificateTimestampsExtension(_timestampList), new DerOctetString(_timestampList));
        yield return Case(
            new X509SignedCertificateTimestampsExtension(_timestampList, forOcsp: true), new DerOctetString(_timestampList), name: "OCSP timestamps");
        yield return Case(new X509CrlNumberExtension(128), "02020080");
        yield return Case(new X509DeltaCrlIndicatorExtension(BigInteger.Pow(2, 100)), "020D10000000000000000000000000", critical: true);
        yield return Case(
            new X509IssuingDistributionPointExtension([_uri], X509CrlScope.EndEntities, CrlReasons.CertificateHold, isIndirect: true),
            new Bc.IssuingDistributionPoint(
                new Bc.DistributionPointName(new Bc.GeneralNames(_bcUri)), true, false, new Bc.ReasonFlags(Bc.ReasonFlags.CertificateHold), true, false),
            critical: true);
        yield return Case(new X509CrlReasonExtension(X509RevocationReason.AACompromise), "0A010A");
        yield return Case(new X509InvalidityDateExtension(_time), "180F32303331303230333034303530365A");
        yield return Case(new X509CertificateIssuerExtension(_names), _bcNames, critical: true);
        yield return Case(new OcspNonceExtension([1, 2, 3]), "0403010203");
        yield return Case(
            new OcspCrlReferencesExtension("http://a", 5, _time), "3024A00A1608687474703A2F2F61A103020105A211180F32303331303230333034303530365A");
        yield return Case(new OcspAcceptableResponsesExtension([OcspAcceptableResponsesExtension.OidBasicResponse]), "300B06092B0601050507300101");
        yield return Case(new OcspArchiveCutoffExtension(_time), "180F32303331303230333034303530365A");
        yield return Case(
            new OcspServiceLocatorExtension(_directory.DirectoryName!, _descriptions),
            new DerSequence(Asn1Object.FromByteArray(_directory.DirectoryName!.Encoded.ToArray()), _bcDescriptions));
        yield return Case(
            new OcspPreferredSignatureAlgorithmsExtension([CertificateSignatureAlgorithm.ECDsaSha256, CertificateSignatureAlgorithm.Ed25519]),
            "3017300C300A06082A8648CE3D0403023007300506032B6570");
        yield return Case(new OcspExtendedRevokedExtension(), "0500");

        static TestCaseData Case(X509Extension extension, object expected, bool critical = false, string? name = null)
        {
            byte[] value = expected is string hex
                ? Org.BouncyCastle.Utilities.Encoders.Hex.Decode(hex)
                : ((Asn1Encodable)expected).GetEncoded(Asn1Encodable.Der);
            return new TestCaseData(extension, value, critical).SetArgDisplayNames(name ?? extension.GetType().Name);
        }
    }

    [TestCaseSource(nameof(Examples))]
    public void EncodesAndDecodes(X509Extension extension, byte[] expected, bool critical)
    {
        Func<X509Extension, X509Extension> decode = X509ExtensionType.Get(extension.GetType()).Decoder;
        var received = new X509Extension(extension.OidValue, extension.RawDataMemory.Span, extension.Critical);
        X509Extension decoded = decode(received);

        Assert.That(extension.RawDataMemory.ToArray(), Is.EqualTo(expected));
        Assert.That(extension.Critical, Is.EqualTo(critical));
        Assert.That(decoded, Is.Not.SameAs(received).And.TypeOf(extension.GetType()));
        Assert.That(decoded.RawDataMemory.ToArray(), Is.EqualTo(expected));
        Assert.That(decoded.Critical, Is.EqualTo(critical));
        Assert.That(decode(extension), Is.SameAs(extension));
    }

    [TestCaseSource(nameof(Examples))]
    public void MalformedValueThrowsCryptographicException(X509Extension extension, byte[] expected, bool critical)
    {
        Func<X509Extension, X509Extension> decode = X509ExtensionType.Get(extension.GetType()).Decoder;

        ParserTests.AssertMalformedInputIsHandled(expected, value => decode(new X509Extension(extension.OidValue, value, critical)));
        Assert.Throws<CryptographicException>(() => decode(new X509Extension(extension.OidValue, [.. expected, 5, 0], critical)));
    }

    [Test]
    public void EveryTypeIsKnownAndHasAnExample()
    {
        Type[] types = [.. typeof(X509Extension).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(X509Extension)))];

        Assert.That(X509ExtensionType.KnownTypes, Is.EquivalentTo(types));
        Assert.That(Examples().Select(c => c.Arguments[0]!.GetType()).Distinct(), Is.EquivalentTo(types));
        foreach (Type type in types)
        {
            string oid = (string)type.GetField("ExtensionOid")!.GetRawConstantValue()!;
            Assert.That(X509ExtensionType.Get(type).Matches(new X509Extension(oid, [], false)), Is.True, type.Name);
        }
    }

    [Test]
    public void PropertiesHaveTheEncodedValues()
    {
        var policies = new X509CertificatePoliciesExtension([
            new("1.2.3", X509PolicyQualifier.FromCpsUri("http://example.com/a"), X509PolicyQualifier.FromUserNotice("Notice"))]);
        Assert.That(policies.Policies[0].Oid, Is.EqualTo("1.2.3"));
        Assert.That(policies.Policies[0].Qualifiers[0].CpsUri, Is.EqualTo("http://example.com/a"));
        Assert.That(policies.Policies[0].Qualifiers[1].NoticeText, Is.EqualTo("Notice"));

        var constraints = new X509NameConstraintsExtension(
            [X509NameConstraint.FromIPNetwork(IPAddress.Parse("10.1.128.0"), 17), X509NameConstraint.FromIPNetwork(IPAddress.IPv6Any, 0)],
            [X509NameConstraint.FromDnsName("example.com")]);
        Assert.That(constraints.Permitted[0].NetworkAddress, Is.EqualTo(IPAddress.Parse("10.1.128.0")));
        Assert.That(constraints.Permitted[0].NetworkMask, Is.EqualTo(IPAddress.Parse("255.255.128.0")));
        Assert.That(constraints.Permitted[1].NetworkMask, Is.EqualTo(IPAddress.IPv6Any));
        Assert.That(constraints.Excluded[0].Text, Is.EqualTo("example.com"));

        var points = new X509CrlDistributionPointsExtension(_points);
        Assert.That(points.DistributionPoints[0].FullName, Is.EqualTo(new[] { _uri }));
        Assert.That(points.DistributionPoints[0].Reasons, Is.Null);
        Assert.That(points.DistributionPoints[1].Reasons, Is.EqualTo(CrlReasons.KeyCompromise | CrlReasons.AaCompromise));
        Assert.That(points.DistributionPoints[1].CrlIssuer, Is.EqualTo(new[] { _directory }));

        var issuing = new X509IssuingDistributionPointExtension([_uri], X509CrlScope.Authorities, CrlReasons.CertificateHold);
        Assert.That(issuing.FullName, Is.EqualTo(new[] { _uri }));
        Assert.That(issuing.Scope, Is.EqualTo(X509CrlScope.Authorities));
        Assert.That(issuing.OnlySomeReasons, Is.EqualTo(CrlReasons.CertificateHold));
        Assert.That(issuing.IsIndirect, Is.False);

        var references = new OcspCrlReferencesExtension("http://a", 5, _time);
        Assert.That(references.Uri, Is.EqualTo("http://a"));
        Assert.That(references.Number, Is.EqualTo((BigInteger)5));
        Assert.That(references.Time, Is.EqualTo(_wholeSeconds));

        var period = new X509PrivateKeyUsagePeriodExtension(null, _time);
        Assert.That(period.NotBefore, Is.Null);
        Assert.That(period.NotAfter, Is.EqualTo(_wholeSeconds));

        var nonce = new OcspNonceExtension();
        var otherNonce = new OcspNonceExtension();
        Assert.That(nonce.Nonce.Length, Is.EqualTo(32));
        Assert.That(nonce.Nonce.ToArray(), Is.Not.EqualTo(otherNonce.Nonce.ToArray()));
        Assert.That(
            new OcspPreferredSignatureAlgorithmsExtension([CertificateSignatureAlgorithm.RsaPssSha256]).Algorithms,
            Is.EqualTo(new[] { CertificateSignatureAlgorithm.RsaPssSha256 }));
    }

    [Test]
    public void SubjectKeyIdentifierMatchesRfc7093()
    {
        using CertificateKey key = CertificateKey.CreateEd25519(new byte[32]);
        using var sha256 = SHA256.Create();
        byte[] expected = [.. sha256.ComputeHash(key.PublicKey.KeyBits.ToArray()).Take(20)];

        Assert.That(new X509SubjectKeyIdentifierExtension(key.PublicKey).SubjectKeyIdentifierBytes.ToArray(), Is.EqualTo(expected));
    }

    [Test]
    public void AuthorityKeyIdentifierReadsIssuerAndSerialNumber()
    {
        byte[] value = new Bc.AuthorityKeyIdentifier([1, 2], new Bc.GeneralNames(_bcDirectory), Org.BouncyCastle.Math.BigInteger.ValueOf(300)).GetDerEncoded();
        X509AuthorityKeyIdentifierExtension extension = Decode<X509AuthorityKeyIdentifierExtension>(value);

        Assert.That(extension.KeyIdentifier!.Value.ToArray(), Is.EqualTo(new byte[] { 1, 2 }));
        Assert.That(extension.CertificateIssuer, Is.EqualTo(new[] { _directory }));
        Assert.That(extension.NamedIssuer, Is.EqualTo(_directory.DirectoryName));
        Assert.That(extension.SerialNumber!.Value.ToArray(), Is.EqualTo(new byte[] { 1, 44 }));
        Assert.That(Decode<X509AuthorityKeyIdentifierExtension>("3000").KeyIdentifier, Is.Null);
        AssertMalformed<X509AuthorityKeyIdentifierExtension>("3003820101");
    }

    [Test]
    public void AuthorityKeyIdentifierIsCreatedFromItsParts()
    {
        byte[] keyIdentifier = [1, 2];
        byte[] serialNumber = [1, 44];
        X509Name issuer = _directory.DirectoryName!;
        var full = X509AuthorityKeyIdentifierExtension.Create(keyIdentifier, issuer, serialNumber);
        byte[] expected = new Bc.AuthorityKeyIdentifier(keyIdentifier, new Bc.GeneralNames(_bcDirectory), Org.BouncyCastle.Math.BigInteger.ValueOf(300)).GetDerEncoded();

        Assert.That(full.RawData, Is.EqualTo(expected));
        Assert.That(new X509AuthorityKeyIdentifierExtension(expected).KeyIdentifier!.Value.ToArray(), Is.EqualTo(keyIdentifier));
        Assert.That(new X509AuthorityKeyIdentifierExtension(expected.AsSpan()).SerialNumber!.Value.ToArray(), Is.EqualTo(serialNumber));

        var fromExtension = X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier(new X509SubjectKeyIdentifierExtension(keyIdentifier, false));
        Assert.That(fromExtension.KeyIdentifier!.Value.ToArray(), Is.EqualTo(keyIdentifier));
        Assert.That(fromExtension.NamedIssuer, Is.Null);
        Assert.That(X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier(keyIdentifier).RawData, Is.EqualTo(fromExtension.RawData));

        var fromIssuer = X509AuthorityKeyIdentifierExtension.CreateFromIssuerNameAndSerialNumber(issuer, serialNumber);
        Assert.That(fromIssuer.KeyIdentifier, Is.Null);
        Assert.That(fromIssuer.NamedIssuer, Is.EqualTo(issuer));
        Assert.That(fromIssuer.SerialNumber!.Value.ToArray(), Is.EqualTo(serialNumber));
    }

    [Test]
    public void AuthorityKeyIdentifierNeedsKeyIdentifierOfCertificate()
    {
        using var key = new TestKey("Ed25519");
        using CertificateWithKey issuer = X509CertificateBuilder.ForSubject("CN=CA").ValidFor(days: 1).AsAuthority().SelfSign(key.Key);
        X509Certificate certificate = UncheckedCertificate.Issue("CN=version 1", key.Key, issuer);

        Assert.Throws<CryptographicException>(() => X509AuthorityKeyIdentifierExtension.CreateFromCertificate(certificate, true, false));
        Assert.That(
            X509AuthorityKeyIdentifierExtension.CreateFromCertificate(certificate, false, true).NamedIssuer, Is.EqualTo(issuer.Certificate.Subject));
    }

    [Test]
    public void EncodedValuesAreAccepted()
    {
        byte[] keyIdentifier = [4, 2, 1, 2];
        byte[] purposes = new X509EnhancedKeyUsageExtension(["1.2.3"]).RawData;
        byte[] access = new X509AuthorityInformationAccessExtension(["http://example.com/o"], null).RawData;

        Assert.That(
            new X509SubjectKeyIdentifierExtension(new AsnEncodedData(keyIdentifier), true).SubjectKeyIdentifierBytes.ToArray(), Is.EqualTo(new byte[] { 1, 2 }));
        Assert.That(
            new X509EnhancedKeyUsageExtension(new AsnEncodedData(new Oid(X509EnhancedKeyUsageExtension.ExtensionOid), purposes), false).Purposes,
            Is.EqualTo(new[] { "1.2.3" }));
        Assert.That(new X509AuthorityInformationAccessExtension(access).EnumerateOcspUris(), Is.EqualTo(new[] { "http://example.com/o" }));
        Assert.That(new X509AuthorityInformationAccessExtension(access.AsSpan()).EnumerateCAIssuersUris(), Is.Empty);

        var oid = new Oid("1.2.3");
        Assert.That(new X509Extension(oid, keyIdentifier, true).OidValue, Is.EqualTo("1.2.3"));
        Assert.That(new X509Extension(oid, keyIdentifier.AsSpan(), true).RawData, Is.EqualTo(keyIdentifier));
    }

    [Test]
    public void RelativeDistributionPointNameIsRead()
    {
        var point = new Bc.DistributionPoint(
            new Bc.DistributionPointName(Bc.DistributionPointName.NameRelativeToCrlIssuer, new DerSet(new DerSequence(Bc.X509Name.CN, new DerUtf8String("CRL 1")))), null, null);
        X509DistributionPoint decoded = Decode<X509CrlDistributionPointsExtension>(new Bc.CrlDistPoint([point]).GetDerEncoded()).DistributionPoints[0];

        Assert.That(decoded.FullName, Is.Empty);
        Assert.That(decoded.RelativeName.Single().Value, Is.EqualTo("CRL 1"));
    }

    [Test]
    public void UserNoticeWithReferenceIsRead()
    {
        // The notice reference has the organization "A" and the number 1, and the text is a BMPString.
        X509PolicyQualifier qualifier = Decode<X509CertificatePoliciesExtension>(
            "3024302206022A03301C301A06082B06010505070202300E30080C014130030201011E020042").Policies[0].Qualifiers[0];

        Assert.That(qualifier.NoticeText, Is.EqualTo("B"));
    }

    [Test]
    public void SignedCertificateTimestampsAreRead()
    {
        IReadOnlyList<X509SignedCertificateTimestamp> timestamps = new X509SignedCertificateTimestampsExtension(_timestampList).Timestamps;

        Assert.That(timestamps, Has.Count.EqualTo(2));
        Assert.That(timestamps[0].LogId.ToArray(), Is.EqualTo(Enumerable.Repeat((byte)7, 32)));
        Assert.That(timestamps[0].Timestamp, Is.EqualTo(_time));
        Assert.That(timestamps[0].Extensions.ToArray(), Is.EqualTo(new byte[] { 9 }));
        Assert.That(timestamps[0].HashAlgorithm, Is.EqualTo(4));
        Assert.That(timestamps[0].SignatureAlgorithm, Is.EqualTo(3));
        Assert.That(timestamps[0].Signature.ToArray(), Is.EqualTo(new byte[] { 1, 2 }));
        Assert.That(timestamps[1].Version, Is.EqualTo(1));
        Assert.That(timestamps[1].Encoded.ToArray(), Is.EqualTo(new byte[] { 1, 0xFF }));
    }

    [Test]
    public void PlatformExtensionsAreRead()
    {
        Assert.That(
            Read<X509KeyUsageExtension>(new Platform.X509KeyUsageExtension(
                Platform.X509KeyUsageFlags.KeyAgreement | Platform.X509KeyUsageFlags.DecipherOnly | Platform.X509KeyUsageFlags.EncipherOnly, true)).KeyUsages,
            Is.EqualTo(X509KeyUsageFlags.KeyAgreement | X509KeyUsageFlags.DecipherOnly | X509KeyUsageFlags.EncipherOnly));
        Assert.That(Read<X509BasicConstraintsExtension>(new Platform.X509BasicConstraintsExtension(true, true, 4, true)).PathLengthConstraint, Is.EqualTo(4));
        Assert.That(Read<X509BasicConstraintsExtension>(new Platform.X509BasicConstraintsExtension(false, false, 0, true)).CertificateAuthority, Is.False);
        Assert.That(
            Read<X509EnhancedKeyUsageExtension>(new Platform.X509EnhancedKeyUsageExtension([new Oid("1.2.3")], true)).Purposes, Is.EqualTo(new[] { "1.2.3" }));
        Assert.That(
            Read<X509SubjectKeyIdentifierExtension>(new Platform.X509SubjectKeyIdentifierExtension([1, 2], false)).SubjectKeyIdentifierBytes.ToArray(),
            Is.EqualTo(new byte[] { 1, 2 }));

#if !NET462
        var builder = new Platform.SubjectAlternativeNameBuilder();
        builder.AddIpAddress(IPAddress.IPv6Loopback);
        builder.AddUserPrincipalName("user@example.com");
        Assert.That(
            Read<X509SubjectAlternativeNameExtension>(builder.Build()).Names,
            Is.EqualTo(new[] { X509GeneralName.FromIPAddress(IPAddress.IPv6Loopback), X509GeneralName.FromUserPrincipalName("user@example.com") }));
#endif

        static T Read<T>(Platform.X509Extension extension) where T : X509Extension => Decode<T>(extension.RawData);
    }

    [Test]
    public void InvalidArgumentsAreRejected()
    {
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier([]));
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.CreateFromIssuerNameAndSerialNumber(_directory.DirectoryName!, []));
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.CreateFromIssuerNameAndSerialNumber(_directory.DirectoryName!, [0, 1]));
        AssertInvalid(() => new X509SubjectKeyIdentifierExtension([], false));
        AssertInvalid(() => new X509SubjectKeyIdentifierExtension("", false));
        AssertInvalid(() => new X509SubjectKeyIdentifierExtension("010", false));
        AssertInvalid(() => new X509SubjectKeyIdentifierExtension("0x", false));
        AssertInvalid(() => new X509AuthorityInformationAccessExtension([], null));
        AssertInvalid(() => new X509AuthorityInformationAccessExtension(["example.com"], null));
        AssertInvalid(() => new X509KeyUsageExtension(X509KeyUsageFlags.None));
        AssertInvalid(() => new X509KeyUsageExtension((X509KeyUsageFlags)(1 << 14)));
        AssertInvalid(() => new X509PrivateKeyUsagePeriodExtension(null, null));
        AssertInvalid(() => new X509PrivateKeyUsagePeriodExtension(_time, _time.AddDays(-1)));
        AssertInvalid(() => new X509CertificatePoliciesExtension([]));
        AssertInvalid(() => new X509CertificatePoliciesExtension([new("1.2.3"), new("1.2.3")]));
        AssertInvalid(() => X509PolicyQualifier.FromCpsUri("example.com"));
        AssertInvalid(() => X509PolicyQualifier.FromUserNotice(new string('a', 201)));
        AssertInvalid(() => new X509PolicyMapping("1.2.3", X509PolicyInformation.OidAnyPolicy));
        AssertInvalid(() => new X509SubjectAlternativeNameExtension(Array.Empty<X509GeneralName>()));
        AssertInvalid(() => new X509SubjectAlternativeNameExtension((IEnumerable<X509GeneralName>)null!));
        AssertInvalid(() => new X509SubjectAlternativeNameExtension([null!]));
        AssertInvalid(() => new X509BasicConstraintsExtension(false, true, 0, true));
        AssertInvalid(() => X509BasicConstraintsExtension.CreateForCertificateAuthority(-1));
        AssertInvalid(() => new X509BasicConstraintsExtension(true, false, 0, false));
        AssertInvalid(() => new X509NameConstraintsExtension(null));
        AssertInvalid(() => new X509NameConstraintsExtension([]));
        AssertInvalid(() => X509NameConstraint.FromIPNetwork(IPAddress.Parse("10.1.0.0"), 8));
        AssertInvalid(() => X509NameConstraint.FromIPNetwork(IPAddress.Loopback, 33));
        AssertInvalid(() => X509NameConstraint.FromUriHost("http://example.com"));
        AssertInvalid(() => new X509PolicyConstraintsExtension(null, null));
        AssertInvalid(() => new X509PolicyConstraintsExtension(-1, null));
        AssertInvalid(() => new X509InhibitAnyPolicyExtension(-1));
        AssertInvalid(() => new X509EnhancedKeyUsageExtension(["no oid"]));
        AssertInvalid(() => new X509EnhancedKeyUsageExtension([X509EnhancedKeyUsageExtension.OidAnyExtendedKeyUsage], critical: true));
        AssertInvalid(() => new X509DistributionPoint(null));
        AssertInvalid(() => new X509DistributionPoint([_uri], CrlReasons.None));
        AssertInvalid(() => new X509TlsFeatureExtension([65536]));
        AssertInvalid(() => new X509SignedCertificateTimestampsExtension([0, 0]));
        AssertInvalid(() => new X509CrlNumberExtension(-1));
        AssertInvalid(() => new X509CrlNumberExtension(BigInteger.Pow(2, 159)));
        AssertInvalid(() => new X509IssuingDistributionPointExtension());
        AssertInvalid(() => new X509IssuingDistributionPointExtension(scope: (X509CrlScope)4));
        AssertInvalid(() => new X509CrlReasonExtension(X509RevocationReason.Unspecified));
        AssertInvalid(() => new X509CrlReasonExtension((X509RevocationReason)7));
        AssertInvalid(() => new OcspNonceExtension([]));
        AssertInvalid(() => new OcspNonceExtension(new byte[129]));
        AssertInvalid(() => new OcspCrlReferencesExtension());
        AssertInvalid(() => new X509Extension("no oid", [], false));
        AssertInvalid(() => new X509Extension((string)null!, [], false));
        AssertInvalid(() => new X509Extension((Oid)null!, [], false));
        AssertInvalid(() => new X509Extension(new Oid(), [], false));
        AssertInvalid(() => new X509Extension("1.2.3", (byte[])null!, false));
        AssertInvalid(() => new X509Extension(new AsnEncodedData([5, 0]), false));
        AssertInvalid(() => new X509KeyUsageExtension(new AsnEncodedData(new Oid("1.2.3"), [3, 2, 1, 6]), false));
        AssertInvalid(() => new X509KeyUsageExtension((AsnEncodedData)null!, false));
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier((byte[])null!));
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier((X509SubjectKeyIdentifierExtension)null!));
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.CreateFromIssuerNameAndSerialNumber(null!, [1]));
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.CreateFromIssuerNameAndSerialNumber(_directory.DirectoryName!, (byte[])null!));
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.Create([], _directory.DirectoryName!, [1]));
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.Create([1], null!, [1]));
        AssertInvalid(() => X509AuthorityKeyIdentifierExtension.CreateFromCertificate(null!, true, true));
        AssertInvalid(() => new X509SubjectKeyIdentifierExtension((byte[])null!, false));
        AssertInvalid(() => new X509SubjectKeyIdentifierExtension((string)null!, false));
        AssertInvalid(() => new X509SubjectKeyIdentifierExtension((CertificatePublicKey)null!));
        AssertInvalid(() => new X509EnhancedKeyUsageExtension((OidCollection)null!, false));
        AssertInvalid(() => new X509EnhancedKeyUsageExtension(new OidCollection { new Oid() }, false));
        var access = new X509AuthorityInformationAccessExtension(["http://example.com/o"], null);
        AssertInvalid(() => access.EnumerateUris((string)null!));
        AssertInvalid(() => access.EnumerateUris((Oid)null!));
        AssertInvalid(() => access.EnumerateUris(new Oid()));
        AssertInvalid(() => new X509ExtensionCollection(null!));
        AssertInvalid(() => new X509ExtensionCollection([null!]));
        AssertInvalid(() => new X509ExtensionCollection([]).GetCriticalExtensionsExcept(null!));

        static void AssertInvalid(Func<object> create) => Assert.That(() => create(), Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public void ForbiddenValuesAreRejected()
    {
        AssertMalformed<X509PrivateKeyUsagePeriodExtension>("3000");
        AssertMalformed<X509PrivateKeyUsagePeriodExtension>("3013A011180F32303331303230333034303530365A");
        AssertMalformed<X509CertificatePoliciesExtension>("3000");
        AssertMalformed<X509CertificatePoliciesExtension>("300C300406022A03300406022A03");
        AssertMalformed<X509PolicyMappingsExtension>("300C300A06022A030604551D2000");
        AssertMalformed<X509SubjectAlternativeNameExtension>("3000");
        AssertMalformed<X509BasicConstraintsExtension>("30060101FF0201FF");
        AssertMalformed<X509NameConstraintsExtension>("3000");
        AssertMalformed<X509NameConstraintsExtension>("300AA0083006820161800101");
        AssertMalformed<X509NameConstraintsExtension>("300AA0083006870401020304");
        AssertMalformed<X509PolicyConstraintsExtension>("3000");
        AssertMalformed<X509CrlDistributionPointsExtension>("3006300481020640");
        AssertMalformed<X509CrlNumberExtension>("0201FF");
        AssertMalformed<X509CrlNumberExtension>("0215" + "01" + new string('0', 40));
        AssertMalformed<X509IssuingDistributionPointExtension>("3000");
        AssertMalformed<X509IssuingDistributionPointExtension>("30068101FF8201FF");
        AssertMalformed<X509CrlReasonExtension>("0A0107");
        AssertMalformed<OcspNonceExtension>("0400");

        Assert.That(Decode<X509CrlNumberExtension>("0214" + "01" + new string('0', 38)).Number, Is.EqualTo(BigInteger.Pow(2, 152)));
        Assert.That(Decode<X509BasicConstraintsExtension>("3003010100").CertificateAuthority, Is.False);
    }

    [TestCaseSource(nameof(Examples))]
    public void PropertiesOfMalformedExtensionThrow(X509Extension extension, byte[] expected, bool critical)
    {
        X509Extension malformed = new X509ExtensionCollection([new X509Extension(extension.OidValue, [1], critical)])[0];

        Assert.That(malformed, Is.TypeOf(extension.GetType()));
        Assert.That(malformed.OidValue, Is.EqualTo(extension.OidValue));
        Assert.That(malformed.RawDataMemory.ToArray(), Is.EqualTo(new byte[] { 1 }));
        Assert.That(malformed.Critical, Is.EqualTo(critical));
        foreach (PropertyInfo property in extension.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            Assert.That(
                () => property.GetValue(malformed),
                Throws.TypeOf<TargetInvocationException>().With.InnerException.TypeOf<CryptographicException>(),
                property.Name);
        }
    }

    [Test]
    public void MembersOfPlatformHaveTheSameValues()
    {
        using var caKey = new TestKey("RSA");
        X509Certificate certificate = X509CertificateBuilder.ForSubject("CN=CA").ValidFor(days: 1).AsAuthority().SelfSign(caKey.Key).Certificate;
        using var platform = new Platform.X509Certificate2(certificate.RawDer.ToArray());

        AssertSame(new X509SubjectKeyIdentifierExtension("0a0B", false), new Platform.X509SubjectKeyIdentifierExtension("0a0B", false));
        Assert.That(new X509SubjectKeyIdentifierExtension("0a0B", false).SubjectKeyIdentifier, Is.EqualTo("0A0B"));
        foreach (Platform.X509SubjectKeyIdentifierHashAlgorithm algorithm in Enum.GetValues(typeof(Platform.X509SubjectKeyIdentifierHashAlgorithm)))
        {
            AssertSame(
                new X509SubjectKeyIdentifierExtension(certificate.PublicKey!, (X509SubjectKeyIdentifierHashAlgorithm)algorithm, false),
                new Platform.X509SubjectKeyIdentifierExtension(platform.PublicKey, algorithm, false));
        }

        AssertSame(new X509BasicConstraintsExtension(true, false, 0, true), new Platform.X509BasicConstraintsExtension(true, false, 0, true));
        AssertSame(new X509BasicConstraintsExtension(true, true, 0, true), new Platform.X509BasicConstraintsExtension(true, true, 0, true));
        AssertSame(new X509BasicConstraintsExtension(false, false, 0, false), new Platform.X509BasicConstraintsExtension(false, false, 0, false));
        var purposes = new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.2.3") }, true);
        AssertSame(purposes, new Platform.X509EnhancedKeyUsageExtension([new Oid("1.2.3")], true));
        Assert.That(purposes.EnhancedKeyUsages[0].Value, Is.EqualTo("1.2.3"));

        foreach (X509KeyUsageFlags flag in Enum.GetValues(typeof(X509KeyUsageFlags)))
        {
            Assert.That(flag.ToString(), Is.EqualTo(((Platform.X509KeyUsageFlags)flag).ToString()));
            if (flag == X509KeyUsageFlags.None) continue;

            var usage = new Platform.X509KeyUsageExtension((Platform.X509KeyUsageFlags)flag, false);
            AssertSame(new X509KeyUsageExtension(flag, false), usage);
            Assert.That(new X509KeyUsageExtension(usage, false).KeyUsages, Is.EqualTo(flag));
        }

#if NET8_0_OR_GREATER
        foreach ((bool key, bool issuer) in new[] { (true, true), (true, false), (false, true), (false, false) })
        {
            AssertSame(
                X509AuthorityKeyIdentifierExtension.CreateFromCertificate(certificate, key, issuer),
                Platform.X509AuthorityKeyIdentifierExtension.CreateFromCertificate(platform, key, issuer));
        }

        var authority = X509AuthorityKeyIdentifierExtension.Create([1, 2], certificate.Issuer, [0x12, 0x34]);
        var platformAuthority = Platform.X509AuthorityKeyIdentifierExtension.Create([1, 2], platform.IssuerName, [0x12, 0x34]);
        AssertSame(authority, platformAuthority);
        Assert.That(authority.RawIssuer!.Value.ToArray(), Is.EqualTo(platformAuthority.RawIssuer!.Value.ToArray()));
        Assert.That(authority.NamedIssuer!.Encoded.ToArray(), Is.EqualTo(platformAuthority.NamedIssuer!.RawData));
        Assert.That(authority.SerialNumber!.Value.ToArray(), Is.EqualTo(platformAuthority.SerialNumber!.Value.ToArray()));

        string[] ocsp = ["http://example.com/o"];
        string[] issuers = ["http://example.com/a", "http://example.com/b"];
        var access = new X509AuthorityInformationAccessExtension(ocsp, issuers);
        AssertSame(access, new Platform.X509AuthorityInformationAccessExtension(ocsp, issuers));
        Assert.That(access.EnumerateOcspUris(), Is.EqualTo(ocsp));
        Assert.That(access.EnumerateCAIssuersUris(), Is.EqualTo(issuers));
        Assert.That(access.EnumerateUris(new Oid(X509AccessDescription.OidOcsp)), Is.EqualTo(ocsp));
#endif

        var names = new X509SubjectAlternativeNameExtension(
            new X509SubjectAlternativeNameExtension([X509GeneralName.FromDnsName("example.com"), X509GeneralName.FromIPAddress(IPAddress.Loopback), _uri]).RawData);
        Assert.That(names.EnumerateDnsNames(), Is.EqualTo(new[] { "example.com" }));
        Assert.That(names.EnumerateIPAddresses(), Is.EqualTo(new[] { IPAddress.Loopback }));

        static void AssertSame(X509Extension extension, Platform.X509Extension platform)
        {
            Assert.That(extension.Oid.Value, Is.EqualTo(platform.Oid!.Value));
            Assert.That(extension.RawData, Is.EqualTo(platform.RawData));
            Assert.That(extension.Critical, Is.EqualTo(platform.Critical));
            Assert.That(new X509Extension(platform, platform.Critical).OidValue, Is.EqualTo(extension.OidValue));
        }
    }

    [Test]
    public void CollectionFindsTypedExtensions()
    {
        var timestamps = new X509SignedCertificateTimestampsExtension(_timestampList, forOcsp: true);
        var extensions = new X509ExtensionCollection([
            new X509Extension(X509KeyUsageExtension.ExtensionOid, [3, 2, 1, 6], true),
            new X509Extension(X509OcspNoCheckExtension.ExtensionOid, [1], false),
            new X509PrecertificatePoisonExtension(),
            timestamps
        ]);

        Assert.That(extensions.Get<X509KeyUsageExtension>()!.KeyUsages, Is.EqualTo(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign));
        Assert.That(extensions.Get<X509SignedCertificateTimestampsExtension>(), Is.SameAs(timestamps));
        Assert.That(extensions.Get<X509CrlNumberExtension>(), Is.Null);
        Assert.That(extensions.OfType<X509KeyUsageExtension>().Single(), Is.SameAs(extensions[X509KeyUsageExtension.ExtensionOid]));
        Assert.That(extensions["1.2.3"], Is.Null);
        Assert.Throws<CryptographicException>(() => extensions.Get<X509OcspNoCheckExtension>());
        Assert.Throws<NotSupportedException>(() => extensions.Get<X509Extension>());
        Assert.Throws<ArgumentException>(() => X509KeyUsageExtension.Decode(extensions[1]));
        Assert.Throws<ArgumentNullException>(() => X509KeyUsageExtension.Decode(null!));
        Assert.That(extensions.GetCriticalExtensionsExcept(X509KeyUsageExtension.ExtensionOid), Is.EqualTo(new[] { extensions[2] }));
    }

#if NET8_0_OR_GREATER
    [Test]
    public void LookupDoesNotAllocate()
    {
        var extensions = new X509ExtensionCollection([new X509Extension(X509KeyUsageExtension.ExtensionOid, [3, 2, 1, 6], true), new X509OcspNoCheckExtension()]);
        _ = extensions.Get<X509OcspNoCheckExtension>();
        _ = extensions.Get<X509CrlNumberExtension>();

        long before = GC.GetAllocatedBytesForCurrentThread();
        X509Extension? found = extensions.Get<X509OcspNoCheckExtension>();
        X509Extension? missing = extensions.Get<X509CrlNumberExtension>();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(found, Is.SameAs(extensions[1]));
        Assert.That(missing, Is.Null);
        Assert.That(allocated, Is.Zero);
    }
#endif

#if !NET462
    [Test]
    public void PrecertificateIsNotValid()
    {
        using RSA rsa = RSA.Create(2048);
        var request = new Platform.CertificateRequest("CN=Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        Assert.That(Validate(), Is.EqualTo(ChainValidationStatus.Valid));

        var poison = new X509PrecertificatePoisonExtension();
        request.CertificateExtensions.Add(new Platform.X509Extension(poison.OidValue, poison.RawDataMemory.ToArray(), poison.Critical));
        Assert.That(Validate(), Is.EqualTo(ChainValidationStatus.Precertificate));

        ChainValidationStatus Validate()
        {
            using Platform.X509Certificate2 platform = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            X509Certificate certificate = X509CertificateParser.ParseDer(platform.RawData);
            ChainValidationOptions options = ChainValidationOptions.WithoutPurpose();
            options.TrustAnchors = [certificate];
            return X509ChainValidator.Validate(certificate, options).Status;
        }
    }
#endif

    private static T Decode<T>(string hex) where T : X509Extension => Decode<T>(Org.BouncyCastle.Utilities.Encoders.Hex.Decode(hex));

    private static T Decode<T>(byte[] value) where T : X509Extension
    {
        string oid = (string)typeof(T).GetField("ExtensionOid")!.GetRawConstantValue()!;
        return new X509ExtensionCollection([new X509Extension(oid, value, false)]).Get<T>()!;
    }

    private static void AssertMalformed<T>(string hex) where T : X509Extension =>
        Assert.Throws<CryptographicException>(() => Decode<T>(hex), $"{typeof(T).Name} {hex}");

    private static Bc.GeneralSubtree Subtree(int tag, string name) => new(new Bc.GeneralName(tag, name));

    private static byte[] EncodeTimestampList()
    {
        byte[] time = BitConverter.GetBytes(_time.ToUnixTimeMilliseconds());
        if (BitConverter.IsLittleEndian) Array.Reverse(time);
        byte[] first = [0, .. Enumerable.Repeat((byte)7, 32), .. time, 0, 1, 9, 4, 3, 0, 2, 1, 2];
        byte[] list = [0, (byte)first.Length, .. first, 0, 2, 1, 0xFF];
        return [0, (byte)list.Length, .. list];
    }
}

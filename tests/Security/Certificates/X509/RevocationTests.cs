// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

/// <summary>
/// Path validation with CRLs and OCSP responses.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class RevocationTests
{
    private const X509KeyUsageFlags AuthorityUsage =
        X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign | X509KeyUsageFlags.DigitalSignature;

    private const ChainValidationStatus Unknown = ChainValidationStatus.RevocationStatusUnknown;
    private const ChainValidationStatus Revoked = ChainValidationStatus.Revoked;
    private const ChainValidationStatus Invalid = ChainValidationStatus.InvalidRevocationInformation;

    private static readonly DateTimeOffset _now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    private static readonly DateTimeOffset _start = _now.AddDays(-1);

    private static readonly CertificateWithKey _root = CreateAuthority("CN=Root", 1);
    private static readonly CertificateWithKey _otherRoot = CreateAuthority("CN=Other root", 2);
    private static readonly CertificateWithKey _ca = CreateAuthority("CN=CA", 3, _root);
    private static readonly CertificateWithKey _crlIssuer = CreateAuthority("CN=CRL issuer", 4, _root);
    private static readonly X509Certificate _leaf = Leaf().Certificate;
    private static readonly X509Crl _rootCrl = Crl().IssueFrom(_root);
    private static readonly X509Crl _caCrl = Crl().IssueFrom(_ca);

    private static readonly X509IssuingDistributionPointExtension _indirect = new(isIndirect: true);

    [OneTimeTearDown]
    public void DisposeKeys()
    {
        _root.Dispose();
        _otherRoot.Dispose();
        _ca.Dispose();
        _crlIssuer.Dispose();
    }

    [Test]
    public void EveryCertificateNeedsStatus()
    {
        AssertStatus(Options(_rootCrl, _caCrl), 0, 0);
        AssertStatus(Options(_caCrl, _rootCrl, _rootCrl), 0, 0);
        AssertStatus(Options(_rootCrl), Unknown, 0);
        AssertStatus(Options(_caCrl), 0, Unknown);
        AssertStatus(Options(), Unknown, Unknown);

        ChainValidationResult result = X509ChainValidator.Validate(_leaf, Options(_rootCrl, _caCrl));
        Assert.That(result.Elements.Select(e => e.RevocationState), Is.EqualTo(new[] {
            CertificateRevocationState.NotRevoked, CertificateRevocationState.NotRevoked, CertificateRevocationState.Unknown
        }));
    }

    [Test]
    public void RevokedLeafIsRejected(
        [Values(X509RevocationReason.Unspecified, X509RevocationReason.CertificateHold)] X509RevocationReason reason,
        [Values] RevocationRequirement requirement,
        [Values] bool usesOcsp)
    {
        // The date does not matter, only that it is reported.
        DateTimeOffset date = _now.AddDays(1);
        ChainValidationOptions options = usesOcsp ? Options(_rootCrl) : Options(_rootCrl, Crl().Revoke(_leaf, date, reason).IssueFrom(_ca));
        if (usesOcsp) options.OcspResponses = [Response().Revoked(Id(_leaf), date, reason).SignFrom(_ca)];
        options.Revocation = requirement;

        ChainElement element = X509ChainValidator.Validate(_leaf, options).Elements[0];

        bool isChecked = requirement != RevocationRequirement.None;
        Assert.That(element.Status, Is.EqualTo(isChecked ? Revoked : ChainValidationStatus.Valid));
        Assert.That(element.RevocationState, Is.EqualTo(isChecked ? CertificateRevocationState.Revoked : CertificateRevocationState.Unknown));
        Assert.That(element.RevocationReason, Is.EqualTo(isChecked ? reason : (X509RevocationReason?)null));
        Assert.That(element.RevocationDate, Is.EqualTo(isChecked ? date : (DateTimeOffset?)null));
    }

    [Test]
    public void RevokedAuthorityCannotVouchForLeaf()
    {
        ChainValidationOptions options = Options(Crl().Revoke(_ca.Certificate, _start).IssueFrom(_root), _caCrl);
        AssertStatus(options, Unknown, Revoked);

        options.Revocation = RevocationRequirement.WhenKnown;
        AssertStatus(options, 0, Revoked);
    }

    [Test]
    public void MissingStatusIsAllowedWhenKnown()
    {
        ChainValidationOptions options = Options();
        options.Revocation = RevocationRequirement.WhenKnown;

        ChainValidationResult result = X509ChainValidator.Validate(_leaf, options);

        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Elements.Select(e => e.RevocationState), Is.All.EqualTo(CertificateRevocationState.Unknown));
    }

    [Test]
    public void RevokedFromAnySourceWins([Values] bool isInCrl)
    {
        X509Crl crl = (isInCrl ? Crl().Revoke(_leaf, _start) : Crl()).IssueFrom(_ca);
        ChainValidationOptions options = Options(_rootCrl, _caCrl, crl);
        options.OcspResponses = [
            Response().Good(Id(_leaf)).SignFrom(_ca),
            (isInCrl ? Response().Good(Id(_leaf)) : Response().Revoked(Id(_leaf), _start)).SignFrom(_ca)
        ];

        AssertStatus(options, Revoked, 0);
    }

    [Test]
    public void UnusableCrlsAreIgnored()
    {
        CertificateWithKey sameName = CreateAuthority("CN=CA", 5, _otherRoot);
        byte[] changed = _caCrl.ExportDer();
        changed[^1] ^= 1;
        X509Extension unknown = new("1.2.3", [5, 0], critical: true);

        Check(X509CrlParser.ParseDer(changed));
        Check(Crl().Revoke(_leaf, _start).IssueFrom(sameName), sameName.Certificate);
        Check(Crl().WithExtension(unknown).Revoke(_leaf, _start).IssueFrom(_ca));
        Check(X509CrlBuilder.WithNumber(1).ValidBetween(_start.AddDays(-1), _now.AddHours(-1)).Revoke(_leaf, _start).IssueFrom(_ca));
        Check(X509CrlBuilder.WithNumber(1).ValidBetween(_now.AddHours(1), _now.AddDays(1)).Revoke(_leaf, _start).IssueFrom(_ca));

        static void Check(X509Crl crl, params X509Certificate[] intermediates)
        {
            AssertStatus(Create(crl), Unknown, 0);
            AssertStatus(Create(crl, _caCrl), 0, 0);

            ChainValidationOptions Create(params X509Crl[] crls)
            {
                ChainValidationOptions options = Options([_rootCrl, .. crls]);
                options.TrustAnchors = [_root.Certificate, _otherRoot.Certificate];
                options.Intermediates = [.. intermediates, _ca.Certificate];
                return options;
            }
        }
    }

    [Test]
    public void ClockToleranceAppliesToRevocationInformation([Values] bool isEarly, [Values] bool usesOcsp)
    {
        DateTimeOffset from = isEarly ? _now.AddMinutes(1) : _start;
        DateTimeOffset to = isEarly ? _now.AddDays(1) : _now.AddMinutes(-1);
        ChainValidationOptions options = usesOcsp
            ? Options(_rootCrl)
            : Options(_rootCrl, X509CrlBuilder.WithNumber(1).ValidBetween(from, to).IssueFrom(_ca));
        if (usesOcsp) options.OcspResponses = [OcspResponseBuilder.ValidBetween(from, to).Good(Id(_leaf)).SignFrom(_ca)];

        AssertStatus(options, Unknown, 0);
        options.ClockTolerance = TimeSpan.FromMinutes(1);
        AssertStatus(options, 0, 0);
    }

#pragma warning disable CS0618 // the legacy API is tested here
    [Test]
    public void LegacySignatureNeedsOption([Values] bool usesOcsp)
    {
        using RSA rsa = TestKey.ImportRsa("RSA");
        using CertificateKey key = CertificateKey.CreateLegacy(rsa);
        CertificateWithKey root = Validity("CN=Root").AsAuthority().WithKeyUsage(AuthorityUsage).SelfSign(key);
        X509Certificate leaf = Leaf(root).Certificate;
        ChainValidationOptions options = usesOcsp
            ? Options()
            : Options(Crl().SignedWith(CertificateSignatureAlgorithm.RsaPkcs1Sha1).IssueFrom(root));
        if (usesOcsp) options.OcspResponses = [Response().Good(Id(leaf, root)).SignedWith(CertificateSignatureAlgorithm.RsaPkcs1Sha1).SignFrom(root)];
        options.TrustAnchors = [root.Certificate];

        Assert.That(X509ChainValidator.Validate(leaf, options).Status, Is.EqualTo(Unknown));
        options.AllowLegacyAlgorithms = true;
        Assert.That(X509ChainValidator.Validate(leaf, options).IsValid, Is.True);
    }
#pragma warning restore CS0618

    [Test]
    public void IssuerOfCrlNeedsValidPathToSameAnchor()
    {
        X509Certificate leaf = LeafWithCrlIssuer(_crlIssuer.Certificate.Subject);
        CertificateWithKey foreignIssuer = CreateAuthority("CN=CRL issuer", 4, _otherRoot);
        X509Crl crl = Crl().WithIssuingDistributionPoint(_indirect).IssueFrom(_crlIssuer);
        X509Crl foreignCrl = Crl().IssueFrom(_otherRoot);

        AssertLeaf(0, _crlIssuer.Certificate, _rootCrl);
        AssertLeaf(Unknown, _crlIssuer.Certificate, Crl().Revoke(_crlIssuer.Certificate, _start).IssueFrom(_root));
        AssertLeaf(Unknown, foreignIssuer.Certificate, _rootCrl);

        void AssertLeaf(ChainValidationStatus expected, X509Certificate issuer, X509Crl rootCrl)
        {
            ChainValidationOptions options = Options(rootCrl, foreignCrl, crl);
            options.TrustAnchors = [_root.Certificate, _otherRoot.Certificate];
            options.Intermediates = [_ca.Certificate, issuer];
            Assert.That(X509ChainValidator.Validate(leaf, options).Elements.Select(e => e.Status), Is.EqualTo(new[] { expected, default, default }));
        }
    }

    [Test]
    public void IssuerOfCrlWithUnknownStatusIsUsedWhenKnown()
    {
        X509Certificate leaf = LeafWithCrlIssuer(_crlIssuer.Certificate.Subject);
        ChainValidationOptions options = Options(Crl().WithIssuingDistributionPoint(_indirect).Revoke(leaf, _start).IssueFrom(_crlIssuer));
        options.Intermediates = [_ca.Certificate, _crlIssuer.Certificate];

        Assert.That(X509ChainValidator.Validate(leaf, options).Elements[0].Status, Is.EqualTo(Unknown));
        options.Revocation = RevocationRequirement.WhenKnown;
        Assert.That(X509ChainValidator.Validate(leaf, options).Elements[0].Status, Is.EqualTo(Revoked));
    }

    [Test]
    public void ReasonsOfSeveralCrlsAreCombined()
    {
        CrlReasons[] reasons = [.. Enumerable.Range(1, 8).Select(i => (CrlReasons)(1 << i))];
        X509Crl[] crls = [.. reasons.Select(reason => Crl().WithIssuingDistributionPoint(new(onlySomeReasons: reason)).IssueFrom(_ca))];

        AssertStatus(Options([_rootCrl, .. crls]), 0, 0);
        for (int i = 0; i < crls.Length; i++)
        {
            AssertStatus(Options([_rootCrl, .. crls.Where((_, index) => index != i)]), Unknown, 0);
        }
    }

    [Test]
    public void DeltaCrlsAreUsed()
    {
        X509Crl held = Crl(10).Revoke(_leaf, _start, X509RevocationReason.CertificateHold).IssueFrom(_ca);
        X509Crl removed = Crl(12).AsDeltaOf(10).Revoke(_leaf, _start, X509RevocationReason.RemoveFromCrl).IssueFrom(_ca);
        X509Crl revoked = Crl(13).AsDeltaOf(10).Revoke(_leaf, _start).IssueFrom(_ca);
        X509Crl laterBase = Crl(15).AsDeltaOf(14).Revoke(_leaf, _start).IssueFrom(_ca);

        AssertStatus(Options(_rootCrl, held, removed), 0, 0);
        AssertStatus(Options(_rootCrl, removed, revoked, held), Revoked, 0);
        AssertStatus(Options(_rootCrl, removed), Unknown, 0);
        AssertStatus(Options(_rootCrl, revoked), Revoked, 0);
        AssertStatus(Options(_rootCrl, Crl(10).IssueFrom(_ca), laterBase), Revoked, 0);

        // The complete CRL is newer.
        AssertStatus(Options(_rootCrl, Crl(14).IssueFrom(_ca), revoked), 0, 0);
    }

    [Test]
    public void DelegatedResponderIsChecked()
    {
        CertificateWithKey withNoCheck = Responder("CN=R1", 11, hasNoCheck: true);
        CertificateWithKey responder = Responder("CN=R2", 12, hasNoCheck: false);
        CertificateWithKey ofOtherCa = Responder("CN=R3", 13, hasNoCheck: true, _root);

        AssertStatus(Create(withNoCheck, _rootCrl), 0, 0);
        AssertStatus(Create(ofOtherCa, _rootCrl), Unknown, 0);
        AssertStatus(Create(responder, _rootCrl), Unknown, 0);

        // The CRL is only about the responder.
        X509IssuingDistributionPointExtension point = new([X509GeneralName.FromUri("http://example.com/responder")]);
        CertificateWithKey withPoint = Responder("CN=R4", 14, hasNoCheck: false, extension: new X509CrlDistributionPointsExtension([new(point.FullName)]));
        AssertStatus(Create(withPoint, _rootCrl), Unknown, 0);
        AssertStatus(Create(withPoint, _rootCrl, Crl().WithIssuingDistributionPoint(point).IssueFrom(_ca)), 0, 0);
        AssertStatus(Create(withPoint, _rootCrl, Crl().WithIssuingDistributionPoint(point).Revoke(withPoint.Certificate, _start).IssueFrom(_ca)), Unknown, 0);

        ChainValidationOptions options = Create(responder, _rootCrl);
        options.Revocation = RevocationRequirement.WhenKnown;
        Assert.That(X509ChainValidator.Validate(_leaf, options).Elements[0].RevocationState, Is.EqualTo(CertificateRevocationState.NotRevoked));

        options = Create(ofOtherCa, _rootCrl);
        options.TrustedResponders = [ofOtherCa.Certificate];
        AssertStatus(options, 0, 0);

        static ChainValidationOptions Create(CertificateWithKey signer, params X509Crl[] crls)
        {
            ChainValidationOptions options = Options(crls);
            options.OcspResponses = [Response().Good(Id(_leaf)).SignFrom(signer)];
            return options;
        }
    }

    [Test]
    public void RespondersCannotVouchForEachOther([Values] bool isReversed)
    {
        CertificateWithKey first = Responder("CN=R1", 11, hasNoCheck: false);
        CertificateWithKey second = Responder("CN=R2", 12, hasNoCheck: false);
        OcspResponse[] loop = [
            Response().Good(Id(_leaf)).Good(Id(first.Certificate)).Good(Id(second.Certificate)).SignFrom(first),
            Response().Good(Id(_leaf)).Good(Id(first.Certificate)).SignFrom(second)
        ];
        OcspResponse ofCa = Response().Good(Id(second.Certificate)).SignFrom(_ca);

        AssertStatus(Create(loop), Unknown, 0);
        AssertStatus(Create([.. loop, ofCa]), 0, 0);

        ChainValidationOptions Create(OcspResponse[] responses)
        {
            ChainValidationOptions options = Options(_rootCrl);
            options.OcspResponses = isReversed ? [.. Enumerable.Reverse(responses)] : responses;
            return options;
        }
    }

    [Test]
    public void ResultInsideLoopIsNotKept([Values] bool isReversed)
    {
        // The second responder is first checked while the first one waits for it, and needed again for the leaf.
        CertificateWithKey first = Responder("CN=R1", 11, hasNoCheck: false);
        CertificateWithKey second = Responder("CN=R2", 12, hasNoCheck: false);
        OcspResponse[] responses = [
            Response().Good(Id(first.Certificate)).SignFrom(second),
            Response().Good(Id(second.Certificate)).SignFrom(first),
            Response().Good(Id(first.Certificate)).SignFrom(_ca),
            Response().Good(Id(_leaf)).SignFrom(first),
            Response().Revoked(Id(_leaf), _start).SignFrom(second)
        ];
        ChainValidationOptions options = Options(_rootCrl);
        options.OcspResponses = isReversed ? [.. Enumerable.Reverse(responses)] : responses;

        AssertStatus(options, Revoked, 0);
    }

    [Test]
    public void ResponseWithoutStatusIsIgnored()
    {
        X509Certificate other = Leaf().Certificate;
        OcspCertId ofRoot = Id(_ca.Certificate, _root);
        var sameSerialNumber = new OcspCertId(ofRoot.HashAlgorithmOid, ofRoot.IssuerNameHash, ofRoot.IssuerKeyHash, _leaf.SerialNumber.ToArray());
        ChainValidationOptions options = Options(_rootCrl);
        options.OcspResponses = [
            Response().Unknown(Id(_leaf)).SignFrom(_ca),
            Response().Good(Id(other)).SignFrom(_ca),
            Response().Good(sameSerialNumber).SignFrom(_root),
            OcspResponse.CreateError(OcspResponseStatus.TryLater)
        ];

        AssertStatus(options, Unknown, 0);
    }

    [Test]
    public void ShortLivedEndEntityNeedsNoStatus()
    {
        TimeSpan lifetime = TimeSpan.FromDays(30);
        ChainValidationOptions options = Options(_rootCrl);

        options.MaxLifetimeWithoutRevocation = lifetime;
        AssertStatus(options, 0, 0);
        options.MaxLifetimeWithoutRevocation = lifetime - TimeSpan.FromSeconds(1);
        AssertStatus(options, Unknown, 0);

        options.MaxLifetimeWithoutRevocation = lifetime;
        options.Crls = [];
        AssertStatus(options, 0, Unknown);
        options.Crls = [_rootCrl, Crl().Revoke(_leaf, _start).IssueFrom(_ca)];
        AssertStatus(options, Revoked, 0);

        options.Crls = [];
        ChainValidationResult result = X509ChainValidator.Validate(_ca.Certificate, options);
        Assert.That(result.Status, Is.EqualTo(Unknown));
    }

    /// <summary>Gets extensions of a certificate that says that there is no revocation information.</summary>
    public static IEnumerable<TestCaseData> NoRevocationCases() => [
        new TestCaseData(ChainValidationStatus.Valid, Array.Empty<X509Extension>()).SetArgDisplayNames("Alone"),
        new TestCaseData(ChainValidationStatus.Valid, new X509Extension[] { new X509AuthorityInformationAccessExtension(null, ["http://example.com/ca"]) })
            .SetArgDisplayNames("CA address"),
        new TestCaseData(Invalid, new X509Extension[] { new X509AuthorityInformationAccessExtension(["http://example.com/ocsp"], null) })
            .SetArgDisplayNames("OCSP address"),
        new TestCaseData(Invalid, new X509Extension[] { new X509CrlDistributionPointsExtension([X509DistributionPoint.FromUri("http://example.com/crl")]) })
            .SetArgDisplayNames("CRL address"),
        new TestCaseData(Invalid, new X509Extension[] { new X509FreshestCrlExtension([X509DistributionPoint.FromUri("http://example.com/crl")]) })
            .SetArgDisplayNames("Delta CRL address"),
        new TestCaseData(Invalid, new X509Extension[] { X509BasicConstraintsExtension.CreateForCertificateAuthority() }).SetArgDisplayNames("CA")
    ];

    [TestCaseSource(nameof(NoRevocationCases))]
    public void NoRevocationAvailableIsChecked(ChainValidationStatus expected, X509Extension[] extensions)
    {
        X509Certificate leaf = UncheckedCertificate.Issue("CN=leaf", _crlIssuer.Key, _root, [new X509NoRevocationAvailableExtension(), .. extensions]);
        ChainValidationOptions options = Options();
        options.TrustAnchors = [UncheckedCertificate.Issue("CN=Root", _root.Key, _root, X509BasicConstraintsExtension.CreateForCertificateAuthority())];
        options.Time = options.TrustAnchors[0].NotBefore;

        ChainElement element = X509ChainValidator.Validate(leaf, options).Elements[0];

        Assert.That(element.Status, Is.EqualTo(expected));
        Assert.That(element.RevocationState, Is.EqualTo(CertificateRevocationState.Unknown));
    }

    [Test]
    public void MalformedDistributionPointIsReported([Values] RevocationRequirement requirement)
    {
        X509Certificate leaf = UncheckedCertificate.Issue(
            "CN=leaf", _crlIssuer.Key, _root, new X509Extension(X509CrlDistributionPointsExtension.ExtensionOid, [0x30, 0x05], critical: false));
        ChainValidationOptions options = Options();
        options.TrustAnchors = [UncheckedCertificate.Issue("CN=Root", _root.Key, _root, X509BasicConstraintsExtension.CreateForCertificateAuthority())];
        options.Time = options.TrustAnchors[0].NotBefore;
        options.Revocation = requirement;

        Assert.That(X509ChainValidator.Validate(leaf, options).Status, Is.EqualTo(requirement switch {
            RevocationRequirement.Required => ChainValidationStatus.MalformedExtension | Unknown,
            RevocationRequirement.WhenKnown => ChainValidationStatus.MalformedExtension,
            _ => ChainValidationStatus.Valid
        }));
    }

    [Test]
    public void PathWithoutRevokedCertificateIsPreferred([Values] bool isReversed)
    {
        X509Certificate renewed = CreateAuthority("CN=CA", 3, _root).Certificate;
        ChainValidationOptions options = Options(Crl().Revoke(_ca.Certificate, _start).IssueFrom(_root), _caCrl);
        options.Intermediates = isReversed ? [renewed, _ca.Certificate] : [_ca.Certificate, renewed];

        ChainValidationResult result = X509ChainValidator.Validate(_leaf, options);

        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Elements[1].Certificate, Is.SameAs(renewed));
    }

    [Test]
    public void SignaturesAreLimited([Values] bool usesOcsp)
    {
        ChainValidationOptions options = Options(_rootCrl);
        if (usesOcsp)
        {
            options.OcspResponses = [.. Enumerable.Range(0, 150).Select(_ => Change(Response().Good(Id(_leaf)).SignFrom(_ca).RawDer, OcspResponse.Decode))];
        }
        else
        {
            options.Crls = [_rootCrl, .. Enumerable.Range(0, 150).Select(_ => Change(_caCrl.RawDer, X509CrlParser.ParseDer))];
        }

        Assert.That(X509ChainValidator.Validate(_leaf, options).Status.HasFlag(ChainValidationStatus.LimitExceeded), Is.True);

        static T Change<T>(ReadOnlyMemory<byte> data, Decoder<T> decode)
        {
            byte[] changed = data.ToArray();
            changed[^1] ^= 1;
            return decode(changed);
        }
    }

    [Test]
    public void ChangedRevocationInformationIsNeverUsed([Values] bool usesOcsp)
    {
        byte[] original = usesOcsp ? Response().Good(Id(_leaf)).SignFrom(_ca).RawDer.ToArray() : _caCrl.ExportDer();
        for (int i = 0; i < original.Length; i++)
        {
            byte[] changed = (byte[])original.Clone();
            changed[i] ^= (byte)(1 << (i % 8));
            ChainValidationOptions options = Options(_rootCrl);
            try
            {
                if (usesOcsp) options.OcspResponses = [OcspResponse.Decode(changed)];
                else options.Crls = [_rootCrl, X509CrlParser.ParseDer(changed)];
            }
            catch (CryptographicException)
            {
                continue;
            }

            Assert.That(X509ChainValidator.Validate(_leaf, options).Elements[0].Status, Is.EqualTo(Unknown), $"Byte {i}");
        }
    }

    [Test]
    public void InvalidOptionsAreRejected()
    {
        ChainValidationOptions options = Options();

        Assert.Throws<ArgumentNullException>(() => options.Crls = null!);
        Assert.Throws<ArgumentNullException>(() => options.OcspResponses = null!);
        Assert.Throws<ArgumentNullException>(() => options.TrustedResponders = null!);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaxLifetimeWithoutRevocation = TimeSpan.FromTicks(-1));
        Rejects(o => o.Crls = [null!]);
        Rejects(o => o.OcspResponses = [null!]);
        Rejects(o => o.TrustedResponders = [null!]);

        static void Rejects(Action<ChainValidationOptions> change)
        {
            ChainValidationOptions options = Options();
            change(options);
            Assert.Throws<ArgumentException>(() => X509ChainValidator.Validate(_leaf, options));
        }
    }

    private delegate T Decoder<T>(ReadOnlySpan<byte> data);

    private static void AssertStatus(ChainValidationOptions options, ChainValidationStatus leaf, ChainValidationStatus ca) =>
        Assert.That(X509ChainValidator.Validate(_leaf, options).Elements.Select(e => e.Status), Is.EqualTo(new[] { leaf, ca, default }));

    private static ChainValidationOptions Options(params X509Crl[] crls)
    {
        ChainValidationOptions options = ChainValidationOptions.WithoutPurpose();
        options.TrustAnchors = [_root.Certificate];
        options.Intermediates = [_ca.Certificate];
        options.Time = _now;
        options.Crls = crls;
        return options;
    }

    private static CertificateKey CreateKey(byte seed) => CertificateKey.CreateEd25519([seed, .. new byte[31]]);

    private static ICertificateRoleStage Validity(string subject) =>
        X509CertificateBuilder.ForSubject(subject).ValidBetween(_start, _start.AddDays(30).AddSeconds(-1));

    private static CertificateWithKey CreateAuthority(string subject, byte seed, CertificateWithKey? issuer = null)
    {
        CertificateKey key = CreateKey(seed);
        IAuthorityStage stage = Validity(subject).AsAuthority().WithKeyUsage(AuthorityUsage);
        X509Certificate certificate = issuer is null ? stage.SelfSign(key).Certificate : stage.WithKey(key.PublicKey).IssueFrom(issuer);
        return new CertificateWithKey(certificate, key, ownsKey: true);
    }

    private static CertificateWithKey Leaf(CertificateWithKey? issuer = null, X509Extension? extension = null)
    {
        CertificateKey key = CreateKey(10);
        IEndEntityStage stage = Validity("CN=leaf");
        if (extension is not null) stage.WithExtension(extension);
        return new CertificateWithKey(stage.WithKey(key.PublicKey).IssueFrom(issuer ?? _ca), key, ownsKey: true);
    }

    private static X509Certificate LeafWithCrlIssuer(X509Name crlIssuer) =>
        Leaf(extension: new X509CrlDistributionPointsExtension([new(null, crlIssuer: [X509GeneralName.FromDirectoryName(crlIssuer)])])).Certificate;

    private static CertificateWithKey Responder(
        string subject, byte seed, bool hasNoCheck, CertificateWithKey? issuer = null, X509Extension? extension = null)
    {
        CertificateKey key = CreateKey(seed);
        IEndEntityStage stage = hasNoCheck
            ? Validity(subject).AsOcspResponder()
            : Validity(subject).WithExtendedKeyUsage(X509EnhancedKeyUsageExtension.OidOcspSigning);
        if (extension is not null) stage.WithExtension(extension);
        return new CertificateWithKey(stage.WithKey(key.PublicKey).IssueFrom(issuer ?? _ca), key, ownsKey: true);
    }

    private static ICrlStage Crl(int number = 1) => X509CrlBuilder.WithNumber(number).ValidBetween(_start, _start.AddDays(7));

    private static IOcspResponseStage Response() => OcspResponseBuilder.ValidBetween(_start, _start.AddDays(7));

    private static OcspCertId Id(X509Certificate certificate, CertificateWithKey? issuer = null) =>
        OcspCertId.Create(certificate, (issuer ?? _ca).Certificate);
}

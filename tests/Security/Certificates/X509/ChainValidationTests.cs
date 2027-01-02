// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using BC = Org.BouncyCastle;
using Kem = CryptoHives.Foundation.Security.Cryptography.Kem;

[TestFixture]
[Parallelizable(ParallelScope.All)]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class ChainValidationTests : IDisposable
{
    private const string Server = X509EnhancedKeyUsageExtension.OidServerAuthentication;
    private const string Client = X509EnhancedKeyUsageExtension.OidClientAuthentication;
    private const string CodeSigning = X509EnhancedKeyUsageExtension.OidCodeSigning;
    private const string Email = X509EnhancedKeyUsageExtension.OidEmailProtection;
    private const string TimeStamping = X509EnhancedKeyUsageExtension.OidTimeStamping;
    private const string AnyPurpose = X509EnhancedKeyUsageExtension.OidAnyExtendedKeyUsage;

    private static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

    private static readonly X509Extension _ca = X509BasicConstraintsExtension.CreateForCertificateAuthority();
    private static readonly X509Extension _caWithoutCas = X509BasicConstraintsExtension.CreateForCertificateAuthority(0);
    private static readonly X509Extension _endEntity = X509BasicConstraintsExtension.CreateForEndEntity();
    private static readonly X509Extension _certSign = new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign);
    private static readonly X509Extension _unknownCritical = new("1.2.3.4", [5, 0], critical: true);
    private static readonly X509Extension _unknown = new("1.2.3.4", [5, 0], critical: false);
    private static readonly X509Extension _poison = new X509PrecertificatePoisonExtension();
    private static readonly X509Extension _policyConstraints = new X509PolicyConstraintsExtension(0, null);
    private static readonly X509Extension _hosts =
        new X509SubjectAlternativeNameExtension([X509GeneralName.FromDnsName("*.example.com"), X509GeneralName.FromDnsName("example.com")]);

    private readonly List<TestKey> _keys = [];

    /// <summary>The extensions of a path with three certificates, and what is wrong with it.</summary>
    public sealed class Scenario
    {
        /// <summary>Gets the name.</summary>
        public string Name { get; set; } = "";

        /// <summary>Gets the problem of each certificate, starting with the leaf.</summary>
        public ChainValidationStatus[] Expected { get; set; } = [default, default, default];

        /// <summary>Gets the purpose, or <c>null</c> for none.</summary>
        public string? Purpose { get; set; }

        /// <summary>Gets the host.</summary>
        public string? Host { get; set; }

        internal X509Extension[] Root { get; set; } = [_ca, _certSign];

        internal X509Extension[] Ca { get; set; } = [_ca, _certSign];

        internal X509Extension[] Leaf { get; set; } = [_hosts];

        /// <summary>Gets a value indicating whether another validator comes to another result on purpose.</summary>
        internal bool IsDifferentFromPlatform { get; set; }

        internal bool IsDifferentOnLinux { get; set; }

        internal bool IsDifferentOnMacOS { get; set; }

        internal bool IsDifferentFromBouncyCastle { get; set; }

        internal bool IsValid => Array.TrueForAll(Expected, status => status == ChainValidationStatus.Valid);

        /// <inheritdoc/>
        public override string ToString() => Name;
    }

    /// <summary>Gets one scenario for each rule.</summary>
    public static IEnumerable<Scenario> Scenarios()
    {
        yield return new() { Name = "No problem" };
        yield return new() { Name = "Host", Host = "www.example.com" };
        yield return new() { Name = "Other host", Host = "www.example.org", Expected = [ChainValidationStatus.HostNameMismatch, 0, 0] };
        yield return new() { Name = "No alternative names", Host = "leaf", Leaf = [_unknown], Expected = [ChainValidationStatus.HostNameMismatch, 0, 0] };
        yield return new() { Name = "CA without constraints", Ca = [_certSign], Expected = [0, ChainValidationStatus.InvalidBasicConstraints, 0] };
        yield return new() { Name = "CA is an end entity", Ca = [_endEntity], Expected = [0, ChainValidationStatus.InvalidBasicConstraints, 0] };
        yield return new() { Name = "CA with version 1", Ca = [], Expected = [0, ChainValidationStatus.InvalidBasicConstraints, 0] };
        yield return new() { Name = "Root with version 1", Root = [] };
        yield return new() { Name = "Root is an end entity", Root = [_endEntity], Expected = [0, 0, ChainValidationStatus.InvalidBasicConstraints], IsDifferentFromBouncyCastle = true };
        yield return new() { Name = "Leaf with version 1", Leaf = [] };
        yield return new() { Name = "CA without keyCertSign", Ca = [_ca, Usage(X509KeyUsageFlags.CrlSign)], Expected = [0, ChainValidationStatus.InvalidKeyUsage, 0] };
        yield return new() { Name = "CA without key usage", Ca = [_ca] };
        yield return new() { Name = "Root without CAs", Root = [_caWithoutCas, _certSign], Expected = [0, ChainValidationStatus.PathLengthExceeded, 0], IsDifferentFromBouncyCastle = true };
        yield return new() { Name = "CA without CAs", Ca = [_caWithoutCas, _certSign] };
        yield return new() { Name = "CA for clients", Purpose = Server, Ca = [_ca, Purposes(Client)], Expected = [0, ChainValidationStatus.WrongPurpose, 0] };
        yield return new() { Name = "Root for clients", Purpose = Server, Root = [_ca, Purposes(Client)], Expected = [0, 0, ChainValidationStatus.WrongPurpose] };
        yield return new() { Name = "CA for any purpose", Purpose = Server, Ca = [_ca, Purposes(AnyPurpose)], IsDifferentOnLinux = true };
        yield return new() { Name = "Leaf for clients", Purpose = Server, Leaf = [Purposes(Client)], Expected = [ChainValidationStatus.WrongPurpose, 0, 0] };
        yield return new() { Name = "Leaf for both", Purpose = Server, Leaf = [Purposes(Client, Server)] };
        yield return new() { Name = "Leaf for any purpose", Purpose = Server, Leaf = [Purposes(AnyPurpose)], IsDifferentOnLinux = true };
        yield return new() { Name = "Leaf without purposes", Purpose = Server };
        yield return new() { Name = "Code signing", Purpose = CodeSigning, Leaf = [Purposes(CodeSigning)] };
        yield return new() { Name = "Code signing for any purpose", Purpose = CodeSigning, Leaf = [Purposes(AnyPurpose)], Expected = [ChainValidationStatus.WrongPurpose, 0, 0], IsDifferentFromPlatform = true };
        yield return new() { Name = "Code signing without purposes", Purpose = CodeSigning, Expected = [ChainValidationStatus.WrongPurpose, 0, 0], IsDifferentFromPlatform = true };
        yield return new() { Name = "E-mail with key agreement", Purpose = Email, Leaf = [Purposes(Email), Usage(X509KeyUsageFlags.KeyAgreement)], IsDifferentFromPlatform = true };
        yield return new() { Name = "E-mail with data encipherment", Purpose = Email, Leaf = [Purposes(Email), Usage(X509KeyUsageFlags.DataEncipherment)], Expected = [ChainValidationStatus.WrongPurpose, 0, 0], IsDifferentFromPlatform = true };
        yield return new() { Name = "Time stamping with key encipherment", Purpose = TimeStamping, Leaf = [Purposes(TimeStamping), Usage(X509KeyUsageFlags.KeyEncipherment)], Expected = [ChainValidationStatus.WrongPurpose, 0, 0], IsDifferentFromPlatform = true };
        yield return new() { Name = "Server with key encipherment", Purpose = Server, Leaf = [Usage(X509KeyUsageFlags.KeyEncipherment)] };
        yield return new() { Name = "Client with key encipherment", Purpose = Client, Leaf = [Usage(X509KeyUsageFlags.KeyEncipherment)], Expected = [ChainValidationStatus.WrongPurpose, 0, 0], IsDifferentFromPlatform = true };
        yield return new() { Name = "Unknown extension", Leaf = [_unknown], Ca = [_ca, _unknown] };
        yield return new() { Name = "Unknown critical extension", Leaf = [_unknownCritical], Expected = [ChainValidationStatus.UnknownCriticalExtension, 0, 0] };
        yield return new() { Name = "CA with unknown critical extension", Ca = [_ca, _unknownCritical], Expected = [0, ChainValidationStatus.UnknownCriticalExtension, 0] };
        yield return new() { Name = "Root with unknown critical extension", Root = [_ca, _unknownCritical], Expected = [0, 0, ChainValidationStatus.UnknownCriticalExtension], IsDifferentFromBouncyCastle = true, IsDifferentOnMacOS = true };
        yield return new() { Name = "Missing policies", Ca = [_ca, _policyConstraints], Expected = [ChainValidationStatus.PolicyViolation, 0, 0], IsDifferentOnLinux = true };
        yield return new() { Name = "Required policy", Ca = [_ca, _policyConstraints, Policies("1.2.3")], Leaf = [Policies("1.2.3")] };
        yield return new() { Name = "Other policy", Ca = [_ca, _policyConstraints, Policies("1.2.3")], Leaf = [Policies("1.2.4")], Expected = [ChainValidationStatus.PolicyViolation, 0, 0], IsDifferentOnLinux = true };
        yield return new() { Name = "Required policy for the root", Root = [_ca, _policyConstraints], Expected = [0, ChainValidationStatus.PolicyViolation, 0], IsDifferentFromBouncyCastle = true, IsDifferentOnLinux = true, IsDifferentOnMacOS = true };
        yield return new() { Name = "Malformed policies", Leaf = [Malformed(X509CertificatePoliciesExtension.ExtensionOid)], Expected = [ChainValidationStatus.MalformedExtension, 0, 0], IsDifferentFromPlatform = true };
        yield return new() { Name = "Precertificate", Leaf = [_poison], Expected = [ChainValidationStatus.Precertificate, 0, 0] };
        yield return new() { Name = "Malformed names", Leaf = [Malformed(X509SubjectAlternativeNameExtension.ExtensionOid)], Expected = [ChainValidationStatus.MalformedExtension, 0, 0], IsDifferentFromPlatform = true };
        yield return new() { Name = "Malformed key usage", Leaf = [Malformed(X509KeyUsageExtension.ExtensionOid)], Expected = [ChainValidationStatus.MalformedExtension, 0, 0], IsDifferentFromPlatform = true, IsDifferentFromBouncyCastle = true };
        yield return new() { Name = "Allowed name", Ca = [_ca, AllowDns("example.com")] };
        yield return new() { Name = "Other name", Ca = [_ca, AllowDns("example.org")], Expected = [ChainValidationStatus.NameConstraintViolation, 0, 0] };
        yield return new() { Name = "Other name for the root", Root = [_ca, AllowDns("example.org")], Expected = [ChainValidationStatus.NameConstraintViolation, 0, 0], IsDifferentFromBouncyCastle = true };
        yield return new() { Name = "Excluded CA", Root = [_ca, ExcludeSubject("CN=CA")], Expected = [0, ChainValidationStatus.NameConstraintViolation, 0], IsDifferentFromBouncyCastle = true };
    }

    /// <summary>Gets the names of all kinds of keys, also of those that cannot sign.</summary>
    public static IEnumerable<string> SubjectKeys() => [.. TestKey.Names, "X25519", "X448", "ML-KEM"];

    /// <summary>Gets the orders of three certificates.</summary>
    public static IEnumerable<int[]> Orders() => [[0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0]];

    /// <inheritdoc/>
    public void Dispose() => _keys.ForEach(key => key.Dispose());

    [TestCaseSource(typeof(TestKey), nameof(TestKey.Names))]
    public void PathOfEveryKeyIsValid(string keyName)
    {
        CertificateWithKey root = CreateRoot(keyName);
        CertificateWithKey ca = Issue("CN=CA", root, keyName, _ca, _certSign);
        X509Certificate leaf = Issue("CN=leaf", ca, keyName, _hosts).Certificate;

        ChainValidationResult result = Validate(leaf, Options([root], leaf, root.Certificate, ca.Certificate));

        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Elements.Select(e => e.Certificate), Is.EqualTo(new[] { leaf, ca.Certificate, root.Certificate }));
        Assert.That(result.TrustAnchor, Is.SameAs(root.Certificate));
    }

    [Test]
    public void KeysCanBeMixed(
        [ValueSource(typeof(TestKey), nameof(TestKey.Names))] string issuerKey,
        [ValueSource(nameof(SubjectKeys))] string subjectKey)
    {
        CertificateWithKey root = CreateAuthority("CN=Root", null, key: CreateKey(issuerKey));
        X509Certificate leaf = X509CertificateBuilder.ForSubject("CN=leaf").ValidBetween(_now.AddDays(-1), _now.AddDays(1))
            .WithKey(CreatePublicKey(subjectKey)).IssueFrom(root);

        Assert.That(Validate(X509CertificateParser.ParseDer(leaf.RawDer.Span), Options([root])).IsValid, Is.True);
    }

    [TestCaseSource(nameof(Scenarios))]
    public void EachRuleIsChecked(Scenario scenario)
    {
        (X509Certificate leaf, ChainValidationOptions options) = Create(scenario);

        ChainValidationResult result = Validate(leaf, options);

        Assert.That(result.Elements.Select(e => e.Status), Is.EqualTo(scenario.Expected));
        Assert.That(result.Status, Is.EqualTo(scenario.Expected.Aggregate((x, y) => x | y)));
        Assert.That(result.IsValid, Is.EqualTo(scenario.IsValid));
    }

#if NET8_0_OR_GREATER
    /// <summary>
    /// Gets the scenarios that .NET decides in the same way. It does not check the key usage for a purpose, accepts code signing
    /// without the purpose, and ignores malformed extensions. On Linux, it also rejects any purpose for a server and does not require
    /// policies. On macOS, it ignores unknown critical extensions and policy constraints of a root.
    /// </summary>
    public static IEnumerable<Scenario> PlatformScenarios() => Scenarios().Where(scenario =>
        !scenario.IsDifferentFromPlatform
        && !(scenario.IsDifferentOnLinux && OperatingSystem.IsLinux())
        && !(scenario.IsDifferentOnMacOS && OperatingSystem.IsMacOS()));

    [TestCaseSource(nameof(PlatformScenarios))]
    public void ResultMatchesPlatform(Scenario scenario)
    {
        (X509Certificate leaf, ChainValidationOptions options) = Create(scenario);
        using var chain = new System.Security.Cryptography.X509Certificates.X509Chain();
        chain.ChainPolicy.TrustMode = System.Security.Cryptography.X509Certificates.X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(Load(options.TrustAnchors[0]));
        chain.ChainPolicy.ExtraStore.Add(Load(options.Intermediates[0]));
        chain.ChainPolicy.RevocationMode = System.Security.Cryptography.X509Certificates.X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        if (scenario.Purpose is not null) chain.ChainPolicy.ApplicationPolicy.Add(new Oid(scenario.Purpose));
        using var certificate = Load(leaf);

        bool isValid = chain.Build(certificate) && (scenario.Host is null || certificate.MatchesHostname(scenario.Host, allowCommonName: false));

        Assert.That(isValid, Is.EqualTo(scenario.IsValid), () => string.Join(", ", chain.ChainStatus.Select(s => s.Status)));

        static System.Security.Cryptography.X509Certificates.X509Certificate2 Load(X509Certificate certificate) =>
#if NET9_0_OR_GREATER
            System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadCertificate(certificate.RawDer.Span);
#else
            new(certificate.RawDer.Span);
#endif
    }
#endif

    /// <summary>
    /// Gets the scenarios that BouncyCastle decides in the same way. It checks neither the purpose nor the host, does not apply the
    /// extensions of a root, and ignores a malformed key usage.
    /// </summary>
    public static IEnumerable<Scenario> BouncyCastleScenarios() =>
        Scenarios().Where(scenario => !scenario.IsDifferentFromBouncyCastle && scenario.Purpose is null && scenario.Host is null);

    [TestCaseSource(nameof(BouncyCastleScenarios))]
    public void ResultMatchesBouncyCastle(Scenario scenario)
    {
        (X509Certificate leaf, ChainValidationOptions options) = Create(scenario);
        var anchor = new BC.Pkix.TrustAnchor(Load(options.TrustAnchors[0]), null);
        var parameters = new BC.Pkix.PkixParameters(new HashSet<BC.Pkix.TrustAnchor> { anchor }) { IsRevocationEnabled = false };
        var path = new BC.Pkix.PkixCertPath([Load(leaf), Load(options.Intermediates[0])]);

        bool isValid = true;
        try
        {
            new BC.Pkix.PkixCertPathValidator().Validate(path, parameters);
        }
        catch (BC.Pkix.PkixCertPathValidatorException)
        {
            isValid = false;
        }

        Assert.That(isValid, Is.EqualTo(scenario.IsValid));

        static BC.X509.X509Certificate Load(X509Certificate certificate) => new(certificate.RawDer.ToArray());
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void DatesAreChecked(int expired)
    {
        TimeSpan[] ages = [.. Enumerable.Range(0, 3).Select(i => TimeSpan.FromDays(i == expired ? 2 : -2))];
        CertificateWithKey root = CreateAuthority("CN=Root", null, notAfter: _now - ages[2]);
        CertificateWithKey ca = CreateAuthority("CN=CA", root, notAfter: _now - ages[1]);
        X509Certificate leaf = CreateAuthority("CN=leaf", ca, notAfter: _now - ages[0]).Certificate;
        ChainValidationOptions options = Options([root], ca.Certificate);

        Assert.That(
            Validate(leaf, options).Elements.Select(e => e.Status),
            Is.EqualTo(Enumerable.Range(0, 3).Select(i => i == expired ? ChainValidationStatus.NotTimeValid : ChainValidationStatus.Valid)));

        options.ClockTolerance = TimeSpan.FromDays(3);
        Assert.That(Validate(leaf, options).IsValid, Is.True);
        options.ClockTolerance = TimeSpan.Zero;
        options.Time = _now.AddDays(-3);
        Assert.That(Validate(leaf, options).IsValid, Is.True);
        options.Time = _now.AddDays(-20);
        Assert.That(Validate(leaf, options).Status, Is.EqualTo(ChainValidationStatus.NotTimeValid));
    }

    [Test]
    public void ExtremeTimesAreAccepted([Values] bool isMaximum)
    {
        CertificateWithKey root = CreateRoot();
        ChainValidationOptions options = Options([root]);
        options.Time = isMaximum ? DateTimeOffset.MaxValue : DateTimeOffset.MinValue;

        Assert.That(Validate(root.Certificate, options).Status, Is.EqualTo(ChainValidationStatus.NotTimeValid));
        options.ClockTolerance = TimeSpan.MaxValue;
        Assert.That(Validate(root.Certificate, options).IsValid, Is.True);
    }

    [Test]
    public void SelfIssuedAuthorityIsNotCounted()
    {
        X509Extension noOtherNames = new X509NameConstraintsExtension([X509NameConstraint.FromDirectoryName(X509Name.FromString("CN=leaf"))]);
        CertificateWithKey root = CreateRoot("P-256", _caWithoutCas, _certSign, noOtherNames);
        CertificateWithKey newKey = Issue("CN=Root", root, "P-256", _ca, _certSign);

        Assert.That(Validate(Issue("CN=leaf", newKey).Certificate, Options([root], newKey.Certificate)).IsValid, Is.True);

        CertificateWithKey other = Issue("CN=CA", newKey, "P-256", _ca, _certSign);
        ChainValidationResult result = Validate(Issue("CN=leaf", other).Certificate, Options([root], newKey.Certificate, other.Certificate));
        Assert.That(result.Elements.Select(e => e.Status), Is.EqualTo(new[] {
            ChainValidationStatus.Valid,
            ChainValidationStatus.PathLengthExceeded | ChainValidationStatus.NameConstraintViolation,
            ChainValidationStatus.Valid,
            ChainValidationStatus.Valid
        }));
    }

    [Test]
    public void AnyCertificateCanBeAnchor()
    {
        CertificateWithKey root = CreateRoot();
        CertificateWithKey ca = Issue("CN=CA", root, "P-256", _ca, _certSign);
        X509Certificate leaf = Issue("CN=leaf", ca, "P-256", _hosts).Certificate;
        X509Certificate sameCa = X509CertificateParser.ParseDer(ca.Certificate.RawDer.Span);
        ChainValidationOptions options = ChainValidationOptions.ForTlsServer("example.com");
        options.Revocation = RevocationRequirement.None;
        options.Intermediates = [ca.Certificate, root.Certificate];

        options.TrustAnchors = [sameCa];
        ChainValidationResult result = Validate(leaf, options);
        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Elements, Has.Count.EqualTo(2));
        Assert.That(result.TrustAnchor, Is.SameAs(sameCa));

        options.TrustAnchors = [leaf];
        options.Revocation = RevocationRequirement.Required;
        Assert.That(Validate(X509CertificateParser.ParseDer(leaf.RawDer.Span), options).IsValid, Is.True);
    }

    [Test]
    public void TrustedLeafIsChecked()
    {
        CertificateWithKey root = CreateRoot("P-256", Purposes(Client), _hosts);
        ChainValidationOptions options = ChainValidationOptions.ForTlsServer("example.org");
        options.TrustAnchors = [root.Certificate];

        Assert.That(Validate(root.Certificate, options).Status, Is.EqualTo(ChainValidationStatus.WrongPurpose | ChainValidationStatus.HostNameMismatch));

        byte[] changed = root.Certificate.RawDer.ToArray();
        changed[^1] ^= 1;
        X509Certificate changedRoot = X509CertificateParser.ParseDer(changed);
        options.TrustAnchors = [changedRoot];
        Assert.That(Validate(changedRoot, options).Status, Is.EqualTo(ChainValidationStatus.InvalidSignature));
    }

    [Test]
    public void MissingIssuerIsReported()
    {
        CertificateWithKey root = CreateRoot();
        CertificateWithKey ca = Issue("CN=CA", root, "P-256", _ca, _certSign);
        X509Certificate leaf = Issue("CN=leaf", ca).Certificate;

        ChainValidationResult result = Validate(leaf, Options([], ca.Certificate));
        Assert.That(result.Elements.Select(e => e.Status), Is.EqualTo(new[] { ChainValidationStatus.Valid, ChainValidationStatus.UntrustedRoot }));
        Assert.That(result.TrustAnchor, Is.Null);

        result = Validate(leaf, Options([], root.Certificate, ca.Certificate));
        Assert.That(result.Elements, Has.Count.EqualTo(3));
        Assert.That(result.Status, Is.EqualTo(ChainValidationStatus.UntrustedRoot));

        ChainValidationOptions options = Options([root], ca.Certificate);
        options.MaxPathLength = 2;
        Assert.That(Validate(leaf, options).Status, Is.EqualTo(ChainValidationStatus.UntrustedRoot));
        options.MaxPathLength = 3;
        Assert.That(Validate(leaf, options).IsValid, Is.True);
    }

    [Test]
    public void SameNameWithAnotherKeyIsNotTrusted()
    {
        CertificateWithKey root = CreateRoot();

        ChainValidationResult result = Validate(Issue("CN=leaf", root).Certificate, Options([CreateRoot()]));

        Assert.That(result.Status, Is.EqualTo(ChainValidationStatus.InvalidSignature));
    }

    [TestCaseSource(nameof(Orders))]
    public void CrossSignedRootsAreTried(int[] order)
    {
        CertificateWithKey first = CreateAuthority("CN=First", null);
        CertificateWithKey second = CreateAuthority("CN=Second", null);
        X509Certificate firstBySecond = CreateAuthority("CN=First", second, key: first.Key).Certificate;
        X509Certificate secondByFirst = CreateAuthority("CN=Second", first, key: second.Key).Certificate;
        X509Certificate expired = CreateAuthority("CN=First", second, notAfter: _now.AddDays(-1), key: first.Key).Certificate;
        X509Certificate leaf = Issue("CN=leaf", first).Certificate;
        X509Certificate[] certificates = [firstBySecond, secondByFirst, expired];
        X509Certificate[] intermediates = [.. order.Select(i => certificates[i])];

        Assert.That(Validate(leaf, Options([second], intermediates)).Elements, Has.Count.EqualTo(3));
        Assert.That(Validate(leaf, Options([second], intermediates)).IsValid, Is.True);
        Assert.That(Validate(leaf, Options([first], intermediates)).Elements, Has.Count.EqualTo(2));
        Assert.That(Validate(leaf, Options([first], intermediates)).IsValid, Is.True);
    }

    [TestCaseSource(nameof(Orders))]
    public void AuthorityWithSeveralKeysIsTried(int[] order)
    {
        CertificateWithKey root = CreateRoot();
        X509Extension sameIdentifier = new X509SubjectKeyIdentifierExtension([1, 2, 3]);
        CertificateWithKey[] authorities = [.. Enumerable.Range(0, 3).Select(_ => Issue("CN=CA", root, "P-256", _ca, sameIdentifier))];
        X509Certificate[] intermediates = [.. order.Select(i => authorities[i].Certificate)];
        X509Extension hint = X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier(new X509SubjectKeyIdentifierExtension([9]));

        ChainValidationResult result = Validate(Issue("CN=leaf", authorities[0], "P-256", hint).Certificate, Options([root], intermediates));

        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Elements[1].Certificate, Is.SameAs(authorities[0].Certificate));
    }

    [Test]
    public void PathWithFewestProblemsIsReported()
    {
        CertificateWithKey root = CreateRoot();
        CertificateWithKey other = Issue("CN=CA", root, "P-256", _ca);
        CertificateWithKey ca = Issue("CN=CA", root, "P-256", _ca);
        X509Certificate worse = Issue("CN=CA", root, ca.Key, _unknownCritical).Certificate;

        ChainValidationResult result = Validate(
            Issue("CN=leaf", ca, "P-256", _unknownCritical).Certificate, Options([root], other.Certificate, worse, ca.Certificate));

        Assert.That(result.Elements[1].Certificate, Is.SameAs(ca.Certificate));
        Assert.That(result.Status, Is.EqualTo(ChainValidationStatus.UnknownCriticalExtension));
    }

    [TestCase("SHA224WITHRSA")]
    [TestCase("SHA224WITHRSAANDMGF1")]
    public void Sha224NeedsOption(string signatureName)
    {
        CertificateWithKey root = CreateRoot("RSA");
        X509Certificate leaf = TestKey.IssueWithBouncyCastle(
            "CN=leaf", root.Key.PublicKey, root.Certificate.Subject.ToString(), root.Key, signatureName);
        ChainValidationOptions options = Options([root]);

        Assert.That(Validate(leaf, options).Elements[0].Status, Is.EqualTo(ChainValidationStatus.WeakAlgorithm));
        options.AllowLegacyAlgorithms = true;
        Assert.That(Validate(leaf, options).IsValid, Is.True);
    }

#pragma warning disable CS0618 // the legacy API is tested here
    [Test]
    public void LegacyAlgorithmsNeedOption()
    {
        using RSA rsa = TestKey.ImportRsa("RSA 1024");
        using CertificateKey weak = CertificateKey.CreateLegacy(rsa);
        CertificateWithKey root = CreateRoot();
        X509Certificate leaf = X509CertificateBuilder.ForSubject("CN=leaf").ValidBetween(_now.AddDays(-1), _now.AddDays(1))
            .WithLegacyKey(weak.PublicKey).IssueFrom(root);
        CertificateWithKey weakRoot = X509CertificateBuilder.ForSubject("CN=Weak").ValidBetween(_now.AddDays(-1), _now.AddDays(1))
            .AsAuthority().SignedWith(CertificateSignatureAlgorithm.RsaPkcs1Sha1).SelfSign(weak);
        X509Certificate sha1Leaf = X509CertificateBuilder.ForSubject("CN=leaf").ValidBetween(_now.AddDays(-1), _now.AddDays(1))
            .SignedWith(CertificateSignatureAlgorithm.RsaPkcs1Sha1).WithKey(root.Key.PublicKey).IssueFrom(weakRoot);
        ChainValidationOptions options = Options([root, weakRoot]);

        Assert.That(GetStatus(leaf), Is.EqualTo(new[] { ChainValidationStatus.WeakAlgorithm, ChainValidationStatus.Valid }));
        Assert.That(GetStatus(sha1Leaf), Is.EqualTo(new[] { ChainValidationStatus.WeakAlgorithm, ChainValidationStatus.WeakAlgorithm }));
        options.AllowLegacyAlgorithms = true;
        Assert.That(GetStatus(leaf), Is.All.EqualTo(ChainValidationStatus.Valid));
        Assert.That(GetStatus(sha1Leaf), Is.All.EqualTo(ChainValidationStatus.Valid));

        ChainValidationStatus[] GetStatus(X509Certificate certificate) => [.. Validate(certificate, options).Elements.Select(e => e.Status)];
    }
#pragma warning restore CS0618

    [Test]
    public void UnknownRevocationStatusIsAnErrorByDefault()
    {
        (X509Certificate leaf, ChainValidationOptions options) = Create(new Scenario());
        options.Revocation = RevocationRequirement.Required;

        Assert.That(Validate(leaf, options).Elements.Select(e => e.Status), Is.EqualTo(new[] {
            ChainValidationStatus.RevocationStatusUnknown, ChainValidationStatus.RevocationStatusUnknown, ChainValidationStatus.Valid
        }));
        Assert.That(ChainValidationOptions.WithoutPurpose().Revocation, Is.EqualTo(RevocationRequirement.Required));
    }

    [Test]
    [CancelAfter(60_000)]
    public void SearchIsLimited()
    {
        CertificateWithKey root = CreateRoot();
        CertificateWithKey ca = Issue("CN=CA", root, "P-256", _ca, _certSign);
        X509Certificate[] sameName = [.. Enumerable.Range(0, 150).Select(i => Issue("CN=CA", ca, ca.Key, _ca, NumberedExtension(i)).Certificate)];
        X509Certificate[] wrongKeys = [.. Enumerable.Range(0, 150).Select(i => Issue("CN=CA", root, CreateKey("Ed25519"), _ca, NumberedExtension(i)).Certificate)];
        X509Certificate leaf = Issue("CN=leaf", ca).Certificate;

        Assert.That(Validate(leaf, Options([], sameName)).Status.HasFlag(ChainValidationStatus.LimitExceeded), Is.True);
        Assert.That(Validate(leaf, Options([root], [.. wrongKeys, ca.Certificate])).Status.HasFlag(ChainValidationStatus.LimitExceeded), Is.True);
    }

    [Test]
    [CancelAfter(60_000)]
    public void NameComparisonsAreLimited()
    {
        X509Extension constraints = new X509NameConstraintsExtension(null, Enumerable.Range(0, 1000).Select(i => X509NameConstraint.FromDnsName($"a{i}.example")));
        X509Extension names = new X509SubjectAlternativeNameExtension([.. Enumerable.Range(0, 1000).Select(i => X509GeneralName.FromDnsName($"b{i}.example"))]);
        CertificateWithKey root = CreateRoot("P-256", _ca, constraints);

        Assert.That(Validate(Issue("CN=leaf", root, "P-256", names).Certificate, Options([root])).Status, Is.EqualTo(ChainValidationStatus.LimitExceeded));
    }

    [Test]
    public void ChangedCertificateIsNeverValid([Values] bool isAuthority)
    {
        (X509Certificate leaf, ChainValidationOptions options) = Create(new Scenario());
        byte[] original = (isAuthority ? options.Intermediates[0] : leaf).RawDer.ToArray();
        for (int i = 0; i < original.Length; i++)
        {
            byte[] changed = (byte[])original.Clone();
            changed[i] ^= (byte)(1 << (i % 8));
            X509Certificate certificate;
            try
            {
                certificate = X509CertificateParser.ParseDer(changed);
            }
            catch (CryptographicException)
            {
                continue;
            }

            if (isAuthority) options.Intermediates = [certificate];
            Assert.That(Validate(isAuthority ? leaf : certificate, options).IsValid, Is.False, $"Byte {i}");
        }
    }

    [Test]
    public void InvalidArgumentsAreRejected()
    {
        ChainValidationOptions options = ChainValidationOptions.WithoutPurpose();
        X509Certificate root = CreateRoot().Certificate;

        Assert.Throws<ArgumentNullException>(() => X509ChainValidator.Validate(null!, options));
        Assert.Throws<ArgumentNullException>(() => X509ChainValidator.Validate(root, null!));
        Assert.Throws<ArgumentNullException>(() => options.TrustAnchors = null!);
        Assert.Throws<ArgumentNullException>(() => options.Intermediates = null!);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.ClockTolerance = TimeSpan.FromTicks(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => options.MaxPathLength = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.Revocation = (RevocationRequirement)5);
        Assert.Throws<ArgumentException>(() => options.AcceptedPolicies = []);
        Assert.Throws<ArgumentException>(() => options.AcceptedPolicies = [null!]);
        Assert.Throws<ArgumentException>(() => options.AcceptedPolicies = ["policy"]);
        Assert.Throws<ArgumentNullException>(() => ChainValidationOptions.ForTlsServer(null!));
        Assert.Throws<ArgumentException>(() => ChainValidationOptions.ForTlsServer("https://example.com"));
        Assert.Throws<ArgumentNullException>(() => ChainValidationOptions.ForPurpose(null!));
        Assert.Throws<ArgumentException>(() => ChainValidationOptions.ForPurpose("server"));
        Assert.Throws<ArgumentException>(() => ChainValidationOptions.ForPurpose(AnyPurpose));

        options.Intermediates = [null!];
        Assert.Throws<ArgumentException>(() => X509ChainValidator.Validate(root, options));
    }

    private static ChainValidationResult Validate(X509Certificate certificate, ChainValidationOptions options)
    {
        ChainValidationResult result = X509ChainValidator.Validate(certificate, options);
        Assert.That(result.Status, Is.EqualTo(result.Elements.Aggregate(ChainValidationStatus.Valid, (status, element) => status | element.Status)));
        return result;
    }

    private static ChainValidationOptions Options(CertificateWithKey[] anchors, params X509Certificate[] intermediates)
    {
        ChainValidationOptions options = ChainValidationOptions.WithoutPurpose();
        options.TrustAnchors = [.. anchors.Select(anchor => anchor.Certificate)];
        options.Intermediates = intermediates;
        options.Revocation = RevocationRequirement.None;
        return options;
    }

    private static X509Extension Usage(X509KeyUsageFlags usage) => new X509KeyUsageExtension(usage);

    private static X509Extension Purposes(params string[] purposes) => new X509EnhancedKeyUsageExtension(purposes);

    private static X509Extension Policies(string oid) => new X509CertificatePoliciesExtension([new X509PolicyInformation(oid)]);

    private static X509Extension Malformed(string oid) => new(oid, [0x30, 0x05], critical: false);

    private static X509Extension AllowDns(string name) => new X509NameConstraintsExtension([X509NameConstraint.FromDnsName(name)]);

    private static X509Extension ExcludeSubject(string name) =>
        new X509NameConstraintsExtension(null, [X509NameConstraint.FromDirectoryName(X509Name.FromString(name))]);

    private static X509Extension NumberedExtension(int number) => new("1.2.3.4", [4, 1, (byte)number], critical: false);

    private (X509Certificate Leaf, ChainValidationOptions Options) Create(Scenario scenario)
    {
        CertificateWithKey root = CreateRoot("P-256", scenario.Root);
        CertificateWithKey ca = Issue("CN=CA", root, "P-256", scenario.Ca);
        X509Certificate leaf = Issue("CN=leaf", ca, "P-256", scenario.Leaf).Certificate;

        ChainValidationOptions options = scenario switch {
            { Host: not null } => ChainValidationOptions.ForTlsServer(scenario.Host),
            { Purpose: Client } => ChainValidationOptions.ForTlsClient(),
            { Purpose: not null } => ChainValidationOptions.ForPurpose(scenario.Purpose),
            _ => ChainValidationOptions.WithoutPurpose()
        };
        options.TrustAnchors = [root.Certificate];
        options.Intermediates = [ca.Certificate];
        options.Revocation = RevocationRequirement.None;
        return (leaf, options);
    }

    private CertificatePublicKey CreatePublicKey(string name)
    {
        switch (name)
        {
            case "X25519":
                return CertificatePublicKey.Create(KnownOids.X25519, default, [9, .. new byte[31]]);
            case "X448":
                return CertificatePublicKey.Create(KnownOids.X448, default, [5, .. new byte[55]]);
            case "ML-KEM":
                using (var key = Kem.MLKem.GenerateKey(Kem.MLKemAlgorithm.MLKem512))
                {
                    return CertificatePublicKey.FromSubjectPublicKeyInfo(key.ExportSubjectPublicKeyInfo());
                }

            default:
                return CreateKey(name).PublicKey;
        }
    }

    private CertificateKey CreateKey(string name)
    {
        var key = new TestKey(name);
        _keys.Add(key);
        return key.Key;
    }

    private CertificateWithKey CreateRoot(string keyName = "P-256") => CreateRoot(keyName, _ca, _certSign);

    private CertificateWithKey CreateRoot(string keyName, params X509Extension[] extensions)
    {
        CertificateWithKey root = CreateAuthority("CN=Root", null, key: CreateKey(keyName));
        return Issue("CN=Root", root, root.Key, extensions);
    }

    private CertificateWithKey CreateAuthority(string subject, CertificateWithKey? issuer, DateTimeOffset? notAfter = null, CertificateKey? key = null)
    {
        key ??= CreateKey("P-256");
        IAuthorityStage stage = X509CertificateBuilder.ForSubject(subject).ValidBetween(_now.AddDays(-10), notAfter ?? _now.AddDays(10)).AsAuthority();
        return issuer is null ? stage.SelfSign(key) : stage.WithKey(key.PublicKey).IssueFrom(issuer).WithKey(key);
    }

    private CertificateWithKey Issue(string subject, CertificateWithKey issuer, string keyName = "P-256", params X509Extension[] extensions) =>
        Issue(subject, issuer, CreateKey(keyName), extensions);

    private static CertificateWithKey Issue(string subject, CertificateWithKey issuer, CertificateKey key, params X509Extension[] extensions) =>
        UncheckedCertificate.Issue(subject, key, issuer, extensions).WithKey(key);
}

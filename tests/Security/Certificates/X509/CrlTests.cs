// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Certificates.X509;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;
using Platform = System.Security.Cryptography.X509Certificates;
using RSA = System.Security.Cryptography.RSA;
using RSASignaturePadding = System.Security.Cryptography.RSASignaturePadding;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CrlTests
{
    private const string PointUri = "http://example.com/1.crl";

    private static readonly DateTimeOffset _start = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly CertificatePublicKey _leafKey = CertificatePublicKey.Create(KnownOids.X25519, default, [9, .. new byte[31]]);
    private static readonly CertificateWithKey _root = CreateAuthority("CN=Root,O=Test");
    private static readonly CertificateWithKey _other = CreateAuthority("CN=Other");
    private static readonly X509IssuingDistributionPointExtension _indirect = new(isIndirect: true);

    [OneTimeTearDown]
    public void DisposeKeys()
    {
        _root.Dispose();
        _other.Dispose();
    }

    [TestCaseSource(typeof(TestKey), nameof(TestKey.Names))]
    public async Task EveryKeySigns(string name)
    {
        using var key = new TestKey(name);
        CertificateWithKey issuer = Validity("CN=Root").AsAuthority().SelfSign(key.Key);
        ICrlStage builder = Crl().Revoke([0, 0x80], _start.AddDays(-1), X509RevocationReason.KeyCompromise);

        foreach (X509Crl crl in new[] { builder.IssueFrom(issuer), await builder.IssueFromAsync(issuer).ConfigureAwait(false) })
        {
            Assert.That(crl.Verify(issuer.Certificate, _start), Is.EqualTo(CrlVerificationStatus.Valid));
            Assert.That(crl.VerifySignature(key.Key.PublicKey), Is.True);
            Assert.That(crl.SignatureAlgorithmOid, Is.EqualTo(key.Key.DefaultSignatureAlgorithm!.Oid));

            Org.BouncyCastle.X509.X509Crl bouncyCastle = new Org.BouncyCastle.X509.X509CrlParser().ReadCrl(crl.ExportDer());
            var certificate = new Org.BouncyCastle.X509.X509CertificateParser().ReadCertificate(issuer.Certificate.ExportDer());
            Assert.DoesNotThrow(() => bouncyCastle.Verify(certificate.GetPublicKey()));
            Org.BouncyCastle.X509.X509CrlEntry entry = bouncyCastle.GetRevokedCertificate(Org.BouncyCastle.Math.BigInteger.ValueOf(128));
            Assert.That(entry.RevocationDate.ToUniversalTime(), Is.EqualTo(_start.AddDays(-1).UtcDateTime));
        }
    }

    [Test]
    public void DefaultsAreWritten()
    {
        X509Crl crl = Crl(300).IssueFrom(_root);

        Assert.That(crl.Version, Is.EqualTo(2));
        Assert.That(crl.Number, Is.EqualTo(new BigInteger(300)));
        Assert.That(crl.BaseNumber, Is.Null);
        Assert.That(crl.ThisUpdate, Is.EqualTo(_start));
        Assert.That(crl.NextUpdate, Is.EqualTo(_start.AddDays(7)));
        Assert.That(crl.Issuer.Encoded.ToArray(), Is.EqualTo(_root.Certificate.Subject.Encoded.ToArray()));
        Assert.That(crl.Extensions.Select(e => (e.OidValue, e.Critical)), Is.EqualTo(new[] {
            (X509AuthorityKeyIdentifierExtension.ExtensionOid, false), (X509CrlNumberExtension.ExtensionOid, false)
        }));
        Assert.That(
            crl.Extensions.Get<X509AuthorityKeyIdentifierExtension>()!.KeyIdentifier!.Value.ToArray(),
            Is.EqualTo(_root.Certificate.Extensions.Get<X509SubjectKeyIdentifierExtension>()!.SubjectKeyIdentifierBytes.ToArray()));

        // The list is absent and not empty.
        Assert.That(crl.RevokedCertificates, Is.Empty);
        AsnReader content = new AsnReader(crl.TbsCertListDer, AsnEncodingRules.DER).ReadSequence();
        for (int i = 0; i < 5; i++) content.ReadEncodedValue();
        Assert.That(content.PeekTag(), Is.EqualTo(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)));

        X509Crl week = X509CrlBuilder.WithNumber(1).ValidFor(days: 7).IssueFrom(_root);
        Assert.That(week.NextUpdate - week.ThisUpdate, Is.EqualTo(TimeSpan.FromDays(7) - TimeSpan.FromSeconds(1)));
        Assert.That(week.Verify(_root.Certificate), Is.EqualTo(CrlVerificationStatus.Valid));
    }

    [Test]
    public void EntriesRoundTrip()
    {
        X509Certificate leaf = Leaf();
        var invalid = new X509InvalidityDateExtension(_start.AddDays(-9));
        X509Crl crl = Crl()
            .Revoke(leaf, _start)
            .Revoke([1], _start, X509RevocationReason.WeakAlgorithmOrKey)
            .Revoke(new X509CrlEntry([2], new DateTimeOffset(2051, 1, 1, 0, 0, 0, TimeSpan.Zero), [invalid, new X509Extension("1.2.3", [5, 0], false)]))
            .IssueFrom(_root);

        Assert.That(X509CrlParser.ParsePem(crl.ExportPem()).ExportDer(), Is.EqualTo(crl.ExportDer()));
        IReadOnlyList<X509CrlEntry> entries = crl.RevokedCertificates;
        Assert.That(entries[0].SerialNumber.ToArray(), Is.EqualTo(leaf.SerialNumber.ToArray()));
        Assert.That(entries[0].Extensions, Is.Empty);
        Assert.That(entries[0].Reason, Is.EqualTo(X509RevocationReason.Unspecified));
        Assert.That(entries[0].InvalidityDate, Is.Null);
        Assert.That(entries[0].CertificateIssuer.Single().DirectoryName, Is.EqualTo(_root.Certificate.Subject));
        Assert.That(entries[1].Reason, Is.EqualTo(X509RevocationReason.WeakAlgorithmOrKey));
        Assert.That(entries[2].RevocationDate.Year, Is.EqualTo(2051));
        Assert.That(entries[2].InvalidityDate, Is.EqualTo(_start.AddDays(-9)));
        Assert.That(entries[2].Extensions["1.2.3"], Is.Not.Null);
    }

    [Test]
    public void EntriesAreCarriedOver()
    {
        X509Crl previous = Crl().Revoke([1], _start, X509RevocationReason.CertificateHold).Revoke([2], _start).IssueFrom(_root);

        X509Crl all = Crl(2).WithEntriesFrom(previous).Revoke([3], _start).IssueFrom(_root);
        X509Crl released = Crl(3).WithEntriesFrom(all, entry => entry.Reason != X509RevocationReason.CertificateHold).IssueFrom(_root);

        Assert.That(GetSerialNumbers(all), Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(all.RevokedCertificates[0].Reason, Is.EqualTo(X509RevocationReason.CertificateHold));
        Assert.That(GetSerialNumbers(released), Is.EqualTo(new[] { 2, 3 }));
        Rejected(() => Crl(2).WithEntriesFrom(previous).IssueFrom(_other), "another issuer");
    }

    [Test]
    public void IndirectCrlNamesIssuers()
    {
        X509Certificate own = Leaf();
        X509Certificate foreign = Leaf(_other, new X509DistributionPoint([X509GeneralName.FromUri(PointUri)], null, [DirectoryName(_root)]));
        X509Certificate unrelated = Leaf(_other);
        X509Crl crl = Crl().WithIssuingDistributionPoint(_indirect)
            .Revoke(own, _start)
            .Revoke(foreign, _start)
            .Revoke(unrelated, _start)
            .Revoke([5], _start)
            .IssueFrom(_root);

        Assert.That(
            crl.RevokedCertificates.Select(e => e.Extensions.HasExtension(X509CertificateIssuerExtension.ExtensionOid)),
            Is.EqualTo(new[] { false, true, false, true }));
        Assert.That(
            crl.RevokedCertificates.Select(e => e.CertificateIssuer.Single().DirectoryName!.ToString()),
            Is.EqualTo(new[] { "CN=Root,O=Test", "CN=Other", "CN=Other", "CN=Root,O=Test" }));
        Assert.That(crl.Verify(_root.Certificate, _start), Is.EqualTo(CrlVerificationStatus.Valid));
        Assert.That(GetState(crl, own), Is.EqualTo(CertificateRevocationState.Revoked));
        Assert.That(GetState(crl, foreign), Is.EqualTo(CertificateRevocationState.Revoked));

        // Its CA did not delegate revocation to the issuer of the CRL.
        Assert.That(GetState(crl, unrelated), Is.EqualTo(CertificateRevocationState.Unknown));

        // The same serial number of another issuer is another certificate.
        X509Certificate sameNumber = Validity("CN=a").WithSerialNumber(foreign.SerialNumber.Span).WithKey(_leafKey).IssueFrom(_root);
        Assert.That(GetState(crl, sameNumber), Is.EqualTo(CertificateRevocationState.NotRevoked));

        X509Crl copy = Crl(2).WithIssuingDistributionPoint(_indirect).WithEntriesFrom(crl, e => e.SerialNumber.Length > 1).IssueFrom(_other);
        Assert.That(GetState(copy, unrelated), Is.EqualTo(CertificateRevocationState.Revoked));

        var bouncyCastle = new Org.BouncyCastle.X509.X509CrlParser().ReadCrl(crl.ExportDer());
        var bcForeign = new Org.BouncyCastle.X509.X509CertificateParser().ReadCertificate(foreign.ExportDer());
        Assert.That(bouncyCastle.IsRevoked(bcForeign), Is.True);
    }

    [Test]
    public void StatusDependsOnScope()
    {
        X509Certificate leaf = Leaf();
        X509Certificate withPoint = Leaf(_root, X509DistributionPoint.FromUri(PointUri));
        X509Certificate authority = Validity("CN=CA").AsAuthority().WithKey(_root.Certificate.PublicKey).IssueFrom(_root);

        AssertStates(null, revoked: [], notRevoked: [leaf, withPoint, authority], unknown: [Leaf(_other)]);
        AssertStates(null, revoked: [leaf, authority], notRevoked: [withPoint], unknown: []);
        AssertStates(new(scope: X509CrlScope.EndEntities), revoked: [leaf], notRevoked: [withPoint], unknown: [authority]);
        AssertStates(new(scope: X509CrlScope.Authorities), revoked: [authority], notRevoked: [], unknown: [leaf, withPoint]);
        AssertStates(new([X509GeneralName.FromUri(PointUri)]), revoked: [], notRevoked: [withPoint], unknown: [leaf, authority]);
        AssertStates(new([X509GeneralName.FromUri(PointUri + "2"), DirectoryName(_root)]), revoked: [], notRevoked: [leaf, withPoint], unknown: []);
        AssertStates(new(onlySomeReasons: CrlReasons.KeyCompromise), revoked: [leaf], notRevoked: [], unknown: [withPoint]);

        static void AssertStates(
            X509IssuingDistributionPointExtension? point, X509Certificate[] revoked, X509Certificate[] notRevoked, X509Certificate[] unknown)
        {
            ICrlStage builder = Crl();
            if (point is not null) builder.WithIssuingDistributionPoint(point);
            foreach (X509Certificate certificate in revoked) builder.Revoke(certificate, _start, X509RevocationReason.KeyCompromise);
            X509Crl crl = builder.IssueFrom(_root);

            foreach (X509Certificate certificate in revoked)
            {
                CertificateRevocationStatus status = crl.GetStatus(certificate);
                Assert.That(status.State, Is.EqualTo(CertificateRevocationState.Revoked));
                Assert.That(status.Entry!.Reason, Is.EqualTo(X509RevocationReason.KeyCompromise));
            }

            foreach (X509Certificate certificate in notRevoked) Assert.That(GetState(crl, certificate), Is.EqualTo(CertificateRevocationState.NotRevoked));
            foreach (X509Certificate certificate in unknown) Assert.That(GetState(crl, certificate), Is.EqualTo(CertificateRevocationState.Unknown));
        }
    }

    [Test]
    public void DeltaUpdatesCompleteCrl()
    {
        X509Certificate held = Leaf(), revokedLater = Leaf(), revoked = Leaf(), valid = Leaf();
        X509Crl complete = Crl(10).Revoke(held, _start, X509RevocationReason.CertificateHold).Revoke(revoked, _start).IssueFrom(_root);
        X509Crl delta = Crl(12).AsDeltaOf(9)
            .Revoke(held, _start, X509RevocationReason.RemoveFromCrl)
            .Revoke(revokedLater, _start, X509RevocationReason.Superseded)
            .IssueFrom(_root);

        Assert.That(delta.BaseNumber, Is.EqualTo(new BigInteger(9)));
        Assert.That(delta.Verify(_root.Certificate, _start), Is.EqualTo(CrlVerificationStatus.Valid));
        Assert.That(GetState(complete, held), Is.EqualTo(CertificateRevocationState.Revoked));
        Assert.That(GetState(delta, held), Is.EqualTo(CertificateRevocationState.Unknown));
        Assert.That(GetState(delta, valid), Is.EqualTo(CertificateRevocationState.Unknown));
        Assert.That(GetState(delta, revokedLater), Is.EqualTo(CertificateRevocationState.Revoked));
        AssertStates(delta, CertificateRevocationState.NotRevoked, CertificateRevocationState.Revoked, CertificateRevocationState.NotRevoked);

        // Changes that this complete CRL already has.
        AssertStates(
            Crl(10).AsDeltaOf(9).Revoke(held, _start, X509RevocationReason.RemoveFromCrl).IssueFrom(_root),
            CertificateRevocationState.Revoked, CertificateRevocationState.NotRevoked, CertificateRevocationState.NotRevoked);

        // A gap between the CRLs, another scope and another issuer.
        foreach (X509Crl other in new[] {
            Crl(12).AsDeltaOf(11).IssueFrom(_root),
            Crl(12).AsDeltaOf(9).WithIssuingDistributionPoint(_indirect).IssueFrom(_root),
            Crl(12).AsDeltaOf(9).IssueFrom(_other)
        })
        {
            AssertStates(other, CertificateRevocationState.Revoked, CertificateRevocationState.Unknown, CertificateRevocationState.Unknown);
        }

        // A delta CRL for some reasons does not hide what the complete CRL has.
        var someReasons = new X509IssuingDistributionPointExtension(onlySomeReasons: CrlReasons.Superseded);
        X509Crl partial = Crl(10).WithIssuingDistributionPoint(someReasons).Revoke(revoked, _start).IssueFrom(_root);
        X509Crl partialDelta = Crl(11).AsDeltaOf(10).WithIssuingDistributionPoint(someReasons).IssueFrom(_root);
        Assert.That(partial.GetStatus(revoked, partialDelta).State, Is.EqualTo(CertificateRevocationState.Revoked));
        Assert.That(partial.GetStatus(valid, partialDelta).State, Is.EqualTo(CertificateRevocationState.Unknown));

        Assert.Throws<ArgumentException>(() => complete.GetStatus(held, complete));
        Assert.Throws<ArgumentException>(() => delta.GetStatus(held, delta));

        void AssertStates(X509Crl d, CertificateRevocationState heldState, CertificateRevocationState laterState, CertificateRevocationState validState)
        {
            Assert.That(complete.GetStatus(held, d).State, Is.EqualTo(heldState));
            Assert.That(complete.GetStatus(revokedLater, d).State, Is.EqualTo(laterState));
            Assert.That(complete.GetStatus(valid, d).State, Is.EqualTo(validState));
            Assert.That(complete.GetStatus(revoked, d).State, Is.EqualTo(CertificateRevocationState.Revoked));
        }
    }

    [Test]
    public void VerifyReportsProblems()
    {
        X509Crl crl = Crl().IssueFrom(_root);
        X509Certificate root = _root.Certificate;
        using var key = new TestKey("Ed25519");
        X509Certificate sameKey = Validity("CN=Root,O=Test").AsAuthority().WithExtension(new X509SubjectKeyIdentifierExtension([1]))
            .WithKeyUsage(X509KeyUsageFlags.KeyCertSign).SelfSign(key.Key).Certificate;

        AssertStatus(crl, root, _start.AddSeconds(-1), CrlVerificationStatus.NotYetValid);
        AssertStatus(crl, root, _start.AddDays(7), CrlVerificationStatus.Valid);
        AssertStatus(crl, root, _start.AddDays(7).AddSeconds(1), CrlVerificationStatus.Expired);
        AssertStatus(crl, sameKey, _start, CrlVerificationStatus.AuthorityKeyMismatch | CrlVerificationStatus.IssuerCannotSignCrls);
        AssertStatus(
            crl, _other.Certificate, _start, CrlVerificationStatus.IssuerMismatch | CrlVerificationStatus.InvalidSignature | CrlVerificationStatus.AuthorityKeyMismatch);
        AssertStatus(
            Crl().WithExtension(new X509Extension("1.2.3", [5, 0], critical: true)).IssueFrom(_root), root, _start, CrlVerificationStatus.UnknownCriticalExtension);
        AssertStatus(Crl().WithExtension(new X509Extension("1.2.3", [5, 0], critical: false)).IssueFrom(_root), root, _start, CrlVerificationStatus.Valid);
        AssertStatus(
            Crl().Revoke(new X509CrlEntry([1], _start, [new X509Extension("1.2.3", [5, 0], critical: true)])).Revoke([2], _start).IssueFrom(_root),
            root, _start, CrlVerificationStatus.UnknownCriticalExtension);

        byte[] changed = crl.ExportDer();
        changed[^1] ^= 1;
        AssertStatus(X509CrlParser.ParseDer(changed), root, _start, CrlVerificationStatus.InvalidSignature);

        static void AssertStatus(X509Crl crl, X509Certificate issuer, DateTimeOffset time, CrlVerificationStatus expected) =>
            Assert.That(crl.Verify(issuer, time), Is.EqualTo(expected));
    }

    [Test]
    public void AuthorityKeyIdentifierCanNameTheCertificate()
    {
        X509Certificate root = _root.Certificate;
        byte[] serialNumber = root.SerialNumber.ToArray();

        Assert.That(VerifyWith(root.Issuer, serialNumber), Is.EqualTo(CrlVerificationStatus.Valid));
        Assert.That(VerifyWith(root.Issuer, [1]), Is.EqualTo(CrlVerificationStatus.AuthorityKeyMismatch));
        Assert.That(VerifyWith(_other.Certificate.Subject, serialNumber), Is.EqualTo(CrlVerificationStatus.AuthorityKeyMismatch));

        CrlVerificationStatus VerifyWith(X509Name issuer, byte[] number) => Crl()
            .WithExtension(X509AuthorityKeyIdentifierExtension.CreateFromIssuerNameAndSerialNumber(issuer, number))
            .IssueFrom(_root).Verify(root, _start);
    }

    [Test]
    public void MalformedCertificateExtensionsAreNotTrusted()
    {
        X509Crl crl = Crl().IssueFrom(_root);
        X509Certificate badUsage = Issue("CN=Root,O=Test", X509KeyUsageExtension.ExtensionOid);
        X509Certificate badKeyIdentifier = Issue("CN=Root,O=Test", X509SubjectKeyIdentifierExtension.ExtensionOid);
        X509Certificate badPoints = Issue("CN=host", X509CrlDistributionPointsExtension.ExtensionOid);

        Assert.That(crl.Verify(badUsage, _start), Is.EqualTo(CrlVerificationStatus.IssuerCannotSignCrls));
        Assert.That(crl.Verify(badKeyIdentifier, _start), Is.EqualTo(CrlVerificationStatus.AuthorityKeyMismatch));
        Assert.That(GetState(crl, badPoints), Is.EqualTo(CertificateRevocationState.Unknown));

        static X509Certificate Issue(string subject, string oid) =>
            UncheckedCertificate.Issue(subject, _root.Key, _root, new X509Extension(oid, [1], critical: false));
    }

    [Test]
    public void StatusIsCompared()
    {
        X509Certificate leaf = Leaf();
        X509Crl crl = Crl().Revoke(leaf, _start, X509RevocationReason.Superseded).IssueFrom(_root);
        CertificateRevocationStatus revoked = crl.GetStatus(leaf);
        CertificateRevocationStatus same = crl.GetStatus(leaf);
        CertificateRevocationStatus valid = crl.GetStatus(Leaf());

        Assert.That(revoked == same, Is.True);
        Assert.That(revoked != valid, Is.True);
        Assert.That(revoked.Equals((object)same), Is.True);
        Assert.That(revoked.Equals((object)"Revoked"), Is.False);
        Assert.That(revoked.GetHashCode(), Is.EqualTo(same.GetHashCode()));
        Assert.That(revoked.ToString(), Is.EqualTo("Revoked: Superseded"));
        Assert.That(valid.ToString(), Is.EqualTo("NotRevoked"));
    }

    [Test]
    public void DurationSetsNextUpdate()
    {
        X509Crl crl = X509CrlBuilder.WithNumber(1).ValidFor(TimeSpan.FromHours(1)).IssueFrom(_root);

        // The end is inclusive.
        Assert.That(crl.NextUpdate - crl.ThisUpdate, Is.EqualTo(TimeSpan.FromSeconds(3599)));
    }

    [Test]
    public void Version1IsRead()
    {
        X509Crl crl = X509CrlParser.ParseDer(Encode(isVersion2: false));

        Assert.That(crl.Version, Is.EqualTo(1));
        Assert.That(crl.NextUpdate, Is.Null);
        Assert.That(crl.Number, Is.Null);
        Assert.That(GetSerialNumbers(crl), Is.EqualTo(new[] { 5 }));
        Assert.That(crl.Verify(_root.Certificate, _start) & ~CrlVerificationStatus.InvalidSignature, Is.EqualTo(CrlVerificationStatus.NoNextUpdate));
    }

    [Test]
    public void MalformedCrlsAreRejected()
    {
        byte[] directory = DirectoryName(_root).Encoded.ToArray();
        Assert.DoesNotThrow(() => Parse([new X509Extension("2.5.29.21", [10, 1, 4], false)]));
        Invalid([new X509Extension("2.5.29.21", [10, 1, 7], false)]);
        Invalid([new X509Extension("2.5.29.21", [10, 1, 12], false)]);
        Invalid([new X509CrlReasonExtension(X509RevocationReason.Superseded), new X509CrlReasonExtension(X509RevocationReason.Superseded)]);
        Invalid([new X509CertificateIssuerExtension([DirectoryName(_other)])]);
        Invalid([], new X509Extension(X509CrlNumberExtension.ExtensionOid, [2, 1, 0xFF], false));
        Invalid([], new X509Extension(X509IssuingDistributionPointExtension.ExtensionOid, [0x30, 0], true));
        Assert.Throws<CryptographicException>(() => X509CrlParser.ParseDer([.. Crl().IssueFrom(_root).ExportDer(), 0]));
        Assert.Throws<CryptographicException>(() => X509CrlParser.ParsePem(_root.Certificate.ExportPem()));

        static X509Crl Parse(X509Extension[] entry, params X509Extension[] list) => X509CrlParser.ParseDer(Encode(isVersion2: true, entry, list));

        static void Invalid(X509Extension[] entry, params X509Extension[] list) => Assert.Throws<CryptographicException>(() => Parse(entry, list));
    }

    [Test]
    public void InvalidArgumentsAreRejected()
    {
        X509Certificate leaf = Leaf();
        var reason = new X509CrlReasonExtension(X509RevocationReason.Superseded);
        var old = new DateTimeOffset(1949, 12, 31, 0, 0, 0, TimeSpan.Zero);
        Invalid(() => X509CrlBuilder.WithNumber(-1));
        Invalid(() => X509CrlBuilder.WithNumber(BigInteger.Pow(2, 159)));
        Invalid(() => X509CrlBuilder.WithNumber(1).ValidFor(0));
        Invalid(() => X509CrlBuilder.WithNumber(1).ValidFor(TimeSpan.FromSeconds(1)));
        Invalid(() => X509CrlBuilder.WithNumber(1).ValidBetween(_start, _start));
        Invalid(() => X509CrlBuilder.WithNumber(1).ValidBetween(_start, _start.AddMilliseconds(1)));
        Invalid(() => X509CrlBuilder.WithNumber(1).ValidBetween(old, _start));
        Invalid(() => Crl().Revoke((X509Certificate)null!, _start));
        Invalid(() => Crl().Revoke((X509CrlEntry)null!));
        Invalid(() => Crl().Revoke(leaf, old));
        Invalid(() => Crl().Revoke(leaf, _start, (X509RevocationReason)7));
        Invalid(() => Crl().Revoke([], _start));
        Invalid(() => Crl().Revoke([0], _start));
        Invalid(() => Crl().Revoke([0x80], _start));
        Invalid(() => Crl().WithEntriesFrom(null!));
        Invalid(() => Crl().AsDeltaOf(-1));
        Invalid(() => Crl().WithIssuingDistributionPoint(new(scope: X509CrlScope.AttributeCertificates)));
        Invalid(() => Crl().WithExtension(new X509OcspNoCheckExtension()));
        Invalid(() => Crl().WithExtension(reason));
        Invalid(() => Crl().WithExtension(new X509Extension(X509DeltaCrlIndicatorExtension.ExtensionOid, [2, 1, 1], false)));
        Invalid(() => Crl().WithExtension(new X509AuthorityInformationAccessExtension(["http://a"], null)));
        Invalid(() => Crl().SignedWith(null!));
        Invalid(() => Crl().IssueFrom(null!));
        X509Crl crl = Crl().IssueFrom(_root);
        Invalid(() => crl.Verify(null!));
        Invalid(() => crl.VerifySignature((X509Certificate)null!));
        Invalid(() => crl.VerifySignature((CertificatePublicKey)null!));
        Invalid(() => crl.GetStatus(null!));
        Invalid(() => crl.GetStatus(null!, crl));
        Invalid(() => crl.GetStatus(leaf, null!));
        Invalid(() => new X509CrlEntry([1], _start, [reason, reason]));
        Invalid(() => new X509CrlEntry([1], _start, [new X509CrlNumberExtension(1)]));
        Invalid(() => new X509CrlEntry([1], _start, [new X509Extension(X509CrlReasonExtension.ExtensionOid, [10, 1, 4], true)]));

        static void Invalid(Func<object> action) => Assert.That(() => action(), Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public void RulesAreChecked()
    {
        X509Certificate leaf = Leaf();
        using var key = new TestKey("Ed25519");
        CertificateWithKey noCrlSign = Validity("CN=a").AsAuthority().WithKeyUsage(X509KeyUsageFlags.KeyCertSign).SelfSign(key.Key);
        CertificateWithKey noSubject = Validity("").WithDnsName("a").WithKeyUsage(X509KeyUsageFlags.CrlSign).SelfSign(key.Key);
        CertificateWithKey delegated = Validity("CN=CRLs").WithKeyUsage(X509KeyUsageFlags.CrlSign).SelfSign(key.Key);

        Rejected(() => Crl().IssueFrom(noCrlSign), "key usage");
        Rejected(() => Crl().IssueFrom(noSubject), "no subject");
        Assert.DoesNotThrow(() => Crl().IssueFrom(delegated));
        Rejected(() => Crl().Revoke(leaf, _start).Revoke(leaf.SerialNumber.Span, _start).IssueFrom(_root), "twice");
        Rejected(() => Crl().Revoke(leaf, _start).IssueFrom(_other), "another issuer");
        Rejected(() => Crl().Revoke(leaf, _start, X509RevocationReason.RemoveFromCrl).IssueFrom(_root), "Only a delta CRL");
        Rejected(() => Crl(5).AsDeltaOf(5).IssueFrom(_root), "lower");
        Rejected(() => Crl(5).AsDeltaOf(4).WithExtension(new X509FreshestCrlExtension([X509DistributionPoint.FromUri(PointUri)])).IssueFrom(_root), "delta CRL");
        Rejected(() => Crl(5).AsDeltaOf(4).AsDeltaOf(3).IssueFrom(_root), "twice");
        Rejected(() => Crl().WithExtension(new X509CrlNumberExtension(1)).IssueFrom(_root), "twice");
        Assert.Throws<ArgumentException>(() => Crl().SignedWith(CertificateSignatureAlgorithm.RsaPkcs1Sha256).IssueFrom(_root));
    }

    [Test]
    public async Task ChangesWhileSigningHaveNoEffect()
    {
        var pending = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var ecdsa = new ECDsaKey("P-256");
        ReadOnlyMemory<byte> digest = default;
        using CertificateKey key = CertificateKey.CreateExternal(TestKey.GetPublicKey(ecdsa), (d, _, _) => {
            digest = d;
            return pending.Task;
        });
        X509Certificate issuer = Validity("CN=a").AsAuthority().WithKey(key.PublicKey).IssueFrom(_root);
        ICrlStage builder = Crl().Revoke([1], _start);

        Rejected(() => builder.IssueFrom(issuer.WithKey(key)), "IssueFromAsync");
        Task<X509Crl> task = builder.IssueFromAsync(issuer.WithKey(key));
        Assert.That(task.IsCompleted, Is.False);
        builder.Revoke([2], _start);
        pending.SetResult(ecdsa.SignHash(digest.Span));
        X509Crl crl = await task.ConfigureAwait(false);

        Assert.That(crl.Verify(issuer, _start), Is.EqualTo(CrlVerificationStatus.Valid));
        Assert.That(GetSerialNumbers(crl), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public void CancellationReachesCaller()
    {
        using var ecdsa = new ECDsaKey("P-256");
        using var cancellation = new CancellationTokenSource();
        using CertificateKey key = CertificateKey.CreateExternal(
            TestKey.GetPublicKey(ecdsa),
            async (_, _, token) => {
                await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                return [];
            });
        X509Certificate issuer = Validity("CN=a").AsAuthority().WithKey(key.PublicKey).IssueFrom(_root);

        Task task = Crl().IssueFromAsync(issuer.WithKey(key), cancellation.Token);
        cancellation.Cancel();
        Assert.That(async () => await task.ConfigureAwait(false), Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void LargeCrlIsIndexed()
    {
        ICrlStage builder = Crl();
        for (int i = 1; i <= 20_000; i++) builder.Revoke([1, (byte)(i >> 8), (byte)(i & 0xFF)], _start);
        X509Crl crl = builder.IssueFrom(_root);

        Assert.That(crl.RevokedCertificates, Has.Count.EqualTo(20_000));
        Assert.That(GetState(crl, Create([1, 0, 1])), Is.EqualTo(CertificateRevocationState.Revoked));
        Assert.That(GetState(crl, Create([1, 0x4E, 0x20])), Is.EqualTo(CertificateRevocationState.Revoked));
        Assert.That(GetState(crl, Create([1, 0x4E, 0x21])), Is.EqualTo(CertificateRevocationState.NotRevoked));

        static X509Certificate Create(byte[] serialNumber) => Validity("CN=a").WithSerialNumber(serialNumber).WithKey(_leafKey).IssueFrom(_root);
    }

#if NET8_0_OR_GREATER
    [TestCase("RSA")]
    [TestCase("P-384")]
    public void PlatformCrlsAreCompatible(string name)
    {
        using var key = new TestKey(name);
        CertificateWithKey root = Validity("CN=Root").AsAuthority().SelfSign(key.Key);
        X509Crl crl = Crl(77).Revoke([1], _start).Revoke([2], _start, X509RevocationReason.Superseded).IssueFrom(root);

        Platform.CertificateRevocationListBuilder platform = Platform.CertificateRevocationListBuilder.Load(crl.ExportDer(), out BigInteger number);
        Assert.That(number, Is.EqualTo(new BigInteger(77)));
        Assert.That(platform.RemoveEntry([2]), Is.True);
        platform.AddEntry([3], _start, Platform.X509RevocationReason.WeakAlgorithmOrKey);

        using RSA rsa = TestKey.ImportRsa("RSA");
        byte[] encoded = platform.Build(
            new Platform.X500DistinguishedName("CN=Platform"),
            Platform.X509SignatureGenerator.CreateForRSA(rsa, RSASignaturePadding.Pkcs1),
            78,
            _start.AddDays(1),
            HashAlgorithmName.SHA256,
            Platform.X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier([1, 2, 3]),
            _start);
        X509Crl parsed = X509CrlParser.ParseDer(encoded);
        using CertificateKey rsaKey = CertificateKey.Create(rsa);

        Assert.That(parsed.VerifySignature(rsaKey.PublicKey), Is.True);
        Assert.That(parsed.Number, Is.EqualTo(new BigInteger(78)));
        Assert.That(GetSerialNumbers(parsed), Is.EqualTo(new[] { 1, 3 }));
        Assert.That(parsed.RevokedCertificates[1].Reason, Is.EqualTo(X509RevocationReason.WeakAlgorithmOrKey));
    }

    [Test]
    public void ReasonsMatchPlatform() => Assert.That(
        Enum.GetValues<X509RevocationReason>().Select(r => (r.ToString(), (int)r)),
        Is.EqualTo(Enum.GetValues<Platform.X509RevocationReason>().Select(r => (r.ToString(), (int)r))));
#endif

    private static void Rejected(Func<object> action, string message) =>
        Assert.That(() => action(), Throws.InvalidOperationException.With.Message.Contains(message));

    private static CertificateWithKey CreateAuthority(string name)
    {
        byte[] seed = new byte[32];
        if (name == "CN=Other") seed[0] = 1;
        CertificateKey key = CertificateKey.CreateEd25519(seed);
        return new CertificateWithKey(Validity(name).AsAuthority().SelfSign(key).Certificate, key, ownsKey: true);
    }

    private static ICertificateRoleStage Validity(string subject) => X509CertificateBuilder.ForSubject(subject).ValidBetween(_start, _start.AddDays(30));

    private static ICrlStage Crl(int number = 1) => X509CrlBuilder.WithNumber(number).ValidBetween(_start, _start.AddDays(7));

    private static X509Certificate Leaf(CertificateWithKey? issuer = null, X509DistributionPoint? point = null)
    {
        IEndEntityStage builder = Validity("CN=host");
        if (point is not null) builder.WithExtension(new X509CrlDistributionPointsExtension([point]));
        return builder.WithKey(_leafKey).IssueFrom(issuer ?? _root);
    }

    private static X509GeneralName DirectoryName(CertificateWithKey authority) => X509GeneralName.FromDirectoryName(authority.Certificate.Subject);

    private static CertificateRevocationState GetState(X509Crl crl, X509Certificate certificate) => crl.GetStatus(certificate).State;

    private static int[] GetSerialNumbers(X509Crl crl) => [.. crl.RevokedCertificates.Select(e => (int)e.SerialNumber.Span[0])];

    private static byte[] Encode(bool isVersion2, X509Extension[]? entryExtensions = null, X509Extension[]? extensions = null)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                if (isVersion2) writer.WriteInteger(1);
                writer.WriteEncodedValue(CertificateSignatureAlgorithm.Ed25519.EncodedAlgorithmIdentifier.Span);
                _root.Certificate.Subject.WriteTo(writer);
                writer.WriteTime(_start);
                using (writer.PushSequence())
                using (writer.PushSequence())
                {
                    writer.WriteInteger(5);
                    writer.WriteTime(_start);
                    if (entryExtensions is { Length: > 0 }) Write(entryExtensions);
                }

                if (extensions is { Length: > 0 })
                {
                    using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true))) Write(extensions);
                }
            }

            writer.WriteEncodedValue(CertificateSignatureAlgorithm.Ed25519.EncodedAlgorithmIdentifier.Span);
            writer.WriteBitString(new byte[64]);
        }

        return writer.Encode();

        void Write(X509Extension[] items) => writer.WriteList(items, nameof(items), static (w, e) => e.WriteTo(w));
    }
}

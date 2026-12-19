// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using Org.BouncyCastle.Ocsp;
using Org.BouncyCastle.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Bc = Org.BouncyCastle.Asn1.X509;
using BcCertificate = Org.BouncyCastle.X509.X509Certificate;

/// <summary>
/// Tests for OCSP requests and for responses that the builder has signed.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class OcspResponseBuilderTests
{
    private static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
    private static readonly DateTimeOffset _thisUpdate = new(_now.UtcTicks - (_now.UtcTicks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
    private static readonly DateTimeOffset _nextUpdate = _thisUpdate.AddDays(1);
    private static readonly CertificateWithKey _ca = CreateCa("CN=CA");
    private static readonly CertificateWithKey _otherCa = CreateCa("CN=Other CA");
    private static readonly CertificateWithKey _responder = CreateResponder(_ca);
    private static readonly OcspCertId _certId = OcspCertId.Create(CreateLeaf(_ca), _ca.Certificate);
    private static readonly OcspCertId _otherCertId = OcspCertId.Create(CreateLeaf(_otherCa), _otherCa.Certificate);
    private static readonly X509Extension _unknown = new("1.3.6.1.4.1.99999.1", [0x05, 0x00], critical: false);
    private static readonly X509Extension _unknownCritical = new("1.3.6.1.4.1.99999.1", [0x05, 0x00], critical: true);

    [OneTimeTearDown]
    public void DisposeKeys()
    {
        _ca.Dispose();
        _otherCa.Dispose();
        _responder.Dispose();
    }

    [TestCaseSource(typeof(TestKey), nameof(TestKey.Names))]
    public async Task EveryKeySigns(string name)
    {
        using var key = new TestKey(name);
        CertificateWithKey authority = CreateCa("CN=CA", key.Key);
        OcspCertId certId = OcspCertId.Create(CreateLeaf(authority), authority.Certificate, "SHA256");
        CertificateWithKey delegated = CreateResponder(_ca, key.Key);

        foreach ((CertificateWithKey responder, OcspCertId id, X509Certificate issuer) in new[] {
            (authority, certId, authority.Certificate), (delegated, _certId, _ca.Certificate)
        })
        {
            IOcspResponseStage builder = Response().Good(id);
            foreach (OcspResponse response in new[] { builder.SignFrom(responder), await builder.SignFromAsync(responder).ConfigureAwait(false) })
            {
                Assert.That(response.Verify(id, issuer), Is.EqualTo(OcspVerificationStatus.Valid));
                Assert.That(response.VerifySignature(issuer), Is.True);
                Assert.That(response.SignatureAlgorithmOid, Is.EqualTo(key.Key.DefaultSignatureAlgorithm!.Oid));
                Assert.That(response.ResponderCerts is not null, Is.EqualTo(responder == delegated));

                var other = (BasicOcspResp)new OcspResp(response.RawDer.ToArray()).GetResponseObject();
                Assert.That(other.Verify(ToBouncyCastle(responder.Certificate).GetPublicKey()), Is.True);
            }
        }
    }

    [Test]
    public void BouncyCastleReadsResponse()
    {
        OcspCertId revoked = NewCertId(1), unspecified = NewCertId(2), unknown = NewCertId(3);
        DateTimeOffset revokedAt = _thisUpdate.AddDays(-3);
        var nonce = new OcspNonceExtension();
        OcspResponse response = Response()
            .Good(_certId, [new OcspArchiveCutoffExtension(revokedAt)])
            .Revoked(revoked, revokedAt, X509RevocationReason.KeyCompromise)
            .Revoked(unspecified, revokedAt)
            .Unknown(unknown)
            .WithNonce(nonce)
            .SignFrom(_responder);

        var other = (BasicOcspResp)new OcspResp(response.RawDer.ToArray()).GetResponseObject();

        Assert.That(other.ResponderId, Is.EqualTo(new RespID(ToBouncyCastle(_responder.Certificate).SubjectDN)));
        Assert.That(
            other.ResponseExtensions.GetExtensionValue(new(OcspNonceExtension.ExtensionOid)).GetOctets(),
            Is.EqualTo(nonce.RawDataMemory.ToArray()));
        Assert.That(other.GetCerts().Single().GetEncoded(), Is.EqualTo(_responder.Certificate.ExportDer()));
        Assert.That(other.Responses, Has.Length.EqualTo(4));
        Assert.That(other.Responses.Select(r => r.ThisUpdate.ToUniversalTime()), Is.All.EqualTo(_thisUpdate.UtcDateTime));
        Assert.That(other.Responses.Select(r => r.NextUpdate!.Value.ToUniversalTime()), Is.All.EqualTo(_nextUpdate.UtcDateTime));
        Assert.That(other.Responses[0].GetCertStatus(), Is.EqualTo(CertificateStatus.Good));
        Assert.That(other.Responses[0].SingleExtensions.GetExtension(new(OcspArchiveCutoffExtension.ExtensionOid)), Is.Not.Null);
        var status = (RevokedStatus)other.Responses[1].GetCertStatus();
        Assert.That(status.RevocationTime.ToUniversalTime(), Is.EqualTo(revokedAt.UtcDateTime));
        Assert.That(status.RevocationReason, Is.EqualTo((int)X509RevocationReason.KeyCompromise));
        Assert.That(((RevokedStatus)other.Responses[2].GetCertStatus()).HasRevocationReason, Is.False);
        Assert.That(other.Responses[3].GetCertStatus(), Is.TypeOf<UnknownStatus>());
    }

    [Test]
    public void ResponseOfBouncyCastleIsVerified([Values] bool usesKeyHash)
    {
        BcCertificate issuer = ToBouncyCastle(_ca.Certificate);
        BcCertificate responder = ToBouncyCastle(_responder.Certificate);
        var nonce = new OcspNonceExtension();
        var generator = new BasicOcspRespGenerator(usesKeyHash ? new RespID(responder.GetPublicKey()) : new RespID(responder.SubjectDN));
        generator.AddResponse(
            new CertificateID(CertificateID.DigestSha1, issuer, new(1, _certId.SerialNumber)),
            new RevokedStatus(_thisUpdate.UtcDateTime, (int)X509RevocationReason.Superseded),
            _thisUpdate.UtcDateTime, _nextUpdate.UtcDateTime, null);
        generator.SetResponseExtensions(ToBouncyCastle(nonce));
        BasicOcspResp basicResponse = generator.Generate(
            "SHA256withECDSA", PrivateKeyFactory.CreateKey(_responder.Key.ExportPkcs8PrivateKey()), [responder], _thisUpdate.UtcDateTime);

        OcspResponse response = OcspResponse.Decode(new OCSPRespGenerator().Generate(0, basicResponse).GetEncoded());

        Assert.That(response.Verify(_certId, _ca.Certificate, new() { Nonce = nonce }), Is.EqualTo(OcspVerificationStatus.Valid));
        Assert.That(response.Nonce!.Nonce.ToArray(), Is.EqualTo(nonce.Nonce.ToArray()));
        Assert.That(response.ResponderKeyHash is not null, Is.EqualTo(usesKeyHash));
        OcspSingleResponse single = response.FindResponse(_certId)!;
        Assert.That(single.Status, Is.EqualTo(OcspCertStatus.Revoked));
        Assert.That(single.RevocationTime, Is.EqualTo(_thisUpdate));
        Assert.That(single.RevocationReason, Is.EqualTo(X509RevocationReason.Superseded));
    }

    [Test]
    public void BouncyCastleReadsRequest()
    {
        var nonce = new OcspNonceExtension();
        var locator = new OcspServiceLocatorExtension(_ca.Certificate.Subject, [new(X509AccessDescription.OidOcsp, X509GeneralName.FromUri("http://a.example"))]);
        var request = new OcspRequest([new OcspSingleRequest(_certId, [locator]), new OcspSingleRequest(_otherCertId)], [nonce]);

        var other = new OcspReq(request.Encode());

        Assert.That(other.GetRequestList(), Has.Length.EqualTo(2));
        Assert.That(other.GetRequestList()[0].GetCertID().MatchesIssuer(ToBouncyCastle(_ca.Certificate)), Is.True);
        Assert.That(other.GetRequestList()[0].SingleRequestExtensions.GetExtension(new(OcspServiceLocatorExtension.ExtensionOid)), Is.Not.Null);
        Assert.That(
            other.RequestExtensions.GetExtensionValue(new(OcspNonceExtension.ExtensionOid)).GetOctets(), Is.EqualTo(nonce.RawDataMemory.ToArray()));
    }

    [Test]
    public void RequestOfBouncyCastleIsDecoded([Values] bool isSigned)
    {
        var nonce = new OcspNonceExtension();
        BcCertificate issuer = ToBouncyCastle(_ca.Certificate);
        var generator = new OcspReqGenerator();
        generator.AddRequest(new CertificateID(CertificateID.DigestSha1, issuer, new(1, _certId.SerialNumber)));
        generator.SetRequestorName(issuer.SubjectDN);
        generator.SetRequestExtensions(ToBouncyCastle(nonce));
        byte[] encoded = (isSigned
            ? generator.Generate("SHA256withECDSA", PrivateKeyFactory.CreateKey(_ca.Key.ExportPkcs8PrivateKey()), [issuer])
            : generator.Generate()).GetEncoded();

        OcspRequest request = OcspRequest.Decode(encoded);

        Assert.That(request.CertIds, Is.EqualTo(new[] { _certId }));
        Assert.That(request.CertIds[0].MatchesIssuer(_ca.Certificate), Is.True);
        Assert.That(request.CertIds[0].MatchesIssuer(_otherCa.Certificate), Is.False);
        Assert.That(request.Nonce!.Nonce.ToArray(), Is.EqualTo(nonce.Nonce.ToArray()));
        Assert.That(request.IsSigned, Is.EqualTo(isSigned));
        Assert.That(request.Encode(), Is.EqualTo(encoded));
    }

    [Test]
    public void ResponderAnswersRequest([Values] bool usesNonce)
    {
        var sent = new OcspRequest([_certId, NewCertId(1)], usesNonce ? [new OcspNonceExtension()] : null);

        OcspRequest received = OcspRequest.Decode(sent.Encode());
        IOcspResponseStage builder = OcspResponseBuilder.ValidFor(TimeSpan.FromHours(1)).WithNonce(received.Nonce).WithResponderKeyHash();
        foreach (OcspCertId certId in received.CertIds) builder.Good(certId);
        OcspResponse response = OcspResponse.Decode(builder.SignFrom(_responder).RawDer.Span);

        foreach (OcspCertId certId in sent.CertIds)
        {
            Assert.That(response.Verify(certId, _ca.Certificate, new() { Nonce = sent.Nonce }), Is.EqualTo(OcspVerificationStatus.Valid));
        }

        Assert.That(response.Nonce is not null, Is.EqualTo(usesNonce));
        Assert.That(response.ResponderName, Is.Null);
        OcspSingleResponse single = response.Responses![0];
        Assert.That(single.NextUpdate - single.ThisUpdate, Is.EqualTo(TimeSpan.FromSeconds(3599)));
    }

    private static IEnumerable<TestCaseData> Verifications()
    {
        OcspResponse valid = Response().Good(_certId).WithNonce(new OcspNonceExtension()).SignFrom(_responder);
        var options = new OcspVerificationOptions();
        byte[] changed = valid.RawDer.ToArray();
        int nameInResponse = IndexOf(changed, _certId.SerialNumber);
        changed[nameInResponse + 1] ^= 1;

        yield return Case("Valid", valid, options, OcspVerificationStatus.Valid);
        yield return Case("Error", OcspResponse.CreateError(OcspResponseStatus.TryLater), options, OcspVerificationStatus.NotSuccessful);
        yield return Case("OtherCertificate", Response().Good(NewCertId(1)).SignFrom(_responder), options, OcspVerificationStatus.NoResponse);
        yield return Case("Changed", OcspResponse.Decode(changed), options, OcspVerificationStatus.InvalidSignature | OcspVerificationStatus.NoResponse);
        yield return Case("OtherNonce", valid, new() { Nonce = new OcspNonceExtension() }, OcspVerificationStatus.NonceMismatch);
        yield return Case("SameNonce", valid, new() { Nonce = valid.Nonce }, OcspVerificationStatus.Valid);
        yield return Case("NoNonce", Response().Good(_certId).SignFrom(_responder), new() { Nonce = valid.Nonce }, OcspVerificationStatus.Valid);
        yield return Case("Start", valid, new() { Time = _thisUpdate }, OcspVerificationStatus.Valid);
        yield return Case("BeforeStart", valid, new() { Time = _thisUpdate.AddSeconds(-1) }, OcspVerificationStatus.NotYetValid);
        yield return Case("End", valid, new() { Time = _nextUpdate }, OcspVerificationStatus.Valid);
        yield return Case("AfterEnd", valid, new() { Time = _nextUpdate.AddSeconds(1) }, OcspVerificationStatus.Expired);
        yield return Case(
            "ClockSlow", valid, new() { Time = _thisUpdate.AddSeconds(-5), ClockTolerance = TimeSpan.FromSeconds(5) }, OcspVerificationStatus.Valid);
        yield return Case(
            "ClockFast", valid, new() { Time = _nextUpdate.AddSeconds(6), ClockTolerance = TimeSpan.FromSeconds(5) }, OcspVerificationStatus.Expired);
        yield return Case("UnknownExtension", Response().Good(_certId, [_unknown]).WithExtension(_unknown).SignFrom(_responder), options, OcspVerificationStatus.Valid);
        yield return Case(
            "CriticalInResponse", Response().Good(_certId).WithExtension(_unknownCritical).SignFrom(_responder), options,
            OcspVerificationStatus.UnknownCriticalExtension);
        yield return Case(
            "CriticalInSingleResponse", Response().Good(_certId, [_unknownCritical]).SignFrom(_responder), options,
            OcspVerificationStatus.UnknownCriticalExtension);
        yield return Case(
            "CriticalForOther", Response().Good(_certId).Good(NewCertId(1), [_unknownCritical]).SignFrom(_responder), options,
            OcspVerificationStatus.Valid);
        yield return Case(
            "ResponderOfOtherCa", Response().Good(_certId).SignFrom(CreateResponder(_otherCa, _responder.Key)), options,
            OcspVerificationStatus.UnauthorizedResponder);

        static TestCaseData Case(string name, OcspResponse response, OcspVerificationOptions options, OcspVerificationStatus expected) =>
            new TestCaseData(response, options, expected).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(Verifications))]
    public void VerifyFindsProblems(OcspResponse response, OcspVerificationOptions options, OcspVerificationStatus expected) =>
        Assert.That(response.Verify(_certId, _ca.Certificate, options), Is.EqualTo(expected));

    [Test]
    public void CertificateOfOtherCaIsNotAccepted()
    {
        OcspResponse response = Response().Good(_otherCertId).SignFrom(_responder);

        Assert.That(response.Verify(_otherCertId, _ca.Certificate), Is.EqualTo(OcspVerificationStatus.IssuerMismatch));
        Assert.That(response.Verify(_otherCertId, _otherCa.Certificate), Is.EqualTo(OcspVerificationStatus.UnauthorizedResponder));
    }

    [Test]
    public void TrustedResponderIsAccepted()
    {
        OcspResponse response = Response().Good(_otherCertId).SignFrom(_responder);
        OcspResponse byHash = Response().Good(_otherCertId).WithResponderKeyHash().SignFrom(_responder);
        var trusted = new OcspVerificationOptions { TrustedResponders = [_otherCa.Certificate, _responder.Certificate] };
        var expired = new OcspVerificationOptions {
            TrustedResponders = [_responder.Certificate],
            Time = _responder.Certificate.NotAfter.AddSeconds(1)
        };
        var unrelated = new OcspVerificationOptions { TrustedResponders = [_ca.Certificate] };

        Assert.That(response.Verify(_otherCertId, _otherCa.Certificate, trusted), Is.EqualTo(OcspVerificationStatus.Valid));
        Assert.That(byHash.Verify(_otherCertId, _otherCa.Certificate, trusted), Is.EqualTo(OcspVerificationStatus.Valid));
        Assert.That(
            response.Verify(_otherCertId, _otherCa.Certificate, expired),
            Is.EqualTo(OcspVerificationStatus.UnauthorizedResponder | OcspVerificationStatus.Expired));
        Assert.That(response.Verify(_otherCertId, _otherCa.Certificate, unrelated), Is.EqualTo(OcspVerificationStatus.UnauthorizedResponder));
    }

    [Test]
    public void BuilderChecksArguments()
    {
        IOcspResponseStage builder = Response();

        Assert.Throws<ArgumentOutOfRangeException>(() => OcspResponseBuilder.ValidFor(TimeSpan.FromSeconds(1)));
        Assert.Throws<ArgumentException>(() => OcspResponseBuilder.ValidBetween(_thisUpdate, _thisUpdate));
        Assert.Throws<ArgumentNullException>(() => builder.Good(null!));
        Assert.Throws<ArgumentException>(() => builder.Revoked(_certId, _thisUpdate, X509RevocationReason.RemoveFromCrl));
        Assert.Throws<ArgumentException>(() => builder.Revoked(_certId, _thisUpdate, (X509RevocationReason)7));
        Assert.Throws<ArgumentException>(() => builder.Good(_certId, [new OcspNonceExtension()]));
        Assert.Throws<ArgumentException>(() => builder.Good(_certId, [_unknown, _unknown]));
        Assert.Throws<ArgumentException>(() => builder.WithExtension(new OcspArchiveCutoffExtension(_thisUpdate)));
        Assert.Throws<ArgumentException>(() => builder.WithExtension(new X509Extension(OcspExtendedRevokedExtension.ExtensionOid, [5, 0], critical: true)));
        Assert.Throws<ArgumentException>(() => builder.WithExtension(new X509Extension(OcspNonceExtension.ExtensionOid, [4, 0], critical: false)));
        Assert.Throws<ArgumentNullException>(() => builder.SignFrom(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => OcspResponse.CreateError(OcspResponseStatus.Successful));
        Assert.Throws<ArgumentOutOfRangeException>(() => OcspResponse.CreateError((OcspResponseStatus)4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OcspVerificationOptions().ClockTolerance = TimeSpan.FromSeconds(-1));
    }

    [Test]
    public void BuilderChecksOptionsWhenSigning()
    {
        CertificateWithKey noUsage = CreateCa("CN=CA", _ca.Key, X509KeyUsageFlags.KeyCertSign);
        CertificateWithKey leaf = X509CertificateBuilder.ForSubject("CN=a").ValidFor(days: 1)
            .WithKey(_responder.Key.PublicKey).IssueFrom(_ca).WithKey(_responder.Key);
        CertificateWithKey expired = X509CertificateBuilder.ForSubject("CN=a").ValidBetween(_now.AddDays(-2), _now.AddDays(-1)).AsOcspResponder()
            .WithKey(_responder.Key.PublicKey).IssueFrom(_ca).WithKey(_responder.Key);
        var nonce = new OcspNonceExtension();

        Assert.Throws<InvalidOperationException>(() => Response().SignFrom(_responder));
        Assert.Throws<InvalidOperationException>(() => Response().Good(_certId).Unknown(_certId).SignFrom(_responder));
        Assert.Throws<InvalidOperationException>(() => Response().Good(_certId).WithNonce(nonce).WithNonce(nonce).SignFrom(_responder));
        Assert.Throws<InvalidOperationException>(() => Response().Good(_certId).SignFrom(noUsage));
        Assert.Throws<InvalidOperationException>(() => Response().Good(_certId).SignFrom(leaf));
        Assert.Throws<InvalidOperationException>(() => Response().Good(_certId).SignFrom(expired));
        Assert.Throws<InvalidOperationException>(() => Response().Good(_certId).Good(_otherCertId).SignFrom(_ca));
        Assert.Throws<ArgumentException>(() => Response().Good(_certId).SignedWith(CertificateSignatureAlgorithm.Ed25519).SignFrom(_responder));
    }

    [Test]
    public async Task AsynchronousKeyOnlySignsAsynchronously()
    {
        using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using CertificateKey local = CertificateKey.Create(ecdsa);
        using CertificateKey key = CertificateKey.CreateExternal(local.PublicKey, async (digest, _, _) => {
            await Task.Yield();
            return ecdsa.SignHash(digest.ToArray());
        });
        CertificateWithKey responder = CreateResponder(_ca, key);
        IOcspResponseStage builder = Response().Good(_certId);

        Assert.That(() => builder.SignFrom(responder), Throws.InvalidOperationException.With.Message.Contains("SignFromAsync"));
        OcspResponse response = await builder.SignFromAsync(responder).ConfigureAwait(false);
        Assert.That(response.Verify(_certId, _ca.Certificate), Is.EqualTo(OcspVerificationStatus.Valid));
    }

    [TestCase(OcspResponseStatus.MalformedRequest)]
    [TestCase(OcspResponseStatus.InternalError)]
    [TestCase(OcspResponseStatus.TryLater)]
    [TestCase(OcspResponseStatus.SignatureRequired)]
    [TestCase(OcspResponseStatus.Unauthorized)]
    public void ErrorIsEncoded(OcspResponseStatus status)
    {
        byte[] encoded = OcspResponse.CreateError(status).RawDer.ToArray();

        Assert.That(encoded, Is.EqualTo(new byte[] { 0x30, 0x03, 0x0A, 0x01, (byte)status }));
        Assert.That(OcspResponse.Decode(encoded).ResponseStatus, Is.EqualTo(status));
        Assert.That(new OcspResp(encoded).Status, Is.EqualTo((int)status));
    }

    [Test]
    public void RequestChecksArguments()
    {
        Assert.Throws<ArgumentException>(() => _ = new OcspRequest(Array.Empty<OcspCertId>()));
        Assert.Throws<ArgumentException>(() => _ = new OcspRequest([_certId, _certId]));
        Assert.Throws<ArgumentNullException>(() => _ = new OcspRequest([_certId, null!]));
        Assert.Throws<ArgumentNullException>(() => _ = new OcspRequest(new OcspSingleRequest[] { null! }));
        Assert.Throws<ArgumentException>(() => _ = new OcspRequest(_certId, [new OcspExtendedRevokedExtension()]));
        Assert.Throws<ArgumentException>(() => _ = new OcspSingleRequest(_certId, [new OcspNonceExtension()]));
    }

    [Test]
    public void RequestThatCannotBeAnsweredIsRejected()
    {
        byte[] encoded = new OcspRequest([NewCertId(1), NewCertId(2)]).Encode();
        encoded[encoded.Length - 1] = 1;
        byte[] shortNonce = new OcspRequest(_certId, [new OcspNonceExtension([1])]).Encode();
        shortNonce[shortNonce.Length - 2] = 0x05;

        Assert.That(() => OcspRequest.Decode(encoded), Throws.TypeOf<CryptographicException>());
        Assert.That(() => OcspRequest.Decode(shortNonce), Throws.TypeOf<CryptographicException>());
        Assert.That(() => OcspRequest.Decode(new OcspRequest(_certId, [_unknownCritical]).Encode()), Throws.TypeOf<CryptographicException>());
        Assert.That(
            () => OcspRequest.Decode(new OcspRequest([new OcspSingleRequest(_certId, [_unknownCritical])]).Encode()),
            Throws.TypeOf<CryptographicException>());
        Assert.That(OcspRequest.Decode(new OcspRequest(_certId, [_unknown]).Encode()).Extensions, Has.Count.EqualTo(1));
    }

    [Test]
    public void MalformedRequestThrowsCryptographicException() => ParserTests.AssertMalformedInputIsHandled(
        new OcspRequest([new OcspSingleRequest(_certId, [_unknown])], [new OcspNonceExtension()]).Encode(), der => _ = OcspRequest.Decode(der).Nonce);

    [Test]
    public void MalformedResponseThrowsCryptographicException() => ParserTests.AssertMalformedInputIsHandled(
        Response().Good(_certId, [_unknown]).WithNonce(new OcspNonceExtension()).WithResponderKeyHash().SignFrom(_responder).RawDer.ToArray(),
        der => OcspResponse.Decode(der).Verify(_certId, _ca.Certificate, new() { Nonce = new OcspNonceExtension() }));

    private static IOcspResponseStage Response() => OcspResponseBuilder.ValidBetween(_thisUpdate, _nextUpdate);

    private static OcspCertId NewCertId(byte serialNumber) =>
        new(_certId.HashAlgorithmOid, _certId.IssuerNameHash, _certId.IssuerKeyHash, [serialNumber]);

    private static CertificateWithKey CreateCa(
        string name, CertificateKey? key = null, X509KeyUsageFlags usage = X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.DigitalSignature) =>
        X509CertificateBuilder.ForSubject(name).ValidBetween(_now.AddDays(-3), _now.AddDays(30)).AsAuthority().WithKeyUsage(usage)
            .SelfSign(key ?? new TestKey("P-256").Key);

    private static CertificateWithKey CreateResponder(CertificateWithKey issuer, CertificateKey? key = null)
    {
        key ??= new TestKey("P-256").Key;
        return X509CertificateBuilder.ForSubject("CN=Responder").ValidBetween(_now.AddDays(-1), _now.AddDays(7)).AsOcspResponder()
            .WithKey(key.PublicKey).IssueFrom(issuer).WithKey(key);
    }

    private static X509Certificate CreateLeaf(CertificateWithKey issuer)
    {
        using var key = new TestKey("P-256");
        return X509CertificateBuilder.ForSubject("CN=leaf").ValidFor(days: 7).WithKey(key.Key.PublicKey).IssueFrom(issuer);
    }

    private static BcCertificate ToBouncyCastle(X509Certificate certificate) =>
        new Org.BouncyCastle.X509.X509CertificateParser().ReadCertificate(certificate.ExportDer());

    private static Bc.X509Extensions ToBouncyCastle(X509Extension extension)
    {
        var generator = new Bc.X509ExtensionsGenerator();
        generator.AddExtension(new(extension.OidValue), extension.Critical, extension.RawDataMemory.ToArray());
        return generator.Generate();
    }

    private static int IndexOf(byte[] data, byte[] value) =>
        Enumerable.Range(0, data.Length - value.Length).First(i => data.AsSpan(i, value.Length).SequenceEqual(value));
}

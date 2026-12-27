// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class OcspTests
{
    private const string CaName = "CN=OCSP Test CA,O=CryptoHives,C=US";

    // ========================================================================
    // CertID creation
    // ========================================================================

    [Test]
    public void CertIdCreateProducesCorrectHashes()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        var leaf = CreateLeaf(caKey, caCert);
        var certId = OcspCertId.Create(leaf, caCert);

        Assert.That(certId.HashAlgorithmOid, Is.EqualTo(OcspCertId.OidSha1));
        Assert.That(certId.IssuerNameHash, Has.Length.EqualTo(20));
        Assert.That(certId.IssuerKeyHash, Has.Length.EqualTo(20));
        Assert.That(certId.SerialNumber, Is.EqualTo(leaf.SerialNumber.ToArray()));
    }

    [Test]
    public void CertIdSha256()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        var leaf = CreateLeaf(caKey, caCert);
        var certId = OcspCertId.Create(leaf, caCert, "SHA256");

        Assert.That(certId.HashAlgorithmOid, Is.EqualTo(OcspCertId.OidSha256));
        Assert.That(certId.IssuerNameHash, Has.Length.EqualTo(32));
        Assert.That(certId.IssuerKeyHash, Has.Length.EqualTo(32));
    }

    [Test]
    public void CertIdMatchesItsIssuer()
    {
        using var caKey = new TestKey("P-256");
        using var otherKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        byte[] name = caCert.Subject.Encoded.ToArray();
        byte[] key = caKey.Key.PublicKey.KeyBits.ToArray();
        using var sha384 = SHA384.Create();
        using var sha512 = SHA512.Create();

        AssertMatches(OcspCertId.Create(caCert, caCert), true);
        AssertMatches(OcspCertId.Create(caCert, caCert, "SHA256"), true);
        AssertMatches(new OcspCertId("2.16.840.1.101.3.4.2.2", sha384.ComputeHash(name), sha384.ComputeHash(key), [1]), true);
        AssertMatches(new OcspCertId("2.16.840.1.101.3.4.2.3", sha512.ComputeHash(name), sha512.ComputeHash(key), [1]), true);
        AssertMatches(new OcspCertId("2.16.840.1.101.3.4.2.3", sha512.ComputeHash(key), sha512.ComputeHash(key), [1]), false);
        AssertMatches(new OcspCertId("1.2.3", sha512.ComputeHash(name), sha512.ComputeHash(key), [1]), false);
        Assert.That(OcspCertId.Create(caCert, caCert).MatchesIssuer(CreateCa(otherKey)), Is.False);
        Assert.Throws<ArgumentNullException>(() => OcspCertId.Create(caCert, caCert).MatchesIssuer(null!));

        void AssertMatches(OcspCertId certId, bool expected) => Assert.That(certId.MatchesIssuer(caCert), Is.EqualTo(expected));
    }

    [Test]
    public void CertIdsAreCompared()
    {
        var certId = new OcspCertId(OcspCertId.OidSha1, [1], [2], [3]);
        var same = new OcspCertId(OcspCertId.OidSha1, [1], [2], [3]);

        Assert.That(certId.Equals((object)same), Is.True);
        Assert.That(certId.GetHashCode(), Is.EqualTo(same.GetHashCode()));
        Assert.That(certId.Equals(new OcspCertId(OcspCertId.OidSha256, [1], [2], [3])), Is.False);
        Assert.That(certId.Equals(new OcspCertId(OcspCertId.OidSha1, [4], [2], [3])), Is.False);
        Assert.That(certId.Equals(new OcspCertId(OcspCertId.OidSha1, [1], [4], [3])), Is.False);
        Assert.That(certId.Equals(new OcspCertId(OcspCertId.OidSha1, [1], [2], [4])), Is.False);
        Assert.That(certId.Equals(null), Is.False);
    }

    [Test]
    public void CertIdChecksArguments()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        Assert.Throws<ArgumentNullException>(() => _ = new OcspCertId(null!, [1], [2], [3]));
        Assert.Throws<ArgumentNullException>(() => _ = new OcspCertId(OcspCertId.OidSha1, null!, [2], [3]));
        Assert.Throws<ArgumentNullException>(() => _ = new OcspCertId(OcspCertId.OidSha1, [1], null!, [3]));
        Assert.Throws<ArgumentNullException>(() => _ = new OcspCertId(OcspCertId.OidSha1, [1], [2], null!));
        Assert.Throws<ArgumentNullException>(() => OcspCertId.Create(null!, caCert));
        Assert.Throws<ArgumentNullException>(() => OcspCertId.Create(caCert, null!));
        Assert.Throws<CryptographicException>(() => OcspCertId.Create(caCert, caCert, "MD5"));
    }

    [TestCase(0, true)]
    [TestCase(1, false)]
    public void OnlyVersion1OfRequestIsRead(int version, bool expected)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        using (writer.PushSequence())
        {
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true))) writer.WriteInteger(version);
            using (writer.PushSequence())
            using (writer.PushSequence())
            {
                new OcspCertId(OcspCertId.OidSha1, new byte[20], new byte[20], [3]).WriteTo(writer);
            }
        }

        byte[] encoded = writer.Encode();
        if (expected)
            Assert.That(OcspRequest.Decode(encoded).CertIds[0].SerialNumber, Is.EqualTo(new byte[] { 3 }));
        else
            Assert.Throws<CryptographicException>(() => OcspRequest.Decode(encoded));
    }

    // ========================================================================
    // Request encoding
    // ========================================================================

    [Test]
    public void RequestEncodeSingleCert()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        var leaf = CreateLeaf(caKey, caCert);
        var certId = OcspCertId.Create(leaf, caCert);
        var request = new OcspRequest(certId);

        byte[] encoded = request.Encode();

        // Verify the DER is valid ASN.1
        var reader = new AsnReader(encoded, AsnEncodingRules.DER);
        var outerSeq = reader.ReadSequence();
        reader.ThrowIfNotEmpty();

        // TBSRequest SEQUENCE
        var tbsSeq = outerSeq.ReadSequence();
        outerSeq.ThrowIfNotEmpty();

        // requestList SEQUENCE OF Request
        var requestList = tbsSeq.ReadSequence();
        tbsSeq.ThrowIfNotEmpty();

        // One Request entry
        var reqSeq = requestList.ReadSequence();
        requestList.ThrowIfNotEmpty();

        // CertID within Request
        var certIdSeq = reqSeq.ReadSequence();
        reqSeq.ThrowIfNotEmpty();

        // AlgorithmIdentifier
        var algSeq = certIdSeq.ReadSequence();
        string oid = algSeq.ReadObjectIdentifier();
        Assert.That(oid, Is.EqualTo(OcspCertId.OidSha1));
    }

    [Test]
    public void RequestEncodeMultipleCerts()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        var leaf1 = CreateLeaf(caKey, caCert);
        var leaf2 = CreateLeaf(caKey, caCert);

        var certId1 = OcspCertId.Create(leaf1, caCert);
        var certId2 = OcspCertId.Create(leaf2, caCert);

        var request = new OcspRequest([certId1, certId2]);
        byte[] encoded = request.Encode();

        // Parse and count entries
        var reader = new AsnReader(encoded, AsnEncodingRules.DER);
        var outerSeq = reader.ReadSequence();
        var tbsSeq = outerSeq.ReadSequence();
        var requestList = tbsSeq.ReadSequence();

        int count = 0;
        while (requestList.HasData)
        {
            requestList.ReadSequence();
            count++;
        }

        Assert.That(count, Is.EqualTo(2));
    }

    [Test]
    public void RequestEncodeDecodeRoundTrip()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        var leaf = CreateLeaf(caKey, caCert);
        var certId = OcspCertId.Create(leaf, caCert);
        var request = new OcspRequest(certId);

        byte[] encoded = request.Encode();

        // Parse back and verify CertID fields
        var reader = new AsnReader(encoded, AsnEncodingRules.DER);
        var outerSeq = reader.ReadSequence();
        var tbsSeq = outerSeq.ReadSequence();
        var requestList = tbsSeq.ReadSequence();
        var reqSeq = requestList.ReadSequence();
        var parsedCertId = OcspCertId.ParseDer(reqSeq);

        Assert.That(parsedCertId.HashAlgorithmOid, Is.EqualTo(certId.HashAlgorithmOid));
        Assert.That(parsedCertId.IssuerNameHash, Is.EqualTo(certId.IssuerNameHash));
        Assert.That(parsedCertId.IssuerKeyHash, Is.EqualTo(certId.IssuerKeyHash));
        Assert.That(parsedCertId.SerialNumber, Is.EqualTo(certId.SerialNumber));
    }

    // ========================================================================
    // Response decoding — successful good
    // ========================================================================

    [Test]
    public void ResponseDecodeSuccessfulGood()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        var leaf = CreateLeaf(caKey, caCert);
        var certId = OcspCertId.Create(leaf, caCert);

        var now = TruncateToSeconds(DateTimeOffset.UtcNow);

        byte[] responseDer = BuildMockOcspResponse(
            caKey.Key, certId, OcspCertStatus.Good, now, now.AddDays(7));

        var response = OcspResponse.Decode(responseDer);

        Assert.That(response.ResponseStatus, Is.EqualTo(OcspResponseStatus.Successful));
        Assert.That(response.Responses, Is.Not.Null);
        Assert.That(response.Responses!, Has.Count.EqualTo(1));
        Assert.That(response.Responses![0].Status, Is.EqualTo(OcspCertStatus.Good));
        Assert.That(response.ProducedAt, Is.Not.Null);
    }

    // ========================================================================
    // Response decoding — successful revoked
    // ========================================================================

    [Test]
    public void ResponseDecodeSuccessfulRevoked()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        var leaf = CreateLeaf(caKey, caCert);
        var certId = OcspCertId.Create(leaf, caCert);

        var now = TruncateToSeconds(DateTimeOffset.UtcNow);
        var revocationTime = TruncateToSeconds(now.AddDays(-1));

        byte[] responseDer = BuildMockOcspResponse(
            caKey.Key, certId, OcspCertStatus.Revoked, now, now.AddDays(7),
            revocationTime, (int)X509RevocationReason.KeyCompromise);

        var response = OcspResponse.Decode(responseDer);

        Assert.That(response.ResponseStatus, Is.EqualTo(OcspResponseStatus.Successful));
        Assert.That(response.Responses![0].Status, Is.EqualTo(OcspCertStatus.Revoked));
        Assert.That(response.Responses[0].RevocationTime, Is.Not.Null);
        Assert.That(response.Responses[0].RevocationReason, Is.EqualTo(X509RevocationReason.KeyCompromise));
    }

    // ========================================================================
    // Response decoding — error statuses
    // ========================================================================

    [Test]
    public void ResponseDecodeErrorStatus()
    {
        // Unauthorized
        byte[] unauthorizedDer = BuildErrorOcspResponse(OcspResponseStatus.Unauthorized);
        var unauthorized = OcspResponse.Decode(unauthorizedDer);
        Assert.That(unauthorized.ResponseStatus, Is.EqualTo(OcspResponseStatus.Unauthorized));
        Assert.That(unauthorized.Responses, Is.Null);

        // TryLater
        byte[] tryLaterDer = BuildErrorOcspResponse(OcspResponseStatus.TryLater);
        var tryLater = OcspResponse.Decode(tryLaterDer);
        Assert.That(tryLater.ResponseStatus, Is.EqualTo(OcspResponseStatus.TryLater));
        Assert.That(tryLater.Responses, Is.Null);
    }

    // ========================================================================
    // Signature verification
    // ========================================================================

    [Test]
    public void ResponseSignatureVerification()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        var leaf = CreateLeaf(caKey, caCert);
        var certId = OcspCertId.Create(leaf, caCert);

        var now = TruncateToSeconds(DateTimeOffset.UtcNow);

        byte[] responseDer = BuildMockOcspResponse(
            caKey.Key, certId, OcspCertStatus.Good, now, now.AddDays(7));

        var response = OcspResponse.Decode(responseDer);
        Assert.That(response.VerifySignature(caCert), Is.True);

        // Verify with a different key fails
        using var otherKey = new TestKey("P-256");
        X509Certificate otherCert = CreateCa(otherKey, "CN=Other CA,C=US");

        Assert.That(response.VerifySignature(otherCert), Is.False);
    }

    [Test]
    public void ResponderIdMustMatchTheSigner()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        var certId = OcspCertId.Create(CreateLeaf(caKey, caCert), caCert);
        var now = TruncateToSeconds(DateTimeOffset.UtcNow);

        byte[] data = BuildResponseData(
            X509Name.FromString("CN=Other"), now, [(certId, OcspCertStatus.Good, now, null, null, null)]);
        var response = OcspResponse.Decode(EncodeFullOcspResponse(data, caKey.Key));

        Assert.That(response.VerifySignature(caCert), Is.False);
        Assert.That(
            response.Verify(certId, caCert),
            Is.EqualTo(OcspVerificationStatus.UnauthorizedResponder | OcspVerificationStatus.NoNextUpdate));
    }

    [Test]
    public void ResponseSignedByDelegatedResponderVerifies()
    {
        using var caKey = new TestKey("P-256");
        using var responderKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        var responder = CreateResponder(responderKey, caKey, caCert);

        var response = CreateResponseWithEmbeddedCert(caKey, caCert, responderKey, responder);

        Assert.That(response.VerifySignature(caCert), Is.True);
    }

    [Test]
    public void ResponseSignedBySelfSignedEmbeddedCertIsRejected([Values] bool usesCaName)
    {
        using var caKey = new TestKey("P-256");
        using var attackerKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        X509Certificate attacker = Responder(usesCaName ? CaName : "CN=Unrelated")
            .WithExtendedKeyUsage(X509EnhancedKeyUsageExtension.OidOcspSigning)
            .SelfSign(attackerKey.Key).Certificate;

        var response = CreateResponseWithEmbeddedCert(caKey, caCert, attackerKey, attacker);

        Assert.That(response.VerifySignature(caCert), Is.False);
    }

    [Test]
    public void ResponseSignedByResponderOfAnotherCaIsRejected([Values] bool usesCaName)
    {
        using var caKey = new TestKey("P-256");
        using var otherCaKey = new TestKey("P-256");
        using var responderKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        X509Certificate otherCa = CreateCa(otherCaKey, usesCaName ? CaName : "CN=Other CA");
        X509Certificate responder = CreateResponder(responderKey, otherCaKey, otherCa);

        var response = CreateResponseWithEmbeddedCert(caKey, caCert, responderKey, responder);

        Assert.That(response.VerifySignature(caCert), Is.False);
    }

    [Test]
    public void ResponseSignedByCertIssuedUnderAnotherIssuerNameIsRejected()
    {
        using var caKey = new TestKey("P-256");
        using var responderKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        var responder = CreateResponder(responderKey, caKey, CreateCa(caKey, "CN=Other CA"));

        var response = CreateResponseWithEmbeddedCert(caKey, caCert, responderKey, responder);

        Assert.That(response.VerifySignature(caCert), Is.False);
    }

    [TestCase(null)]
    [TestCase(X509EnhancedKeyUsageExtension.OidServerAuthentication)]
    [TestCase(X509EnhancedKeyUsageExtension.OidAnyExtendedKeyUsage)]
    public void ResponseSignedByCertWithoutOcspSigningUsageIsRejected(string? extendedKeyUsage)
    {
        using var caKey = new TestKey("P-256");
        using var leafKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        IEndEntityStage builder = Responder();
        if (extendedKeyUsage is not null) builder.WithExtendedKeyUsage(extendedKeyUsage);
        X509Certificate leaf = builder.WithKey(leafKey.Key.PublicKey).IssueFrom(caCert.WithKey(caKey.Key));

        var response = CreateResponseWithEmbeddedCert(caKey, caCert, leafKey, leaf);

        Assert.That(response.VerifySignature(caCert), Is.False);
    }

    [Test]
    public void ResponseSignedByResponderWithMalformedExtendedKeyUsageIsRejected()
    {
        using var caKey = new TestKey("P-256");
        using var responderKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        X509Certificate responder = UncheckedCertificate.Issue(
            "CN=OCSP Responder",
            responderKey.Key,
            caCert.WithKey(caKey.Key),
            new X509Extension(X509EnhancedKeyUsageExtension.ExtensionOid, [0x30, 0x05, 0x06], critical: false));

        var response = CreateResponseWithEmbeddedCert(caKey, caCert, responderKey, responder);

        Assert.That(response.VerifySignature(caCert), Is.False);
    }

    [TestCase(X509KeyUsageFlags.DigitalSignature, true)]
    [TestCase(X509KeyUsageFlags.NonRepudiation, true)]
    [TestCase(X509KeyUsageFlags.KeyEncipherment, false)]
    public void ResponderKeyUsageMustAllowSigning(X509KeyUsageFlags usage, bool expected)
    {
        using var caKey = new TestKey("P-256");
        using var responderKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        X509Certificate responder = Responder()
            .WithKeyUsage(usage)
            .WithExtendedKeyUsage(X509EnhancedKeyUsageExtension.OidOcspSigning)
            .WithKey(responderKey.Key.PublicKey)
            .IssueFrom(caCert.WithKey(caKey.Key));

        var response = CreateResponseWithEmbeddedCert(caKey, caCert, responderKey, responder);

        Assert.That(response.VerifySignature(caCert), Is.EqualTo(expected));
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public void ResponderWithUnknownExtensionIsRejectedOnlyIfCritical(bool critical, bool expected)
    {
        using var caKey = new TestKey("P-256");
        using var responderKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        X509Certificate responder = Responder()
            .WithExtendedKeyUsage(X509EnhancedKeyUsageExtension.OidOcspSigning)
            .WithExtension(new X509Extension("1.3.6.1.4.1.99999.1", [0x05, 0x00], critical))
            .WithKey(responderKey.Key.PublicKey)
            .IssueFrom(caCert.WithKey(caKey.Key));

        var response = CreateResponseWithEmbeddedCert(caKey, caCert, responderKey, responder);

        Assert.That(response.VerifySignature(caCert), Is.EqualTo(expected));
    }

    [Test]
    public void ResponderMustBeValidAtTheTimeOfChecking()
    {
        using var caKey = new TestKey("P-256");
        using var responderKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        var responder = CreateResponder(responderKey, caKey, caCert);

        var response = CreateResponseWithEmbeddedCert(caKey, caCert, responderKey, responder);

        Assert.That(response.VerifySignature(caCert, responder.NotBefore), Is.True);
        Assert.That(response.VerifySignature(caCert, responder.NotAfter), Is.True);
        Assert.That(response.VerifySignature(caCert, responder.NotBefore.AddSeconds(-1)), Is.False);
        Assert.That(response.VerifySignature(caCert, responder.NotAfter.AddSeconds(1)), Is.False);
    }

    // ========================================================================
    // FindResponse matches CertId
    // ========================================================================

    [Test]
    public void FindResponseMatchesCertId()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);

        var leaf1 = CreateLeaf(caKey, caCert);
        var leaf2 = CreateLeaf(caKey, caCert);

        var certId1 = OcspCertId.Create(leaf1, caCert);
        var certId2 = OcspCertId.Create(leaf2, caCert);

        var now = TruncateToSeconds(DateTimeOffset.UtcNow);

        byte[] responseDer = BuildMockOcspResponseMulti(
            caKey.Key, certId1, certId2, now, now.AddDays(7));

        var response = OcspResponse.Decode(responseDer);

        var found1 = response.FindResponse(certId1);
        Assert.That(found1, Is.Not.Null);
        Assert.That(found1!.Status, Is.EqualTo(OcspCertStatus.Good));
        Assert.That(found1.CertId.SerialNumber, Is.EqualTo(certId1.SerialNumber));

        var found2 = response.FindResponse(certId2);
        Assert.That(found2, Is.Not.Null);
        Assert.That(found2!.CertId.SerialNumber, Is.EqualTo(certId2.SerialNumber));

        Assert.That(response.SignatureAlgorithmOid, Is.EqualTo(CertificateSignatureAlgorithm.ECDsaSha256.Oid));
        Assert.That(
            caKey.Key.PublicKey.VerifyData(
                response.TbsResponseDataDer!.Value.Span, response.SignatureValue!.Value.Span, CertificateSignatureAlgorithm.ECDsaSha256),
            Is.True);
        Assert.Throws<ArgumentNullException>(() => response.VerifySignature(null!));
        Assert.Throws<ArgumentNullException>(() => response.Verify(null!, caCert));
        Assert.Throws<ArgumentNullException>(() => response.Verify(certId1, null!));
    }

    // ========================================================================
    // Helpers
    // ========================================================================

    [Test]
    public void MalformedResponseThrowsCryptographicException()
    {
        using var caKey = new TestKey("P-256");
        X509Certificate caCert = CreateCa(caKey);
        var certId = OcspCertId.Create(caCert, caCert);
        var now = TruncateToSeconds(DateTimeOffset.UtcNow);
        byte[] response = BuildMockOcspResponse(
            caKey.Key, certId, OcspCertStatus.Revoked, now, now.AddDays(1), now, 1, embeddedCert: caCert);

        ParserTests.AssertMalformedInputIsHandled(response, der => _ = OcspResponse.Decode(der).SignatureAlgorithmOid);
    }

    private static X509Certificate CreateCa(TestKey key, string name = CaName) =>
        X509CertificateBuilder.ForSubject(name).ValidBetween(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1))
            .AsAuthority().SelfSign(key.Key).Certificate;

    private static X509Certificate CreateLeaf(TestKey caKey, X509Certificate caCert)
    {
        using var key = new TestKey("P-256");
        return X509CertificateBuilder.ForSubject("CN=leaf").ValidFor(days: 30)
            .WithKey(key.Key.PublicKey).IssueFrom(caCert.WithKey(caKey.Key));
    }

    private static ICertificateRoleStage Responder(string name = "CN=OCSP Responder") =>
        X509CertificateBuilder.ForSubject(name).ValidBetween(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

    private static X509Certificate CreateResponder(TestKey responderKey, TestKey issuerKey, X509Certificate issuer) =>
        Responder().AsOcspResponder().WithKey(responderKey.Key.PublicKey).IssueFrom(issuer.WithKey(issuerKey.Key));

    private static OcspResponse CreateResponseWithEmbeddedCert(
        TestKey caKey, X509Certificate caCert, TestKey signerKey, X509Certificate embeddedCert)
    {
        var certId = OcspCertId.Create(CreateLeaf(caKey, caCert), caCert);
        var now = TruncateToSeconds(DateTimeOffset.UtcNow);

        return OcspResponse.Decode(BuildMockOcspResponse(
            signerKey.Key, certId, OcspCertStatus.Good, now, now.AddDays(7), embeddedCert: embeddedCert));
    }

    private static DateTimeOffset TruncateToSeconds(DateTimeOffset dt) =>
        new(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, dt.Second, dt.Offset);

    /// <summary>
    /// Builds a mock OCSP response with a single SingleResponse, signed with the given key.
    /// </summary>
    private static byte[] BuildMockOcspResponse(
        CertificateKey signingKey,
        OcspCertId certId,
        OcspCertStatus status,
        DateTimeOffset thisUpdate,
        DateTimeOffset? nextUpdate,
        DateTimeOffset? revocationTime = null,
        int? revocationReason = null,
        X509Certificate? embeddedCert = null)
    {
        // Build ResponseData (TBS)
        byte[] tbsResponseData = BuildResponseData(
            embeddedCert?.Subject ?? X509Name.FromString(CaName), thisUpdate, [(certId, status, thisUpdate, nextUpdate, revocationTime, revocationReason)]);

        return EncodeFullOcspResponse(tbsResponseData, signingKey, embeddedCert);
    }

    /// <summary>
    /// Builds a mock OCSP response with two SingleResponses (both Good).
    /// </summary>
    private static byte[] BuildMockOcspResponseMulti(
        CertificateKey signingKey,
        OcspCertId certId1,
        OcspCertId certId2,
        DateTimeOffset thisUpdate,
        DateTimeOffset? nextUpdate)
    {
        byte[] tbsResponseData = BuildResponseData(
            X509Name.FromString(CaName),
            thisUpdate,
            [
                (certId1, OcspCertStatus.Good, thisUpdate, nextUpdate, null, null),
                (certId2, OcspCertStatus.Good, thisUpdate, nextUpdate, null, null),
            ]);

        return EncodeFullOcspResponse(tbsResponseData, signingKey);
    }

    private static byte[] BuildResponseData(
        X509Name responderName,
        DateTimeOffset producedAt,
        List<(OcspCertId certId, OcspCertStatus status, DateTimeOffset thisUpdate, DateTimeOffset? nextUpdate, DateTimeOffset? revocationTime, int? revocationReason)> entries)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.PushSequence(); // ResponseData

        // ResponderID ::= CHOICE { byName [1] Name, byKey [2] KeyHash }
        var byNameTag = new Asn1Tag(TagClass.ContextSpecific, 1, isConstructed: true);
        writer.PushSequence(byNameTag);
        responderName.WriteTo(writer);
        writer.PopSequence(byNameTag);

        // producedAt GeneralizedTime
        writer.WriteGeneralizedTime(producedAt, omitFractionalSeconds: true);

        // responses SEQUENCE OF SingleResponse
        writer.PushSequence();
        foreach (var entry in entries)
        {
            WriteSingleResponse(writer, entry.certId, entry.status, entry.thisUpdate, entry.nextUpdate, entry.revocationTime, entry.revocationReason);
        }
        writer.PopSequence();

        writer.PopSequence(); // ResponseData
        return writer.Encode();
    }

    private static void WriteSingleResponse(
        AsnWriter writer,
        OcspCertId certId,
        OcspCertStatus status,
        DateTimeOffset thisUpdate,
        DateTimeOffset? nextUpdate,
        DateTimeOffset? revocationTime,
        int? revocationReason)
    {
        writer.PushSequence(); // SingleResponse

        // certID
        certId.WriteTo(writer);

        // certStatus CHOICE
        switch (status)
        {
            case OcspCertStatus.Good:
                // good [0] IMPLICIT NULL
                writer.WriteNull(new Asn1Tag(TagClass.ContextSpecific, 0));
                break;
            case OcspCertStatus.Revoked:
                // revoked [1] IMPLICIT RevokedInfo
                var revokedTag = new Asn1Tag(TagClass.ContextSpecific, 1, isConstructed: true);
                writer.PushSequence(revokedTag);
                writer.WriteGeneralizedTime(revocationTime!.Value, omitFractionalSeconds: true);
                if (revocationReason.HasValue)
                {
                    var reasonTag = new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true);
                    writer.PushSequence(reasonTag);
                    writer.WriteEnumeratedValue((X509RevocationReason)revocationReason.Value);
                    writer.PopSequence(reasonTag);
                }
                writer.PopSequence(revokedTag);
                break;
            case OcspCertStatus.Unknown:
                // unknown [2] IMPLICIT NULL
                writer.WriteNull(new Asn1Tag(TagClass.ContextSpecific, 2));
                break;
        }

        // thisUpdate GeneralizedTime
        writer.WriteGeneralizedTime(thisUpdate, omitFractionalSeconds: true);

        // nextUpdate [0] EXPLICIT GeneralizedTime OPTIONAL
        if (nextUpdate.HasValue)
        {
            var nextUpdateTag = new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true);
            writer.PushSequence(nextUpdateTag);
            writer.WriteGeneralizedTime(nextUpdate.Value, omitFractionalSeconds: true);
            writer.PopSequence(nextUpdateTag);
        }

        writer.PopSequence(); // SingleResponse
    }

    private static byte[] EncodeFullOcspResponse(byte[] tbsResponseData, CertificateKey signingKey, X509Certificate? embeddedCert = null)
    {
        // BasicOCSPResponse
        var basicWriter = new AsnWriter(AsnEncodingRules.DER);
        basicWriter.PushSequence();
        basicWriter.WriteEncodedValue(tbsResponseData); // tbsResponseData
        basicWriter.WriteEncodedValue(signingKey.DefaultSignatureAlgorithm!.EncodedAlgorithmIdentifier.Span);
        basicWriter.WriteBitString(signingKey.SignData(tbsResponseData));
        if (embeddedCert is not null)
        {
            // certs [0] EXPLICIT SEQUENCE OF Certificate
            var certsTag = new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true);
            basicWriter.PushSequence(certsTag);
            basicWriter.PushSequence();
            basicWriter.WriteEncodedValue(embeddedCert.RawDer.Span);
            basicWriter.PopSequence();
            basicWriter.PopSequence(certsTag);
        }
        basicWriter.PopSequence();
        byte[] basicDer = basicWriter.Encode();

        // ResponseBytes
        var responseBytesWriter = new AsnWriter(AsnEncodingRules.DER);
        responseBytesWriter.PushSequence();
        responseBytesWriter.WriteObjectIdentifier("1.3.6.1.5.5.7.48.1.1");
        responseBytesWriter.WriteOctetString(basicDer);
        responseBytesWriter.PopSequence();
        byte[] responseBytesDer = responseBytesWriter.Encode();

        // OCSPResponse
        var outerWriter = new AsnWriter(AsnEncodingRules.DER);
        outerWriter.PushSequence();
        outerWriter.WriteEnumeratedValue(OcspResponseStatus.Successful);
        // responseBytes [0] EXPLICIT
        var ctx0 = new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true);
        outerWriter.PushSequence(ctx0);
        outerWriter.WriteEncodedValue(responseBytesDer);
        outerWriter.PopSequence(ctx0);
        outerWriter.PopSequence();

        return outerWriter.Encode();
    }

    private static byte[] BuildErrorOcspResponse(OcspResponseStatus status)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.PushSequence();
        writer.WriteEnumeratedValue(status);
        writer.PopSequence();
        return writer.Encode();
    }
}

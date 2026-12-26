// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asn1;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;

/// <summary>
/// Represents the overall status of an OCSP response per RFC 6960 §4.2.1.
/// </summary>
public enum OcspResponseStatus
{
    /// <summary>The response contains a valid confirmation.</summary>
    Successful = 0,

    /// <summary>The request was malformed.</summary>
    MalformedRequest = 1,

    /// <summary>An internal server error occurred.</summary>
    InternalError = 2,

    /// <summary>The responder is busy; try again later.</summary>
    TryLater = 3,

    /// <summary>The request must be signed.</summary>
    SignatureRequired = 5,

    /// <summary>The client is not authorized to make this request.</summary>
    Unauthorized = 6,
}

/// <summary>
/// Represents the revocation status of a single certificate in an OCSP response.
/// </summary>
public enum OcspCertStatus
{
    /// <summary>The certificate is not revoked.</summary>
    Good,

    /// <summary>The certificate has been revoked.</summary>
    Revoked,

    /// <summary>The responder does not know about the certificate.</summary>
    Unknown,
}

/// <summary>
/// Represents a single response for one certificate within a <see cref="OcspResponse"/>.
/// </summary>
/// <remarks>
/// Corresponds to the SingleResponse ASN.1 type defined in RFC 6960 §4.2.1.
/// </remarks>
public sealed class OcspSingleResponse
{
    private static readonly Asn1Tag _goodTag = X509DerEncoding.ContextTag(0);
    private static readonly Asn1Tag _revokedTag = X509DerEncoding.ContextTag(1, isConstructed: true);
    private static readonly Asn1Tag _unknownTag = X509DerEncoding.ContextTag(2);
    private static readonly Asn1Tag _reasonTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _nextUpdateTag = X509DerEncoding.ContextTag(0, isConstructed: true);

    internal OcspSingleResponse(
        OcspCertId certId,
        OcspCertStatus status,
        DateTimeOffset thisUpdate,
        DateTimeOffset? nextUpdate,
        DateTimeOffset? revocationTime,
        X509RevocationReason? revocationReason,
        X509ExtensionCollection extensions)
    {
        CertId = certId;
        Status = status;
        ThisUpdate = thisUpdate;
        NextUpdate = nextUpdate;
        RevocationTime = revocationTime;
        RevocationReason = revocationReason;
        Extensions = extensions;
    }

    /// <summary>
    /// Gets the certificate identifier for this response.
    /// </summary>
    public OcspCertId CertId { get; }

    /// <summary>
    /// Gets the revocation status of the certificate.
    /// </summary>
    public OcspCertStatus Status { get; }

    /// <summary>
    /// Gets the time at which the status was known to be correct.
    /// </summary>
    public DateTimeOffset ThisUpdate { get; }

    /// <summary>
    /// Gets the time at or before which newer information will be available, or <c>null</c>.
    /// </summary>
    public DateTimeOffset? NextUpdate { get; }

    /// <summary>
    /// Gets the revocation time if the certificate is revoked; otherwise <c>null</c>.
    /// </summary>
    public DateTimeOffset? RevocationTime { get; }

    /// <summary>
    /// Gets the reason if the certificate is revoked and a reason was provided; otherwise <c>null</c>.
    /// </summary>
    public X509RevocationReason? RevocationReason { get; }

    /// <summary>
    /// Gets the extensions for this certificate.
    /// </summary>
    public X509ExtensionCollection Extensions { get; }

    internal static OcspSingleResponse Read(AsnReader reader)
    {
        AsnReader sequence = reader.ReadSequence();
        OcspCertId certId = OcspCertId.ParseDer(sequence);

        OcspCertStatus status;
        DateTimeOffset? revocationTime = null;
        X509RevocationReason? reason = null;
        if (sequence.IsNext(_goodTag))
        {
            sequence.ReadNull(_goodTag);
            status = OcspCertStatus.Good;
        }
        else if (sequence.IsNext(_revokedTag))
        {
            status = OcspCertStatus.Revoked;
            AsnReader revoked = sequence.ReadSequence(_revokedTag);
            revocationTime = revoked.ReadGeneralizedTime();
            if (revoked.HasData)
            {
                AsnReader wrapper = revoked.ReadSequence(_reasonTag);
                reason = wrapper.ReadEnumeratedValue<X509RevocationReason>();
                wrapper.ThrowIfNotEmpty();
            }

            revoked.ThrowIfNotEmpty();
        }
        else
        {
            sequence.ReadNull(_unknownTag);
            status = OcspCertStatus.Unknown;
        }

        DateTimeOffset thisUpdate = sequence.ReadGeneralizedTime();
        DateTimeOffset? nextUpdate = null;
        if (sequence.IsNext(_nextUpdateTag))
        {
            AsnReader wrapper = sequence.ReadSequence(_nextUpdateTag);
            nextUpdate = wrapper.ReadGeneralizedTime();
            wrapper.ThrowIfNotEmpty();
        }

        X509ExtensionCollection extensions = OcspExtensionRules.ReadOptional(sequence, 1);
        sequence.ThrowIfNotEmpty();
        return new OcspSingleResponse(certId, status, thisUpdate, nextUpdate, revocationTime, reason, extensions);
    }

    internal void WriteTo(AsnWriter writer, DateTimeOffset thisUpdate, DateTimeOffset nextUpdate)
    {
        using (writer.PushSequence())
        {
            CertId.WriteTo(writer);
            switch (Status)
            {
                case OcspCertStatus.Good:
                    writer.WriteNull(_goodTag);
                    break;

                case OcspCertStatus.Revoked:
                    WriteRevokedInfo(writer);
                    break;

                default:
                    writer.WriteNull(_unknownTag);
                    break;
            }

            writer.WriteGeneralizedTime(thisUpdate, omitFractionalSeconds: true);
            using (writer.PushSequence(_nextUpdateTag))
            {
                writer.WriteGeneralizedTime(nextUpdate, omitFractionalSeconds: true);
            }

            OcspExtensionRules.WriteOptional(writer, Extensions, 1);
        }
    }

    private void WriteRevokedInfo(AsnWriter writer)
    {
        using (writer.PushSequence(_revokedTag))
        {
            writer.WriteGeneralizedTime(RevocationTime!.Value, omitFractionalSeconds: true);
            if (RevocationReason is { } reason)
            {
                using (writer.PushSequence(_reasonTag))
                {
                    writer.WriteEnumeratedValue(reason);
                }
            }
        }
    }
}

/// <summary>
/// Represents an OCSP response per RFC 6960 §4.2.
/// </summary>
/// <remarks>
/// Use <see cref="Decode"/> to parse a response received from a responder, and <see cref="Verify"/> before
/// relying on it. <see cref="OcspResponseBuilder"/> creates signed responses.
/// </remarks>
public sealed class OcspResponse
{
    internal static readonly Asn1Tag ResponderNameTag = X509DerEncoding.ContextTag(1, isConstructed: true);
    internal static readonly Asn1Tag ResponderKeyHashTag = X509DerEncoding.ContextTag(2, isConstructed: true);

    private const string OidBasicOcspResponse = OcspAcceptableResponsesExtension.OidBasicResponse;

    private static readonly Asn1Tag _responseBytesTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _versionTag = X509DerEncoding.ContextTag(0, isConstructed: true);

    private readonly SignedData? _signedData;
    private string? _signatureAlgorithmOid;

    private OcspResponse(byte[] encoded, OcspResponseStatus responseStatus)
    {
        RawDer = encoded;
        ResponseStatus = responseStatus;
        Extensions = X509ExtensionCollection.Empty;
    }

    // BasicOCSPResponse ::= SEQUENCE { tbsResponseData, signatureAlgorithm, signature, certs [0] EXPLICIT OPTIONAL }
    private OcspResponse(byte[] encoded, AsnReader basicResponse)
    {
        RawDer = encoded;
        ResponseStatus = OcspResponseStatus.Successful;

        SignedData signedData = SignedData.Read(basicResponse);
        _signedData = signedData;
        if (basicResponse.IsNext(SignedData.CertificatesTag))
        {
            AsnReader wrapper = basicResponse.ReadSequence(SignedData.CertificatesTag);
            AsnReader certificates = wrapper.ReadSequence();
            wrapper.ThrowIfNotEmpty();
            var responderCerts = new List<X509Certificate>();
            while (certificates.HasData) responderCerts.Add(X509CertificateParser.Parse(certificates.ReadEncodedValue()));
            ResponderCerts = responderCerts.AsReadOnly();
        }

        basicResponse.ThrowIfNotEmpty();

        // ResponseData ::= SEQUENCE { version [0], responderID, producedAt, responses, responseExtensions [1] OPTIONAL }
        AsnReader content = new AsnReader(signedData.Content, AsnEncodingRules.DER).ReadSequence();
        if (content.IsNext(_versionTag))
        {
            AsnReader version = content.ReadSequence(_versionTag);
            version.ReadVersion(maximum: 0);
            version.ThrowIfNotEmpty();
        }

        bool isName = content.IsNext(ResponderNameTag);
        AsnReader responder = content.ReadSequence(isName ? ResponderNameTag : ResponderKeyHashTag);
        if (isName)
        {
            ResponderName = X509Name.ParseDer(responder);
        }
        else
        {
            ResponderKeyHash = responder.ReadOctets();
        }

        responder.ThrowIfNotEmpty();

        ProducedAt = content.ReadGeneralizedTime();
        AsnReader responses = content.ReadSequence();
        var singleResponses = new List<OcspSingleResponse>();
        while (responses.HasData) singleResponses.Add(OcspSingleResponse.Read(responses));
        Responses = singleResponses.AsReadOnly();
        Extensions = OcspExtensionRules.ReadOptional(content, 1);
        content.ThrowIfNotEmpty();
    }

    /// <summary>
    /// Gets the overall response status.
    /// </summary>
    public OcspResponseStatus ResponseStatus { get; }

    /// <summary>
    /// Gets the DER-encoded response, for an HTTP body with the content type application/ocsp-response.
    /// </summary>
    public ReadOnlyMemory<byte> RawDer { get; }

    /// <summary>
    /// Gets the individual certificate responses, or <c>null</c> if the response is not successful.
    /// </summary>
    public IReadOnlyList<OcspSingleResponse>? Responses { get; }

    /// <summary>
    /// Gets the time the response was produced, or <c>null</c> if the response is not successful.
    /// </summary>
    public DateTimeOffset? ProducedAt { get; }

    /// <summary>
    /// Gets the name of the responder, or <c>null</c> if it is identified by its key.
    /// </summary>
    public X509Name? ResponderName { get; }

    /// <summary>
    /// Gets the SHA-1 hash of the key of the responder, or <c>null</c> if it is identified by its name.
    /// </summary>
    public ReadOnlyMemory<byte>? ResponderKeyHash { get; }

    /// <summary>
    /// Gets the extensions of the whole response.
    /// </summary>
    public X509ExtensionCollection Extensions { get; }

    /// <summary>
    /// Gets the nonce, or <c>null</c> if there is none.
    /// </summary>
    /// <exception cref="CryptographicException">The nonce is malformed.</exception>
    public OcspNonceExtension? Nonce => Extensions.Get<OcspNonceExtension>();

    /// <summary>
    /// Gets the signature algorithm OID, or <c>null</c> if the response is not successful.
    /// </summary>
    public string? SignatureAlgorithmOid => _signatureAlgorithmOid ??= _signedData?.Algorithm.ToString();

    /// <summary>
    /// Gets the raw signature value bytes, or <c>null</c> if the response is not successful.
    /// </summary>
    public ReadOnlyMemory<byte>? SignatureValue => _signedData?.Signature;

    /// <summary>
    /// Gets the raw DER-encoded ResponseData for signature verification, or <c>null</c> if the response is not successful.
    /// </summary>
    public ReadOnlyMemory<byte>? TbsResponseDataDer => _signedData?.Content;

    /// <summary>
    /// Gets the optional certificates included in the response, or <c>null</c> if none are present.
    /// </summary>
    public IReadOnlyList<X509Certificate>? ResponderCerts { get; }

    /// <summary>
    /// Decodes an OCSP response from DER-encoded bytes.
    /// </summary>
    /// <param name="data">The DER-encoded OCSP response.</param>
    /// <returns>The parsed <see cref="OcspResponse"/>.</returns>
    /// <exception cref="CryptographicException">The data is not a valid OCSP response.</exception>
    public static OcspResponse Decode(ReadOnlySpan<byte> data)
    {
        try
        {
            return DecodeResponse(data.ToArray());
        }
        catch (AsnContentException e)
        {
            throw new CryptographicException("The OCSP response is malformed.", e);
        }
    }

    /// <summary>
    /// Creates a response that only has an error. It is not signed.
    /// </summary>
    /// <param name="status">The error.</param>
    /// <returns>The response.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="status"/> is unknown or not an error.</exception>
    public static OcspResponse CreateError(OcspResponseStatus status)
    {
        if (status is not (OcspResponseStatus.MalformedRequest or OcspResponseStatus.InternalError or OcspResponseStatus.TryLater
            or OcspResponseStatus.SignatureRequired or OcspResponseStatus.Unauthorized))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new OcspResponse(Encode(status, null), status);
    }

    /// <summary>
    /// Finds the response for a specific certificate identifier.
    /// </summary>
    /// <param name="certId">The certificate identifier to search for.</param>
    /// <returns>The matching <see cref="OcspSingleResponse"/>, or <c>null</c> if not found.</returns>
    public OcspSingleResponse? FindResponse(OcspCertId certId) => Responses?.FirstOrDefault(response => response.CertId.Equals(certId));

    /// <summary>
    /// Checks whether the response can be used for a certificate: its signer, times, nonce and critical extensions.
    /// </summary>
    /// <param name="certId">The certificate identifier that was asked for.</param>
    /// <param name="issuer">The certificate of the CA that issued the certificate. Whether it is trusted is not checked.</param>
    /// <param name="options">The options, or <c>null</c> for the defaults.</param>
    /// <returns>The problems, or <see cref="OcspVerificationStatus.Valid"/>. Use <see cref="FindResponse"/> for the status of the certificate.</returns>
    /// <remarks>
    /// The caller has to check whether the certificate of the responder is revoked, unless it has <see cref="X509OcspNoCheckExtension"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="certId"/> or <paramref name="issuer"/> is <c>null</c>.</exception>
    public OcspVerificationStatus Verify(OcspCertId certId, X509Certificate issuer, OcspVerificationOptions? options = null)
    {
        if (certId is null) throw new ArgumentNullException(nameof(certId));
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));
        return VerifySingle(certId, FindResponse(certId), issuer, options ?? new OcspVerificationOptions(), limits: null, out _);
    }

    /// <summary>
    /// Gets the hash algorithm of the signature, or <c>null</c> if it is part of the algorithm or not supported.
    /// </summary>
    internal HashAlgorithmName? SignatureHashAlgorithm =>
        _signedData is { } signedData ? CertificateSignatureAlgorithm.TryDecode(signedData.EncodedAlgorithm)?.HashAlgorithm : null;

    /// <summary>
    /// Checks whether a single response can be used.
    /// </summary>
    /// <param name="certId">The certificate identifier that was asked for.</param>
    /// <param name="response">The single response, or <c>null</c> if there is none.</param>
    /// <param name="issuer">The certificate of the CA.</param>
    /// <param name="options">The options.</param>
    /// <param name="limits">The limits for signatures, or <c>null</c> for none.</param>
    /// <param name="signer">The certificate of the signer, or <c>null</c> if none was found.</param>
    internal OcspVerificationStatus VerifySingle(
        OcspCertId certId,
        OcspSingleResponse? response,
        X509Certificate issuer,
        OcspVerificationOptions options,
        ValidationLimits? limits,
        out X509Certificate? signer)
    {
        signer = null;
        if (_signedData is null) return OcspVerificationStatus.NotSuccessful;

        DateTimeOffset now = options.Time ?? DateTimeOffset.UtcNow;
        OcspVerificationStatus status = CheckSignature(issuer, options, now, limits, out signer);
        AddIf(!certId.MatchesIssuer(issuer), OcspVerificationStatus.IssuerMismatch);
        AddIf(!HasExpectedNonce(options.Nonce), OcspVerificationStatus.NonceMismatch);

        AddIf(response is null, OcspVerificationStatus.NoResponse);
        if (response is not null)
        {
            AddIf(response.ThisUpdate - now > options.ClockTolerance, OcspVerificationStatus.NotYetValid);
            AddIf(now - response.NextUpdate > options.ClockTolerance, OcspVerificationStatus.Expired);
            AddIf(response.NextUpdate is null, OcspVerificationStatus.NoNextUpdate);
        }

        AddIf(
            OcspExtensionRules.HasUnknownCritical(Extensions, OcspExtensionRules.IsProcessedInResponse)
                || (response is not null && OcspExtensionRules.HasUnknownCritical(response.Extensions, OcspExtensionRules.IsProcessedInSingleResponse)),
            OcspVerificationStatus.UnknownCriticalExtension);
        return status;

        void AddIf(bool condition, OcspVerificationStatus flag)
        {
            if (condition) status |= flag;
        }
    }

    /// <summary>
    /// Verifies only that the response was signed by the issuer or by a responder it has authorized.
    /// </summary>
    /// <param name="issuerCert">The trusted certificate of the CA that issued the certificate in question.</param>
    /// <param name="time">The time at which a responder certificate must be valid. If <c>null</c>, uses <see cref="DateTimeOffset.UtcNow"/>.</param>
    /// <returns><c>true</c> if the signature is valid and the signer is authorized; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="issuerCert"/> is <c>null</c>.</exception>
    /// <remarks>
    /// An embedded certificate is accepted as the signer only if <paramref name="issuerCert"/> issued it
    /// directly for OCSP signing (RFC 6960 §4.2.2.2). Use <see cref="Verify"/> to also check the certificate
    /// identifier, the update times and the nonce.
    /// </remarks>
    public bool VerifySignature(X509Certificate issuerCert, DateTimeOffset? time = null)
    {
        if (issuerCert is null) throw new ArgumentNullException(nameof(issuerCert));

        return _signedData is not null && CheckSignature(issuerCert, new OcspVerificationOptions(), time ?? DateTimeOffset.UtcNow, limits: null, out _) == OcspVerificationStatus.Valid;
    }

    internal static byte[] HashKey(CertificatePublicKey key) => CryptoHelper.HashData(HashAlgorithmName.SHA1, key.KeyBits.Span);

    internal static OcspResponse Create(byte[] basicResponse) => DecodeResponse(Encode(OcspResponseStatus.Successful, basicResponse));

    // OCSPResponse ::= SEQUENCE { responseStatus, responseBytes [0] EXPLICIT SEQUENCE { responseType, response OCTET STRING } OPTIONAL }
    private static byte[] Encode(OcspResponseStatus status, byte[]? basicResponse)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            writer.WriteEnumeratedValue(status);
            if (basicResponse is not null)
            {
                using (writer.PushSequence(_responseBytesTag))
                using (writer.PushSequence())
                {
                    writer.WriteOid(OidBasicOcspResponse);
                    writer.WriteOctetString(basicResponse);
                }
            }
        }

        return writer.Encode();
    }

    private static OcspResponse DecodeResponse(byte[] data)
    {
        var reader = new AsnReader(data, AsnEncodingRules.DER);
        AsnReader outer = reader.ReadSequence();
        reader.ThrowIfNotEmpty();

        OcspResponseStatus status = outer.ReadEnumeratedValue<OcspResponseStatus>();
        if (status != OcspResponseStatus.Successful)
        {
            // An error should not have content. If it does, it has no meaning.
            if (outer.HasData) outer.ReadEncodedValue();
            outer.ThrowIfNotEmpty();
            return new OcspResponse(data, status);
        }

        AsnReader wrapper = outer.ReadSequence(_responseBytesTag);
        outer.ThrowIfNotEmpty();
        AsnReader responseBytes = wrapper.ReadSequence();
        wrapper.ThrowIfNotEmpty();

        string responseType = responseBytes.ReadObjectIdentifier();
        if (responseType != OidBasicOcspResponse) throw new CryptographicException($"Unsupported OCSP response type: {responseType}");

        var basicReader = new AsnReader(responseBytes.ReadOctets(), AsnEncodingRules.DER);
        responseBytes.ThrowIfNotEmpty();
        AsnReader basicResponse = basicReader.ReadSequence();
        basicReader.ThrowIfNotEmpty();
        return new OcspResponse(data, basicResponse);
    }

    private static bool IsAuthorizedResponder(
        X509Certificate cert, X509Certificate issuerCert, OcspVerificationOptions options, DateTimeOffset time, ValidationLimits? limits) =>
        IsValidAt(cert, options, time)
            && cert.Issuer.Equals(issuerCert.Subject)
            && HasResponderExtensions(cert.Extensions)
            && limits?.TryUseSignature() is not false
            && cert.VerifySignature(issuerCert);

    private static bool IsValidAt(X509Certificate cert, OcspVerificationOptions options, DateTimeOffset time) =>
        cert.NotBefore - time <= options.ClockTolerance && time - cert.NotAfter <= options.ClockTolerance;

    private static bool HasResponderExtensions(X509ExtensionCollection extensions)
    {
        IReadOnlyList<X509Extension> unknown = extensions.GetCriticalExtensionsExcept(
            X509BasicConstraintsExtension.ExtensionOid,
            X509KeyUsageExtension.ExtensionOid,
            X509EnhancedKeyUsageExtension.ExtensionOid,
            X509OcspNoCheckExtension.ExtensionOid);
        if (unknown.Count > 0) return false;

        try
        {
            // anyExtendedKeyUsage is not enough: RFC 6960 requires the OCSP signing usage itself.
            return extensions.Get<X509EnhancedKeyUsageExtension>() is { } extendedKeyUsage
                && extendedKeyUsage.Purposes.Contains(X509EnhancedKeyUsageExtension.OidOcspSigning)
                && (extensions.Get<X509KeyUsageExtension>() is not { } keyUsage ||
                    (keyUsage.KeyUsages & (X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation)) != 0);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private OcspVerificationStatus CheckSignature(
        X509Certificate issuer, OcspVerificationOptions options, DateTimeOffset time, ValidationLimits? limits, out X509Certificate? signer)
    {
        var status = OcspVerificationStatus.UnauthorizedResponder;
        foreach (X509Certificate candidate in GetAllowedSigners(issuer, options, time, limits))
        {
            if (limits?.TryUseSignature() is false) break;

            if (_signedData!.Value.Verify(candidate.TryGetPublicKey()))
            {
                signer = candidate;
                return OcspVerificationStatus.Valid;
            }

            status = OcspVerificationStatus.InvalidSignature;
        }

        signer = null;
        return status;
    }

    private IEnumerable<X509Certificate> GetAllowedSigners(
        X509Certificate issuer, OcspVerificationOptions options, DateTimeOffset time, ValidationLimits? limits)
    {
        if (IsResponder(issuer)) yield return issuer;

        foreach (X509Certificate trusted in options.TrustedResponders)
        {
            if (IsResponder(trusted) && IsValidAt(trusted, options, time)) yield return trusted;
        }

        foreach (X509Certificate embedded in ResponderCerts ?? [])
        {
            if (IsResponder(embedded) && IsAuthorizedResponder(embedded, issuer, options, time, limits)) yield return embedded;
        }
    }

    private bool IsResponder(X509Certificate certificate) =>
        ResponderName is not null
            ? ResponderName.Equals(certificate.Subject)
            : certificate.TryGetPublicKey() is { } key && HashKey(key).AsSpan().SequenceEqual(ResponderKeyHash!.Value.Span);

    private bool HasExpectedNonce(OcspNonceExtension? expected)
    {
        if (expected is null) return true;

        try
        {
            return Nonce is not { } nonce || nonce.Nonce.Span.SequenceEqual(expected.Nonce.Span);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}

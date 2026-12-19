// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The options of an OCSP response that is being built. It checks and encodes them.
/// </summary>
internal sealed class OcspResponseStage(CertificateValidity validity) : IOcspResponseStage
{
    private readonly List<OcspSingleResponse> _responses = [];
    private readonly List<X509Extension> _extensions = [];
    private CertificateSignatureAlgorithm? _algorithm;
    private bool _usesKeyHash;

    public IOcspResponseStage Good(OcspCertId certId, IEnumerable<X509Extension>? extensions = null) =>
        Add(certId, OcspCertStatus.Good, extensions);

    public IOcspResponseStage Unknown(OcspCertId certId, IEnumerable<X509Extension>? extensions = null) =>
        Add(certId, OcspCertStatus.Unknown, extensions);

    public IOcspResponseStage Revoked(
        OcspCertId certId,
        DateTimeOffset revokedAt,
        X509RevocationReason reason = X509RevocationReason.Unspecified,
        IEnumerable<X509Extension>? extensions = null)
    {
        if (!X509CrlReasonExtension.IsKnown(reason) || reason == X509RevocationReason.RemoveFromCrl)
            throw new ArgumentException("The reason is unknown or only for delta CRLs.", nameof(reason));

        return Add(certId, OcspCertStatus.Revoked, extensions, revokedAt, reason == X509RevocationReason.Unspecified ? null : reason);
    }

    public IOcspResponseStage WithNonce(OcspNonceExtension? nonce) => nonce is null ? this : WithExtension(nonce);

    public IOcspResponseStage WithExtension(X509Extension extension)
    {
        extension = CertificateExtensionRules.DecodeArgument(extension);
        OcspExtensionRules.CheckResponseArgument(extension);
        _extensions.Add(extension);
        return this;
    }

    public IOcspResponseStage WithResponderKeyHash()
    {
        _usesKeyHash = true;
        return this;
    }

    public IOcspResponseStage SignedWith(CertificateSignatureAlgorithm algorithm)
    {
        _algorithm = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
        return this;
    }

    public OcspResponse SignFrom(CertificateWithKey responder)
    {
        if (responder is null) throw new ArgumentNullException(nameof(responder));

        SignedData.CheckSynchronous(responder.Key, nameof(SignFromAsync));
        CertificateSignatureAlgorithm algorithm = SignedData.GetAlgorithm(responder.Key, _algorithm);
        byte[] content = Encode(responder.Certificate, out X509Certificate? embedded);
        return OcspResponse.Create(SignedData.Sign(content, responder.Key, algorithm, embedded));
    }

    public async Task<OcspResponse> SignFromAsync(CertificateWithKey responder, CancellationToken cancellationToken = default)
    {
        if (responder is null) throw new ArgumentNullException(nameof(responder));

        CertificateSignatureAlgorithm algorithm = SignedData.GetAlgorithm(responder.Key, _algorithm);
        byte[] content = Encode(responder.Certificate, out X509Certificate? embedded);
        return OcspResponse.Create(
            await SignedData.SignAsync(content, responder.Key, algorithm, cancellationToken, embedded).ConfigureAwait(false));
    }

    private static void Require(bool condition, string message) => CertificateExtensionRules.Require(condition, message);

    private static void CheckDelegatedResponder(X509Certificate responder, DateTimeOffset now)
    {
        Require(
            CertificateExtensionRules.Get<X509EnhancedKeyUsageExtension>(responder)?.Purposes
                .Contains(X509EnhancedKeyUsageExtension.OidOcspSigning) == true,
            "The responder is not the CA of all the certificates and does not have the extended key usage for OCSP signing.");
        Require(now >= responder.NotBefore && now <= responder.NotAfter, "The certificate of the responder is not valid now.");
    }

    private OcspResponseStage Add(
        OcspCertId certId,
        OcspCertStatus status,
        IEnumerable<X509Extension>? extensions,
        DateTimeOffset? revokedAt = null,
        X509RevocationReason? reason = null)
    {
        if (certId is null) throw new ArgumentNullException(nameof(certId));

        X509ExtensionCollection checkedExtensions =
            OcspExtensionRules.CheckArguments(extensions, OcspExtensionRules.CheckSingleResponseArgument, nameof(extensions));

        // The times of the update are set when signing.
        _responses.Add(new OcspSingleResponse(certId, status, default, null, revokedAt, reason, checkedExtensions));
        return this;
    }

    private byte[] Encode(X509Certificate responder, out X509Certificate? embedded)
    {
        Require(_responses.Count > 0, "The response has no certificate.");
        Require(new HashSet<OcspCertId>(_responses.Select(response => response.CertId)).Count == _responses.Count, "A certificate is added twice.");
        CertificateExtensionRules.CheckUnique(_extensions);
        CertificateExtensionRules.CheckSignerUsage(responder, X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation);

        DateTimeOffset producedAt = DateTimeOffset.UtcNow;
        bool isAuthority = _responses.TrueForAll(response => response.CertId.MatchesIssuer(responder));
        if (!isAuthority) CheckDelegatedResponder(responder, producedAt);
        embedded = isAuthority ? null : responder;
        (DateTimeOffset thisUpdate, DateTimeOffset nextUpdate) = validity.Get();

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            bool usesKeyHash = _usesKeyHash || responder.Subject.RelativeNames.Count == 0;
            using (writer.PushSequence(usesKeyHash ? OcspResponse.ResponderKeyHashTag : OcspResponse.ResponderNameTag))
            {
                if (usesKeyHash)
                {
                    writer.WriteOctetString(OcspResponse.HashKey(responder.PublicKey));
                }
                else
                {
                    responder.Subject.WriteTo(writer);
                }
            }

            writer.WriteGeneralizedTime(producedAt, omitFractionalSeconds: true);
            writer.WriteList(_responses, nameof(_responses), (w, response) => response.WriteTo(w, thisUpdate, nextUpdate));
            OcspExtensionRules.WriteOptional(writer, _extensions, 1);
        }

        return writer.Encode();
    }
}

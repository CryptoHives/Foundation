// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asn1;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;

/// <summary>
/// Identifies a certificate in an OCSP request per RFC 6960 §4.1.1.
/// </summary>
/// <remarks>
/// <para>
/// A <see cref="OcspCertId"/> contains the hash algorithm used, a hash of the
/// issuer's distinguished name, a hash of the issuer's public key, and the
/// certificate serial number. Together these fields uniquely identify a
/// certificate without transmitting the full issuer name or key.
/// </para>
/// </remarks>
public sealed class OcspCertId : IEquatable<OcspCertId>
{
    /// <summary>OID for SHA-1 (1.3.14.3.2.26).</summary>
    public const string OidSha1 = "1.3.14.3.2.26";

    /// <summary>OID for SHA-256 (2.16.840.1.101.3.4.2.1).</summary>
    public const string OidSha256 = "2.16.840.1.101.3.4.2.1";

    /// <summary>
    /// Gets the hash algorithm OID used to compute the issuer hashes.
    /// </summary>
    public string HashAlgorithmOid { get; }

    /// <summary>
    /// Gets the hash of the issuer's DER-encoded distinguished name.
    /// </summary>
    public byte[] IssuerNameHash { get; }

    /// <summary>
    /// Gets the hash of the issuer's public key (BIT STRING value from SPKI).
    /// </summary>
    public byte[] IssuerKeyHash { get; }

    /// <summary>
    /// Gets the serial number of the certificate being checked.
    /// </summary>
    public byte[] SerialNumber { get; }

    /// <summary>
    /// Initializes a new <see cref="OcspCertId"/> with pre-computed values.
    /// </summary>
    /// <param name="hashAlgorithmOid">The hash algorithm OID.</param>
    /// <param name="issuerNameHash">The hash of the issuer's DER-encoded name.</param>
    /// <param name="issuerKeyHash">The hash of the issuer's public key bytes.</param>
    /// <param name="serialNumber">The certificate serial number.</param>
    /// <exception cref="ArgumentNullException">Any parameter is <c>null</c>.</exception>
    public OcspCertId(string hashAlgorithmOid, byte[] issuerNameHash, byte[] issuerKeyHash, byte[] serialNumber)
    {
        if (hashAlgorithmOid is null) throw new ArgumentNullException(nameof(hashAlgorithmOid));
        if (issuerNameHash is null) throw new ArgumentNullException(nameof(issuerNameHash));
        if (issuerKeyHash is null) throw new ArgumentNullException(nameof(issuerKeyHash));
        if (serialNumber is null) throw new ArgumentNullException(nameof(serialNumber));

        HashAlgorithmOid = hashAlgorithmOid;
        IssuerNameHash = (byte[])issuerNameHash.Clone();
        IssuerKeyHash = (byte[])issuerKeyHash.Clone();
        SerialNumber = (byte[])serialNumber.Clone();
    }

    /// <summary>
    /// Creates a <see cref="OcspCertId"/> from a certificate and its issuer.
    /// </summary>
    /// <param name="certificate">The certificate to identify.</param>
    /// <param name="issuer">The issuer certificate.</param>
    /// <param name="hashAlgorithm">
    /// The hash algorithm name (<c>"SHA1"</c> or <c>"SHA256"</c>). Defaults to <c>"SHA1"</c>.
    /// </param>
    /// <returns>A new <see cref="OcspCertId"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> or <paramref name="issuer"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The hash algorithm is not supported.</exception>
    public static OcspCertId Create(X509Certificate certificate, X509Certificate issuer, string hashAlgorithm = "SHA1")
    {
        if (certificate is null) throw new ArgumentNullException(nameof(certificate));
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));

        string oid = ResolveHashOid(hashAlgorithm);
        HashAlgorithmName hashName = ResolveHashName(hashAlgorithm);

        byte[] issuerNameHash = CryptoHelper.HashData(hashName, certificate.Issuer.Encoded.Span);

        // The key is hashed without the tag, length and unused bit count of its BIT STRING.
        byte[] issuerKeyBytes = Spki.Read(issuer.SubjectPublicKeyInfoDer.Span, out _, out _);
        byte[] issuerKeyHash = CryptoHelper.HashData(hashName, issuerKeyBytes);

        return new OcspCertId(oid, issuerNameHash, issuerKeyHash, certificate.SerialNumber.ToArray());
    }

    /// <summary>
    /// Returns whether the certificate is from a CA, as far as its name and key tell.
    /// </summary>
    /// <param name="issuer">The certificate of the CA.</param>
    /// <returns><c>false</c> also if the hash algorithm or the key of the CA is not supported.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="issuer"/> is <c>null</c>.</exception>
    public bool MatchesIssuer(X509Certificate issuer)
    {
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));

        HashAlgorithmName? hashName = HashAlgorithmOid switch {
            OidSha1 => HashAlgorithmName.SHA1,
            OidSha256 => HashAlgorithmName.SHA256,
            "2.16.840.1.101.3.4.2.2" => HashAlgorithmName.SHA384,
            "2.16.840.1.101.3.4.2.3" => HashAlgorithmName.SHA512,
            _ => null
        };
        return hashName is { } name
            && issuer.TryGetPublicKey() is { } key
            && CryptoHelper.HashData(name, issuer.Subject.Encoded.Span).AsSpan().SequenceEqual(IssuerNameHash)
            && CryptoHelper.HashData(name, key.KeyBits.Span).AsSpan().SequenceEqual(IssuerKeyHash);
    }

    /// <inheritdoc/>
    public bool Equals(OcspCertId? other) =>
        other is not null
        && HashAlgorithmOid == other.HashAlgorithmOid
        && SerialNumber.AsSpan().SequenceEqual(other.SerialNumber)
        && IssuerNameHash.AsSpan().SequenceEqual(other.IssuerNameHash)
        && IssuerKeyHash.AsSpan().SequenceEqual(other.IssuerKeyHash);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as OcspCertId);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (byte value in SerialNumber) hash.Add(value);
        return hash.ToHashCode();
    }

    /// <summary>
    /// Writes this <see cref="OcspCertId"/> to an <see cref="AsnWriter"/> as a CertID SEQUENCE.
    /// </summary>
    /// <param name="writer">The ASN.1 writer.</param>
    internal void WriteTo(AsnWriter writer)
    {
        // CertID ::= SEQUENCE { hashAlgorithm, issuerNameHash, issuerKeyHash, serialNumber }
        writer.PushSequence();

        // AlgorithmIdentifier ::= SEQUENCE { algorithm OID, parameters ANY OPTIONAL }
        writer.PushSequence();
        writer.WriteObjectIdentifier(HashAlgorithmOid);
        writer.WriteNull();
        writer.PopSequence();

        writer.WriteOctetString(IssuerNameHash);
        writer.WriteOctetString(IssuerKeyHash);
        writer.WriteInteger(SerialNumber);

        writer.PopSequence();
    }

    /// <summary>
    /// Parses a CertID from an <see cref="AsnReader"/> positioned at the CertID SEQUENCE.
    /// </summary>
    /// <param name="reader">The ASN.1 reader.</param>
    /// <returns>The parsed <see cref="OcspCertId"/>.</returns>
    internal static OcspCertId ParseDer(AsnReader reader)
    {
        var seq = reader.ReadSequence();

        // AlgorithmIdentifier
        var algSeq = seq.ReadSequence();
        string hashOid = algSeq.ReadObjectIdentifier();
        while (algSeq.HasData)
            algSeq.ReadEncodedValue(); // skip optional parameters (e.g. NULL)

        byte[] issuerNameHash = seq.ReadOctetString();
        byte[] issuerKeyHash = seq.ReadOctetString();
        byte[] serialNumber = seq.ReadIntegerBytes().ToArray();

        seq.ThrowIfNotEmpty();
        return new OcspCertId(hashOid, issuerNameHash, issuerKeyHash, serialNumber);
    }

    private static string ResolveHashOid(string hashAlgorithm) =>
        hashAlgorithm.ToUpperInvariant() switch {
            "SHA1" => OidSha1,
            "SHA256" => OidSha256,
            _ => throw new CryptographicException($"Unsupported OCSP hash algorithm: {hashAlgorithm}"),
        };

    private static HashAlgorithmName ResolveHashName(string hashAlgorithm) =>
        hashAlgorithm.ToUpperInvariant() switch {
            "SHA1" => HashAlgorithmName.SHA1,
            "SHA256" => HashAlgorithmName.SHA256,
            _ => throw new CryptographicException($"Unsupported OCSP hash algorithm: {hashAlgorithm}"),
        };
}

/// <summary>
/// Asks for the status of one certificate in an <see cref="OcspRequest"/>.
/// </summary>
public sealed class OcspSingleRequest
{
    /// <summary>
    /// Creates the request for one certificate.
    /// </summary>
    /// <param name="certId">The identifier of the certificate.</param>
    /// <param name="extensions">The extensions, such as <see cref="OcspServiceLocatorExtension"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="certId"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">An extension is malformed, occurs twice or is not for this place.</exception>
    public OcspSingleRequest(OcspCertId certId, IEnumerable<X509Extension>? extensions = null)
        : this(
            certId ?? throw new ArgumentNullException(nameof(certId)),
            OcspExtensionRules.CheckArguments(extensions, OcspExtensionRules.CheckSingleRequestArgument, nameof(extensions)))
    {
    }

    private OcspSingleRequest(OcspCertId certId, X509ExtensionCollection extensions)
    {
        CertId = certId;
        Extensions = extensions;
    }

    /// <summary>
    /// Gets the identifier of the certificate.
    /// </summary>
    public OcspCertId CertId { get; }

    /// <summary>
    /// Gets the extensions.
    /// </summary>
    public X509ExtensionCollection Extensions { get; }

    // Request ::= SEQUENCE { reqCert CertID, singleRequestExtensions [0] EXPLICIT Extensions OPTIONAL }
    internal static OcspSingleRequest Read(AsnReader reader)
    {
        AsnReader sequence = reader.ReadSequence();
        OcspCertId certId = OcspCertId.ParseDer(sequence);
        X509ExtensionCollection extensions = OcspExtensionRules.ReadOptional(sequence, 0);
        sequence.ThrowIfNotEmpty();
        return new OcspSingleRequest(certId, extensions);
    }

    internal void WriteTo(AsnWriter writer)
    {
        using (writer.PushSequence())
        {
            CertId.WriteTo(writer);
            OcspExtensionRules.WriteOptional(writer, Extensions, 0);
        }
    }
}

/// <summary>
/// Represents an OCSP request per RFC 6960 §4.1.
/// </summary>
/// <remarks>
/// <para>
/// An OCSP request contains one or more <see cref="OcspCertId"/> entries
/// identifying certificates whose revocation status is being queried.
/// </para>
/// <para>
/// Use <see cref="Encode"/> to produce a DER-encoded request suitable for
/// an HTTP POST body (Content-Type: application/ocsp-request).
/// </para>
/// </remarks>
public sealed class OcspRequest
{
    private static readonly Asn1Tag _versionTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _requestorNameTag = X509DerEncoding.ContextTag(1, isConstructed: true);
    private static readonly Asn1Tag _signatureTag = X509DerEncoding.ContextTag(0, isConstructed: true);

    private readonly byte[] _encoded;

    /// <summary>
    /// Initializes a new <see cref="OcspRequest"/> for a single certificate identifier.
    /// </summary>
    /// <param name="certId">The certificate identifier.</param>
    /// <param name="extensions">The extensions, such as a new <see cref="OcspNonceExtension"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="certId"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">An extension is malformed, occurs twice or is not for requests.</exception>
    public OcspRequest(OcspCertId certId, IEnumerable<X509Extension>? extensions = null)
        : this([new OcspSingleRequest(certId)], extensions)
    {
    }

    /// <summary>
    /// Initializes a new <see cref="OcspRequest"/> with multiple certificate identifiers.
    /// </summary>
    /// <param name="certIds">The certificate identifiers to include.</param>
    /// <param name="extensions">The extensions, such as a new <see cref="OcspNonceExtension"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="certIds"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="certIds"/> is empty or has an identifier twice, or an extension is malformed,
    /// occurs twice or is not for requests.</exception>
    public OcspRequest(IReadOnlyList<OcspCertId> certIds, IEnumerable<X509Extension>? extensions = null)
        : this([.. (certIds ?? throw new ArgumentNullException(nameof(certIds))).Select(certId => new OcspSingleRequest(certId))], extensions)
    {
    }

    /// <summary>
    /// Initializes a new <see cref="OcspRequest"/> whose entries can have extensions.
    /// </summary>
    /// <param name="requests">The certificates to ask for.</param>
    /// <param name="extensions">The extensions, such as a new <see cref="OcspNonceExtension"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="requests"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="requests"/> is empty or has an identifier twice, or an extension is malformed,
    /// occurs twice or is not for requests.</exception>
    public OcspRequest(IReadOnlyList<OcspSingleRequest> requests, IEnumerable<X509Extension>? extensions = null)
    {
        if (requests is null) throw new ArgumentNullException(nameof(requests));
        if (requests.Count == 0) throw new ArgumentException("At least one certificate is required.", nameof(requests));
        if (requests.Contains(null!)) throw new ArgumentNullException(nameof(requests));

        Requests = [.. requests];
        CertIds = [.. requests.Select(request => request.CertId)];
        if (HasDuplicates(CertIds)) throw new ArgumentException("A certificate occurs twice.", nameof(requests));

        Extensions = OcspExtensionRules.CheckArguments(extensions, OcspExtensionRules.CheckRequestArgument, nameof(extensions));
        _encoded = EncodeRequest();
    }

    private OcspRequest(byte[] encoded, IReadOnlyList<OcspSingleRequest> requests, X509ExtensionCollection extensions, bool isSigned)
    {
        _encoded = encoded;
        Requests = requests;
        CertIds = [.. requests.Select(request => request.CertId)];
        Extensions = extensions;
        IsSigned = isSigned;
    }

    /// <summary>
    /// Gets the certificates to ask for, with their extensions.
    /// </summary>
    public IReadOnlyList<OcspSingleRequest> Requests { get; }

    /// <summary>
    /// Gets the list of certificate identifiers in this request.
    /// </summary>
    public IReadOnlyList<OcspCertId> CertIds { get; }

    /// <summary>
    /// Gets the extensions.
    /// </summary>
    public X509ExtensionCollection Extensions { get; }

    /// <summary>
    /// Gets the nonce, or <c>null</c> if there is none.
    /// </summary>
    public OcspNonceExtension? Nonce => Extensions.Get<OcspNonceExtension>();

    /// <summary>
    /// Gets a value indicating whether the request has a signature. This library does not verify it.
    /// </summary>
    public bool IsSigned { get; }

    /// <summary>
    /// Decodes a request, for example in a responder.
    /// </summary>
    /// <param name="data">The DER-encoded request.</param>
    /// <returns>The request.</returns>
    /// <exception cref="CryptographicException">The request is malformed, has a certificate twice, or has a critical extension that this
    /// library does not know. The answer is <see cref="OcspResponseStatus.MalformedRequest"/>.</exception>
    public static OcspRequest Decode(ReadOnlySpan<byte> data)
    {
        try
        {
            return DecodeRequest(data.ToArray());
        }
        catch (AsnContentException e)
        {
            throw new CryptographicException("The OCSP request is malformed.", e);
        }
    }

    /// <summary>
    /// Encodes this OCSP request as DER bytes.
    /// </summary>
    /// <returns>The DER-encoded OCSP request.</returns>
    public byte[] Encode() => (byte[])_encoded.Clone();

    // OCSPRequest ::= SEQUENCE { tbsRequest TBSRequest, optionalSignature [0] EXPLICIT Signature OPTIONAL }
    private static OcspRequest DecodeRequest(byte[] data)
    {
        var reader = new AsnReader(data, AsnEncodingRules.DER);
        AsnReader outer = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        AsnReader content = outer.ReadSequence();

        // TBSRequest ::= SEQUENCE { version [0], requestorName [1] OPTIONAL, requestList, requestExtensions [2] OPTIONAL }
        if (content.IsNext(_versionTag))
        {
            AsnReader version = content.ReadSequence(_versionTag);
            version.ReadVersion(maximum: 0);
            version.ThrowIfNotEmpty();
        }

        if (content.IsNext(_requestorNameTag))
        {
            AsnReader name = content.ReadSequence(_requestorNameTag);
            X509GeneralName.Read(name);
            name.ThrowIfNotEmpty();
        }

        IReadOnlyList<OcspSingleRequest> requests = content.ReadList(OcspSingleRequest.Read);
        X509ExtensionCollection extensions = OcspExtensionRules.ReadOptional(content, 2);
        content.ThrowIfNotEmpty();

        bool isSigned = outer.IsNext(_signatureTag);
        if (isSigned)
        {
            AsnReader wrapper = outer.ReadSequence(_signatureTag);
            wrapper.ReadSequence();
            wrapper.ThrowIfNotEmpty();
        }

        outer.ThrowIfNotEmpty();

        var result = new OcspRequest(data, requests, extensions, isSigned);
        if (HasDuplicates(result.CertIds)) throw new AsnContentException("A certificate occurs twice.");
        if (OcspExtensionRules.HasUnknownCritical(extensions, OcspExtensionRules.IsProcessedInRequest)
            || requests.Any(request => OcspExtensionRules.HasUnknownCritical(request.Extensions, OcspExtensionRules.IsProcessedInSingleRequest)))
        {
            throw new CryptographicException("The OCSP request has a critical extension that is not supported.");
        }

        // A nonce with a wrong length makes the request malformed (RFC 9654 section 2.1).
        _ = result.Nonce;
        return result;
    }

    private static bool HasDuplicates(IReadOnlyList<OcspCertId> certIds) => new HashSet<OcspCertId>(certIds).Count != certIds.Count;

    private byte[] EncodeRequest()
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        using (writer.PushSequence())
        {
            writer.WriteList(Requests, nameof(Requests), static (w, request) => request.WriteTo(w));
            OcspExtensionRules.WriteOptional(writer, Extensions, 2);
        }

        return writer.Encode();
    }
}

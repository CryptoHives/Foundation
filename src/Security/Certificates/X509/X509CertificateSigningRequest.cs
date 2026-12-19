// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Security.Cryptography;

/// <summary>
/// Represents a PKCS#10 Certificate Signing Request per RFC 2986.
/// </summary>
/// <remarks>
/// <para>
/// Instances are immutable and created by <see cref="CsrParser"/>
/// or <see cref="CsrBuilder"/>.
/// </para>
/// <para>
/// The raw CertificationRequestInfo bytes are retained for
/// signature verification via <see cref="VerifySignature"/>.
/// </para>
/// </remarks>
public sealed class X509CertificateSigningRequest
{
    private readonly SignedData _signedData;
    private CertificatePublicKey? _publicKey;

    internal X509CertificateSigningRequest(
        int version,
        X509Name subject,
        ReadOnlyMemory<byte> subjectPublicKeyInfoDer,
        string subjectPublicKeyAlgorithmOid,
        X509ExtensionCollection extensions,
        SignedData signedData,
        ReadOnlyMemory<byte> rawDer)
    {
        Version = version;
        Subject = subject;
        SubjectPublicKeyInfoDer = subjectPublicKeyInfoDer;
        SubjectPublicKeyAlgorithmOid = subjectPublicKeyAlgorithmOid;
        Extensions = extensions;
        SignatureAlgorithmOid = signedData.Algorithm.ToString();
        RawDer = rawDer;
        _signedData = signedData;
    }

    /// <summary>
    /// Gets the CSR version (1 = v1).
    /// </summary>
    public int Version { get; }

    /// <summary>
    /// Gets the subject distinguished name.
    /// </summary>
    public X509Name Subject { get; }

    /// <summary>
    /// Gets the raw DER-encoded SubjectPublicKeyInfo structure.
    /// </summary>
    public ReadOnlyMemory<byte> SubjectPublicKeyInfoDer { get; }

    /// <summary>
    /// Gets the OID of the public key algorithm from the SubjectPublicKeyInfo.
    /// </summary>
    public string SubjectPublicKeyAlgorithmOid { get; }

    /// <summary>
    /// Gets the public key.
    /// </summary>
    /// <exception cref="CryptographicException">The key is malformed.</exception>
    /// <exception cref="NotSupportedException">The key algorithm, curve or size is not supported.</exception>
    public CertificatePublicKey PublicKey => _publicKey ??= CertificatePublicKey.Decode(SubjectPublicKeyInfoDer);

    /// <summary>
    /// Gets the requested extensions (from the extensionRequest attribute).
    /// </summary>
    public X509ExtensionCollection Extensions { get; }

    /// <summary>
    /// Gets the signature algorithm OID.
    /// </summary>
    public string SignatureAlgorithmOid { get; }

    /// <summary>
    /// Gets the raw signature value bytes.
    /// </summary>
    public ReadOnlyMemory<byte> SignatureValue => _signedData.Signature;

    /// <summary>
    /// Gets the raw DER-encoded CertificationRequestInfo.
    /// </summary>
    public ReadOnlyMemory<byte> CertificationRequestInfoDer => _signedData.Content;

    /// <summary>
    /// Gets the complete raw DER-encoded CSR.
    /// </summary>
    public ReadOnlyMemory<byte> RawDer { get; }

    /// <summary>
    /// Exports the request as a DER-encoded byte array.
    /// </summary>
    /// <returns>A copy of the raw DER-encoded request.</returns>
    public byte[] ExportDer() => RawDer.ToArray();

    /// <summary>
    /// Exports the request as a PEM-encoded string with the "CERTIFICATE REQUEST" label.
    /// </summary>
    /// <returns>The PEM-encoded request.</returns>
    public string ExportPem() => PemHelper.Encode(RawDer.Span, "CERTIFICATE REQUEST");

    /// <summary>
    /// Extracts the raw public key bytes from the SubjectPublicKeyInfo structure.
    /// </summary>
    /// <returns>The raw public key bytes.</returns>
    public byte[] GetPublicKey() => Spki.Read(SubjectPublicKeyInfoDer.Span, out _, out _);

    /// <summary>
    /// Verifies the signature with the key of the request, which proves that the requester has the private key.
    /// </summary>
    /// <returns><c>true</c> if the signature is valid. It does not prove who the requester is.</returns>
    public bool VerifySignature() => _signedData.Verify(_publicKey ??= CertificatePublicKey.TryDecode(SubjectPublicKeyInfoDer));
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The outer shape that certificates, CRLs and OCSP responses share: signed content, algorithm and signature.
/// </summary>
internal readonly struct SignedData
{
    /// <summary>The tag of the certificates that an OCSP response can have after the signature.</summary>
    public static readonly Asn1Tag CertificatesTag = X509DerEncoding.ContextTag(0, isConstructed: true);

    private SignedData(
        ReadOnlyMemory<byte> content, ObjectIdentifier algorithm, ReadOnlyMemory<byte> encodedAlgorithm, ReadOnlyMemory<byte> signature)
    {
        Content = content;
        Algorithm = algorithm;
        EncodedAlgorithm = encodedAlgorithm;
        Signature = signature;
    }

    /// <summary>Gets the signed bytes.</summary>
    public ReadOnlyMemory<byte> Content { get; }

    /// <summary>Gets the signature algorithm.</summary>
    public ObjectIdentifier Algorithm { get; }

    /// <summary>Gets the encoded algorithm identifier.</summary>
    public ReadOnlyMemory<byte> EncodedAlgorithm { get; }

    /// <summary>Gets the signature.</summary>
    public ReadOnlyMemory<byte> Signature { get; }

    /// <summary>
    /// Reads the three fields, which refer to the memory of the reader.
    /// </summary>
    /// <param name="reader">The reader positioned at the signed content.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    public static SignedData Read(AsnReader reader)
    {
        ReadOnlyMemory<byte> content = reader.ReadEncodedValue();
        ObjectIdentifier algorithm = reader.ReadAlgorithmIdentifier(out ReadOnlyMemory<byte> encodedAlgorithm);
        return new SignedData(content, algorithm, encodedAlgorithm, reader.ReadBitStringBytes());
    }

    /// <summary>
    /// Reads the algorithm identifier inside the signed content, which has to be the same as the outer one.
    /// </summary>
    /// <param name="reader">The reader positioned at the algorithm identifier.</param>
    /// <exception cref="AsnContentException">The data is malformed, or the algorithm is different.</exception>
    public void CheckInnerAlgorithm(AsnReader reader)
    {
        if (!reader.ReadEncodedValue().Span.SequenceEqual(EncodedAlgorithm.Span))
            throw new AsnContentException("The signature algorithm differs from the one that is signed.");
    }

    /// <summary>
    /// Verifies the signature.
    /// </summary>
    /// <param name="key">The public key of the signer, or <c>null</c> if it could not be read.</param>
    /// <returns><c>false</c> also if the algorithm is not supported or does not fit the key.</returns>
    public bool Verify(CertificatePublicKey? key) =>
        key is { CanVerify: true }
        && CertificateSignatureAlgorithm.TryDecode(EncodedAlgorithm) is { } algorithm
        && key.VerifyData(Content.Span, Signature.Span, algorithm);

    /// <summary>
    /// Signs content and encodes the three fields as a SEQUENCE.
    /// </summary>
    /// <param name="content">The encoded content.</param>
    /// <param name="key">The key.</param>
    /// <param name="algorithm">The algorithm, which the content may name as well.</param>
    /// <param name="certificate">The certificate to add after the signature, which only an OCSP response has.</param>
    public static byte[] Sign(
        ReadOnlyMemory<byte> content, CertificateKey key, CertificateSignatureAlgorithm algorithm, X509Certificate? certificate = null) =>
        Encode(content, algorithm, key.SignData(content.Span, algorithm), certificate);

    /// <summary>
    /// Signs content asynchronously and encodes the three fields as a SEQUENCE.
    /// </summary>
    /// <param name="content">The encoded content.</param>
    /// <param name="key">The key.</param>
    /// <param name="algorithm">The algorithm, which the content may name as well.</param>
    /// <param name="cancellationToken">The token passed to the signer.</param>
    /// <param name="certificate">The certificate to add after the signature, which only an OCSP response has.</param>
    public static async Task<byte[]> SignAsync(
        ReadOnlyMemory<byte> content,
        CertificateKey key,
        CertificateSignatureAlgorithm algorithm,
        CancellationToken cancellationToken,
        X509Certificate? certificate = null)
    {
        byte[] signature = await key.SignDataAsync(content, algorithm, cancellationToken).ConfigureAwait(false);
        return Encode(content, algorithm, signature, certificate);
    }

    /// <summary>
    /// Gets the algorithm for a signature.
    /// </summary>
    /// <param name="signer">The key that signs.</param>
    /// <param name="requested">The algorithm that was asked for, or <c>null</c> for the default of the key.</param>
    /// <exception cref="InvalidOperationException">The key cannot sign.</exception>
    public static CertificateSignatureAlgorithm GetAlgorithm(CertificateKey signer, CertificateSignatureAlgorithm? requested) =>
        (signer.CanSign ? requested ?? signer.DefaultSignatureAlgorithm : null)
            ?? throw new InvalidOperationException($"The {signer.PublicKey.Algorithm} key cannot sign.");

    /// <summary>
    /// Checks that a key can be used by a synchronous method.
    /// </summary>
    /// <param name="signer">The key that signs.</param>
    /// <param name="asyncMethod">The name of the asynchronous method.</param>
    /// <exception cref="InvalidOperationException">The key only signs asynchronously.</exception>
    public static void CheckSynchronous(CertificateKey signer, string asyncMethod)
    {
        if (signer.RequiresAsync) throw new InvalidOperationException($"The key can only sign with {asyncMethod}.");
    }

    private static byte[] Encode(
        ReadOnlyMemory<byte> content, CertificateSignatureAlgorithm algorithm, byte[] signature, X509Certificate? certificate)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            writer.WriteEncodedValue(content.Span);
            writer.WriteEncodedValue(algorithm.EncodedAlgorithmIdentifier.Span);
            writer.WriteBitString(signature);
            if (certificate is not null)
            {
                using (writer.PushSequence(CertificatesTag))
                using (writer.PushSequence())
                {
                    writer.WriteEncodedValue(certificate.RawDer.Span);
                }
            }
        }

        return writer.Encode();
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using System;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// An RSA or EC key whose private operation is a callback.
/// </summary>
internal sealed class ExternalCertificateKey : CertificateKey
{
    private readonly CertificateDigestSigner? _signer;
    private readonly CertificateDigestSignerAsync? _asyncSigner;
    private readonly ECDsaSignatureFormat _ecdsaFormat;

    /// <summary>
    /// Initializes a key with one of the two callbacks.
    /// </summary>
    /// <param name="publicKey">The public key.</param>
    /// <param name="signer">The synchronous callback.</param>
    /// <param name="asyncSigner">The asynchronous callback.</param>
    /// <param name="defaultAlgorithm">The default algorithm of the signer.</param>
    /// <param name="ecdsaFormat">The format of ECDSA signatures.</param>
    public ExternalCertificateKey(
        CertificatePublicKey publicKey,
        CertificateDigestSigner? signer,
        CertificateDigestSignerAsync? asyncSigner,
        CertificateSignatureAlgorithm? defaultAlgorithm,
        ECDsaSignatureFormat ecdsaFormat)
        : base(publicKey)
    {
        if (ecdsaFormat is not (ECDsaSignatureFormat.Concatenated or ECDsaSignatureFormat.Der))
            throw new ArgumentOutOfRangeException(nameof(ecdsaFormat));

        if (publicKey.Algorithm is not (CertificateKeyAlgorithm.Rsa or CertificateKeyAlgorithm.ECDsa))
        {
            throw new ArgumentException(
                $"{publicKey.Algorithm} does not sign a digest. Derive from {nameof(CertificateKey)} instead.", nameof(publicKey));
        }

        DefaultSignatureAlgorithm = defaultAlgorithm
            ?? CertificateSignatureAlgorithm.GetDefault(publicKey)
            ?? throw new ArgumentException("Signing with this curve or key size is not supported.", nameof(publicKey));
        if (!DefaultSignatureAlgorithm.CanSignWith(publicKey))
            throw new ArgumentException($"The algorithm {defaultAlgorithm} does not fit the key.", nameof(defaultAlgorithm));

        _signer = signer;
        _asyncSigner = asyncSigner;
        _ecdsaFormat = ecdsaFormat;
    }

    /// <inheritdoc/>
    public override bool CanSign => true;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm DefaultSignatureAlgorithm { get; }

    /// <inheritdoc/>
    public override bool RequiresAsync => _signer is null;

    private protected override bool ChecksSignatures => true;

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm)
    {
        byte[] digest = CryptoHelper.HashData(algorithm.HashAlgorithm!.Value, data);
        return ConvertAndCheck(digest, _signer!((byte[])digest.Clone(), algorithm), algorithm);
    }

    /// <inheritdoc/>
    protected override async Task<byte[]> SignDataCoreAsync(
        ReadOnlyMemory<byte> data, CertificateSignatureAlgorithm algorithm, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_asyncSigner is null) return SignDataCore(data.Span, algorithm);

        byte[] digest = CryptoHelper.HashData(algorithm.HashAlgorithm!.Value, data.Span);
        byte[] signature = await _asyncSigner((byte[])digest.Clone(), algorithm, cancellationToken).ConfigureAwait(false);
        return ConvertAndCheck(digest, signature, algorithm);
    }

    private byte[] ConvertAndCheck(byte[] digest, byte[]? signature, CertificateSignatureAlgorithm algorithm)
    {
        if (signature is null) throw new CryptographicException("The external signer returned no signature.");

        // The caller of the signer could still change its array.
        signature = (byte[])signature.Clone();
        if (algorithm.Scheme == SignatureScheme.ECDsa && _ecdsaFormat == ECDsaSignatureFormat.Concatenated)
        {
            int fieldSize = PublicKey.Curve!.FieldSize;
            if (signature.Length != 2 * fieldSize)
                throw new CryptographicException($"The external signer has to return an ECDSA signature of {2 * fieldSize} bytes.");

            signature = X509DerEncoding.EncodeEcdsaSignature(signature.AsSpan(0, fieldSize), signature.AsSpan(fieldSize));
        }

        if (!PublicKey.VerifyDigest(digest, signature, algorithm))
        {
            throw new CryptographicException(
                "The signature of the external signer does not match the public key. Check its key, hash, padding and signature format.");
        }

        return signature;
    }
}

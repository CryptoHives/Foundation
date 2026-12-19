// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Rsa;
using System;
using System.Security.Cryptography;

/// <summary>
/// An RSA key that signs with managed code.
/// </summary>
internal sealed class RsaCertificateKey : CertificateKey
{
    private readonly RsaKeyParameters _key;
    private readonly bool _allowsLegacy;

    private RsaCertificateKey(CertificatePublicKey publicKey, RsaKeyParameters key, bool allowsLegacy) : base(publicKey)
    {
        _key = key;
        _allowsLegacy = allowsLegacy;
    }

    /// <inheritdoc/>
    public override bool CanSign => true;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm DefaultSignatureAlgorithm => CertificateSignatureAlgorithm.RsaPkcs1Sha256;

    private protected override bool ChecksSignatures => true;

    private protected override bool AllowsLegacy => _allowsLegacy;

    /// <summary>
    /// Copies and checks the parameters of an RSA key.
    /// </summary>
    /// <param name="key">The platform key.</param>
    /// <param name="allowLegacy">Whether the key can be short and can sign with SHA-1.</param>
    public static RsaCertificateKey Import(RSA key, bool allowLegacy)
    {
        RSAParameters source;
        try
        {
            source = key.ExportParameters(includePrivateParameters: true);
        }
        catch (Exception e) when (e is CryptographicException or NotSupportedException or NotImplementedException)
        {
            throw NotExportable(e);
        }

        if (source.D is null || source.P is null || source.Q is null || source.DP is null || source.DQ is null || source.InverseQ is null)
            throw NotExportable(null);

        // The exported arrays belong to this object from here on.
        var parameters = new RsaKeyParameters(
            source.Modulus!, source.Exponent!, source.D, source.P, source.Q, source.DP, source.DQ, source.InverseQ);
        try
        {
            CertificatePublicKey publicKey = CertificatePublicKey.FromRsa(source.Modulus, source.Exponent);
            int minimumBits = allowLegacy ? CertificatePublicKey.MinLegacyRsaSigningBits : CertificatePublicKey.MinRsaSigningBits;
            if (publicKey.KeySizeBits < minimumBits)
                throw new ArgumentException($"An RSA key needs at least {minimumBits} bits to sign.", nameof(key));

            CheckKeyPair(parameters);
            return new RsaCertificateKey(publicKey, parameters, allowLegacy);
        }
        catch
        {
            parameters.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Creates the exception for a private key that cannot be read.
    /// </summary>
    /// <param name="inner">The cause.</param>
    internal static CryptographicException NotExportable(Exception? inner) => new(
        $"The private key cannot be exported. Use {nameof(CertificateKey)}.{nameof(CreateExternal)} to sign with such a key.", inner);

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm)
    {
        HashAlgorithmName hash = algorithm.HashAlgorithm!.Value;
        byte[] digest = CryptoHelper.HashData(hash, data);
        return algorithm.Scheme == SignatureScheme.RsaPss
            ? RsaPss.Sign(digest, hash, _key, algorithm.SaltLength)
            : RsaPkcs1.Sign(digest, hash, _key);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing) => _key.Dispose();

    private static void CheckKeyPair(RsaKeyParameters key)
    {
        try
        {
            // The private operation checks its result with the public key.
            _ = RsaPkcs1.Sign(new byte[32], HashAlgorithmName.SHA256, key);
        }
        catch (ArgumentException e)
        {
            throw new CryptographicException("The RSA private key is not valid.", e);
        }
    }
}

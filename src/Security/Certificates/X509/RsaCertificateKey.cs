// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using System;
using System.Security.Cryptography;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;
using RSA = System.Security.Cryptography.RSA;
using RSAParameters = System.Security.Cryptography.RSAParameters;

/// <summary>
/// An RSA key that signs with managed code.
/// </summary>
internal sealed class RsaCertificateKey : CertificateKey
{
    private readonly RSAKeyParameters _key;
    private readonly bool _allowsLegacy;

    private RsaCertificateKey(
        CertificatePublicKey publicKey, RSAKeyParameters key, bool allowsLegacy, CertificateSignatureAlgorithm defaultAlgorithm)
        : base(publicKey)
    {
        _key = key;
        _allowsLegacy = allowsLegacy;
        DefaultSignatureAlgorithm = defaultAlgorithm;
    }

    /// <inheritdoc/>
    public override bool CanSign => true;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm DefaultSignatureAlgorithm { get; }

    private protected override bool ChecksSignatures => true;

    private protected override bool AllowsLegacy => _allowsLegacy;

    /// <summary>
    /// Copies and checks the parameters of an RSA key.
    /// </summary>
    /// <param name="key">The platform key.</param>
    /// <param name="allowLegacy">Whether the key can be short and can sign with SHA-1.</param>
    public static RsaCertificateKey Import(RSA key, bool allowLegacy) =>
        Import(key, allowLegacy, KnownOids.RsaEncryption, X509DerEncoding.Null);

    /// <summary>
    /// Copies and checks the parameters of an RSA key that signs with PSS only.
    /// </summary>
    /// <param name="key">The platform key.</param>
    /// <param name="parameters">The encoded parameters that limit the key, or empty.</param>
    public static RsaCertificateKey ImportPss(RSA key, ReadOnlySpan<byte> parameters) =>
        Import(key, allowLegacy: false, KnownOids.RsaPss, parameters);

    private static RsaCertificateKey Import(
        RSA key, bool allowLegacy, ReadOnlySpan<byte> oid, ReadOnlySpan<byte> algorithmParameters)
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
        var parameters = new RSAKeyParameters(
            source.Modulus!, source.Exponent!, source.D, source.P, source.Q, source.DP, source.DQ, source.InverseQ);
        bool created = false;
        try
        {
            CertificatePublicKey publicKey = CertificatePublicKey.FromRsa(oid, algorithmParameters, source.Modulus, source.Exponent);
            int minimumBits = allowLegacy ? CertificatePublicKey.MinLegacyRsaSigningBits : CertificatePublicKey.MinRsaSigningBits;
            if (publicKey.KeySizeBits < minimumBits)
                throw new ArgumentException($"An RSA key needs at least {minimumBits} bits to sign.", nameof(key));

            RsaCertificateKey result = Create(publicKey, parameters, allowLegacy);
            created = true;
            return result;
        }
        finally
        {
            if (!created) parameters.Dispose();
        }
    }

    /// <summary>
    /// Creates a key after checking that its parameters belong together.
    /// </summary>
    /// <param name="publicKey">The public key.</param>
    /// <param name="parameters">The private key, which belongs to the result, and is erased if it is not valid.</param>
    /// <param name="allowLegacy">Whether the key can sign with SHA-1.</param>
    /// <exception cref="CryptographicException">The private key is not valid.</exception>
    internal static RsaCertificateKey Create(CertificatePublicKey publicKey, RSAKeyParameters parameters, bool allowLegacy)
    {
        bool created = false;
        try
        {
            CertificateSignatureAlgorithm defaultAlgorithm = CertificateSignatureAlgorithm.GetDefault(publicKey)
                ?? (allowLegacy ? CertificateSignatureAlgorithm.RsaPkcs1Sha256 : null)
                ?? throw new CryptographicException("The size or the parameters of the RSA key are not supported for signing.");
            CheckKeyPair(parameters);
            var result = new RsaCertificateKey(publicKey, parameters, allowLegacy, defaultAlgorithm);
            created = true;
            return result;
        }
        finally
        {
            if (!created) parameters.Dispose();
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
            ? RSAPss.Sign(digest, hash, _key, algorithm.SaltLength)
            : RSAPkcs1.Sign(digest, hash, _key);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing) => _key.Dispose();

    private protected override byte[] EncodePkcs8() => CertificateKeyFormat.WriteRsa(PublicKey, _key);

    private static void CheckKeyPair(RSAKeyParameters key)
    {
        if (!HasMatchingPrimes(key)) throw new CryptographicException("The RSA private key is not valid.");

        try
        {
            // The private operation checks its result with the public key.
            _ = RSAPkcs1.Sign(new byte[32], HashAlgorithmName.SHA256, key);
        }
        catch (ArgumentException e)
        {
            throw new CryptographicException("The RSA private key is not valid.", e);
        }
    }

    /// <summary>
    /// Checks that n = p * q, and that dp and dq belong to d, which signing does not use.
    /// </summary>
    private static bool HasMatchingPrimes(RSAKeyParameters key)
    {
        int n = LimbCount(key.Modulus);
        int d = LimbCount(key.PrivateExponent!);
        int p = LimbCount(key.P!);
        int q = LimbCount(key.Q!);
        int product = Math.Max(p + q, n);
        using var secrets = new SecretBuffer<ulong>(new ulong[(2 * product) + d + (3 * p) + (3 * q)]);

        Span<ulong> primeP = Load(key.P!, secrets.Take(p));
        Span<ulong> primeQ = Load(key.Q!, secrets.Take(q));
        Span<ulong> actual = secrets.Take(product);
        BigUInt.Mul(primeP, primeQ, actual);
        if (!BigUInt.ConstantTimeEqual(actual, Load(key.Modulus, secrets.Take(product)))) return false;

        Span<ulong> exponent = Load(key.PrivateExponent!, secrets.Take(d));
        return HasExponent(exponent, primeP, key.Dp!, secrets.Take(p), secrets.Take(p))
            && HasExponent(exponent, primeQ, key.Dq!, secrets.Take(q), secrets.Take(q));
    }

    private static bool HasExponent(
        ReadOnlySpan<ulong> d, Span<ulong> prime, byte[] expected, Span<ulong> actual, Span<ulong> loaded)
    {
        // The modulus is odd, and so are its factors.
        prime[0] ^= 1;
        if (BigUInt.IsZero(prime)) return false;

        BigUInt.ModReduce(d, prime, actual);
        return BigUInt.ConstantTimeEqual(actual, Load(expected, loaded));
    }

    private static Span<ulong> Load(byte[] value, Span<ulong> result)
    {
        BigUInt.FromBigEndianBytes(value, result);
        return result;
    }

    private static int LimbCount(byte[] value) => (value.Length + 7) / 8;
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using CH = CryptoHives.Foundation.Security.Cryptography;
using EncryptedPkcs8 = CryptoHives.Foundation.Security.Cryptography.KeyFormats.EncryptedPkcs8;
using MLDsa = CryptoHives.Foundation.Security.Cryptography.Dsa.MLDsa;
using MLKem = CryptoHives.Foundation.Security.Cryptography.Kem.MLKem;
using PbePassword = CryptoHives.Foundation.Security.Cryptography.KeyFormats.PbePassword;
using PemFormat = CryptoHives.Foundation.Security.Cryptography.KeyFormats.PemFormat;
using PemLabels = CryptoHives.Foundation.Security.Cryptography.KeyFormats.PemLabels;
using SlhDsa = CryptoHives.Foundation.Security.Cryptography.Dsa.SlhDsa;
using X25519DiffieHellman = CryptoHives.Foundation.Security.Cryptography.Asymmetric.X25519DiffieHellman;
using X448DiffieHellman = CryptoHives.Foundation.Security.Cryptography.Asymmetric.X448DiffieHellman;

/// <summary>
/// Signs a digest with an RSA or EC private key that this library cannot read.
/// </summary>
/// <param name="digest">The plain digest, not a <c>DigestInfo</c>.</param>
/// <param name="algorithm">The signature algorithm, which gives the hash and the RSA padding. The PSS salt has the length of the hash.</param>
/// <returns>The signature.</returns>
public delegate byte[] CertificateDigestSigner(ReadOnlySpan<byte> digest, CertificateSignatureAlgorithm algorithm);

/// <summary>
/// Signs a digest asynchronously with an RSA or EC private key that this library cannot read, such as one in a key service.
/// </summary>
/// <param name="digest">The plain digest, not a <c>DigestInfo</c>.</param>
/// <param name="algorithm">The signature algorithm, which gives the hash and the RSA padding. The PSS salt has the length of the hash.</param>
/// <param name="cancellationToken">The token of the caller.</param>
/// <returns>The signature.</returns>
public delegate Task<byte[]> CertificateDigestSignerAsync(
    ReadOnlyMemory<byte> digest, CertificateSignatureAlgorithm algorithm, CancellationToken cancellationToken);

/// <summary>
/// How an external signer returns an ECDSA signature.
/// </summary>
public enum ECDsaSignatureFormat
{
    /// <summary><c>r || s</c>, each padded to the length of the group order, as <see cref="ECDsa"/> returns it.</summary>
    Concatenated,

    /// <summary>A DER-encoded <c>SEQUENCE { r, s }</c>.</summary>
    Der
}

/// <summary>
/// A private key with its public key.
/// </summary>
/// <remarks>
/// A key that signs a digest elsewhere can be used with <see cref="CreateExternal(CertificatePublicKey, CertificateDigestSigner,
/// CertificateSignatureAlgorithm?, ECDsaSignatureFormat)"/>. For one that signs the whole message, derive from this class.
/// </remarks>
public abstract class CertificateKey : IDisposable
{
    private bool _disposed;

    /// <summary>
    /// Initializes a key held by a derived class.
    /// </summary>
    /// <param name="publicKey">The public key.</param>
    /// <exception cref="ArgumentNullException"><paramref name="publicKey"/> is <c>null</c>.</exception>
    protected CertificateKey(CertificatePublicKey publicKey)
    {
        PublicKey = publicKey ?? throw new ArgumentNullException(nameof(publicKey));
    }

    /// <summary>
    /// Gets the public key.
    /// </summary>
    public CertificatePublicKey PublicKey { get; }

    /// <summary>
    /// Gets a value indicating whether the key can sign, which ML-KEM, X25519 and X448 keys cannot.
    /// </summary>
    public abstract bool CanSign { get; }

    /// <summary>
    /// Gets the algorithm used if the caller does not choose one, or <c>null</c> if the key cannot sign.
    /// </summary>
    public abstract CertificateSignatureAlgorithm? DefaultSignatureAlgorithm { get; }

    /// <summary>
    /// Gets a value indicating whether only the asynchronous methods can sign.
    /// </summary>
    public virtual bool RequiresAsync => false;

    private protected virtual bool ChecksSignatures => false;

    private protected virtual bool AllowsLegacy => false;

    /// <summary>
    /// Creates a key from the parameters of an RSA key, which are copied. Signing does not use <paramref name="key"/>.
    /// </summary>
    /// <param name="key">The key, which stays the caller's to dispose.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key has less than 2048 bits.</exception>
    /// <exception cref="CryptographicException">The private key cannot be exported, or is not valid.</exception>
    public static CertificateKey Create(RSA key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return RsaCertificateKey.Import(key, allowLegacy: false);
    }

    /// <summary>
    /// Creates a key that only signs with RSASSA-PSS, from the parameters of an RSA key, which are copied.
    /// </summary>
    /// <param name="key">The key, which stays the caller's to dispose.</param>
    /// <param name="algorithm">The PSS algorithm whose hash is the only one for the key, and whose salt length is the shortest, or
    /// <c>null</c> if the key can use any.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key has less than 2048 bits, or <paramref name="algorithm"/> is not a PSS algorithm
    /// that can sign.</exception>
    /// <exception cref="CryptographicException">The private key cannot be exported, or is not valid.</exception>
    /// <remarks>Many implementations do not support certificates with such a key. <see cref="Create(RSA)"/> creates one that can
    /// sign with PSS too.</remarks>
    public static CertificateKey CreateRsaPss(RSA key, CertificateSignatureAlgorithm? algorithm = null)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (algorithm is { CanLimitKey: false })
            throw new ArgumentException($"The algorithm {algorithm} cannot limit an RSA key for PSS.", nameof(algorithm));

        return RsaCertificateKey.ImportPss(key, algorithm is null ? default : algorithm.GetParameters().Span);
    }

    /// <summary>
    /// Creates a key for old devices from an RSA key of at least 1024 bits, which can also sign with
    /// <see cref="CertificateSignatureAlgorithm.RsaPkcs1Sha1"/>.
    /// </summary>
    /// <param name="key">The key, which stays the caller's to dispose. Its parameters are copied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key has less than 1024 bits.</exception>
    /// <exception cref="CryptographicException">The private key cannot be exported, or is not valid.</exception>
    /// <remarks>
    /// Such certificates can be forged, so trust them only for the devices that need them. The default algorithm still uses SHA-256.
    /// </remarks>
    [Obsolete("Short RSA keys and SHA-1 signatures are insecure. Use this only for devices that support nothing else.")]
    public static CertificateKey CreateLegacy(RSA key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return RsaCertificateKey.Import(key, allowLegacy: true);
    }

    /// <summary>
    /// Creates a key from the parameters of an ECDSA key, which are copied. Signing does not use <paramref name="key"/>.
    /// </summary>
    /// <param name="key">The key, which stays the caller's to dispose.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The curve is not P-256, P-384 or P-521.</exception>
    /// <exception cref="CryptographicException">The private key cannot be exported, or is not valid.</exception>
    /// <exception cref="PlatformNotSupportedException">.NET Framework 4.6.2 cannot export the parameters. Use
    /// <see cref="GenerateECDsa"/> or <see cref="CreateECDsa"/>.</exception>
    public static CertificateKey Create(ECDsa key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return ECDsaCertificateKey.Import(key);
    }

    /// <summary>
    /// Generates an ECDSA key.
    /// </summary>
    /// <param name="curveName">The name or OID of P-256, P-384 or P-521.</param>
    /// <exception cref="ArgumentNullException"><paramref name="curveName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The curve is not supported.</exception>
    public static CertificateKey GenerateECDsa(string curveName)
    {
        if (curveName is null) throw new ArgumentNullException(nameof(curveName));
        return ECDsaCertificateKey.Generate(curveName);
    }

    /// <summary>
    /// Creates an ECDSA key from its private value and computes the public key.
    /// </summary>
    /// <param name="curveName">The name or OID of P-256, P-384 or P-521.</param>
    /// <param name="privateKey">The big-endian private value, padded to the length of the group order. It is copied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="curveName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The curve is not supported, or the private key has the wrong length.</exception>
    /// <exception cref="CryptographicException">The private key is out of range.</exception>
    public static CertificateKey CreateECDsa(string curveName, ReadOnlySpan<byte> privateKey)
    {
        if (curveName is null) throw new ArgumentNullException(nameof(curveName));
        return ECDsaCertificateKey.Import(curveName, privateKey);
    }

    /// <summary>
    /// Creates a key that signs with an ML-DSA key.
    /// </summary>
    /// <param name="key">The key with its private part, which stays the caller's to dispose and must live as long as the result.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key has no private part.</exception>
    public static CertificateKey Create(MLDsa key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return new MLDsaCertificateKey(key);
    }

    /// <summary>
    /// Creates a key that signs with an SLH-DSA key.
    /// </summary>
    /// <param name="key">The key with its private part, which stays the caller's to dispose and must live as long as the result.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key has no private part.</exception>
    public static CertificateKey Create(SlhDsa key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return new SlhDsaCertificateKey(key);
    }

    /// <summary>
    /// Creates a key for an ML-KEM key, which can be in a certificate but cannot sign.
    /// </summary>
    /// <param name="key">The key, which stays the caller's to dispose and must live as long as the result.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    public static CertificateKey Create(MLKem key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        return new KeyEstablishmentCertificateKey(key.ExportSubjectPublicKeyInfo(), key.ExportPkcs8PrivateKey, ownedKey: null);
    }

    /// <summary>
    /// Creates a key for an X25519 key, which can be in a certificate but cannot sign.
    /// </summary>
    /// <param name="key">The key with its private part, which stays the caller's to dispose and must live as long as the result.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key has no private part.</exception>
    public static CertificateKey Create(X25519DiffieHellman key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (!key.HasPrivateKey) throw new ArgumentException("The key has no private part.", nameof(key));
        return new KeyEstablishmentCertificateKey(key.ExportSubjectPublicKeyInfo(), key.ExportPkcs8PrivateKey, ownedKey: null);
    }

    /// <summary>
    /// Creates a key for an X448 key, which can be in a certificate but cannot sign.
    /// </summary>
    /// <param name="key">The key with its private part, which stays the caller's to dispose and must live as long as the result.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key has no private part.</exception>
    public static CertificateKey Create(X448DiffieHellman key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (!key.HasPrivateKey) throw new ArgumentException("The key has no private part.", nameof(key));
        return new KeyEstablishmentCertificateKey(key.ExportSubjectPublicKeyInfo(), key.ExportPkcs8PrivateKey, ownedKey: null);
    }

    /// <summary>
    /// Creates an Ed25519 key from its seed.
    /// </summary>
    /// <param name="seed">The 32-byte private key (RFC 8032), which is copied.</param>
    /// <exception cref="ArgumentException">The seed has the wrong length.</exception>
    public static CertificateKey CreateEd25519(ReadOnlySpan<byte> seed) => EdDsaCertificateKey.FromEd25519Seed(seed);

    /// <summary>
    /// Creates an Ed448 key from its seed.
    /// </summary>
    /// <param name="seed">The 57-byte private key (RFC 8032), which is copied.</param>
    /// <exception cref="ArgumentException">The seed has the wrong length.</exception>
    public static CertificateKey CreateEd448(ReadOnlySpan<byte> seed) => EdDsaCertificateKey.FromEd448Seed(seed);

    /// <summary>
    /// Reads a private key of any supported algorithm from PKCS#8 <c>PrivateKeyInfo</c>.
    /// </summary>
    /// <param name="source">The encoded key.</param>
    /// <exception cref="CryptographicException">The key is malformed, not valid or not supported. RSA keys need at least 2048 bits.</exception>
    public static CertificateKey ImportPkcs8PrivateKey(ReadOnlySpan<byte> source) => CertificateKeyFormat.Read(source);

    /// <summary>
    /// Reads an encrypted private key from PKCS#8 <c>EncryptedPrivateKeyInfo</c>.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="source">The encoded key.</param>
    /// <exception cref="CryptographicException">The password is wrong, or the key is malformed, not valid or not supported.</exception>
    public static CertificateKey ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source)
    {
        byte[] privateKey = EncryptedPkcs8.Read(source, PbePassword.FromChars(password));
        try
        {
            return CertificateKeyFormat.Read(privateKey);
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(privateKey);
        }
    }

    /// <summary>
    /// Reads the private key from a PEM text with one <c>PRIVATE KEY</c> block. Other blocks, such as certificates, are ignored.
    /// </summary>
    /// <param name="source">The PEM text.</param>
    /// <exception cref="ArgumentException">There is no such block, more than one, or it is malformed.</exception>
    /// <exception cref="CryptographicException">The key is malformed, not valid or not supported.</exception>
    public static CertificateKey ImportFromPem(ReadOnlySpan<char> source)
    {
        byte[] privateKey = CertificateKeyFormat.DecodePem(source, PemLabels.Pkcs8PrivateKey);
        try
        {
            return CertificateKeyFormat.Read(privateKey);
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(privateKey);
        }
    }

    /// <summary>
    /// Reads the private key from a PEM text with one <c>ENCRYPTED PRIVATE KEY</c> block. Other blocks are ignored.
    /// </summary>
    /// <param name="source">The PEM text.</param>
    /// <param name="password">The password.</param>
    /// <exception cref="ArgumentException">There is no such block, more than one, or it is malformed.</exception>
    /// <exception cref="CryptographicException">The password is wrong, or the key is malformed, not valid or not supported.</exception>
    public static CertificateKey ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password) =>
        ImportEncryptedPkcs8PrivateKey(password, CertificateKeyFormat.DecodePem(source, PemLabels.EncryptedPkcs8PrivateKey));

    /// <summary>
    /// Creates an RSA or EC key whose private part stays in a device, the operating system or elsewhere.
    /// </summary>
    /// <param name="publicKey">The public key.</param>
    /// <param name="signer">Signs a digest. Every signature is verified, and exceptions are passed on unchanged.</param>
    /// <param name="defaultAlgorithm">The default algorithm, if the signer does not support the one of this library.</param>
    /// <param name="ecdsaFormat">The format in which the signer returns ECDSA signatures.</param>
    /// <exception cref="ArgumentNullException"><paramref name="publicKey"/> or <paramref name="signer"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key does not sign a digest or is not supported for signing, or
    /// <paramref name="defaultAlgorithm"/> does not fit it.</exception>
    public static CertificateKey CreateExternal(
        CertificatePublicKey publicKey,
        CertificateDigestSigner signer,
        CertificateSignatureAlgorithm? defaultAlgorithm = null,
        ECDsaSignatureFormat ecdsaFormat = ECDsaSignatureFormat.Concatenated)
    {
        if (publicKey is null) throw new ArgumentNullException(nameof(publicKey));
        if (signer is null) throw new ArgumentNullException(nameof(signer));
        return new ExternalCertificateKey(publicKey, signer, null, defaultAlgorithm, ecdsaFormat);
    }

    /// <summary>
    /// Creates an RSA or EC key whose private part is in a key service. It can only be used with the asynchronous methods.
    /// </summary>
    /// <param name="publicKey">The public key.</param>
    /// <param name="signer">Signs a digest. Every signature is verified, and exceptions are passed on unchanged.</param>
    /// <param name="defaultAlgorithm">The default algorithm, if the signer does not support the one of this library.</param>
    /// <param name="ecdsaFormat">The format in which the signer returns ECDSA signatures.</param>
    /// <exception cref="ArgumentNullException"><paramref name="publicKey"/> or <paramref name="signer"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The key does not sign a digest or is not supported for signing, or
    /// <paramref name="defaultAlgorithm"/> does not fit it.</exception>
    public static CertificateKey CreateExternal(
        CertificatePublicKey publicKey,
        CertificateDigestSignerAsync signer,
        CertificateSignatureAlgorithm? defaultAlgorithm = null,
        ECDsaSignatureFormat ecdsaFormat = ECDsaSignatureFormat.Concatenated)
    {
        if (publicKey is null) throw new ArgumentNullException(nameof(publicKey));
        if (signer is null) throw new ArgumentNullException(nameof(signer));
        return new ExternalCertificateKey(publicKey, null, signer, defaultAlgorithm, ecdsaFormat);
    }

    /// <summary>
    /// Signs data.
    /// </summary>
    /// <param name="data">The data, which is hashed if the algorithm needs it.</param>
    /// <param name="algorithm">The algorithm, or <c>null</c> for <see cref="DefaultSignatureAlgorithm"/>.</param>
    /// <returns>The signature in the encoding that certificates use.</returns>
    /// <exception cref="ArgumentException"><paramref name="algorithm"/> does not fit the key.</exception>
    /// <exception cref="InvalidOperationException">The key cannot sign, or only asynchronously.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="CryptographicException">Signing failed, or the signature does not match the public key.</exception>
    public byte[] SignData(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm? algorithm = null)
    {
        algorithm = ResolveAlgorithm(algorithm);
        if (RequiresAsync) throw new InvalidOperationException($"The key can only sign with {nameof(SignDataAsync)}.");

        return CheckSignature(data, SignDataCore(data, algorithm), algorithm);
    }

    /// <summary>
    /// Signs data asynchronously. This works for every key that can sign.
    /// </summary>
    /// <param name="data">The data, which must not change before the task completes.</param>
    /// <param name="algorithm">The algorithm, or <c>null</c> for <see cref="DefaultSignatureAlgorithm"/>.</param>
    /// <param name="cancellationToken">The token passed to the signer.</param>
    /// <returns>The signature in the encoding that certificates use.</returns>
    /// <exception cref="ArgumentException"><paramref name="algorithm"/> does not fit the key.</exception>
    /// <exception cref="InvalidOperationException">The key cannot sign.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="CryptographicException">Signing failed, or the signature does not match the public key.</exception>
    public Task<byte[]> SignDataAsync(
        ReadOnlyMemory<byte> data, CertificateSignatureAlgorithm? algorithm = null, CancellationToken cancellationToken = default)
    {
        algorithm = ResolveAlgorithm(algorithm);
        return SignAndCheckAsync(data, algorithm, cancellationToken);
    }

    /// <summary>
    /// Writes the private key as PKCS#8 <c>PrivateKeyInfo</c>.
    /// </summary>
    /// <returns>The encoded key, which the caller must erase.</returns>
    /// <exception cref="CryptographicException">The private key is not available, as for external keys.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public byte[] ExportPkcs8PrivateKey()
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
        return EncodePkcs8();
    }

    /// <summary>
    /// Returns the number of characters that <see cref="TryExportPkcs8PrivateKeyPem"/> writes.
    /// </summary>
    /// <exception cref="CryptographicException">The private key is not available, as for external keys.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public int GetPkcs8PrivateKeyPemSize()
    {
        byte[] privateKey = ExportPkcs8PrivateKey();
        CH.CryptographicOperations.ZeroMemory(privateKey);
        return PemFormat.GetEncodedSize(privateKey.Length, PemLabels.Pkcs8PrivateKey);
    }

    /// <summary>
    /// Writes the private key as PEM into a buffer, which the caller must erase.
    /// </summary>
    /// <param name="destination">The buffer.</param>
    /// <param name="charsWritten">The number of characters written.</param>
    /// <returns><c>false</c> if the buffer is too small.</returns>
    /// <exception cref="CryptographicException">The private key is not available, as for external keys.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public bool TryExportPkcs8PrivateKeyPem(Span<char> destination, out int charsWritten)
    {
        byte[] privateKey = ExportPkcs8PrivateKey();
        try
        {
            return PemFormat.TryEncode(privateKey, PemLabels.Pkcs8PrivateKey, destination, out charsWritten);
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(privateKey);
        }
    }

    /// <summary>
    /// Writes the private key as encrypted PKCS#8 <c>EncryptedPrivateKeyInfo</c>.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="options">The encryption algorithm and the iteration count.</param>
    /// <returns>The encoded key.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The private key is not available, as for external keys.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, CH.PbeOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));

        byte[] privateKey = ExportPkcs8PrivateKey();
        try
        {
            return EncryptedPkcs8.Write(privateKey, PbePassword.FromChars(password), options);
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(privateKey);
        }
    }

    /// <summary>
    /// Writes the private key as encrypted PKCS#8 in PEM.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="options">The encryption algorithm and the iteration count.</param>
    /// <returns>The PEM text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <c>null</c>.</exception>
    /// <exception cref="CryptographicException">The private key is not available, as for external keys.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, CH.PbeOptions options) =>
        PemFormat.EncodePublic(ExportEncryptedPkcs8PrivateKey(password, options), PemLabels.EncryptedPkcs8PrivateKey);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Signs data with an algorithm that has been checked.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="algorithm">The algorithm, which fits the key.</param>
    /// <returns>The signature in the encoding that certificates use, which is a DER SEQUENCE for ECDSA. It is verified afterwards.</returns>
    protected abstract byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm);

    /// <summary>
    /// Signs data asynchronously with an algorithm that has been checked. The base implementation calls <see cref="SignDataCore"/>.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="algorithm">The algorithm, which fits the key.</param>
    /// <param name="cancellationToken">The token of the caller.</param>
    /// <returns>The signature in the encoding that certificates use, which is a DER SEQUENCE for ECDSA. It is verified afterwards.</returns>
    protected virtual Task<byte[]> SignDataCoreAsync(
        ReadOnlyMemory<byte> data, CertificateSignatureAlgorithm algorithm, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(SignDataCore(data.Span, algorithm));
    }

    /// <summary>
    /// Releases what the key holds.
    /// </summary>
    /// <param name="disposing"><c>true</c> if called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
    }

    private protected virtual byte[] EncodePkcs8() => throw new CryptographicException("The private key cannot be exported.");

    private CertificateSignatureAlgorithm ResolveAlgorithm(CertificateSignatureAlgorithm? algorithm)
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);

        algorithm ??= DefaultSignatureAlgorithm;
        if (!CanSign || algorithm is null) throw new InvalidOperationException($"The {PublicKey.Algorithm} key cannot sign.");
        if (!algorithm.CanSignWith(PublicKey, AllowsLegacy))
            throw new ArgumentException($"The algorithm {algorithm} cannot sign with this {PublicKey.Algorithm} key.", nameof(algorithm));

        return algorithm;
    }

    private async Task<byte[]> SignAndCheckAsync(
        ReadOnlyMemory<byte> data, CertificateSignatureAlgorithm algorithm, CancellationToken cancellationToken)
    {
        byte[] signature = await SignDataCoreAsync(data, algorithm, cancellationToken).ConfigureAwait(false);
        return CheckSignature(data.Span, signature, algorithm);
    }

    private byte[] CheckSignature(ReadOnlySpan<byte> data, byte[] signature, CertificateSignatureAlgorithm algorithm)
    {
        if (!ChecksSignatures && (signature is null || !PublicKey.VerifyData(data, signature, algorithm)))
            throw new CryptographicException("The signature does not match the public key.");

        return signature;
    }
}

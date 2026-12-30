// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using System.Security.Cryptography;

/// <summary>
/// A fully managed, cross-platform RSA implementation.
/// </summary>
/// <remarks>
/// <para>
/// This implementation works identically on all .NET platforms without OS-specific dependencies.
/// It has no key generation; the key comes from <see cref="RSAKeyParameters"/>.
/// </para>
/// <para>
/// An imported key belongs to this instance, which erases it when another key is imported and on dispose.
/// </para>
/// </remarks>
internal sealed class RSAKey : IDisposable
{
    private RSAKeyParameters? _key;

    /// <summary>
    /// Gets the key size in bits (the bit length of the modulus).
    /// </summary>
    public int KeySizeBits => _key?.KeySizeBits ?? 0;

    /// <summary>
    /// Gets a value indicating whether this instance contains a private key.
    /// </summary>
    public bool HasPrivateKey => _key?.HasPrivateKey ?? false;

    /// <summary>
    /// Initializes a new <see cref="RSAKey"/> with no key.
    /// </summary>
    public RSAKey()
    {
    }

    /// <summary>
    /// Initializes a new <see cref="RSAKey"/> with the specified key parameters.
    /// </summary>
    /// <param name="key">The RSA key parameters to use.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    public RSAKey(RSAKeyParameters key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));

        _key = key;
    }

    /// <summary>
    /// Imports key parameters, replacing any previously imported key.
    /// </summary>
    /// <param name="key">The RSA key parameters to import, which belong to this instance from then on.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    public void ImportKey(RSAKeyParameters key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));

        if (!ReferenceEquals(key, _key)) _key?.Dispose();
        _key = key;
    }

    /// <summary>
    /// Exports key parameters.
    /// </summary>
    /// <param name="includePrivateParameters">
    /// <c>true</c> to include private key material; <c>false</c> for public key only.
    /// </param>
    /// <returns>A copy of the key, which the caller disposes.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The requested key is not available.</exception>
    public RSAKeyParameters ExportKey(bool includePrivateParameters)
    {
        return includePrivateParameters ? RequirePrivateKey().Copy() : RequireKey().ToPublicKey();
    }

    /// <summary>
    /// Signs a hash using PKCS#1 v1.5 padding.
    /// </summary>
    /// <param name="hash">The hash value to sign.</param>
    /// <param name="hashAlgorithm">The hash algorithm name (e.g., "SHA256").</param>
    /// <returns>The signature as a byte array.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">No private key is available.</exception>
    public byte[] SignPkcs1(ReadOnlySpan<byte> hash, string hashAlgorithm) =>
        RSAPkcs1.Sign(hash, ToHashAlgorithmName(hashAlgorithm), RequirePrivateKey());

    /// <summary>
    /// Verifies a PKCS#1 v1.5 signature against a hash.
    /// </summary>
    /// <param name="hash">The hash value to verify.</param>
    /// <param name="signature">The signature to verify.</param>
    /// <param name="hashAlgorithm">The hash algorithm name (e.g., "SHA256").</param>
    /// <returns><c>true</c> if the signature is valid; otherwise, <c>false</c>.</returns>
    public bool VerifyPkcs1(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature, string hashAlgorithm) =>
        RSAPkcs1.Verify(hash, signature, ToHashAlgorithmName(hashAlgorithm), RequireKey());

    /// <summary>
    /// Signs a hash using PSS padding.
    /// </summary>
    /// <param name="hash">The hash value to sign.</param>
    /// <param name="hashAlgorithm">The hash algorithm name (e.g., "SHA256").</param>
    /// <param name="saltLength">The salt length in bytes. Use -1 for hash length (default).</param>
    /// <returns>The signature as a byte array.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">No private key is available.</exception>
    public byte[] SignPss(ReadOnlySpan<byte> hash, string hashAlgorithm, int saltLength = -1) =>
        RSAPss.Sign(hash, ToHashAlgorithmName(hashAlgorithm), RequirePrivateKey(), saltLength);

    /// <summary>
    /// Verifies a PSS signature against a hash.
    /// </summary>
    /// <param name="hash">The hash value to verify.</param>
    /// <param name="signature">The signature to verify.</param>
    /// <param name="hashAlgorithm">The hash algorithm name (e.g., "SHA256").</param>
    /// <param name="saltLength">The expected salt length in bytes. Use -1 for hash length (default).</param>
    /// <returns><c>true</c> if the signature is valid; otherwise, <c>false</c>.</returns>
    public bool VerifyPss(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature, string hashAlgorithm, int saltLength = -1) =>
        RSAPss.Verify(hash, signature, ToHashAlgorithmName(hashAlgorithm), RequireKey(), saltLength);

    /// <summary>
    /// Encrypts data using PKCS#1 v1.5 padding.
    /// </summary>
    /// <param name="plaintext">The data to encrypt.</param>
    /// <returns>The encrypted ciphertext.</returns>
    public byte[] EncryptPkcs1(ReadOnlySpan<byte> plaintext) =>
        RSAPkcs1.Encrypt(plaintext, RequireKey());

    /// <summary>
    /// Decrypts data using PKCS#1 v1.5 padding.
    /// </summary>
    /// <remarks>
    /// The exception for invalid padding helps an attacker who can submit ciphertexts (Bleichenbacher's attack).
    /// Do not reveal the failure to the sender, and prefer <see cref="DecryptOaep"/>.
    /// </remarks>
    /// <param name="ciphertext">The data to decrypt.</param>
    /// <returns>The decrypted plaintext.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">No private key is available.</exception>
    public byte[] DecryptPkcs1(ReadOnlySpan<byte> ciphertext) =>
        RSAPkcs1.Decrypt(ciphertext, RequirePrivateKey());

    /// <summary>
    /// Encrypts data using OAEP padding.
    /// </summary>
    /// <param name="plaintext">The data to encrypt.</param>
    /// <param name="hashAlgorithm">The hash algorithm name for OAEP (e.g., "SHA256").</param>
    /// <returns>The encrypted ciphertext.</returns>
    public byte[] EncryptOaep(ReadOnlySpan<byte> plaintext, string hashAlgorithm) =>
        RSAOaep.Encrypt(plaintext, RequireKey(), ToHashAlgorithmName(hashAlgorithm));

    /// <summary>
    /// Decrypts data using OAEP padding.
    /// </summary>
    /// <param name="ciphertext">The data to decrypt.</param>
    /// <param name="hashAlgorithm">The hash algorithm name for OAEP (e.g., "SHA256").</param>
    /// <returns>The decrypted plaintext.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">No private key is available.</exception>
    public byte[] DecryptOaep(ReadOnlySpan<byte> ciphertext, string hashAlgorithm) =>
        RSAOaep.Decrypt(ciphertext, RequirePrivateKey(), ToHashAlgorithmName(hashAlgorithm));

    /// <inheritdoc />
    public void Dispose()
    {
        _key?.Dispose();
        _key = null;
    }

    private RSAKeyParameters RequireKey() =>
        _key ?? throw new CryptographicException("No key imported.");

    private RSAKeyParameters RequirePrivateKey()
    {
        if (_key is null) throw new CryptographicException("No key imported.");
        if (!_key.HasPrivateKey) throw new CryptographicException("Private key required.");
        return _key;
    }

    private static HashAlgorithmName ToHashAlgorithmName(string name) => name.ToUpperInvariant() switch {
        "SHA1" => HashAlgorithmName.SHA1,
        "SHA224" => new HashAlgorithmName("SHA224"),
        "SHA256" => HashAlgorithmName.SHA256,
        "SHA384" => HashAlgorithmName.SHA384,
        "SHA512" => HashAlgorithmName.SHA512,
        "SHA3-256" => HashAlgorithmName.SHA3_256,
        "SHA3-384" => HashAlgorithmName.SHA3_384,
        "SHA3-512" => HashAlgorithmName.SHA3_512,
        _ => throw new ArgumentException($"Unsupported hash algorithm: {name}", nameof(name))
    };
}

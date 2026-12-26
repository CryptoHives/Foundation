// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if NET8_0_OR_GREATER

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using System.IO;
using System.Security.Cryptography;
using Bcl = System.Security.Cryptography;

/// <summary>
/// A fully managed RSA implementation that inherits from <see cref="RSA"/>
/// for drop-in compatibility with the .NET BCL cryptography API.
/// </summary>
/// <remarks>
/// <para>
/// Private-key operations use RSA blinding and are written to avoid branches and memory accesses that depend
/// on secrets. The JIT gives no guarantee of constant time.
/// </para>
/// <para>
/// Unlike the default <see cref="RSA.Create()"/> which delegates to the OS
/// (CNG on Windows, OpenSSL on Linux), this implementation is fully managed
/// and works identically across all platforms. Only a new key pair comes from the platform: it is
/// generated on first use, unless a key is imported before.
/// </para>
/// </remarks>
public sealed class RsaManaged : RSA
{
    private RsaKeyParameters? _key;
    private bool _disposed;

    /// <summary>
    /// Initializes a new <see cref="RsaManaged"/> instance with a 2048-bit key.
    /// </summary>
    public RsaManaged() : this(2048)
    {
    }

    /// <summary>
    /// Initializes a new <see cref="RsaManaged"/> instance with the specified key size.
    /// </summary>
    /// <param name="keySizeInBits">The key size in bits (2048, 3072, or 4096).</param>
    /// <exception cref="CryptographicException">The key size is not supported.</exception>
    public RsaManaged(int keySizeInBits)
    {
        LegalKeySizesValue = [new KeySizes(2048, 4096, 1024)];
        KeySize = keySizeInBits;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A different size discards the current key.
    /// </remarks>
    public override int KeySize
    {
        get => base.KeySize;
        set
        {
            if (value == KeySizeValue) return;

            base.KeySize = value;
            _key?.Dispose();
            _key = null;
        }
    }

    /// <inheritdoc />
    public override RSAParameters ExportParameters(bool includePrivateParameters)
    {
        RsaKeyParameters key = GetKey();
        if (includePrivateParameters && !key.HasPrivateKey)
            throw new CryptographicException("The key has no private parameters.");

        var p = new RSAParameters
        {
            Modulus = (byte[])key.Modulus.Clone(),
            Exponent = (byte[])key.PublicExponent.Clone()
        };

        if (includePrivateParameters)
        {
            p.D = (byte[])key.PrivateExponent!.Clone();
            p.P = (byte[])key.P!.Clone();
            p.Q = (byte[])key.Q!.Clone();
            p.DP = (byte[])key.Dp!.Clone();
            p.DQ = (byte[])key.Dq!.Clone();
            p.InverseQ = (byte[])key.QInv!.Clone();
        }

        return p;
    }

    /// <inheritdoc />
    public override void ImportParameters(RSAParameters parameters)
    {
        if (parameters.Modulus is null || parameters.Exponent is null)
            throw new CryptographicException("Invalid RSA parameters.");

        if (_disposed) throw new ObjectDisposedException(nameof(RsaManaged));

        RsaKeyParameters key;
        if (parameters.D is not null)
        {
            key = new RsaKeyParameters(
                Copy(parameters.Modulus),
                Copy(parameters.Exponent),
                Copy(parameters.D),
                Copy(parameters.P ?? throw new CryptographicException("Missing P.")),
                Copy(parameters.Q ?? throw new CryptographicException("Missing Q.")),
                Copy(parameters.DP ?? throw new CryptographicException("Missing DP.")),
                Copy(parameters.DQ ?? throw new CryptographicException("Missing DQ.")),
                Copy(parameters.InverseQ ?? throw new CryptographicException("Missing InverseQ.")));
        }
        else
        {
            key = new RsaKeyParameters(Copy(parameters.Modulus), Copy(parameters.Exponent));
        }

        _key?.Dispose();
        _key = key;

        KeySizeValue = parameters.Modulus.Length * 8;
    }

    /// <inheritdoc />
    public override byte[] SignHash(byte[] hash, Bcl.HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
    {
        if (hash is null) throw new ArgumentNullException(nameof(hash));
        if (padding is null) throw new ArgumentNullException(nameof(padding));

        RsaKeyParameters key = GetKey();
        if (!key.HasPrivateKey)
            throw new CryptographicException("Private key required for signing.");

        if (padding == RSASignaturePadding.Pkcs1)
            return RsaPkcs1.Sign(hash, hashAlgorithm, key);

        if (padding == RSASignaturePadding.Pss)
            return RsaPss.Sign(hash, hashAlgorithm, key);

        throw new CryptographicException($"Unsupported padding mode: {padding}");
    }

    /// <inheritdoc />
    public override bool VerifyHash(byte[] hash, byte[] signature, Bcl.HashAlgorithmName hashAlgorithm, RSASignaturePadding padding)
    {
        if (hash is null) throw new ArgumentNullException(nameof(hash));
        if (signature is null) throw new ArgumentNullException(nameof(signature));
        if (padding is null) throw new ArgumentNullException(nameof(padding));

        RsaKeyParameters key = GetKey();

        if (padding == RSASignaturePadding.Pkcs1)
            return RsaPkcs1.Verify(hash, signature, hashAlgorithm, key);

        if (padding == RSASignaturePadding.Pss)
            return RsaPss.Verify(hash, signature, hashAlgorithm, key);

        throw new CryptographicException($"Unsupported padding mode: {padding}");
    }

    /// <inheritdoc />
    public override byte[] Encrypt(byte[] data, RSAEncryptionPadding padding)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (padding is null) throw new ArgumentNullException(nameof(padding));

        RsaKeyParameters key = GetKey();

        if (padding == RSAEncryptionPadding.Pkcs1)
            return RsaPkcs1.Encrypt(data, key);

        if (padding == RSAEncryptionPadding.OaepSHA1)
            return RsaOaep.Encrypt(data, key, HashAlgorithmName.SHA1);

        if (padding == RSAEncryptionPadding.OaepSHA256)
            return RsaOaep.Encrypt(data, key, HashAlgorithmName.SHA256);

        if (padding == RSAEncryptionPadding.OaepSHA384)
            return RsaOaep.Encrypt(data, key, HashAlgorithmName.SHA384);

        if (padding == RSAEncryptionPadding.OaepSHA512)
            return RsaOaep.Encrypt(data, key, HashAlgorithmName.SHA512);

        throw new CryptographicException($"Unsupported encryption padding: {padding}");
    }

    /// <inheritdoc />
    public override byte[] Decrypt(byte[] data, RSAEncryptionPadding padding)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (padding is null) throw new ArgumentNullException(nameof(padding));

        RsaKeyParameters key = GetKey();
        if (!key.HasPrivateKey)
            throw new CryptographicException("Private key required for decryption.");

        if (padding == RSAEncryptionPadding.Pkcs1)
            return RsaPkcs1.Decrypt(data, key);

        if (padding == RSAEncryptionPadding.OaepSHA1)
            return RsaOaep.Decrypt(data, key, HashAlgorithmName.SHA1);

        if (padding == RSAEncryptionPadding.OaepSHA256)
            return RsaOaep.Decrypt(data, key, HashAlgorithmName.SHA256);

        if (padding == RSAEncryptionPadding.OaepSHA384)
            return RsaOaep.Decrypt(data, key, HashAlgorithmName.SHA384);

        if (padding == RSAEncryptionPadding.OaepSHA512)
            return RsaOaep.Decrypt(data, key, HashAlgorithmName.SHA512);

        throw new CryptographicException($"Unsupported encryption padding: {padding}");
    }

    /// <inheritdoc />
    protected override byte[] HashData(byte[] data, int offset, int count, Bcl.HashAlgorithmName hashAlgorithm) =>
        CryptoHelper.HashData(hashAlgorithm, data.AsSpan(offset, count));

    /// <inheritdoc />
    protected override byte[] HashData(Stream data, Bcl.HashAlgorithmName hashAlgorithm) =>
        CryptoHelper.HashData(hashAlgorithm, data);

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _key?.Dispose();
            _key = null;
            _disposed = true;
        }

        base.Dispose(disposing);
    }

    private RsaKeyParameters GetKey()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RsaManaged));
        if (_key is not null) return _key;

        using RSA generator = RSA.Create(KeySize);
        RSAParameters p = generator.ExportParameters(true);
        _key = new RsaKeyParameters(p.Modulus!, p.Exponent!, p.D!, p.P!, p.Q!, p.DP!, p.DQ!, p.InverseQ!);
        return _key;
    }

    private static byte[] Copy(byte[] value) => (byte[])value.Clone();
}

#endif

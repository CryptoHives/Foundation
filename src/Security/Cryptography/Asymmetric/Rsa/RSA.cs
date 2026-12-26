// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using System.IO;
using Bcl = System.Security.Cryptography;

/// <summary>
/// A fully managed RSA implementation that inherits from <see cref="Bcl.RSA"/>
/// for drop-in compatibility with the .NET BCL cryptography API.
/// </summary>
/// <remarks>
/// <para>
/// Private-key operations use RSA blinding and are written to avoid branches and memory accesses that depend
/// on secrets. The JIT gives no guarantee of constant time.
/// </para>
/// <para>
/// Unlike the default <see cref="Bcl.RSA.Create()"/> which delegates to the OS
/// (CNG on Windows, OpenSSL on Linux), this implementation is fully managed
/// and works identically across all platforms. Only a new key pair comes from the platform: it is
/// generated on first use, unless a key is imported before.
/// </para>
/// </remarks>
public sealed class RSA : Bcl.RSA
{
    private RSAKeyParameters? _key;
    private bool _disposed;

    private RSA(int keySizeInBits)
    {
        LegalKeySizesValue = [new Bcl.KeySizes(1024, 16384, 64)];
        KeySize = keySizeInBits;
    }

    /// <summary>
    /// Creates an <see cref="RSA"/> with a 2048-bit key.
    /// </summary>
    /// <returns>The new instance.</returns>
    public static new RSA Create() => new(2048);

    /// <summary>
    /// Creates an <see cref="RSA"/> with the specified key size.
    /// </summary>
    /// <param name="keySizeInBits">The key size in bits, from 1024 to 16384 in steps of 64.</param>
    /// <returns>The new instance.</returns>
    /// <remarks>
    /// The key is generated on first use, which fails on macOS for more than 8192 bits.
    /// </remarks>
    /// <exception cref="Bcl.CryptographicException">The key size is not supported.</exception>
#if NET462 || NETSTANDARD2_0
    public static RSA Create(int keySizeInBits) => new(keySizeInBits);
#else
    public static new RSA Create(int keySizeInBits) => new(keySizeInBits);
#endif

    /// <summary>
    /// Creates an <see cref="RSA"/> with a copy of the specified key.
    /// </summary>
    /// <param name="parameters">The key.</param>
    /// <returns>The new instance.</returns>
    /// <exception cref="Bcl.CryptographicException">The key is not valid.</exception>
    public static RSA Create(RSAParameters parameters)
    {
        RSA key = Create();
        key.ImportParameters(parameters);
        return key;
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
    public override Bcl.RSAParameters ExportParameters(bool includePrivateParameters)
    {
        RSAKeyParameters key = GetKey();
        if (includePrivateParameters && !key.HasPrivateKey)
            throw new Bcl.CryptographicException("The key has no private parameters.");

        var p = new Bcl.RSAParameters {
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
    public override void ImportParameters(Bcl.RSAParameters parameters)
    {
        if (parameters.Modulus is null || parameters.Exponent is null)
            throw new Bcl.CryptographicException("Invalid RSA parameters.");

        if (_disposed) throw new ObjectDisposedException(nameof(RSA));

        RSAKeyParameters key;
        if (parameters.D is not null)
        {
            key = new RSAKeyParameters(
                Copy(parameters.Modulus),
                Copy(parameters.Exponent),
                Copy(parameters.D),
                Copy(parameters.P ?? throw new Bcl.CryptographicException("Missing P.")),
                Copy(parameters.Q ?? throw new Bcl.CryptographicException("Missing Q.")),
                Copy(parameters.DP ?? throw new Bcl.CryptographicException("Missing DP.")),
                Copy(parameters.DQ ?? throw new Bcl.CryptographicException("Missing DQ.")),
                Copy(parameters.InverseQ ?? throw new Bcl.CryptographicException("Missing InverseQ.")));
        }
        else
        {
            key = new RSAKeyParameters(Copy(parameters.Modulus), Copy(parameters.Exponent));
        }

        _key?.Dispose();
        _key = key;

        KeySizeValue = parameters.Modulus.Length * 8;
    }

    /// <inheritdoc />
    public override byte[] SignHash(byte[] hash, Bcl.HashAlgorithmName hashAlgorithm, Bcl.RSASignaturePadding padding)
    {
        if (hash is null) throw new ArgumentNullException(nameof(hash));
        if (padding is null) throw new ArgumentNullException(nameof(padding));

        RSAKeyParameters key = GetKey();
        if (!key.HasPrivateKey)
            throw new Bcl.CryptographicException("Private key required for signing.");

        if (padding == Bcl.RSASignaturePadding.Pkcs1)
            return RSAPkcs1.Sign(hash, hashAlgorithm, key);

        if (padding == Bcl.RSASignaturePadding.Pss)
            return RSAPss.Sign(hash, hashAlgorithm, key);

        throw new Bcl.CryptographicException($"Unsupported padding mode: {padding}");
    }

    /// <inheritdoc />
    public override bool VerifyHash(byte[] hash, byte[] signature, Bcl.HashAlgorithmName hashAlgorithm, Bcl.RSASignaturePadding padding)
    {
        if (hash is null) throw new ArgumentNullException(nameof(hash));
        if (signature is null) throw new ArgumentNullException(nameof(signature));
        if (padding is null) throw new ArgumentNullException(nameof(padding));

        RSAKeyParameters key = GetKey();

        if (padding == Bcl.RSASignaturePadding.Pkcs1)
            return RSAPkcs1.Verify(hash, signature, hashAlgorithm, key);

        if (padding == Bcl.RSASignaturePadding.Pss)
            return RSAPss.Verify(hash, signature, hashAlgorithm, key);

        throw new Bcl.CryptographicException($"Unsupported padding mode: {padding}");
    }

    /// <inheritdoc />
    public override byte[] Encrypt(byte[] data, Bcl.RSAEncryptionPadding padding)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (padding is null) throw new ArgumentNullException(nameof(padding));

        RSAKeyParameters key = GetKey();

        if (padding == Bcl.RSAEncryptionPadding.Pkcs1)
            return RSAPkcs1.Encrypt(data, key);

        if (padding == Bcl.RSAEncryptionPadding.OaepSHA1)
            return RSAOaep.Encrypt(data, key, HashAlgorithmName.SHA1);

        if (padding == Bcl.RSAEncryptionPadding.OaepSHA256)
            return RSAOaep.Encrypt(data, key, HashAlgorithmName.SHA256);

        if (padding == Bcl.RSAEncryptionPadding.OaepSHA384)
            return RSAOaep.Encrypt(data, key, HashAlgorithmName.SHA384);

        if (padding == Bcl.RSAEncryptionPadding.OaepSHA512)
            return RSAOaep.Encrypt(data, key, HashAlgorithmName.SHA512);

        throw new Bcl.CryptographicException($"Unsupported encryption padding: {padding}");
    }

    /// <inheritdoc />
    public override byte[] Decrypt(byte[] data, Bcl.RSAEncryptionPadding padding)
    {
        if (data is null) throw new ArgumentNullException(nameof(data));
        if (padding is null) throw new ArgumentNullException(nameof(padding));

        RSAKeyParameters key = GetKey();
        if (!key.HasPrivateKey)
            throw new Bcl.CryptographicException("Private key required for decryption.");

        if (padding == Bcl.RSAEncryptionPadding.Pkcs1)
            return RSAPkcs1.Decrypt(data, key);

        if (padding == Bcl.RSAEncryptionPadding.OaepSHA1)
            return RSAOaep.Decrypt(data, key, HashAlgorithmName.SHA1);

        if (padding == Bcl.RSAEncryptionPadding.OaepSHA256)
            return RSAOaep.Decrypt(data, key, HashAlgorithmName.SHA256);

        if (padding == Bcl.RSAEncryptionPadding.OaepSHA384)
            return RSAOaep.Decrypt(data, key, HashAlgorithmName.SHA384);

        if (padding == Bcl.RSAEncryptionPadding.OaepSHA512)
            return RSAOaep.Decrypt(data, key, HashAlgorithmName.SHA512);

        throw new Bcl.CryptographicException($"Unsupported encryption padding: {padding}");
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

    private RSAKeyParameters GetKey()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RSA));
        if (_key is not null) return _key;

        using Bcl.RSA generator = CreateGenerator(KeySize);
        if (generator.KeySize != KeySize) throw new Bcl.CryptographicException("The platform cannot generate a key of this size.");

        Bcl.RSAParameters p = generator.ExportParameters(true);
        _key = new RSAKeyParameters(p.Modulus!, p.Exponent!, p.D!, p.P!, p.Q!, p.DP!, p.DQ!, p.InverseQ!);
        return _key;
    }

    private static Bcl.RSA CreateGenerator(int keySize)
    {
#if NET462
        // The type that RSA.Create returns ignores KeySize.
        return new Bcl.RSACng(keySize);
#elif NETSTANDARD2_0
        var generator = Bcl.RSA.Create();
        generator.KeySize = keySize;
        return generator;
#else
        return Bcl.RSA.Create(keySize);
#endif
    }

    private static byte[] Copy(byte[] value) => (byte[])value.Clone();
}

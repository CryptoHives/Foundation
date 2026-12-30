// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using System;
using System.Security.Cryptography;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;
using RandomNumberGenerator = CryptoHives.Foundation.Security.Cryptography.Rng.RandomNumberGenerator;

/// <summary>
/// Implements PKCS#1 v1.5 signature and encryption padding (RFC 8017 §§8.2, 7.2).
/// </summary>
internal static class RSAPkcs1
{
    // DigestInfo DER prefixes for common hash algorithms (RFC 8017 §9.2 Notes)
    private static ReadOnlySpan<byte> DigestInfoSha1 =>
    [
        0x30, 0x21, 0x30, 0x09, 0x06, 0x05, 0x2B, 0x0E,
        0x03, 0x02, 0x1A, 0x05, 0x00, 0x04, 0x14
    ];

    private static ReadOnlySpan<byte> DigestInfoSha224 =>
    [
        0x30, 0x2D, 0x30, 0x0D, 0x06, 0x09, 0x60, 0x86,
        0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x04, 0x05,
        0x00, 0x04, 0x1C
    ];

    private static ReadOnlySpan<byte> DigestInfoSha256 =>
    [
        0x30, 0x31, 0x30, 0x0D, 0x06, 0x09, 0x60, 0x86,
        0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01, 0x05,
        0x00, 0x04, 0x20
    ];

    private static ReadOnlySpan<byte> DigestInfoSha384 =>
    [
        0x30, 0x41, 0x30, 0x0D, 0x06, 0x09, 0x60, 0x86,
        0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x02, 0x05,
        0x00, 0x04, 0x30
    ];

    private static ReadOnlySpan<byte> DigestInfoSha512 =>
    [
        0x30, 0x51, 0x30, 0x0D, 0x06, 0x09, 0x60, 0x86,
        0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x03, 0x05,
        0x00, 0x04, 0x40
    ];

    private static ReadOnlySpan<byte> DigestInfoSha3_256 =>
    [
        0x30, 0x31, 0x30, 0x0D, 0x06, 0x09, 0x60, 0x86,
        0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x08, 0x05,
        0x00, 0x04, 0x20
    ];

    private static ReadOnlySpan<byte> DigestInfoSha3_384 =>
    [
        0x30, 0x41, 0x30, 0x0D, 0x06, 0x09, 0x60, 0x86,
        0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x09, 0x05,
        0x00, 0x04, 0x30
    ];

    private static ReadOnlySpan<byte> DigestInfoSha3_512 =>
    [
        0x30, 0x51, 0x30, 0x0D, 0x06, 0x09, 0x60, 0x86,
        0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x0A, 0x05,
        0x00, 0x04, 0x40
    ];

    /// <summary>
    /// Signs a hash using PKCS#1 v1.5 signature padding.
    /// </summary>
    /// <param name="hash">The hash value to sign.</param>
    /// <param name="hashAlgorithm">The hash algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="key">The RSA private key.</param>
    /// <returns>The signature as a big-endian byte array.</returns>
    /// <exception cref="CryptographicException">Thrown if the hash has the wrong length or the key is too small for it.</exception>
    public static byte[] Sign(ReadOnlySpan<byte> hash, HashAlgorithmName hashAlgorithm, RSAKeyParameters key)
    {
        int k = key.Modulus.Length;
        byte[] em = EncodePkcs1Signature(hash, hashAlgorithm, k);
        return RSACore.PrivateOp(em, key);
    }

    /// <summary>
    /// Verifies a PKCS#1 v1.5 signature against a hash.
    /// </summary>
    /// <param name="hash">The expected hash value.</param>
    /// <param name="signature">The signature to verify.</param>
    /// <param name="hashAlgorithm">The hash algorithm that produced <paramref name="hash"/>.</param>
    /// <param name="key">The RSA public key.</param>
    /// <returns><c>true</c> if the signature is valid; otherwise, <c>false</c>.</returns>
    /// <exception cref="CryptographicException">Thrown if the hash algorithm is not supported.</exception>
    public static bool Verify(
        ReadOnlySpan<byte> hash,
        ReadOnlySpan<byte> signature,
        HashAlgorithmName hashAlgorithm,
        RSAKeyParameters key)
    {
        if (hash.Length != CryptoHelper.GetHashLength(hashAlgorithm)) return false;

        int k = key.Modulus.Length;
        if (signature.Length != k) return false;

        Span<byte> expected = k <= CryptoHelper.MaxStackBytes ? stackalloc byte[k] : new byte[k];
        Span<byte> actual = k <= CryptoHelper.MaxStackBytes ? stackalloc byte[k] : new byte[k];
        try
        {
            EncodePkcs1Signature(hash, hashAlgorithm, expected);
        }
        catch (CryptographicException)
        {
            return false;
        }

        try
        {
            RSACore.PublicOp(signature, key, actual);
        }
        catch (ArgumentException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    /// <summary>
    /// Encrypts data using PKCS#1 v1.5 encryption padding (Type 2).
    /// </summary>
    /// <param name="plaintext">The data to encrypt (at most k - 11 bytes).</param>
    /// <param name="key">The RSA public key.</param>
    /// <returns>The ciphertext as a big-endian byte array.</returns>
    /// <exception cref="CryptographicException">Thrown if the plaintext is too long.</exception>
    public static byte[] Encrypt(ReadOnlySpan<byte> plaintext, RSAKeyParameters key)
    {
        int k = key.Modulus.Length;
        if (plaintext.Length > k - 11)
            throw new CryptographicException("Message too long for PKCS#1 v1.5 encryption.");

        // EM = 0x00 || 0x02 || PS || 0x00 || M
        byte[] em = new byte[k];
        using var emSecret = new SecretBuffer<byte>(em);
        em[0] = 0x00;
        em[1] = 0x02;

        int psLen = k - plaintext.Length - 3;

        // PS must be random non-zero bytes
        Span<byte> ps = em.AsSpan(2, psLen);
        RandomNumberGenerator.Fill(ps);
        for (int i = 0; i < ps.Length; i++)
        {
            while (ps[i] == 0) RandomNumberGenerator.Fill(ps.Slice(i, 1));
        }

        em[2 + psLen] = 0x00;
        plaintext.CopyTo(em.AsSpan(3 + psLen));

        return RSACore.PublicOp(em, key);
    }

    /// <summary>
    /// Decrypts data using PKCS#1 v1.5 encryption padding (Type 2).
    /// </summary>
    /// <param name="ciphertext">The ciphertext to decrypt.</param>
    /// <param name="key">The RSA private key.</param>
    /// <returns>The decrypted plaintext.</returns>
    /// <exception cref="CryptographicException">Thrown if the padding is invalid.</exception>
    public static byte[] Decrypt(ReadOnlySpan<byte> ciphertext, RSAKeyParameters key)
    {
        int k = key.Modulus.Length;
        if (ciphertext.Length != k || k < 11) throw new CryptographicException("The ciphertext length does not match the key.");

        byte[] em = RSACore.PrivateOp(ciphertext, key);
        using var emSecret = new SecretBuffer<byte>(em);

        // Validate: EM = 0x00 || 0x02 || PS || 0x00 || M
        // No early exit, so that the time does not reveal which check failed (Bleichenbacher's attack)
        int valid = 1;
        valid &= ConstantTimeByteEq(em[0], 0x00);
        valid &= ConstantTimeByteEq(em[1], 0x02);

        for (int i = 2; i < 10; i++)
        {
            valid &= 1 - ConstantTimeByteEq(em[i], 0x00);
        }

        // Find the 0x00 separator after PS (PS must be at least 8 bytes)
        int separatorIdx = 0;
        int foundSep = 0;
        for (int i = 10; i < k; i++)
        {
            int isZero = ConstantTimeByteEq(em[i], 0x00);
            int isFirst = isZero & (1 - foundSep);
            separatorIdx = ConstantTimeSelect(isFirst, i, separatorIdx);
            foundSep |= isFirst;
        }

        valid &= foundSep;

        if (valid == 0)
            throw new CryptographicException("Invalid PKCS#1 v1.5 encryption padding.");

        int msgStart = separatorIdx + 1;
        byte[] result = new byte[k - msgStart];
        Buffer.BlockCopy(em, msgStart, result, 0, result.Length);
        return result;
    }

    /// <summary>
    /// Creates the EMSA-PKCS1-v1_5 encoded message for signature operations.
    /// </summary>
    private static byte[] EncodePkcs1Signature(ReadOnlySpan<byte> hash, HashAlgorithmName hashAlgorithm, int emLen)
    {
        byte[] em = new byte[emLen];
        EncodePkcs1Signature(hash, hashAlgorithm, em);
        return em;
    }

    /// <summary>
    /// Creates the EMSA-PKCS1-v1_5 encoded message for signature operations in a buffer of the encoded length.
    /// </summary>
    private static void EncodePkcs1Signature(ReadOnlySpan<byte> hash, HashAlgorithmName hashAlgorithm, Span<byte> em)
    {
        ReadOnlySpan<byte> digestInfo = GetDigestInfoPrefix(hashAlgorithm);
        if (hash.Length != CryptoHelper.GetHashLength(hashAlgorithm))
            throw new CryptographicException("The hash length does not match the hash algorithm.");

        int tLen = digestInfo.Length + hash.Length;
        int emLen = em.Length;

        if (emLen < tLen + 11)
            throw new CryptographicException("Intended encoded message length too short.");

        // EM = 0x00 || 0x01 || PS || 0x00 || T
        em[0] = 0x00;
        em[1] = 0x01;

        int psLen = emLen - tLen - 3;
        em.Slice(2, psLen).Fill(0xFF);
        em[2 + psLen] = 0x00;

        digestInfo.CopyTo(em.Slice(3 + psLen));
        hash.CopyTo(em.Slice(3 + psLen + digestInfo.Length));
    }

    private static ReadOnlySpan<byte> GetDigestInfoPrefix(HashAlgorithmName hashAlgorithm)
    {
        if (hashAlgorithm == HashAlgorithmName.SHA1) return DigestInfoSha1;
        if (hashAlgorithm == HashAlgorithmName.SHA256) return DigestInfoSha256;
        if (hashAlgorithm == HashAlgorithmName.SHA384) return DigestInfoSha384;
        if (hashAlgorithm == HashAlgorithmName.SHA512) return DigestInfoSha512;
        if (hashAlgorithm == HashAlgorithmName.SHA3_256) return DigestInfoSha3_256;
        if (hashAlgorithm == HashAlgorithmName.SHA3_384) return DigestInfoSha3_384;
        if (hashAlgorithm == HashAlgorithmName.SHA3_512) return DigestInfoSha3_512;
        if (hashAlgorithm.Name == "SHA224") return DigestInfoSha224;
        throw new CryptographicException($"Unsupported hash algorithm: {hashAlgorithm.Name}");
    }

    private static int ConstantTimeByteEq(byte a, byte b)
    {
        uint diff = (uint)(a ^ b);
        return (int)(1 - ((diff | (~diff + 1)) >> 31));
    }

    private static int ConstantTimeSelect(int condition, int a, int b)
    {
        int mask = -condition; // 0 or 0xFFFFFFFF
        return (a & mask) | (b & ~mask);
    }
}

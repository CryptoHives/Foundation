// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;
using RandomNumberGenerator = CryptoHives.Foundation.Security.Cryptography.Rng.RandomNumberGenerator;

/// <summary>
/// Implements RSAES-OAEP encryption and decryption (RFC 8017 §7.1).
/// </summary>
/// <remarks>
/// OAEP (Optimal Asymmetric Encryption Padding) provides IND-CCA2 security
/// and is preferred over PKCS#1 v1.5 for encryption.
/// </remarks>
internal static class RsaOaep
{
    /// <summary>
    /// Encrypts data using RSAES-OAEP.
    /// </summary>
    /// <param name="plaintext">The data to encrypt.</param>
    /// <param name="key">The RSA public key.</param>
    /// <param name="hashAlgorithm">The hash algorithm for OAEP (e.g., SHA-256).</param>
    /// <param name="label">Optional label (default empty).</param>
    /// <returns>The ciphertext.</returns>
    /// <exception cref="CryptographicException">Thrown if the plaintext is too long.</exception>
    public static byte[] Encrypt(
        ReadOnlySpan<byte> plaintext,
        RsaKeyParameters key,
        HashAlgorithmName hashAlgorithm,
        ReadOnlySpan<byte> label = default)
    {
        int k = key.Modulus.Length;
        int hLen = GetHashLength(hashAlgorithm);

        // mLen <= k - 2hLen - 2
        if (plaintext.Length > k - 2 * hLen - 2)
            throw new CryptographicException("Message too long for OAEP encryption.");

        // The encoding can be undone without a key.
        byte[] em = OaepEncode(plaintext, k, hashAlgorithm, label);
        using var emSecret = new SecretBuffer<byte>(em);
        return RsaCore.PublicOp(em, key);
    }

    /// <summary>
    /// Decrypts data using RSAES-OAEP.
    /// </summary>
    /// <param name="ciphertext">The ciphertext to decrypt.</param>
    /// <param name="key">The RSA private key.</param>
    /// <param name="hashAlgorithm">The hash algorithm for OAEP (must match encryption).</param>
    /// <param name="label">Optional label (default empty, must match encryption).</param>
    /// <returns>The decrypted plaintext.</returns>
    /// <exception cref="CryptographicException">Thrown if decryption or padding validation fails.</exception>
    public static byte[] Decrypt(
        ReadOnlySpan<byte> ciphertext,
        RsaKeyParameters key,
        HashAlgorithmName hashAlgorithm,
        ReadOnlySpan<byte> label = default)
    {
        if (ciphertext.Length != key.Modulus.Length) throw new CryptographicException("The ciphertext length does not match the key.");

        byte[] em = RsaCore.PrivateOp(ciphertext, key);
        using var emSecret = new SecretBuffer<byte>(em);
        return OaepDecode(em, hashAlgorithm, label);
    }

    /// <summary>
    /// OAEP encoding (EME-OAEP-Encode, RFC 8017 §7.1.1 Step 2).
    /// </summary>
    private static byte[] OaepEncode(
        ReadOnlySpan<byte> message,
        int k,
        HashAlgorithmName hashAlgorithm,
        ReadOnlySpan<byte> label)
    {
        int hLen = GetHashLength(hashAlgorithm);

        // lHash = Hash(L)
        byte[] lHash = HashData(hashAlgorithm, label);

        // DB = lHash || PS || 0x01 || M
        int dbLen = k - hLen - 1;
        byte[] db = new byte[dbLen];
        using var dbSecret = new SecretBuffer<byte>(db);
        lHash.CopyTo(db.AsSpan());
        // PS is already zeros (from array init)
        int psLen = dbLen - hLen - message.Length - 1;
        db[hLen + psLen] = 0x01;
        message.CopyTo(db.AsSpan(hLen + psLen + 1));

        // Generate random seed
        byte[] seed = new byte[hLen];
        using var seedSecret = new SecretBuffer<byte>(seed);
        RandomNumberGenerator.Fill(seed);

        // dbMask = MGF1(seed, dbLen)
        byte[] dbMask = Mgf1(seed, dbLen, hashAlgorithm);
        using var dbMaskSecret = new SecretBuffer<byte>(dbMask);

        // EM = 0x00 || maskedSeed || maskedDB
        byte[] em = new byte[k];
        Span<byte> maskedSeed = em.AsSpan(1, hLen);
        Span<byte> maskedDb = em.AsSpan(1 + hLen);

        // maskedDB = DB ⊕ dbMask
        Xor(db, dbMask, maskedDb);

        // seedMask = MGF1(maskedDB, hLen)
        byte[] seedMask = Mgf1(maskedDb, hLen, hashAlgorithm);
        using var seedMaskSecret = new SecretBuffer<byte>(seedMask);

        // maskedSeed = seed ⊕ seedMask
        Xor(seed, seedMask, maskedSeed);

        return em;
    }

    /// <summary>
    /// OAEP decoding (EME-OAEP-Decode, RFC 8017 §7.1.2 Step 3).
    /// </summary>
    private static byte[] OaepDecode(
        byte[] em,
        HashAlgorithmName hashAlgorithm,
        ReadOnlySpan<byte> label)
    {
        int k = em.Length;
        int hLen = GetHashLength(hashAlgorithm);

        if (k < 2 * hLen + 2)
            throw new CryptographicException("Decryption error.");

        // Collects the results of all checks without an early exit
        int valid = 1;

        // Y || maskedSeed || maskedDB
        valid &= ConstantTimeByteEq(em[0], 0x00);
        ReadOnlySpan<byte> maskedSeed = em.AsSpan(1, hLen);
        ReadOnlySpan<byte> maskedDb = em.AsSpan(1 + hLen);

        // seedMask = MGF1(maskedDB, hLen)
        byte[] seedMask = Mgf1(maskedDb, hLen, hashAlgorithm);
        using var seedMaskSecret = new SecretBuffer<byte>(seedMask);

        // seed = maskedSeed ⊕ seedMask
        byte[] seed = new byte[hLen];
        using var seedSecret = new SecretBuffer<byte>(seed);
        Xor(maskedSeed, seedMask, seed);

        // dbMask = MGF1(seed, k - hLen - 1)
        int dbLen = k - hLen - 1;
        byte[] dbMask = Mgf1(seed, dbLen, hashAlgorithm);
        using var dbMaskSecret = new SecretBuffer<byte>(dbMask);

        // DB = maskedDB ⊕ dbMask
        byte[] db = new byte[dbLen];
        using var dbSecret = new SecretBuffer<byte>(db);
        Xor(maskedDb, dbMask, db);

        // DB = lHash' || PS || 0x01 || M
        byte[] lHash = HashData(hashAlgorithm, label);

        // Verify lHash' == lHash
        valid &= CryptographicOperations.FixedTimeEquals(db.AsSpan(0, hLen), lHash) ? 1 : 0;

        // Find 0x01 separator, reading every byte
        int separatorIdx = 0;
        int foundSep = 0;
        for (int i = hLen; i < dbLen; i++)
        {
            int isOne = ConstantTimeByteEq(db[i], 0x01);
            int isZero = ConstantTimeByteEq(db[i], 0x00);
            int isFirst = isOne & (1 - foundSep);
            separatorIdx = ConstantTimeSelect(isFirst, i, separatorIdx);
            foundSep |= isFirst;

            // Any non-zero, non-0x01 byte before separator is invalid
            valid &= isZero | isOne | foundSep;
        }

        valid &= foundSep;

        if (valid == 0)
            throw new CryptographicException("Decryption error.");

        int msgStart = separatorIdx + 1;
        byte[] result = new byte[dbLen - msgStart];
        Buffer.BlockCopy(db, msgStart, result, 0, result.Length);
        return result;
    }

    /// <summary>
    /// MGF1 mask generation function (RFC 8017 §B.2.1).
    /// </summary>
    internal static byte[] Mgf1(ReadOnlySpan<byte> seed, int maskLen, HashAlgorithmName hashAlgorithm)
    {
        byte[] mask = new byte[maskLen];
        Mgf1(seed, hashAlgorithm, mask);
        return mask;
    }

    /// <summary>
    /// MGF1 mask generation function (RFC 8017 §B.2.1) into a buffer.
    /// </summary>
    /// <param name="seed">The seed, which can be secret.</param>
    /// <param name="hashAlgorithm">The hash algorithm.</param>
    /// <param name="mask">Receives the mask; its length is the mask length.</param>
    internal static void Mgf1(ReadOnlySpan<byte> seed, HashAlgorithmName hashAlgorithm, Span<byte> mask)
    {
        int bufferLength = seed.Length + 4;
        Span<byte> buffer = bufferLength <= CryptoHelper.MaxStackBytes ? stackalloc byte[bufferLength] : new byte[bufferLength];
        Span<byte> hash = stackalloc byte[CryptoHelper.MaxHashBytes];
        seed.CopyTo(buffer);

        try
        {
            int offset = 0;
            for (uint counter = 0; offset < mask.Length; counter++)
            {
                BinaryPrimitives.WriteUInt32BigEndian(buffer.Slice(seed.Length), counter);
                int hLen = CryptoHelper.HashData(hashAlgorithm, buffer, hash);

                int copyLen = Math.Min(hLen, mask.Length - offset);
                hash.Slice(0, copyLen).CopyTo(mask.Slice(offset));
                offset += copyLen;
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    private static int GetHashLength(HashAlgorithmName hashAlgorithm) =>
        CryptoHelper.GetHashLength(hashAlgorithm);

    private static byte[] HashData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> data) =>
        CryptoHelper.HashData(hashAlgorithm, data);

    private static void Xor(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, Span<byte> result)
    {
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = (byte)(a[i] ^ b[i]);
        }
    }

    private static int ConstantTimeByteEq(byte a, byte b)
    {
        uint diff = (uint)(a ^ b);
        return (int)(1 - ((diff | (~diff + 1)) >> 31));
    }

    private static int ConstantTimeSelect(int condition, int a, int b)
    {
        int mask = -condition;
        return (a & mask) | (b & ~mask);
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

using CH = CryptoHives.Foundation.Security.Cryptography;

/// <summary>
/// Internal cryptographic helper for the asymmetric module.
/// Provides managed hash/HMAC creation and constant-time comparison
/// without depending on OS cryptographic APIs.
/// </summary>
internal static class CryptoHelper
{
    /// <summary>
    /// Gets the output size in bytes for a named hash algorithm.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm identifier.</param>
    /// <returns>The hash output size in bytes.</returns>
    /// <exception cref="CryptographicException">The hash algorithm is not supported.</exception>
    internal static int GetHashLength(HashAlgorithmName hashAlgorithm)
    {
        if (hashAlgorithm == HashAlgorithmName.SHA1) return 20;
        if (hashAlgorithm == HashAlgorithmName.SHA256) return 32;
        if (hashAlgorithm == HashAlgorithmName.SHA384) return 48;
        if (hashAlgorithm == HashAlgorithmName.SHA512) return 64;
        throw new CryptographicException($"Unsupported hash algorithm: {hashAlgorithm.Name}");
    }

    /// <summary>
    /// Computes a hash of the given data using the named algorithm.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm identifier.</param>
    /// <param name="data">The data to hash.</param>
    /// <returns>The hash value.</returns>
    internal static byte[] HashData(HashAlgorithmName hashAlgorithm, ReadOnlySpan<byte> data)
    {
        using var hasher = CreateHash(hashAlgorithm);
        byte[] result = new byte[hasher.HashSize / 8];
        hasher.TryComputeHash(data, result, out _);
        return result;
    }

    /// <summary>
    /// Computes a hash of the rest of a stream using the named algorithm.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm identifier.</param>
    /// <param name="data">The stream to hash.</param>
    /// <returns>The hash value.</returns>
    internal static byte[] HashData(HashAlgorithmName hashAlgorithm, Stream data)
    {
        using var hasher = CreateHash(hashAlgorithm);
        byte[] buffer = new byte[4096];
        int read;
        while ((read = data.Read(buffer, 0, buffer.Length)) > 0)
        {
            hasher.AppendData(buffer.AsSpan(0, read));
        }

        byte[] result = new byte[hasher.HashSize / 8];
        hasher.TryGetHashAndReset(result, out _);
        return result;
    }

    /// <summary>
    /// Computes HMAC using the named hash algorithm.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm identifier.</param>
    /// <param name="key">The HMAC key.</param>
    /// <param name="data">The data to authenticate.</param>
    /// <returns>The MAC tag.</returns>
    internal static byte[] HmacCompute(HashAlgorithmName hashAlgorithm, byte[] key, ReadOnlySpan<byte> data)
    {
        using var hmac = CreateHmac(hashAlgorithm, key);
        return hmac.ComputeHash(data);
    }

    /// <summary>
    /// Computes HMAC using the named hash algorithm into an existing buffer.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm identifier.</param>
    /// <param name="key">The HMAC key.</param>
    /// <param name="data">The data to authenticate.</param>
    /// <param name="destination">Receives the MAC tag. May overlap <paramref name="key"/> or <paramref name="data"/>.</param>
    internal static void HmacCompute(HashAlgorithmName hashAlgorithm, byte[] key, ReadOnlySpan<byte> data, Span<byte> destination)
    {
        using var hmac = CreateHmac(hashAlgorithm, key);
        hmac.Update(data);
        hmac.Finalize(destination);
    }

    /// <summary>
    /// Constant-time byte span comparison.
    /// </summary>
    /// <param name="left">The first span to compare.</param>
    /// <param name="right">The second span to compare.</param>
    /// <returns><c>true</c> if the spans are equal; otherwise, <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    internal static bool FixedTimeEquals(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        if (left.Length != right.Length) return false;
        int result = 0;
        for (int i = 0; i < left.Length; i++)
            result |= left[i] ^ right[i];
        return result == 0;
    }

#pragma warning disable CS0618 // SHA-1 and MD5 obsolete warning - intentionally supported for legacy compatibility
    private static CH.Hash.HashAlgorithm CreateHash(HashAlgorithmName hashAlgorithm)
    {
        if (hashAlgorithm == HashAlgorithmName.SHA1) return CH.Hash.SHA1.Create();
        if (hashAlgorithm == HashAlgorithmName.SHA256) return CH.Hash.SHA256.Create();
        if (hashAlgorithm == HashAlgorithmName.SHA384) return CH.Hash.SHA384.Create();
        if (hashAlgorithm == HashAlgorithmName.SHA512) return CH.Hash.SHA512.Create();
        if (hashAlgorithm == HashAlgorithmName.MD5) return CH.Hash.MD5.Create();
        if (hashAlgorithm.Name == "SHA3-256") return CH.Hash.SHA3_256.Create();
        if (hashAlgorithm.Name == "SHA3-384") return CH.Hash.SHA3_384.Create();
        if (hashAlgorithm.Name == "SHA3-512") return CH.Hash.SHA3_512.Create();
        throw new CryptographicException($"Unsupported hash algorithm: {hashAlgorithm.Name}");
    }

    private static CH.Mac.HmacCore CreateHmac(HashAlgorithmName hashAlgorithm, byte[] key)
    {
        if (hashAlgorithm == HashAlgorithmName.SHA256) return new CH.Mac.HmacSha256(key);
        if (hashAlgorithm == HashAlgorithmName.SHA384) return new CH.Mac.HmacSha384(key);
        if (hashAlgorithm == HashAlgorithmName.SHA512) return new CH.Mac.HmacSha512(key);
        if (hashAlgorithm == HashAlgorithmName.SHA1) return new CH.Mac.HmacSha1(key);
        if (hashAlgorithm == HashAlgorithmName.MD5) return new CH.Mac.HmacMd5(key);
        throw new CryptographicException($"Unsupported HMAC hash: {hashAlgorithm.Name}");
    }
#pragma warning restore CS0618
}

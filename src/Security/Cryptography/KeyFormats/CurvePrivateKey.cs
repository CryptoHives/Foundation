// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.KeyFormats;

using System;
using OS = System.Security.Cryptography;

/// <summary>
/// Reads and writes <c>CurvePrivateKey</c> (RFC 8410 section 7), an octet string within the one of PKCS#8.
/// </summary>
internal static class CurvePrivateKey
{
    private const byte OctetStringTag = 0x04;
    private const int HeaderSize = 2;

    /// <summary>
    /// Encodes a private key.
    /// </summary>
    /// <param name="privateKey">The private key, shorter than 128 bytes.</param>
    /// <returns>The DER encoding, which must be erased after use.</returns>
    public static byte[] Write(ReadOnlySpan<byte> privateKey)
    {
        byte[] encoded = new byte[HeaderSize + privateKey.Length];
        encoded[0] = OctetStringTag;
        encoded[1] = (byte)privateKey.Length;
        privateKey.CopyTo(encoded.AsSpan(HeaderSize));
        return encoded;
    }

    /// <summary>
    /// Decodes a private key.
    /// </summary>
    /// <param name="source">The DER encoding.</param>
    /// <param name="size">The size of the private key, less than 128 bytes.</param>
    /// <returns>The part of <paramref name="source"/> with the private key.</returns>
    /// <exception cref="OS.CryptographicException">The encoding is malformed, or the key has the wrong size.</exception>
    public static ReadOnlySpan<byte> Read(ReadOnlySpan<byte> source, int size)
    {
        if (source.Length != HeaderSize + size || source[0] != OctetStringTag || source[1] != size)
            throw new OS.CryptographicException("The private key is malformed or has the wrong size.");

        return source[HeaderSize..];
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.KeyFormats;

using CryptoHives.Foundation.Security.Cryptography.Asn1;
using System;
using System.Formats.Asn1;
using OS = System.Security.Cryptography;

/// <summary>
/// Reads and writes <c>CurvePrivateKey</c> (RFC 8410 section 7), an octet string within the one of PKCS#8.
/// </summary>
internal static class CurvePrivateKey
{
    private const byte OctetStringTag = 0x04;
    private const int HeaderSize = 2;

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

    /// <summary>
    /// Encodes a private key as PKCS#8 <c>PrivateKeyInfo</c>, with the key in an OCTET STRING inside the
    /// <c>privateKey</c> OCTET STRING (RFC 8410 section 7).
    /// </summary>
    /// <param name="algorithmOid">The algorithm OID.</param>
    /// <param name="privateKey">The private key.</param>
    /// <returns>The DER encoding, which the caller must erase.</returns>
    public static byte[] WritePkcs8(string algorithmOid, ReadOnlySpan<byte> privateKey)
    {
        using var pooled = PooledAsnWriter.Get();
        WritePkcs8(pooled.Writer, algorithmOid, privateKey);
        return pooled.Writer.Encode();
    }

    /// <summary>
    /// Encodes a private key as PKCS#8 <c>PrivateKeyInfo</c> into a buffer, which the caller must erase.
    /// </summary>
    /// <param name="algorithmOid">The algorithm OID.</param>
    /// <param name="privateKey">The private key.</param>
    /// <param name="destination">The buffer.</param>
    /// <param name="bytesWritten">The number of bytes written.</param>
    /// <returns><see langword="false"/> if the buffer is too small; nothing is written then.</returns>
    public static bool TryWritePkcs8(string algorithmOid, ReadOnlySpan<byte> privateKey, Span<byte> destination, out int bytesWritten)
    {
        using var pooled = PooledAsnWriter.Get();
        WritePkcs8(pooled.Writer, algorithmOid, privateKey);
        return pooled.Writer.TryEncode(destination, out bytesWritten);
    }

    /// <summary>
    /// Returns the length of the PKCS#8 encoding of a private key, which depends only on its size.
    /// </summary>
    /// <param name="algorithmOid">The algorithm OID.</param>
    /// <param name="size">The size of the private key in bytes.</param>
    /// <returns>The length in bytes.</returns>
    public static int GetPkcs8Length(string algorithmOid, int size)
    {
        using var pooled = PooledAsnWriter.Get();
        WritePkcs8(pooled.Writer, algorithmOid, new byte[size]);
        return pooled.Writer.GetEncodedLength();
    }

    private static void WritePkcs8(AsnWriter writer, string algorithmOid, ReadOnlySpan<byte> privateKey)
    {
        using (writer.PushSequence())
        {
            Pkcs8.WriteHeader(writer, algorithmOid, default);
            using (writer.PushOctetString())
            {
                writer.WriteOctetString(privateKey);
            }
        }
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.KeyFormats;

using CryptoHives.Foundation.Security.Cryptography.Asn1;
using System;
using System.Formats.Asn1;
using OS = System.Security.Cryptography;

/// <summary>
/// Reads and writes PKCS#8 <c>PrivateKeyInfo</c> / <c>OneAsymmetricKey</c> (RFC 5958 §2).
/// </summary>
/// <remarks>
/// <code>
/// OneAsymmetricKey ::= SEQUENCE {
///     version                 INTEGER,
///     privateKeyAlgorithm     AlgorithmIdentifier,
///     privateKey              OCTET STRING,
///     attributes          [0] IMPLICIT Attributes OPTIONAL,
///     publicKey           [1] IMPLICIT BIT STRING OPTIONAL }
/// </code>
/// Version 0 is written, matching what .NET 10 emits for all three PQC families: none of them puts
/// the public key in the optional <c>[1]</c> field, because every one of these private key formats
/// already contains or can recompute it.
/// </remarks>
internal static class Pkcs8
{
    /// <summary>
    /// Encodes a private key blob as a <c>PrivateKeyInfo</c>.
    /// </summary>
    /// <param name="algorithmOid">The algorithm OID.</param>
    /// <param name="privateKey">
    /// The contents of the <c>privateKey</c> OCTET STRING. For ML-KEM and ML-DSA this is itself a
    /// DER-encoded CHOICE (see <see cref="PqcPrivateKeyChoice"/>); for SLH-DSA it is the raw key.
    /// </param>
    /// <param name="parameters">The algorithm parameters as one DER-encoded value, or empty to omit them.</param>
    /// <returns>The DER encoding. Should be erased after use.</returns>
    public static byte[] Write(
        string algorithmOid, ReadOnlySpan<byte> privateKey, ReadOnlySpan<byte> parameters = default)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;

        using (writer.PushSequence())
        {
            WriteHeader(writer, algorithmOid, parameters);
            writer.WriteOctetString(privateKey);
        }

        return writer.Encode();
    }

    /// <summary>
    /// Writes the version and algorithm, which come before the octet string with the private key.
    /// </summary>
    /// <param name="writer">The writer, in the sequence of the <c>PrivateKeyInfo</c>.</param>
    /// <param name="algorithmOid">The algorithm OID.</param>
    /// <param name="parameters">The DER-encoded parameters, or empty to omit them.</param>
    public static void WriteHeader(AsnWriter writer, string algorithmOid, ReadOnlySpan<byte> parameters)
    {
        writer.WriteInteger(0);
        AlgorithmIdentifier.Write(writer, algorithmOid, parameters);
    }

    /// <summary>
    /// Decodes a <c>PrivateKeyInfo</c> of an algorithm without parameters.
    /// </summary>
    /// <param name="source">The DER encoding.</param>
    /// <param name="algorithmOid">Receives the algorithm OID.</param>
    /// <returns>The contents of the <c>privateKey</c> OCTET STRING, as a slice of <paramref name="source"/>.</returns>
    /// <exception cref="OS.CryptographicException">The structure is malformed, carries unexpected
    /// algorithm parameters, or is followed by trailing data.</exception>
    public static ReadOnlySpan<byte> Read(ReadOnlySpan<byte> source, out string algorithmOid)
        => Read(source, allowParameters: false, out algorithmOid, out _);

    /// <summary>
    /// Decodes a <c>PrivateKeyInfo</c>.
    /// </summary>
    /// <param name="source">The DER encoding.</param>
    /// <param name="algorithmOid">Receives the algorithm OID.</param>
    /// <param name="parameters">Receives the algorithm parameters as one DER-encoded value, or empty if they are
    /// absent.</param>
    /// <returns>The contents of the <c>privateKey</c> OCTET STRING, as a slice of <paramref name="source"/>.</returns>
    /// <exception cref="OS.CryptographicException">The structure is malformed, or is followed by trailing
    /// data.</exception>
    public static ReadOnlySpan<byte> Read(ReadOnlySpan<byte> source, out string algorithmOid, out byte[] parameters)
        => Read(source, allowParameters: true, out algorithmOid, out parameters);

    private static ReadOnlySpan<byte> Read(
        ReadOnlySpan<byte> source, bool allowParameters, out string algorithmOid, out byte[] parameters)
    {
        const AsnEncodingRules Der = AsnEncodingRules.DER;

        try
        {
            AsnDecoder.ReadSequence(source, Der, out int offset, out int length, out int consumed);
            DerGuard.NoTrailingData(source.Slice(consumed));
            ReadOnlySpan<byte> info = source.Slice(offset, length);

            if (!AsnDecoder.TryReadInt32(info, Der, out int version, out consumed) || version > 1)
            {
                throw new OS.CryptographicException(
                    "Unsupported PKCS#8 PrivateKeyInfo version.");
            }

            info = info.Slice(consumed);

            // The AlgorithmIdentifier holds no secret, so it is read from a copy.
            AsnDecoder.ReadEncodedValue(info, Der, out _, out _, out consumed);
            var algorithm = new AsnReader(info.Slice(0, consumed).ToArray(), Der);
            algorithmOid = AlgorithmIdentifier.Read(algorithm, allowParameters, out parameters);
            DerGuard.NoTrailingData(algorithm);
            info = info.Slice(consumed);

            if (!AsnDecoder.TryReadPrimitiveOctetString(info, Der, out ReadOnlySpan<byte> privateKey, out consumed))
            {
                throw new OS.CryptographicException("The PKCS#8 PrivateKeyInfo structure is malformed.");
            }

            info = info.Slice(consumed);

            // attributes [0] and publicKey [1] are optional and we do not use either. Skip them
            // rather than reject: a structure carrying them is still well formed, and the in-box
            // readers accept it.
            while (!info.IsEmpty)
            {
                AsnDecoder.ReadEncodedValue(info, Der, out _, out _, out consumed);
                info = info.Slice(consumed);
            }

            return privateKey;
        }
        catch (AsnContentException e)
        {
            throw new OS.CryptographicException("The PKCS#8 PrivateKeyInfo structure is malformed.", e);
        }
    }
}

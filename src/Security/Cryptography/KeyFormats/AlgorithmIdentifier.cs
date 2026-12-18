// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.KeyFormats;

using System;
using System.Formats.Asn1;
using OS = System.Security.Cryptography;

/// <summary>
/// Reads and writes the <c>AlgorithmIdentifier</c> of a key (RFC 5280 §4.1.1.2).
/// </summary>
internal static class AlgorithmIdentifier
{
    /// <summary>
    /// Writes an <c>AlgorithmIdentifier</c>.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="algorithmOid">The algorithm OID.</param>
    /// <param name="parameters">The parameters as one DER-encoded value, or empty to omit them.</param>
    /// <exception cref="ArgumentException"><paramref name="parameters"/> is not a single encoded value.</exception>
    public static void Write(AsnWriter writer, string algorithmOid, ReadOnlySpan<byte> parameters)
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(algorithmOid);
            if (!parameters.IsEmpty) writer.WriteEncodedValue(parameters);
        }
    }

    /// <summary>
    /// Reads an <c>AlgorithmIdentifier</c>.
    /// </summary>
    /// <param name="reader">The reader positioned at the structure.</param>
    /// <param name="allowParameters">Whether parameters are accepted.</param>
    /// <param name="parameters">Receives the parameters as one DER-encoded value, or empty if they are absent.</param>
    /// <returns>The algorithm OID.</returns>
    /// <exception cref="AsnContentException">The structure is malformed.</exception>
    /// <exception cref="OS.CryptographicException">The structure has parameters that are not allowed, or
    /// trailing data.</exception>
    public static string Read(AsnReader reader, bool allowParameters, out byte[] parameters)
    {
        AsnReader algorithm = reader.ReadSequence();
        string algorithmOid = algorithm.ReadObjectIdentifier();

        if (!allowParameters) DerGuard.NoAlgorithmParameters(algorithm);

        parameters = algorithm.HasData ? algorithm.ReadEncodedValue().ToArray() : [];
        DerGuard.NoTrailingData(algorithm);
        return algorithmOid;
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates;

using CryptoHives.Foundation.Security.Cryptography.Dsa;
using CryptoHives.Foundation.Security.Cryptography.Kem;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;

/// <summary>
/// Finds the parameter set for the DER content bytes of an OID in <see cref="PqcKeyOids"/>.
/// </summary>
internal static class PqcOids
{
    private static readonly MLKemAlgorithm[] _mlKem = [MLKemAlgorithm.MLKem512, MLKemAlgorithm.MLKem768, MLKemAlgorithm.MLKem1024];

    private static readonly MLDsaAlgorithm[] _mlDsa = [MLDsaAlgorithm.MLDsa44, MLDsaAlgorithm.MLDsa65, MLDsaAlgorithm.MLDsa87];

    private static readonly SlhDsaAlgorithm[] _slhDsa =
    [
        SlhDsaAlgorithm.SlhDsaSha2_128s, SlhDsaAlgorithm.SlhDsaSha2_128f,
        SlhDsaAlgorithm.SlhDsaSha2_192s, SlhDsaAlgorithm.SlhDsaSha2_192f,
        SlhDsaAlgorithm.SlhDsaSha2_256s, SlhDsaAlgorithm.SlhDsaSha2_256f,
        SlhDsaAlgorithm.SlhDsaShake128s, SlhDsaAlgorithm.SlhDsaShake128f,
        SlhDsaAlgorithm.SlhDsaShake192s, SlhDsaAlgorithm.SlhDsaShake192f,
        SlhDsaAlgorithm.SlhDsaShake256s, SlhDsaAlgorithm.SlhDsaShake256f
    ];

    /// <summary>2.16.840.1.101.3.4.3</summary>
    private static ReadOnlySpan<byte> SignatureArc => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x03];

    /// <summary>2.16.840.1.101.3.4.4</summary>
    private static ReadOnlySpan<byte> KemArc => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x04];

    /// <summary>Returns the ML-KEM parameter set, or <c>null</c>.</summary>
    /// <param name="oid">The DER content bytes.</param>
    public static MLKemAlgorithm? GetMLKem(ReadOnlySpan<byte> oid) => Find(oid, KemArc, 1, _mlKem);

    /// <summary>Returns the ML-DSA parameter set, or <c>null</c>.</summary>
    /// <param name="oid">The DER content bytes.</param>
    public static MLDsaAlgorithm? GetMLDsa(ReadOnlySpan<byte> oid) => Find(oid, SignatureArc, 17, _mlDsa);

    /// <summary>Returns the SLH-DSA parameter set, or <c>null</c>.</summary>
    /// <param name="oid">The DER content bytes.</param>
    public static SlhDsaAlgorithm? GetSlhDsa(ReadOnlySpan<byte> oid) => Find(oid, SignatureArc, 20, _slhDsa);

    private static T? Find<T>(ReadOnlySpan<byte> oid, ReadOnlySpan<byte> arc, int first, T[] algorithms) where T : class
    {
        if (oid.Length != arc.Length + 1 || !oid.StartsWith(arc)) return null;

        int index = oid[arc.Length] - first;
        return index >= 0 && index < algorithms.Length ? algorithms[index] : null;
    }
}

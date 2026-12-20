// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Hash;

using CryptoHives.Foundation.Security.Cryptography.Hash;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OS = System.Security.Cryptography;

/// <summary>
/// SHA-1, SHA-2, SHA-3, SHAKE and HMAC with the vectors of the NIST CAVP.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class HashCavpTests
{
    private static readonly string[] _families =
    [
        "SHA-1", "SHA-224", "SHA-256", "SHA-384", "SHA-512", "SHA-512/224", "SHA-512/256",
        "SHA3-224", "SHA3-256", "SHA3-384", "SHA3-512", "SHAKE128", "SHAKE256",
    ];

    private static IEnumerable<HashAlgorithmRegistry.HashImplementation> Implementations() =>
        _families.SelectMany(HashAlgorithmRegistry.ByFamily).Where(i => i.IsSupported);

    [Test]
    public async Task Message(
        [ValueSource(nameof(Implementations))] HashAlgorithmRegistry.HashImplementation implementation,
        [Values("ShortMsg", "LongMsg")] string kind)
    {
        string family = implementation.AlgorithmFamily;
        (CavpArchive archive, string prefix) = family switch {
            _ when family.StartsWith("SHAKE", StringComparison.Ordinal) => (CavpArchive.Shake, family),
            _ when family.StartsWith("SHA3", StringComparison.Ordinal) => (CavpArchive.Sha3, family.Replace('-', '_')),
            _ => (CavpArchive.Sha, family.Replace("-", "").Replace('/', '_')),
        };

        using OS.HashAlgorithm algorithm = implementation.Create();
        foreach (CavpVector vector in await archive.Read(prefix + kind).ConfigureAwait(false))
        {
            byte[] expected = vector.Bytes(vector.Has("MD") ? "MD" : "Output");

            byte[] hash = algorithm.ComputeHash(vector.Bytes("Msg", vector.Number("Len") / 8));

            // The SHAKE files ask for less output than the implementations give by default.
            Assert.That(hash.AsSpan(0, expected.Length).ToArray(), Is.EqualTo(expected), $"{vector.Text("Len")} bits");
        }
    }

    [TestCase(128)]
    [TestCase(256)]
    public async Task ShakeVariableOutput(int strength)
    {
        foreach (CavpVector vector in await CavpArchive.Shake.Read($"SHAKE{strength}VariableOut").ConfigureAwait(false))
        {
            int length = vector.Number("Outputlen") / 8;
            using HashAlgorithm shake = strength == 128 ? Shake128.Create(length) : Shake256.Create(length);

            Assert.That(shake.ComputeHash(vector.Bytes("Msg")), Is.EqualTo(vector.Bytes("Output")));
        }
    }

    [TestCase(20)]
    [TestCase(32)]
    [TestCase(48)]
    [TestCase(64)]
    public async Task Hmac(int hashLength)
    {
        IReadOnlyList<CavpVector> vectors = await CavpArchive.Hmac.Read("HMAC").ConfigureAwait(false);
        foreach (CavpVector vector in vectors.Where(v => v.Number("L") == hashLength))
        {
            byte[] key = vector.Bytes("Key");
            using IMac hmac = hashLength switch {
                20 => HmacSha1.Create(key),
                32 => HmacSha256.Create(key),
                48 => HmacSha384.Create(key),
                _ => HmacSha512.Create(key),
            };
            byte[] mac = new byte[hashLength];

            hmac.Update(vector.Bytes("Msg"));
            hmac.Finalize(mac);

            Assert.That(mac.AsSpan(0, vector.Number("Tlen")).ToArray(), Is.EqualTo(vector.Bytes("Mac")));
        }
    }
}

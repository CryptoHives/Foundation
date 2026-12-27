// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Hash.Blake;

using CryptoHives.Foundation.Security.Cryptography.Hash;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using CH = CryptoHives.Foundation.Security.Cryptography;

/// <summary>
/// Tests for BLAKE3 derive-key mode (<see cref="Blake3Mode.DeriveKey"/>).
/// </summary>
/// <remarks>
/// <para>
/// Vectors are the <c>derive_key</c> column of the upstream BLAKE3 project's
/// <c>test_vectors/test_vectors.json</c>, under that file's own context string
/// (<see cref="OfficialContext"/>). Input is the same deterministic pattern the rest of the
/// BLAKE3 suite uses: byte <c>i</c> is <c>i mod 251</c>.
/// </para>
/// <para>
/// Derive-key is the one BLAKE3 mode with two passes -- the context string is hashed under
/// <c>DERIVE_KEY_CONTEXT</c> to produce a 32-byte key, which then seeds a
/// <c>DERIVE_KEY_MATERIAL</c> pass over the key material. The realistic failure mode is a SIMD
/// kernel carrying the wrong flag word into one of those passes, which is what the tier
/// cross-checks below are for.
/// </para>
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class Blake3DeriveKeyTests
{
    /// <summary>
    /// The context string used by the upstream test vector file.
    /// </summary>
    private const string OfficialContext = "BLAKE3 2019-12-27 16:29:52 test vectors context";

    /// <summary>
    /// Generates the standard BLAKE3 test input pattern: byte <c>i</c> is <c>i mod 251</c>.
    /// </summary>
    /// <param name="length">The input length.</param>
    /// <returns>The generated input.</returns>
    private static byte[] GenerateTestInput(int length)
    {
        byte[] input = new byte[length];
        for (int i = 0; i < length; i++)
        {
            input[i] = (byte)(i % 251);
        }

        return input;
    }

    /// <summary>
    /// The derived keys of the official vector file.
    /// </summary>
    /// <param name="outputBytes">The output size to request; the file has 131 bytes.</param>
    [Test]
    public async Task OfficialVectors([Values(32, 64, 131)] int outputBytes)
    {
        (_, string context, List<(int Length, byte[] Output)> cases) = await BlakeVectorFile.Blake3("derive_key").ConfigureAwait(false);
        using var blake3 = Blake3.CreateDeriveKey(context, outputBytes);
        foreach ((int length, byte[] output) in cases)
        {
            Assert.That(
                blake3.ComputeHash(GenerateTestInput(length)), Is.EqualTo(output.AsSpan(0, outputBytes).ToArray()), $"{length} bytes");
        }
    }

    /// <summary>
    /// Verifies that the UTF-8 span overload agrees with the string overload.
    /// </summary>
    [Test]
    public void Utf8ContextMatchesStringContext()
    {
        byte[] keyMaterial = GenerateTestInput(128);

        using var fromString = Blake3.CreateDeriveKey(OfficialContext);
        using var fromUtf8 = Blake3.CreateDeriveKey(Encoding.UTF8.GetBytes(OfficialContext));

        Assert.That(fromUtf8.ComputeHash(keyMaterial), Is.EqualTo(fromString.ComputeHash(keyMaterial)));
    }

    /// <summary>
    /// Verifies that a non-ASCII context is encoded as UTF-8 rather than truncated.
    /// </summary>
    [Test]
    public void NonAsciiContextIsUtf8Encoded()
    {
        const string context = "CryptoHives \u2603 derive-key test";
        byte[] keyMaterial = GenerateTestInput(64);

        using var fromString = Blake3.CreateDeriveKey(context);
        using var fromUtf8 = Blake3.CreateDeriveKey(Encoding.UTF8.GetBytes(context));

        Assert.That(fromUtf8.ComputeHash(keyMaterial), Is.EqualTo(fromString.ComputeHash(keyMaterial)));
    }

    /// <summary>
    /// Verifies that the context string is genuine domain separation: the same key material
    /// under two different contexts must not collide.
    /// </summary>
    [Test]
    public void DifferentContextsDeriveDifferentKeys()
    {
        byte[] keyMaterial = GenerateTestInput(64);

        using var first = Blake3.CreateDeriveKey("CryptoHives 2026-01-01 context one");
        using var second = Blake3.CreateDeriveKey("CryptoHives 2026-01-01 context two");

        Assert.That(second.ComputeHash(keyMaterial), Is.Not.EqualTo(first.ComputeHash(keyMaterial)));
    }

    /// <summary>
    /// Verifies that derive-key output differs from plain and keyed hashing of the same input,
    /// i.e. that the domain-separation flags actually reach the compression function.
    /// </summary>
    [Test]
    public void DeriveKeyDiffersFromHashAndKeyedHash()
    {
        byte[] keyMaterial = GenerateTestInput(64);
        byte[] key = new byte[Blake3.KeySizeBytes];

        using var plain = Blake3.Create();
        using var keyed = Blake3.CreateKeyed(key);
        using var derive = Blake3.CreateDeriveKey(OfficialContext);

        byte[] derived = derive.ComputeHash(keyMaterial);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(derived, Is.Not.EqualTo(plain.ComputeHash(keyMaterial)));
            Assert.That(derived, Is.Not.EqualTo(keyed.ComputeHash(keyMaterial)));
        }
    }

    /// <summary>
    /// Verifies the mode and algorithm name a derive-key instance reports.
    /// </summary>
    [Test]
    public void ModeAndAlgorithmNameAreReported()
    {
        using var blake3 = Blake3.CreateDeriveKey(OfficialContext);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(blake3.Mode, Is.EqualTo(Blake3Mode.DeriveKey));
            Assert.That(blake3.AlgorithmName, Is.EqualTo("BLAKE3-DeriveKey"));
        }
    }

    /// <summary>
    /// Verifies that a derive-key instance survives reuse. The context key lives in the same
    /// state slot as a caller-supplied key, so an Initialize() that treated derive-key as
    /// unkeyed would overwrite it with the IV and silently change every subsequent result.
    /// </summary>
    [Test]
    public void ReusingInstanceReproducesTheSameDerivedKey()
    {
        byte[] keyMaterial = GenerateTestInput(128);

        using var blake3 = Blake3.CreateDeriveKey(OfficialContext);
        byte[] first = blake3.ComputeHash(keyMaterial);
        byte[] second = blake3.ComputeHash(keyMaterial);

        using var fresh = Blake3.CreateDeriveKey(OfficialContext);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(second, Is.EqualTo(first));
            Assert.That(first, Is.EqualTo(fresh.ComputeHash(keyMaterial)));
        }
    }

    /// <summary>
    /// Verifies that a derive-key instance refuses to be pooled, the same way a keyed instance
    /// does -- its state carries derived key material.
    /// </summary>
    [Test]
    public void TryResetRefusesDeriveKeyInstance()
    {
        using var blake3 = Blake3.CreateDeriveKey(OfficialContext);

        Assert.That(blake3.TryReset(), Is.False);
    }

    /// <summary>
    /// Verifies that streaming the key material in pieces matches hashing it in one call.
    /// </summary>
    [Test]
    public void StreamingMatchesOneShot()
    {
        byte[] keyMaterial = GenerateTestInput(8193);

        using var oneShot = Blake3.CreateDeriveKey(OfficialContext);
        byte[] expected = oneShot.ComputeHash(keyMaterial);

        using var streaming = Blake3.CreateDeriveKey(OfficialContext);
        streaming.Absorb(keyMaterial.AsSpan(0, 1000));
        streaming.Absorb(keyMaterial.AsSpan(1000, 7000));
        streaming.Absorb(keyMaterial.AsSpan(8000));

        byte[] actual = new byte[expected.Length];
        streaming.Squeeze(actual);

        Assert.That(actual, Is.EqualTo(expected));
    }

    /// <summary>
    /// Verifies that an empty or null context is rejected.
    /// </summary>
    [Test]
    public void InvalidContextThrows()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => Blake3.CreateDeriveKey((string)null!));
            Assert.Throws<ArgumentException>(() => Blake3.CreateDeriveKey(string.Empty));
            Assert.Throws<ArgumentException>(() => Blake3.CreateDeriveKey(ReadOnlySpan<byte>.Empty));
        }
    }

    /// <summary>
    /// Verifies that an invalid output size is rejected.
    /// </summary>
    [Test]
    public void InvalidOutputSizeThrows()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Blake3.CreateDeriveKey(OfficialContext, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Blake3.CreateDeriveKey(OfficialContext, -1));
        }
    }

    /// <summary>
    /// Cross-validates the AVX2 derive-key path against the scalar one. Both derive-key passes
    /// run through the same SIMD kernels as plain hashing, so a kernel that dropped or
    /// mistyped the flag word would diverge here while plain hashing stayed correct.
    /// </summary>
    /// <param name="inputLength">The key-material length.</param>
    [TestCase(0)]
    [TestCase(1024)]
    [TestCase(2048)]
    [TestCase(8192)]
    [TestCase(8193)]
    [TestCase(10240)]
    [TestCase(16384)]
    [TestCase(31744)]
    public void Avx2MatchesScalar(int inputLength)
    {
        if ((Blake3.SimdSupport & CH.SimdSupport.Avx2) == 0)
        {
            Assert.Ignore("AVX2 is not supported on this platform.");
        }

        AssertTierMatchesScalar(CH.SimdSupport.Avx2, inputLength);
    }

    /// <summary>
    /// Cross-validates the AVX-512 derive-key path against the scalar one.
    /// </summary>
    /// <param name="inputLength">The key-material length.</param>
    [TestCase(0)]
    [TestCase(1024)]
    [TestCase(2048)]
    [TestCase(8192)]
    [TestCase(8193)]
    [TestCase(10240)]
    [TestCase(16384)]
    [TestCase(31744)]
    public void Avx512MatchesScalar(int inputLength)
    {
        if ((Blake3.SimdSupport & CH.SimdSupport.Avx512F) == 0)
        {
            Assert.Ignore("AVX-512 is not supported on this platform.");
        }

        AssertTierMatchesScalar(CH.SimdSupport.Avx512F | CH.SimdSupport.Avx2, inputLength);
    }

    /// <summary>
    /// Cross-validates the NEON derive-key path against the scalar one.
    /// </summary>
    /// <param name="inputLength">The key-material length.</param>
    [TestCase(0)]
    [TestCase(1024)]
    [TestCase(2048)]
    [TestCase(8192)]
    [TestCase(8193)]
    [TestCase(10240)]
    [TestCase(16384)]
    [TestCase(31744)]
    public void NeonMatchesScalar(int inputLength)
    {
        if ((Blake3.SimdSupport & CH.SimdSupport.Neon) == 0)
        {
            Assert.Ignore("NEON is not supported on this platform.");
        }

        AssertTierMatchesScalar(CH.SimdSupport.Neon, inputLength);
    }

    /// <summary>
    /// Asserts that one SIMD tier derives the same key as the scalar path.
    /// </summary>
    /// <param name="simdSupport">The tier to compare against scalar.</param>
    /// <param name="inputLength">The key-material length.</param>
    private static void AssertTierMatchesScalar(CH.SimdSupport simdSupport, int inputLength)
    {
        byte[] keyMaterial = GenerateTestInput(inputLength);
        byte[] contextUtf8 = Encoding.UTF8.GetBytes(OfficialContext);

        using var scalar = Blake3.CreateDeriveKey(CH.SimdSupport.None, contextUtf8, 32);
        using var tier = Blake3.CreateDeriveKey(simdSupport, contextUtf8, 32);

        Assert.That(tier.ComputeHash(keyMaterial), Is.EqualTo(scalar.ComputeHash(keyMaterial)));
    }
}

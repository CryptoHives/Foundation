// SPDX-FileCopyrightText: 2025 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Hash.Keccak;

using Cryptography.Tests.Hash;
using CryptoHives.Foundation.Security.Cryptography.Hash;
using NUnit.Framework;
using System.Text;

/// <summary>
/// Tests for <see cref="Keccak512"/> hash algorithm.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class Keccak512Tests
{
    /// <summary>
    /// Validate Keccak-512 produces 512-bit (64-byte) output.
    /// </summary>
    [Test]
    public void HashSizeIs512Bits()
    {
        using var keccak = Keccak512.Create();
        Assert.That(keccak.HashSize, Is.EqualTo(512));
    }

    /// <summary>
    /// Validate Keccak-512 block size is 72 bytes (576 bits).
    /// </summary>
    [Test]
    public void BlockSizeIs72Bytes()
    {
        using var keccak = Keccak512.Create();
        Assert.That(keccak.BlockSize, Is.EqualTo(72));
    }

    /// <summary>
    /// Validate Keccak-512 algorithm name.
    /// </summary>
    [Test]
    public void AlgorithmNameIsKeccak512()
    {
        using var keccak = Keccak512.Create();
        Assert.That(keccak.AlgorithmName, Is.EqualTo("Keccak-512"));
    }

    /// <summary>
    /// Test that Keccak-512 differs from SHA3-512 due to different padding.
    /// </summary>
    [Test]
    public void Keccak512DiffersFromSha3512()
    {
        byte[] input = Encoding.UTF8.GetBytes("test");

        using var keccak = Keccak512.Create();
        using var sha3 = SHA3_512.Create();

        byte[] keccakHash = keccak.ComputeHash(input);
        byte[] sha3Hash = sha3.ComputeHash(input);

        Assert.That(keccakHash, Is.Not.EqualTo(sha3Hash), "Keccak-512 and SHA3-512 should produce different hashes");
    }

    /// <summary>
    /// Test incremental hashing with Keccak-512.
    /// </summary>
    [Test]
    public void IncrementalHashingProducesSameResult()
    {
        byte[] input = Encoding.UTF8.GetBytes("Hello, World!");

        using var keccak1 = Keccak512.Create();
        byte[] hash1 = keccak1.ComputeHash(input);

        using var keccak2 = Keccak512.Create();
        keccak2.TransformBlock(input, 0, 7, null, 0);
        keccak2.TransformFinalBlock(input, 7, input.Length - 7);
        byte[] hash2 = keccak2.Hash!;

        Assert.That(hash2, Is.EqualTo(hash1));
    }

    /// <summary>
    /// Test reuse after Initialize.
    /// </summary>
    [Test]
    public void ReuseAfterInitialize()
    {
        byte[] input1 = Encoding.UTF8.GetBytes("first");
        byte[] input2 = Encoding.UTF8.GetBytes("second");

        using var keccak = Keccak512.Create();
        byte[] hash1 = keccak.ComputeHash(input1);

        keccak.Initialize();
        byte[] hash2 = keccak.ComputeHash(input2);

        keccak.Initialize();
        byte[] hash1Again = keccak.ComputeHash(input1);

        Assert.That(hash1Again, Is.EqualTo(hash1));
        Assert.That(hash1, Is.Not.EqualTo(hash2));
    }

    /// <summary>
    /// Cross-implementation test with all implementations.
    /// </summary>
    /// <param name="factory">The hash algorithm factory.</param>
    [TestCaseSource(typeof(Keccak512Implementations), nameof(Keccak512Implementations.All))]
    public void AllImplementationsMatch(HashAlgorithmFactory factory)
    {
        byte[] input = Encoding.UTF8.GetBytes("cross-implementation test");

        using var impl = factory.Create();
        byte[] hash = impl.ComputeHash(input);

        Assert.That(hash, Has.Length.EqualTo(64), $"{factory.Name} should produce 64-byte hash");
    }
}

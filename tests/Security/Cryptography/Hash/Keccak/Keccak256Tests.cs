// SPDX-FileCopyrightText: 2025 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Hash.Keccak;

using Cryptography.Tests.Hash;
using CryptoHives.Foundation.Security.Cryptography.Hash;
using NUnit.Framework;
using System.Text;

/// <summary>
/// Tests for <see cref="Keccak256"/> hash algorithm.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class Keccak256Tests
{
    /// <summary>
    /// Validate Keccak-256 produces 256-bit (32-byte) output.
    /// </summary>
    [Test]
    public void HashSizeIs256Bits()
    {
        using var keccak = Keccak256.Create();
        Assert.That(keccak.HashSize, Is.EqualTo(256));
    }

    /// <summary>
    /// Validate Keccak-256 block size is 136 bytes (1088 bits).
    /// </summary>
    [Test]
    public void BlockSizeIs136Bytes()
    {
        using var keccak = Keccak256.Create();
        Assert.That(keccak.BlockSize, Is.EqualTo(136));
    }

    /// <summary>
    /// Validate Keccak-256 algorithm name.
    /// </summary>
    [Test]
    public void AlgorithmNameIsKeccak256()
    {
        using var keccak = Keccak256.Create();
        Assert.That(keccak.AlgorithmName, Is.EqualTo("Keccak-256"));
    }

    /// <summary>
    /// Test that Keccak-256 differs from SHA3-256 due to different padding.
    /// </summary>
    [Test]
    public void Keccak256DiffersFromSha3256()
    {
        byte[] input = Encoding.UTF8.GetBytes("test");

        using var keccak = Keccak256.Create();
        using var sha3 = SHA3_256.Create();

        byte[] keccakHash = keccak.ComputeHash(input);
        byte[] sha3Hash = sha3.ComputeHash(input);

        Assert.That(keccakHash, Is.Not.EqualTo(sha3Hash), "Keccak-256 and SHA3-256 should produce different hashes");
    }

    /// <summary>
    /// Test incremental hashing with Keccak-256.
    /// </summary>
    [Test]
    public void IncrementalHashingProducesSameResult()
    {
        byte[] input = Encoding.UTF8.GetBytes("Hello, World!");

        using var keccak1 = Keccak256.Create();
        byte[] hash1 = keccak1.ComputeHash(input);

        using var keccak2 = Keccak256.Create();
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

        using var keccak = Keccak256.Create();
        byte[] hash1 = keccak.ComputeHash(input1);

        keccak.Initialize();
        byte[] hash2 = keccak.ComputeHash(input2);

        keccak.Initialize();
        byte[] hash1Again = keccak.ComputeHash(input1);

        Assert.That(hash1Again, Is.EqualTo(hash1));
        Assert.That(hash1, Is.Not.EqualTo(hash2));
    }

}




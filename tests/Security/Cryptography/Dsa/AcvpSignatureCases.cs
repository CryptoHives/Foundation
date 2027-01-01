// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Dsa;

using System.Text.Json;

/// <summary>
/// An ACVP signature generation case of ML-DSA or SLH-DSA.
/// </summary>
internal sealed class AcvpSigGenCase(int tcId, bool deterministic, string hashAlg, string sk, string message, string mu, string context, string randomness, string signature)
{
    /// <summary>The ACVP test case id.</summary>
    public int TcId { get; } = tcId;

    /// <summary>Whether the signature is deterministic; otherwise <see cref="Randomness"/> is injected.</summary>
    public bool Deterministic { get; } = deterministic;

    /// <summary>The pre-hash function, or <c>none</c> for a pure signature.</summary>
    public string HashAlg { get; } = hashAlg;

    /// <summary>The private key.</summary>
    public string Sk { get; } = sk;

    /// <summary>The message.</summary>
    public string Message { get; } = message;

    /// <summary>The value μ of ML-DSA, in the groups that have it instead of a message.</summary>
    public string Mu { get; } = mu;

    /// <summary>The context.</summary>
    public string Context { get; } = context;

    /// <summary>The randomness of a hedged signature.</summary>
    public string Randomness { get; } = randomness;

    /// <summary>The expected signature.</summary>
    public string Signature { get; } = signature;

    /// <summary>
    /// Reads a case.
    /// </summary>
    /// <param name="group">The test group.</param>
    /// <param name="test">The test.</param>
    /// <param name="randomness">The name of the randomness: <c>rnd</c> for ML-DSA, <c>additionalRandomness</c> for SLH-DSA.</param>
    /// <returns>The case.</returns>
    public static AcvpSigGenCase Read(JsonElement group, JsonElement test, string randomness) => new(
        test.GetProperty("tcId").GetInt32(),
        group.GetProperty("deterministic").GetBoolean(),
        AcvpFile.Text(test, "hashAlg"),
        AcvpFile.Text(test, "sk"),
        AcvpFile.Text(test, "message"),
        AcvpFile.Text(test, "mu"),
        AcvpFile.Text(test, "context"),
        AcvpFile.Text(test, randomness),
        AcvpFile.Text(test, "signature"));
}

/// <summary>
/// An ACVP signature verification case of ML-DSA or SLH-DSA.
/// </summary>
internal sealed class AcvpSigVerCase(int tcId, string hashAlg, string reason, bool passed, string pk, string message, string mu, string context, string signature)
{
    /// <summary>The ACVP test case id.</summary>
    public int TcId { get; } = tcId;

    /// <summary>The pre-hash function, or <c>none</c> for a pure signature.</summary>
    public string HashAlg { get; } = hashAlg;

    /// <summary>What the case tests.</summary>
    public string Reason { get; } = reason;

    /// <summary>Whether the signature is valid.</summary>
    public bool Passed { get; } = passed;

    /// <summary>The public key.</summary>
    public string Pk { get; } = pk;

    /// <summary>The message.</summary>
    public string Message { get; } = message;

    /// <summary>The value μ of ML-DSA, in the groups that have it instead of a message.</summary>
    public string Mu { get; } = mu;

    /// <summary>The context.</summary>
    public string Context { get; } = context;

    /// <summary>The signature.</summary>
    public string Signature { get; } = signature;

    /// <summary>
    /// Reads a case.
    /// </summary>
    /// <param name="test">The test.</param>
    /// <returns>The case.</returns>
    public static AcvpSigVerCase Read(JsonElement test) => new(
        test.GetProperty("tcId").GetInt32(),
        AcvpFile.Text(test, "hashAlg"),
        AcvpFile.Text(test, "reason"),
        test.GetProperty("testPassed").GetBoolean(),
        AcvpFile.Text(test, "pk"),
        AcvpFile.Text(test, "message"),
        AcvpFile.Text(test, "mu"),
        AcvpFile.Text(test, "context"),
        AcvpFile.Text(test, "signature"));
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using CryptoHives.Foundation.Security.Cryptography.Hash;
using System;

/// <summary>
/// Implements the signatures of RFC 8032: Ed25519 (section 5.1) and Ed448 (section 5.2), both without pre-hash.
/// </summary>
internal static class EdDsaCore
{
    /// <summary>
    /// The size of the longest context in bytes.
    /// </summary>
    public const int MaxContextSize = 255;

    private const int MaxEncodedSize = 57;

    /// <summary>
    /// Computes the public key of a private key.
    /// </summary>
    /// <param name="curve">The curve.</param>
    /// <param name="privateKey">The private key.</param>
    /// <param name="publicKey">Receives the public key.</param>
    public static void DerivePublicKey(EdwardsCurve curve, ReadOnlySpan<byte> privateKey, Span<byte> publicKey)
    {
        using var secretBytes = new SecretBuffer<byte>(stackalloc byte[2 * MaxEncodedSize]);
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[curve.ScalarLimbs]);
        Span<ulong> scalar = secrets.Take(curve.ScalarLimbs);

        ExpandPrivateKey(curve, privateKey, secretBytes.Take(2 * curve.EncodedSize), scalar);
        curve.MultiplyBase(scalar, publicKey);
    }

    /// <summary>
    /// Signs a message.
    /// </summary>
    /// <param name="curve">The curve.</param>
    /// <param name="privateKey">The private key.</param>
    /// <param name="publicKey">The public key of <paramref name="privateKey"/>. Any other value reveals the private key.</param>
    /// <param name="context">The context, which must be empty for Ed25519.</param>
    /// <param name="message">The message.</param>
    /// <param name="signature">Receives the signature. May overlap <paramref name="message"/>.</param>
    public static void Sign(
        EdwardsCurve curve, ReadOnlySpan<byte> privateKey, ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> context,
        ReadOnlySpan<byte> message, Span<byte> signature)
    {
        int size = curve.EncodedSize;
        int limbs = curve.ScalarLimbs;
        using var secretBytes = new SecretBuffer<byte>(stackalloc byte[4 * MaxEncodedSize]);
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[2 * limbs]);

        Span<byte> expanded = secretBytes.Take(2 * size);
        Span<ulong> s = secrets.Take(limbs);
        ExpandPrivateKey(curve, privateKey, expanded, s);

        Span<byte> nonceHash = secretBytes.Take(2 * size);
        Span<ulong> r = secrets.Take(limbs);
        ComputeHash(curve, context, expanded[size..], default, message, nonceHash);
        curve.ReduceScalar(nonceHash, r);

        // Writing R to the destination before the second hash could change an overlapping message. The signature would
        // then use the nonce with another k, which reveals the private key.
        Span<byte> result = stackalloc byte[2 * size];
        curve.MultiplyBase(r, result[..size]);

        Span<ulong> k = stackalloc ulong[limbs];
        ComputeChallenge(curve, context, result[..size], publicKey, message, k);
        curve.MultiplyAddScalar(r, k, s, result[size..]);
        result.CopyTo(signature);
    }

    /// <summary>
    /// Verifies a signature.
    /// </summary>
    /// <param name="curve">The curve.</param>
    /// <param name="publicKey">The public key.</param>
    /// <param name="context">The context, which must be empty for Ed25519.</param>
    /// <param name="message">The message.</param>
    /// <param name="signature">The signature, which can have any length.</param>
    /// <returns><see langword="true"/> if the signature is valid.</returns>
    /// <remarks>
    /// Checks S·B = R + k·A without the cofactor, which RFC 8032 permits.
    /// </remarks>
    public static bool Verify(
        EdwardsCurve curve, ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> context, ReadOnlySpan<byte> message,
        ReadOnlySpan<byte> signature)
    {
        int size = curve.EncodedSize;
        if (signature.Length != 2 * size) return false;

        Span<ulong> s = stackalloc ulong[curve.ScalarLimbs];
        Span<ulong> point = stackalloc ulong[curve.PointLimbs];
        if (!curve.TryDecodeScalar(signature[size..], s) || !curve.TryDecode(publicKey, point)) return false;

        Span<ulong> k = stackalloc ulong[curve.ScalarLimbs];
        ComputeChallenge(curve, context, signature[..size], publicKey, message, k);

        // The encoding of the result is canonical, so an R with another encoding does not match.
        Span<byte> expected = stackalloc byte[size];
        curve.MultiplyBaseAndSubtractPublic(s, k, point, expected);
        return expected.SequenceEqual(signature[..size]);
    }

    private static void ComputeChallenge(
        EdwardsCurve curve, ReadOnlySpan<byte> context, ReadOnlySpan<byte> r, ReadOnlySpan<byte> publicKey,
        ReadOnlySpan<byte> message, Span<ulong> k)
    {
        Span<byte> hash = stackalloc byte[2 * curve.EncodedSize];
        ComputeHash(curve, context, r, publicKey, message, hash);
        curve.ReduceScalar(hash, k);
    }

    private static void ExpandPrivateKey(
        EdwardsCurve curve, ReadOnlySpan<byte> privateKey, Span<byte> expanded, Span<ulong> scalar)
    {
        using (HashAlgorithm algorithm = CreateHash(curve))
        {
            algorithm.AppendData(privateKey);
            algorithm.TryGetHashAndReset(expanded, out _);
        }

        // The first half becomes the scalar, and the second half is the prefix of the nonce hash.
        if (curve == EdwardsCurve.Ed25519)
        {
            expanded[0] &= 0xF8;
            expanded[31] &= 0x7F;
            expanded[31] |= 0x40;
        }
        else
        {
            expanded[0] &= 0xFC;
            expanded[55] |= 0x80;
        }

        // For Ed448 this leaves out the last byte, which is always zero.
        BigUInt.FromLittleEndianBytes(expanded[..(curve.ScalarLimbs * sizeof(ulong))], scalar);
    }

    private static void ComputeHash(
        EdwardsCurve curve, ReadOnlySpan<byte> context, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second,
        ReadOnlySpan<byte> message, Span<byte> hash)
    {
        using HashAlgorithm algorithm = CreateHash(curve);
        if (curve == EdwardsCurve.Ed448)
        {
            algorithm.AppendData("SigEd448"u8);
            algorithm.AppendData([0, (byte)context.Length]);
            algorithm.AppendData(context);
        }

        algorithm.AppendData(first);
        algorithm.AppendData(second);
        algorithm.AppendData(message);
        algorithm.TryGetHashAndReset(hash, out _);
    }

    private static HashAlgorithm CreateHash(EdwardsCurve curve) =>
        curve == EdwardsCurve.Ed25519 ? SHA512.Create() : Shake256.Create(2 * curve.EncodedSize);
}

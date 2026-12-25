// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.Rsa;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using System;
using System.Collections.Concurrent;
using RsaKeyParameters = CryptoHives.Foundation.Security.Cryptography.Asymmetric.RsaKeyParameters;

/// <summary>
/// RSA keys that are generated once for each size and shared by the tests.
/// </summary>
internal static class RsaTestKey
{
    private static readonly ConcurrentDictionary<int, Lazy<AsymmetricCipherKeyPair>> _pairs = new();

    /// <summary>Gets the key pair as BouncyCastle parameters.</summary>
    /// <param name="bits">The size of the modulus.</param>
    public static AsymmetricCipherKeyPair Pair(int bits) => _pairs.GetOrAdd(bits, size => new(() => {
        var generator = new RsaKeyPairGenerator();
        generator.Init(new RsaKeyGenerationParameters(BigInteger.ValueOf(65537), new SecureRandom(), size, 100));
        return generator.GenerateKeyPair();
    })).Value;

    /// <summary>Creates a new copy of the private key.</summary>
    /// <param name="bits">The size of the modulus.</param>
    public static RsaKeyParameters Create(int bits = 2048) => Create(Values(bits));

    /// <summary>Creates a private key from n, e, d, p, q, dp, dq and qInv.</summary>
    /// <param name="values">The values, big-endian.</param>
    public static RsaKeyParameters Create(byte[][] values) =>
        new(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7]);

    /// <summary>Gets new copies of n, e, d, p, q, dp, dq and qInv.</summary>
    /// <param name="bits">The size of the modulus.</param>
    public static byte[][] Values(int bits = 2048)
    {
        var key = (RsaPrivateCrtKeyParameters)Pair(bits).Private;
        return Array.ConvertAll(
            [key.Modulus, key.PublicExponent, key.Exponent, key.P, key.Q, key.DP, key.DQ, key.QInv],
            (BigInteger value) => value.ToByteArrayUnsigned());
    }
}

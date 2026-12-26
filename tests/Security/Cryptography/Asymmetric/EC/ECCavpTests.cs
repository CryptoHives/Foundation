// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.EC;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using CryptoHives.Foundation.Security.Cryptography.Hash;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using HashAlgorithm = CryptoHives.Foundation.Security.Cryptography.Hash.HashAlgorithm;
using SHA1 = CryptoHives.Foundation.Security.Cryptography.Hash.SHA1;
using SHA256 = CryptoHives.Foundation.Security.Cryptography.Hash.SHA256;
using SHA384 = CryptoHives.Foundation.Security.Cryptography.Hash.SHA384;
using SHA512 = CryptoHives.Foundation.Security.Cryptography.Hash.SHA512;

/// <summary>
/// ECDSA, ECDH and the key checks over the NIST curves, with the vectors of the NIST CAVP.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ECCavpTests
{
    [Test]
    public async Task KeyPair([Values("P-256", "P-384", "P-521")] string curveName)
    {
        WeierstrassCurve curve = ECDsaKey.ResolveCurve(curveName);
        foreach (CavpVector vector in await Vectors(CavpArchive.Ecdsa, "KeyPair.rsp", "d", curveName).ConfigureAwait(false))
        {
            (_, byte[] x, byte[] y) = ECMath.ImportKey(curve, Value(vector, "d", curve), null, null);

            Assert.That(x, Is.EqualTo(Value(vector, "Qx", curve)));
            Assert.That(y, Is.EqualTo(Value(vector, "Qy", curve)));
        }
    }

    [Test]
    public async Task PublicKeyValidation([Values("P-256", "P-384", "P-521")] string curveName)
    {
        WeierstrassCurve curve = ECDsaKey.ResolveCurve(curveName);
        foreach (CavpVector vector in await Vectors(CavpArchive.Ecdsa, "PKV.rsp", "Qx", curveName).ConfigureAwait(false))
        {
            using var key = new ECDsaKey();
            void Import() => key.ImportPublicKey(Value(vector, "Qx", curve), Value(vector, "Qy", curve), curveName);

            if (IsPass(vector)) Assert.DoesNotThrow(Import);
            else Assert.Throws<CryptographicException>(Import, vector.Text("Result"));
        }
    }

    // The library derives its nonces from the message, so it cannot reproduce the signatures.
    [Test]
    public async Task SignatureGeneration(
        [Values("P-256", "P-384", "P-521")] string curveName, [Values("SHA-224", "SHA-256", "SHA-384", "SHA-512")] string hashName)
    {
        WeierstrassCurve curve = ECDsaKey.ResolveCurve(curveName);
        foreach (CavpVector vector in await Vectors(CavpArchive.Ecdsa, "SigGen.txt", "Msg", curveName, hashName).ConfigureAwait(false))
        {
            using var key = new ECDsaKey();
            key.ImportKey(Value(vector, "d", curve), Value(vector, "Qx", curve), Value(vector, "Qy", curve), curveName);
            byte[] hash = Hash(vector, hashName);

            Assert.That(key.VerifyHash(hash, Signature(vector, curve)), Is.True);
            Assert.That(key.VerifyHash(hash, key.SignHash(hash)), Is.True);
        }
    }

    [Test]
    public async Task SignatureVerification(
        [Values("P-256", "P-384", "P-521")] string curveName,
        [Values("SHA-1", "SHA-224", "SHA-256", "SHA-384", "SHA-512")] string hashName)
    {
        WeierstrassCurve curve = ECDsaKey.ResolveCurve(curveName);
        foreach (CavpVector vector in await Vectors(CavpArchive.Ecdsa, "SigVer.rsp", "Msg", curveName, hashName).ConfigureAwait(false))
        {
            using var key = new ECDsaKey();
            key.ImportPublicKey(Value(vector, "Qx", curve), Value(vector, "Qy", curve), curveName);

            Assert.That(key.VerifyHash(Hash(vector, hashName), Signature(vector, curve)), Is.EqualTo(IsPass(vector)), vector.Text("Result"));
        }
    }

    [Test]
    public async Task SharedSecret([Values("P-256", "P-384", "P-521")] string curveName)
    {
        WeierstrassCurve curve = ECDsaKey.ResolveCurve(curveName);
        foreach (CavpVector vector in await Vectors(CavpArchive.Ecdh, "KAS_ECC_CDH_PrimitiveTest.txt", "COUNT", curveName).ConfigureAwait(false))
        {
            (byte[]? privateKey, _, _) = ECMath.ImportKey(
                curve, Value(vector, "dIUT", curve), Value(vector, "QIUTx", curve), Value(vector, "QIUTy", curve));

            byte[] secret = ECMath.DeriveSharedSecret(
                curve, privateKey, Value(vector, "QCAVSx", curve), Value(vector, "QCAVSy", curve));

            Assert.That(secret, Is.EqualTo(Value(vector, "ZIUT", curve)));
        }
    }

    private static async Task<CavpVector[]> Vectors(CavpArchive archive, string file, string marker, params string[] section)
    {
        IReadOnlyList<CavpVector> vectors = await archive.Read(file, marker).ConfigureAwait(false);
        CavpVector[] selected = [.. vectors.Where(v => section.All(v.Has))];
        Assert.That(selected, Is.Not.Empty);
        return selected;
    }

    private static bool IsPass(CavpVector vector) => vector.Text("Result").StartsWith("P", StringComparison.Ordinal);

    // The files write P-521 values with 130 to 136 digits. Values that are out of range stay longer than the field.
    private static byte[] Value(CavpVector vector, string name, WeierstrassCurve curve)
    {
        string text = vector.Text(name).TrimStart('0');
        return TestHelpers.FromHexString(text.PadLeft(Math.Max(2 * curve.FieldSize, text.Length + (text.Length % 2)), '0'));
    }

    private static byte[] Signature(CavpVector vector, WeierstrassCurve curve) =>
        [.. Value(vector, "R", curve), .. Value(vector, "S", curve)];

    private static byte[] Hash(CavpVector vector, string name)
    {
#pragma warning disable CS0618 // SHA-1 is obsolete, but part of the vectors.
        using HashAlgorithm algorithm = name switch {
            "SHA-1" => SHA1.Create(),
            "SHA-224" => SHA224.Create(),
            "SHA-256" => SHA256.Create(),
            "SHA-384" => SHA384.Create(),
            "SHA-512" => SHA512.Create(),
            _ => throw new ArgumentException("Unknown hash algorithm.", nameof(name))
        };
#pragma warning restore CS0618
        return algorithm.ComputeHash(vector.Bytes("Msg"));
    }
}

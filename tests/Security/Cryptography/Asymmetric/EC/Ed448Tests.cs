// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#pragma warning disable CA1872 // Prefer 'System.Convert.ToHexString(byte[])' over call chains based on 'System.BitConverter.ToString(byte[])'

namespace Cryptography.Tests.Asymmetric.EC;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC;
using CryptoHives.Foundation.Security.Cryptography.Rng;
using NUnit.Framework;
using System;
using System.Globalization;
using System.Numerics;
using Sys = System.Security.Cryptography;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class Ed448Tests
{
    // ========================================================================
    // RFC 8032 §7.4 Test Vectors
    // ========================================================================

    [Test]
    [TestCase(
        "cd23d24f714274e744343237b93290f511f6425f98e64459ff203e8985083ffdf60500553abc0e05cd02184bdb89c4ccd67e" +
        "187951267eb328",
        "dcea9e78f35a1bf3499a831b10b86c90aac01cd84b67a0109b55a36e9328b1e365fce161d71ce7131a543ea4cb5f7e9f1d8b" +
        "00696447001400",
        "0c3e544074ec63b0265e0c",
        "1f0a8888ce25e8d458a21130879b840a9089d999aaba039eaf3e3afa090a09d389dba82c4ff2ae8ac5cdfb7c55e94d5d961a" +
        "29fe0109941e00b8dbdeea6d3b051068df7254c0cdc129cbe62db2dc957dbb47b51fd3f213fb8698f064774250a5028961c9" +
        "bf8ffd973fe5d5c206492b140e00")]
    [TestCase(
        "258cdd4ada32ed9c9ff54e63756ae582fb8fab2ac721f2c8e676a72768513d939f63dddb55609133f29adf86ec9929dccb52" +
        "c1c5fd2ff7e21b",
        "3ba16da0c6f2cc1f30187740756f5e798d6bc5fc015d7c63cc9510ee3fd44adc24d8e968b6e46e6f94d19b945361726bd75e" +
        "149ef09817f580",
        "64a65f3cdedcdd66811e2915",
        "7eeeab7c4e50fb799b418ee5e3197ff6bf15d43a14c34389b59dd1a7b1b85b4ae90438aca634bea45e3a2695f1270f07fdcd" +
        "f7c62b8efeaf00b45c2c96ba457eb1a8bf075a3db28e5c24f6b923ed4ad747c3c9e03c7079efb87cb110d3a99861e72003cb" +
        "ae6d6b8b827e4e6c143064ff3c00")]
    [TestCase(
        "7ef4e84544236752fbb56b8f31a23a10e42814f5f55ca037cdcc11c64c9a3b2949c1bb60700314611732a6c2fea98eebc026" +
        "6a11a93970100e",
        "b3da079b0aa493a5772029f0467baebee5a8112d9d3a22532361da294f7bb3815c5dc59e176b4d9f381ca0938e13c6c07b17" +
        "4be65dfa578e80",
        "64a65f3cdedcdd66811e2915e7",
        "6a12066f55331b6c22acd5d5bfc5d71228fbda80ae8dec26bdd306743c5027cb4890810c162c027468675ecf645a83176c0d" +
        "7323a2ccde2d80efe5a1268e8aca1d6fbc194d3f77c44986eb4ab4177919ad8bec33eb47bbb5fc6e28196fd1caf56b4e7e0b" +
        "a5519234d047155ac727a1053100")]
    [TestCase(
        "d65df341ad13e008567688baedda8e9dcdc17dc024974ea5b4227b6530e339bff21f99e68ca6968f3cca6dfe0fb9f4fab4fa" +
        "135d5542ea3f01",
        "df9705f58edbab802c7f8363cfe5560ab1c6132c20a9f1dd163483a26f8ac53a39d6808bf4a1dfbd261b099bb03b3fb50906" +
        "cb28bd8a081f00",
        "bd0f6a3747cd561bdddf4640a332461a4a30a12a434cd0bf40d766d9c6d458e5512204a30c17d1f50b5079631f64eb311218" +
        "2da3005835461113718d1a5ef944",
        "554bc2480860b49eab8532d2a533b7d578ef473eeb58c98bb2d0e1ce488a98b18dfde9b9b90775e67f47d4a1c3482058efc9" +
        "f40d2ca033a0801b63d45b3b722ef552bad3b4ccb667da350192b61c508cf7b6b5adadc2c8d9a446ef003fb05cba5f30e88e" +
        "36ec2703b349ca229c2670833900")]
    [TestCase(
        "2ec5fe3c17045abdb136a5e6a913e32ab75ae68b53d2fc149b77e504132d37569b7e766ba74a19bd6162343a21c8590aa9ce" +
        "bca9014c636df5",
        "79756f014dcfe2079f5dd9e718be4171e2ef2486a08f25186f6bff43a9936b9bfe12402b08ae65798a3d81e22e9ec80e7690" +
        "862ef3d4ed3a00",
        "15777532b0bdd0d1389f636c5f6b9ba734c90af572877e2d272dd078aa1e567cfa80e12928bb542330e8409f3174504107ec" +
        "d5efac61ae7504dabe2a602ede89e5cca6257a7c77e27a702b3ae39fc769fc54f2395ae6a1178cab4738e543072fc1c177fe" +
        "71e92e25bf03e4ecb72f47b64d0465aaea4c7fad372536c8ba516a6039c3c2a39f0e4d832be432dfa9a706a6e5c7e19f3979" +
        "64ca4258002f7c0541b590316dbc5622b6b2a6fe7a4abffd96105eca76ea7b98816af0748c10df048ce012d901015a51f189" +
        "f3888145c03650aa23ce894c3bd889e030d565071c59f409a9981b51878fd6fc110624dcbcde0bf7a69ccce38fabdf86f3be" +
        "f6044819de11",
        "c650ddbb0601c19ca11439e1640dd931f43c518ea5bea70d3dcde5f4191fe53f00cf966546b72bcc7d58be2b9badef287439" +
        "54e3a44a23f880e8d4f1cfce2d7a61452d26da05896f0a50da66a239a8a188b6d825b3305ad77b73fbac0836ecc60987fd08" +
        "527c1a8e80d5823e65cafe2a3d00")]
    public void Rfc8032Vectors(string seedHex, string publicKeyHex, string messageHex, string signatureHex)
    {
        byte[] seed = TestHelpers.FromHexString(seedHex);
        byte[] message = TestHelpers.FromHexString(messageHex);
        byte[] publicKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, publicKey);
        byte[] signature = Ed448.Sign(seed, message);

        Assert.That(publicKey, Is.EqualTo(TestHelpers.FromHexString(publicKeyHex)));
        Assert.That(signature, Is.EqualTo(TestHelpers.FromHexString(signatureHex)));
        Assert.That(Ed448.Verify(publicKey, message, signature), Is.True);
    }

    [Test]
    public void SignatureMatchesBouncyCastleForRandomKeys()
    {
        for (int length = 0; length < 64; length++)
        {
            byte[] seed = new byte[57];
            byte[] message = new byte[length];
            RandomNumberGenerator.Fill(seed);
            RandomNumberGenerator.Fill(message);

            var signer = new Org.BouncyCastle.Crypto.Signers.Ed448Signer([]);
            signer.Init(true, new Org.BouncyCastle.Crypto.Parameters.Ed448PrivateKeyParameters(seed));
            signer.BlockUpdate(message, 0, message.Length);

            Assert.That(Ed448.Sign(seed, message), Is.EqualTo(signer.GenerateSignature()));
        }
    }

    [Test]
    public void Rfc8032Vector1PublicKey()
    {
        byte[] seed = TestHelpers.FromHexString(
            "6c82a562cb808d10d632be89c8513ebf6c929f34ddfa8c9f63c9960ef6e348a" +
            "3528c8a3fcc2f044e39a3fc5b94492f8f032e7549a20098f95b");
        byte[] expectedPub = TestHelpers.FromHexString(
            "5fd7449b59b461fd2ce787ec616ad46a1da1342485a70e1f8a0ea75d80e96778" +
            "edf124769b46c7061bd6783df1e50f6cd1fa1abeafe8256180");

        byte[] pubKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, pubKey);

        Assert.That(pubKey, Is.EqualTo(expectedPub),
            $"PubKey mismatch!\nGot:      {BitConverter.ToString(pubKey).Replace("-", "").ToUpperInvariant()}\nExpected: 5fd7449b59b461fd2ce787ec616ad46a1da1342485a70e1f8a0ea75d80e96778edf124769b46c7061bd6783df1e50f6cd1fa1abeafe8256180");
    }

    [Test]
    public void Rfc8032Vector1Sign()
    {
        byte[] seed = TestHelpers.FromHexString(
            "6c82a562cb808d10d632be89c8513ebf6c929f34ddfa8c9f63c9960ef6e348a" +
            "3528c8a3fcc2f044e39a3fc5b94492f8f032e7549a20098f95b");
        byte[] message = Array.Empty<byte>();
        byte[] expectedSig = TestHelpers.FromHexString(
            "533a37f6bbe457251f023c0d88f976ae2dfb504a843e34d2074fd823d41a591f" +
            "2b233f034f628281f2fd7a22ddd47d7828c59bd0a21bfd3980ff0d2028d4b18a" +
            "9df63e006c5d1c2d345b925d8dc00b4104852db99ac5c7cdda8530a113a0f4db" +
            "b61149f05a7363268c71d95808ff2e652600");

        byte[] sig = Ed448.Sign(seed, message);

        Assert.That(sig, Is.EqualTo(expectedSig),
            $"Sig mismatch!\nGot:      {BitConverter.ToString(sig).Replace("-", "").ToUpperInvariant()}\nExpected: 533a37f6bbe457251f023c0d88f976ae2dfb504a843e34d2074fd823d41a591f2b233f034f628281f2fd7a22ddd47d7828c59bd0a21bfd3980ff0d2028d4b18a9df63e006c5d1c2d345b925d8dc00b4104852db99ac5c7cdda8530a113a0f4dbb61149f05a7363268c71d95808ff2e652600");
    }

    [Test]
    public void Rfc8032Vector1Verify()
    {
        byte[] pubKey = TestHelpers.FromHexString(
            "5fd7449b59b461fd2ce787ec616ad46a1da1342485a70e1f8a0ea75d80e96778" +
            "edf124769b46c7061bd6783df1e50f6cd1fa1abeafe8256180");
        byte[] message = Array.Empty<byte>();
        byte[] sig = TestHelpers.FromHexString(
            "533a37f6bbe457251f023c0d88f976ae2dfb504a843e34d2074fd823d41a591f" +
            "2b233f034f628281f2fd7a22ddd47d7828c59bd0a21bfd3980ff0d2028d4b18a" +
            "9df63e006c5d1c2d345b925d8dc00b4104852db99ac5c7cdda8530a113a0f4db" +
            "b61149f05a7363268c71d95808ff2e652600");

        bool valid = Ed448.Verify(pubKey, message, sig);
        Assert.That(valid, Is.True);
    }

    [Test]
    public void Rfc8032Vector2PublicKey()
    {
        byte[] seed = TestHelpers.FromHexString(
            "c4eab05d357007c632f3dbb48489924d552b08fe0c353a0d4a1f00acda2c463a" +
            "fbea67c5e8d2877c5e3bc397a659949ef8021e954e0a12274e");
        byte[] expectedPub = TestHelpers.FromHexString(
            "43ba28f430cdff456ae531545f7ecd0ac834a55d9358c0372bfa0c6c6798c086" +
            "6aea01eb00742802b8438ea4cb82169c235160627b4c3a9480");

        byte[] pubKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, pubKey);

        Assert.That(pubKey, Is.EqualTo(expectedPub),
            $"PubKey mismatch!\nGot:      {BitConverter.ToString(pubKey).Replace("-", "").ToUpperInvariant()}\nExpected: 43ba28f430cdff456ae531545f7ecd0ac834a55d9358c0372bfa0c6c6798c0866aea01eb00742802b8438ea4cb82169c235160627b4c3a9480");
    }

    [Test]
    public void Rfc8032Vector2Sign()
    {
        byte[] seed = TestHelpers.FromHexString(
            "c4eab05d357007c632f3dbb48489924d552b08fe0c353a0d4a1f00acda2c463a" +
            "fbea67c5e8d2877c5e3bc397a659949ef8021e954e0a12274e");
        byte[] message = [0x03];
        byte[] expectedSig = TestHelpers.FromHexString(
            "26b8f91727bd62897af15e41eb43c377efb9c610d48f2335cb0bd0087810f435" +
            "2541b143c4b981b7e18f62de8ccdf633fc1bf037ab7cd779805e0dbcc0aae1cb" +
            "cee1afb2e027df36bc04dcecbf154336c19f0af7e0a6472905e799f1953d2a0f" +
            "f3348ab21aa4adafd1d234441cf807c03a00");

        byte[] sig = Ed448.Sign(seed, message);

        Assert.That(sig, Is.EqualTo(expectedSig),
            $"Sig mismatch!\nGot:      {BitConverter.ToString(sig).Replace("-", "").ToUpperInvariant()}\nExpected: 26b8f91727bd62897af15e41eb43c377efb9c610d48f2335cb0bd0087810f4352541b143c4b981b7e18f62de8ccdf633fc1bf037ab7cd779805e0dbcc0aae1cbcee1afb2e027df36bc04dcecbf154336c19f0af7e0a6472905e799f1953d2a0ff3348ab21aa4adafd1d234441cf807c03a00");
    }

    [Test]
    public void Rfc8032Vector2Verify()
    {
        byte[] pubKey = TestHelpers.FromHexString(
            "43ba28f430cdff456ae531545f7ecd0ac834a55d9358c0372bfa0c6c6798c086" +
            "6aea01eb00742802b8438ea4cb82169c235160627b4c3a9480");
        byte[] message = [0x03];
        byte[] sig = TestHelpers.FromHexString(
            "26b8f91727bd62897af15e41eb43c377efb9c610d48f2335cb0bd0087810f435" +
            "2541b143c4b981b7e18f62de8ccdf633fc1bf037ab7cd779805e0dbcc0aae1cb" +
            "cee1afb2e027df36bc04dcecbf154336c19f0af7e0a6472905e799f1953d2a0f" +
            "f3348ab21aa4adafd1d234441cf807c03a00");

        bool valid = Ed448.Verify(pubKey, message, sig);
        Assert.That(valid, Is.True);
    }

    // ========================================================================
    // BouncyCastle Cross-Validation
    // ========================================================================

    [Test]
    public void BouncyCastlePublicKeyCrossValidation()
    {
        byte[] seed = TestHelpers.FromHexString(
            "6c82a562cb808d10d632be89c8513ebf6c929f34ddfa8c9f63c9960ef6e348a" +
            "3528c8a3fcc2f044e39a3fc5b94492f8f032e7549a20098f95b");

        byte[] ourPubKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, ourPubKey);

        var bcPriv = new Org.BouncyCastle.Crypto.Parameters.Ed448PrivateKeyParameters(seed);
        byte[] bcPubKey = bcPriv.GeneratePublicKey().GetEncoded();

        Assert.That(ourPubKey, Is.EqualTo(bcPubKey),
            $"Public key mismatch vs BouncyCastle!\nOurs: {BitConverter.ToString(ourPubKey).Replace("-", "").ToUpperInvariant()}\nBC:   {BitConverter.ToString(bcPubKey).Replace("-", "").ToUpperInvariant()}");
    }

    [Test]
    public void BouncyCastleSignCrossValidation()
    {
        byte[] seed = TestHelpers.FromHexString(
            "6c82a562cb808d10d632be89c8513ebf6c929f34ddfa8c9f63c9960ef6e348a" +
            "3528c8a3fcc2f044e39a3fc5b94492f8f032e7549a20098f95b");
        byte[] message = "Hello, Ed448!"u8.ToArray();

        byte[] ourSig = Ed448.Sign(seed, message);

        // Verify our signature with BouncyCastle
        var bcPriv = new Org.BouncyCastle.Crypto.Parameters.Ed448PrivateKeyParameters(seed);
        var bcPub = bcPriv.GeneratePublicKey();
        var bcSigner = new Org.BouncyCastle.Crypto.Signers.Ed448Signer(Array.Empty<byte>());
        bcSigner.Init(false, bcPub);
        bcSigner.BlockUpdate(message, 0, message.Length);
        bool bcValid = bcSigner.VerifySignature(ourSig);

        Assert.That(bcValid, Is.True,
            $"BouncyCastle rejected our signature!\nSig: {BitConverter.ToString(ourSig).Replace("-", "").ToUpperInvariant()}");
    }

    [Test]
    public void BouncyCastleVerifyCrossValidation()
    {
        byte[] seed = TestHelpers.FromHexString(
            "c4eab05d357007c632f3dbb48489924d552b08fe0c353a0d4a1f00acda2c463a" +
            "fbea67c5e8d2877c5e3bc397a659949ef8021e954e0a12274e");
        byte[] message = "Cross-validation test"u8.ToArray();

        // Sign with BouncyCastle
        var bcPriv = new Org.BouncyCastle.Crypto.Parameters.Ed448PrivateKeyParameters(seed);
        var bcSigner = new Org.BouncyCastle.Crypto.Signers.Ed448Signer(Array.Empty<byte>());
        bcSigner.Init(true, bcPriv);
        bcSigner.BlockUpdate(message, 0, message.Length);
        byte[] bcSig = bcSigner.GenerateSignature();

        // Verify with our implementation
        byte[] pubKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, pubKey);
        bool valid = Ed448.Verify(pubKey, message, bcSig);

        Assert.That(valid, Is.True,
            $"Our Verify rejected BouncyCastle's signature!\nSig: {BitConverter.ToString(bcSig).Replace("-", "").ToUpperInvariant()}");
    }

    // ========================================================================
    // Sign / Verify Round-Trip
    // ========================================================================

    [Test]
    public void SignVerifyRoundTrip()
    {
        byte[] seed = new byte[57];
        RandomNumberGenerator.Fill(seed);

        byte[] pubKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, pubKey);

        byte[] message = "Hello, Ed448!"u8.ToArray();
        byte[] sig = Ed448.Sign(seed, message);

        bool valid = Ed448.Verify(pubKey, message, sig);
        Assert.That(valid, Is.True);
    }

    [Test]
    public void SignVerifyRoundTripEmptyMessage()
    {
        byte[] seed = new byte[57];
        RandomNumberGenerator.Fill(seed);

        byte[] pubKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, pubKey);

        byte[] sig = Ed448.Sign(seed, Array.Empty<byte>());
        bool valid = Ed448.Verify(pubKey, Array.Empty<byte>(), sig);
        Assert.That(valid, Is.True);
    }

    // ========================================================================
    // Tampered Message / Signature
    // ========================================================================

    [Test]
    public void TamperedMessageFails()
    {
        byte[] seed = new byte[57];
        RandomNumberGenerator.Fill(seed);

        byte[] pubKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, pubKey);

        byte[] message = "Original message"u8.ToArray();
        byte[] sig = Ed448.Sign(seed, message);

        byte[] tampered = "Tampered message"u8.ToArray();
        bool valid = Ed448.Verify(pubKey, tampered, sig);
        Assert.That(valid, Is.False);
    }

    [Test]
    public void TamperedSignatureFails()
    {
        byte[] seed = new byte[57];
        RandomNumberGenerator.Fill(seed);

        byte[] pubKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, pubKey);

        byte[] message = "Test message"u8.ToArray();
        byte[] sig = Ed448.Sign(seed, message);

        sig[0] ^= 1;
        bool valid = Ed448.Verify(pubKey, message, sig);
        Assert.That(valid, Is.False);
    }

    [Test]
    public void TamperedPublicKeyFails()
    {
        byte[] seed = new byte[57];
        RandomNumberGenerator.Fill(seed);

        byte[] pubKey = new byte[57];
        Ed448.PublicKeyFromSeed(seed, pubKey);

        byte[] message = "Test message"u8.ToArray();
        byte[] sig = Ed448.Sign(seed, message);

        pubKey[0] ^= 1;
        bool valid = Ed448.Verify(pubKey, message, sig);
        Assert.That(valid, Is.False);
    }

    // ========================================================================
    // Base Point Tests
    // ========================================================================

    [Test]
    public void ScalarMulBaseByOne()
    {
        // [1]*B should encode as the base point B
        Span<ulong> k = stackalloc ulong[7];
        k[0] = 1;
        byte[] result = new byte[57];
        Ed448.ScalarMulBaseEncoded(k, result);

        // Cross-validate with BigInteger reference
        byte[] scalarBytes = new byte[56];
        scalarBytes[0] = 1;
        byte[] refResult = BigIntRefScalarMulBase(scalarBytes);

        Assert.That(result, Is.EqualTo(refResult),
            $"[1]*B mismatch!\nGot:    {BitConverter.ToString(result).Replace("-", "").ToUpperInvariant()}\nBigInt: {BitConverter.ToString(refResult).Replace("-", "").ToUpperInvariant()}");
    }

    [Test]
    public void ScalarMulBaseByTwo()
    {
        Span<ulong> k = stackalloc ulong[7];
        k[0] = 2;
        byte[] result = new byte[57];
        Ed448.ScalarMulBaseEncoded(k, result);

        byte[] scalarBytes = new byte[56];
        scalarBytes[0] = 2;
        byte[] refResult = BigIntRefScalarMulBase(scalarBytes);

        Assert.That(result, Is.EqualTo(refResult),
            $"[2]*B mismatch!\nGot:    {BitConverter.ToString(result).Replace("-", "").ToUpperInvariant()}\nBigInt: {BitConverter.ToString(refResult).Replace("-", "").ToUpperInvariant()}");
    }

    [Test]
    public void ScalarMulBaseGroupOrderReturnsIdentity()
    {
        // [L]*B should be the identity (0:1)
        // L = 2^446 − 13818066809895115352007386748515426880336692474882178609894547503885 (LE 56 bytes)
        byte[] lBytes = new byte[57];
        byte[] lHex = TestHelpers.FromHexString("f34458ab92c27823558fc58d72c26c219036d6ae49db4ec4e923ca7cffffffffffffffffffffffffffffffffffffffffffffffffffffff3f");
        Array.Copy(lHex, lBytes, 56);

        Span<ulong> k = stackalloc ulong[7];
        BigUInt.FromLittleEndianBytes(lBytes.AsSpan(0, 56), k);
        byte[] result = new byte[57];
        Ed448.ScalarMulBaseEncoded(k, result);

        // Identity encodes as y=1, x=0: byte[0]=1, rest 0
        byte[] identity = new byte[57];
        identity[0] = 1;
        Assert.That(result, Is.EqualTo(identity),
            $"[L]*B should be identity!\nGot: {BitConverter.ToString(result).Replace("-", "").ToUpperInvariant()}");
    }

    [Test]
    public void ScalarMulBaseSmallScalarsCrossValidate()
    {
        // Verify base point is on curve: x^2 + y^2 = 1 - 39081*x^2*y^2
        BigInteger bx2 = RefBx * RefBx % RefP;
        BigInteger by2 = RefBy * RefBy % RefP;
        BigInteger lhs = (bx2 + by2) % RefP;
        BigInteger dxy2 = (RefP - 39081) * bx2 % RefP * by2 % RefP;
        BigInteger rhs = (1 + dxy2) % RefP;
        Assert.That(lhs, Is.EqualTo(rhs), "Base point not on curve!");

        // Verify Bx is even (RFC 8032 Table 2: X(B) has bit 0 = 0)
        Assert.That(RefBx.IsEven, Is.True, "Bx should be even (positive root)");

        Span<ulong> k = stackalloc ulong[7];
        foreach (ulong scalar in new ulong[] { 1, 2, 3, 7, 15, 100, 1000 })
        {
            byte[] scalarBytes = new byte[56];
            scalarBytes[0] = (byte)(scalar & 0xFF);
            if (scalar > 255) scalarBytes[1] = (byte)((scalar >> 8) & 0xFF);

            BigUInt.FromLittleEndianBytes(scalarBytes, k);
            byte[] result = new byte[57];
            Ed448.ScalarMulBaseEncoded(k, result);

            byte[] refResult = BigIntRefScalarMulBase(scalarBytes);
            Assert.That(result, Is.EqualTo(refResult),
                $"Failed for scalar {scalar}:\nManaged: {BitConverter.ToString(result).Replace("-", "").ToUpperInvariant()}\nBigInt:  {BitConverter.ToString(refResult).Replace("-", "").ToUpperInvariant()}");
        }
    }

    // ========================================================================
    // BigInteger Reference Implementation (a=1 Edwards)
    // ========================================================================

    private static readonly BigInteger RefP = BigInteger.Pow(2, 448) - BigInteger.Pow(2, 224) - 1;

    // d = -39081 mod p
    private static readonly BigInteger RefD = RefP - 39081;

    // Base point B from RFC 8032 §5.2 Table 2 (sourced from RFC 7748 edwards448 base point).
    // X(B) = 224580040295924300187604334099896036246789641632564134246125461686950415467406032909029192869357953282578032075146446173674602635247710
    private static readonly BigInteger RefBx = BigInteger.Parse(
        "224580040295924300187604334099896036246789641632564134246125461686950415467406032909029192869357953282578032075146446173674602635247710", CultureInfo.InvariantCulture);

    // Y(B) = 298819210078481492676017930443930673437544040154080242095928241372331506189835876003536878655418784733982303233503462500531545062832660
    private static readonly BigInteger RefBy = BigInteger.Parse(
        "298819210078481492676017930443930673437544040154080242095928241372331506189835876003536878655418784733982303233503462500531545062832660", CultureInfo.InvariantCulture);

    private static byte[] BigIntRefScalarMulBase(byte[] scalarLE)
    {
        BigInteger s = BigIntegerFromLittleEndianUnsigned(scalarLE);
        var (rx, ry) = BigIntScalarMul(s, (RefBx, RefBy));

        byte[] yBytes = BigIntegerToLittleEndianUnsigned(ry);
        byte[] encoded = new byte[57];
        Array.Copy(yBytes, encoded, Math.Min(yBytes.Length, 56));
        if (!rx.IsEven) encoded[56] = 0x80;
        return encoded;
    }

    private static BigInteger BigIntegerFromLittleEndianUnsigned(byte[] value)
    {
#if NET8_0_OR_GREATER
        return new BigInteger(value, isUnsigned: true, isBigEndian: false);
#else
        byte[] tmp = new byte[value.Length + 1];
        Buffer.BlockCopy(value, 0, tmp, 0, value.Length);
        return new BigInteger(tmp);
#endif
    }

    private static byte[] BigIntegerToLittleEndianUnsigned(BigInteger value)
    {
#if NET8_0_OR_GREATER
        return value.ToByteArray(isUnsigned: true, isBigEndian: false);
#else
        byte[] bytes = value.ToByteArray();
        if (bytes.Length > 1 && bytes[^1] == 0)
        {
            byte[] trimmed = new byte[bytes.Length - 1];
            Buffer.BlockCopy(bytes, 0, trimmed, 0, trimmed.Length);
            return trimmed;
        }

        return bytes;
#endif
    }

    private static (BigInteger x, BigInteger y) BigIntScalarMul(
        BigInteger k, (BigInteger x, BigInteger y) point)
    {
        var result = (x: BigInteger.Zero, y: BigInteger.One); // identity
        var temp = point;
        while (k > 0)
        {
            if (!k.IsEven)
                result = BigIntPointAdd(result, temp);
            temp = BigIntPointAdd(temp, temp);
            k >>= 1;
        }

        return result;
    }

    private static (BigInteger x, BigInteger y) BigIntPointAdd(
        (BigInteger x, BigInteger y) p1, (BigInteger x, BigInteger y) p2)
    {
        // a=1 Edwards: x^2 + y^2 = 1 + d*x^2*y^2, d = -39081 mod p
        // x3 = (x1y2 + x2y1) / (1 + d*x1x2y1y2)
        // y3 = (y1y2 - x1x2) / (1 - d*x1x2y1y2)
        BigInteger x1 = p1.x, y1 = p1.y, x2 = p2.x, y2 = p2.y;
        BigInteger dxy = RefD * x1 % RefP * x2 % RefP * y1 % RefP * y2 % RefP;

        BigInteger numX = (x1 * y2 + x2 * y1) % RefP;
        BigInteger numY = ((y1 * y2 - x1 * x2) % RefP + RefP) % RefP;
        BigInteger denX = (1 + dxy) % RefP;
        BigInteger denY = (1 - dxy + RefP) % RefP;

        BigInteger x3 = numX * BigInteger.ModPow(denX, RefP - 2, RefP) % RefP;
        BigInteger y3 = numY * BigInteger.ModPow(denY, RefP - 2, RefP) % RefP;

        return ((x3 + RefP) % RefP, (y3 + RefP) % RefP);
    }
}

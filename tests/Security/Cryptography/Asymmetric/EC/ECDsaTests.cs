// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462
namespace Cryptography.Tests.Asymmetric.EC;

using NUnit.Framework;
using System;
using System.Security.Cryptography;
using Managed = CryptoHives.Foundation.Security.Cryptography.Asymmetric;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ECDsaTests
{
    [TestCase("nistP256")]
    [TestCase("nistP384")]
    [TestCase("nistP521")]
    public void GeneratedKeyWorksWithPlatform(string curveName)
    {
        using var managed = Managed.ECDsa.Create();
        managed.GenerateKey(ECCurve.CreateFromFriendlyName(curveName));
        using var platform = ECDsa.Create(managed.ExportParameters(true));
        byte[] data = [1, 2, 3];

        byte[] signature = managed.SignData(data, HashAlgorithmName.SHA256);
        Assert.That(platform.VerifyData(data, signature, HashAlgorithmName.SHA256), Is.True);

        signature = platform.SignData(data, HashAlgorithmName.SHA256);
        Assert.That(managed.VerifyData(data, signature, HashAlgorithmName.SHA256), Is.True);
    }

    [Test]
    public void CreateReturnsManagedType()
    {
        using ECDsa created = Managed.ECDsa.Create();
        using ECDsa withCurve = Managed.ECDsa.Create(ECCurve.NamedCurves.nistP384);
        using ECDsa withKey = Managed.ECDsa.Create(withCurve.ExportParameters(true));

        Assert.That(created, Is.TypeOf<Managed.ECDsa>());
        Assert.That(withCurve, Is.TypeOf<Managed.ECDsa>());
        Assert.That(withKey, Is.TypeOf<Managed.ECDsa>());
        Assert.That(withKey.ExportParameters(true).D, Is.EqualTo(withCurve.ExportParameters(true).D));
    }

    [Test]
    public void DisposeDoesNotEraseImportedParameters()
    {
        using var platform = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        ECParameters parameters = platform.ExportParameters(true);
        byte[] expected = (byte[])parameters.D!.Clone();

        var managed = Managed.ECDsa.Create();
        managed.ImportParameters(parameters);
        managed.Dispose();

        Assert.That(parameters.D, Is.EqualTo(expected));
        Assert.Throws<ObjectDisposedException>(() => managed.SignHash(new byte[32]));
    }

    [Test]
    public void KeyIsGeneratedOnFirstUse()
    {
        using var managed = Managed.ECDsa.Create(ECCurve.NamedCurves.nistP384);
        byte[] hash = ComputeSha256([1, 2, 3]);

        byte[] signature = managed.SignHash(hash);

        using var platform = ECDsa.Create(managed.ExportParameters(false));
        Assert.That(platform.KeySize, Is.EqualTo(384));
        Assert.That(VerifyHashP1363(platform, hash, signature), Is.True);
    }

    [TestCase(256)]
    [TestCase(384)]
    [TestCase(521)]
    public void KeySizeSelectsNistCurve(int keySize)
    {
        using var managed = Managed.ECDsa.Create(ECCurve.CreateFromValue("1.3.36.3.3.2.8.1.1.13"));

        managed.KeySize = keySize;

        Assert.That(managed.KeySize, Is.EqualTo(keySize));
        Assert.That(managed.ExportParameters(false).Q.X, Has.Length.EqualTo((keySize + 7) / 8));
    }

    [Test]
    public void KeySizesMatchThePlatform()
    {
        using var platform = ECDsa.Create();
        using var managed = Managed.ECDsa.Create();

        Assert.That(Describe(managed.LegalKeySizes), Is.EqualTo(Describe(platform.LegalKeySizes)));
        Assert.Throws<CryptographicException>(() => managed.KeySize = 512);

        static string Describe(KeySizes[] sizes) =>
            string.Join(", ", Array.ConvertAll(sizes, s => $"{s.MinSize}-{s.MaxSize}/{s.SkipSize}"));
    }

    [Test]
    public void PublicKeyIsComputedFromPrivateKey()
    {
        using var platform = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        ECParameters expected = platform.ExportParameters(true);

        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(new ECParameters { Curve = expected.Curve, D = expected.D });

        Assert.That(managed.ExportParameters(false).Q.X, Is.EqualTo(expected.Q.X));
        Assert.That(managed.ExportParameters(false).Q.Y, Is.EqualTo(expected.Q.Y));
    }

    [Test]
    public void InvalidKeyIsRejected()
    {
        using var managed = Managed.ECDsa.Create();
        byte[] one = new byte[32];
        one[31] = 1;
        ECCurve curve = ECCurve.NamedCurves.nistP256;

        Assert.Throws<CryptographicException>(
            () => managed.ImportParameters(new ECParameters { Curve = curve, Q = new ECPoint { X = one, Y = one } }));
        Assert.Throws<CryptographicException>(
            () => managed.ImportParameters(new ECParameters { Curve = curve, D = new byte[32] }));
    }

    [Test]
    public void PublicKeyCannotSign()
    {
        using var platform = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(platform.ExportParameters(false));

        Assert.Throws<CryptographicException>(() => managed.SignHash(new byte[32]));
        Assert.Throws<CryptographicException>(() => managed.ExportParameters(true));
    }

    [TestCase("MD5")]
    [TestCase("SHA1")]
    [TestCase("SHA256")]
    [TestCase("SHA384")]
    [TestCase("SHA512")]
    [TestCase("SHA3-256")]
    [TestCase("SHA3-384")]
    [TestCase("SHA3-512")]
    public void SignDataHashesArrayAndStreamAlike(string hashName)
    {
        var hashAlgorithm = new HashAlgorithmName(hashName);
        byte[] data = new byte[10000];
        for (int i = 0; i < data.Length; i++) data[i] = (byte)(i % 251);

        using var managed = Managed.ECDsa.Create();
        managed.GenerateKey(ECCurve.NamedCurves.nistP256);
        byte[] signature = managed.SignData(new System.IO.MemoryStream(data), hashAlgorithm);

        Assert.That(managed.VerifyData(data, signature, hashAlgorithm), Is.True);
        data[9999] ^= 1;
        Assert.That(managed.VerifyData(data, signature, hashAlgorithm), Is.False);
    }

    // ========================================================================
    // ECDSA Sign / Verify Round-Trip
    // ========================================================================

    [Test]
    [TestCase("nistP256")]
    [TestCase("nistP384")]
    [TestCase("nistP521")]
    public void SignVerifyRoundTrip(string curveName)
    {
        var bclCurve = ECCurve.CreateFromFriendlyName(curveName);
        using var bclEcdsa = ECDsa.Create(bclCurve);
        var p = bclEcdsa.ExportParameters(true);

        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(p);

        byte[] data = "Test ECDSA sign/verify"u8.ToArray();
        byte[] hash = ComputeSha256(data);

        byte[] signature = managed.SignHash(hash);
        bool valid = managed.VerifyHash(hash, signature);

        Assert.That(valid, Is.True);
    }

    // ========================================================================
    // Cross-Validation: Managed signs, BCL verifies
    // ========================================================================

    [Test]
    [TestCase("nistP256")]
    [TestCase("nistP384")]
    [TestCase("nistP521")]
    public void ManagedSignBclVerify(string curveName)
    {
        var bclCurve = ECCurve.CreateFromFriendlyName(curveName);
        using var bclEcdsa = ECDsa.Create(bclCurve);
        var p = bclEcdsa.ExportParameters(true);

        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(p);

        byte[] data = "Cross-validation managed→BCL"u8.ToArray();
        byte[] hash = ComputeSha256(data);

        byte[] signature = managed.SignHash(hash);

        bool valid = VerifyHashP1363(bclEcdsa, hash, signature);
        Assert.That(valid, Is.True);
    }

    // ========================================================================
    // Cross-Validation: BCL signs, Managed verifies
    // ========================================================================

    [Test]
    [TestCase("nistP256")]
    [TestCase("nistP384")]
    [TestCase("nistP521")]
    public void BclSignManagedVerify(string curveName)
    {
        var bclCurve = ECCurve.CreateFromFriendlyName(curveName);
        using var bclEcdsa = ECDsa.Create(bclCurve);
        var p = bclEcdsa.ExportParameters(true);

        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(p);

        byte[] data = "Cross-validation BCL→managed"u8.ToArray();
        byte[] hash = ComputeSha256(data);

        byte[] signature = SignHashP1363(bclEcdsa, hash);

        bool valid = managed.VerifyHash(hash, signature);
        Assert.That(valid, Is.True);
    }

    // ========================================================================
    // Tampered signature fails
    // ========================================================================

    [Test]
    public void TamperedSignatureFails()
    {
        using var bclEcdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = bclEcdsa.ExportParameters(true);

        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(p);

        byte[] hash = ComputeSha256("Original"u8.ToArray());
        byte[] signature = managed.SignHash(hash);

        signature[0] ^= 1;
        bool valid = managed.VerifyHash(hash, signature);

        Assert.That(valid, Is.False);
    }

    [Test]
    public void WrongHashFails()
    {
        using var bclEcdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = bclEcdsa.ExportParameters(true);

        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(p);

        byte[] hash1 = ComputeSha256("Message 1"u8.ToArray());
        byte[] hash2 = ComputeSha256("Message 2"u8.ToArray());

        byte[] signature = managed.SignHash(hash1);
        bool valid = managed.VerifyHash(hash2, signature);

        Assert.That(valid, Is.False);
    }

    // ========================================================================
    // Key Import/Export
    // ========================================================================

    [Test]
    public void ExportImportRoundTrip()
    {
        using var bclEcdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var original = bclEcdsa.ExportParameters(true);

        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(original);
        var exported = managed.ExportParameters(true);

        Assert.That(exported.Q.X, Is.EqualTo(original.Q.X));
        Assert.That(exported.Q.Y, Is.EqualTo(original.Q.Y));
        Assert.That(exported.D, Is.EqualTo(original.D));
    }
    // ========================================================================
    // Brainpool Curves and secp256k1
    // ========================================================================

    [Test]
    [TestCase("1.3.36.3.3.2.8.1.1.7", "brainpoolP256r1")]
    [TestCase("1.3.36.3.3.2.8.1.1.11", "brainpoolP384r1")]
    [TestCase("1.3.36.3.3.2.8.1.1.13", "brainpoolP512r1")]
    [TestCase("1.3.132.0.10", "secp256k1")]
    public void NamedCurveSignVerifyRoundTrip(string oid, string name)
    {
        using var managed = Managed.ECDsa.Create();
        managed.GenerateKey(ECCurve.CreateFromValue(oid));

        byte[] hash = ComputeSha256("Brainpool test"u8.ToArray());
        byte[] signature = managed.SignHash(hash);
        bool valid = managed.VerifyHash(hash, signature);

        Assert.That(valid, Is.True, $"Round-trip failed for {name}");
    }

    [Test]
    [TestCase("1.3.36.3.3.2.8.1.1.7", "brainpoolP256r1")]
    [TestCase("1.3.36.3.3.2.8.1.1.11", "brainpoolP384r1")]
    [TestCase("1.3.36.3.3.2.8.1.1.13", "brainpoolP512r1")]
    [TestCase("1.3.132.0.10", "secp256k1")]
    public void NamedCurveManagedSignBclVerify(string oid, string name)
    {
        PlatformCurve.Require(oid, name);

        var curve = ECCurve.CreateFromValue(oid);
        using var bclEcdsa = ECDsa.Create(curve);
        var p = bclEcdsa.ExportParameters(true);

        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(p);

        byte[] hash = ComputeSha256("Brainpool cross-validation"u8.ToArray());
        byte[] signature = managed.SignHash(hash);

        bool valid = VerifyHashP1363(bclEcdsa, hash, signature);
        Assert.That(valid, Is.True, $"Managed→BCL failed for {name}");
    }

    [Test]
    [TestCase("1.3.36.3.3.2.8.1.1.7", "brainpoolP256r1")]
    [TestCase("1.3.36.3.3.2.8.1.1.11", "brainpoolP384r1")]
    [TestCase("1.3.36.3.3.2.8.1.1.13", "brainpoolP512r1")]
    [TestCase("1.3.132.0.10", "secp256k1")]
    public void NamedCurveBclSignManagedVerify(string oid, string name)
    {
        PlatformCurve.Require(oid, name);

        var curve = ECCurve.CreateFromValue(oid);
        using var bclEcdsa = ECDsa.Create(curve);
        var p = bclEcdsa.ExportParameters(true);

        using var managed = Managed.ECDsa.Create();
        managed.ImportParameters(p);

        byte[] hash = ComputeSha256("Brainpool cross-validation BCL→managed"u8.ToArray());
        byte[] signature = SignHashP1363(bclEcdsa, hash);

        bool valid = managed.VerifyHash(hash, signature);
        Assert.That(valid, Is.True, $"BCL→Managed failed for {name}");
    }

    private static byte[] ComputeSha256(byte[] data)
    {
#if NET8_0_OR_GREATER
        return SHA256.HashData(data);
#else
        using var sha = SHA256.Create();
        return sha.ComputeHash(data);
#endif
    }

    private static byte[] SignHashP1363(ECDsa ecdsa, byte[] hash)
    {
#if NET8_0_OR_GREATER
        return ecdsa.SignHash(hash, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
#else
        byte[] signature = ecdsa.SignHash(hash);
        if (IsDerEcdsaSignature(signature))
        {
            return DerToP1363(signature, ecdsa.KeySize);
        }

        return signature;
#endif
    }

    private static bool VerifyHashP1363(ECDsa ecdsa, byte[] hash, byte[] signature)
    {
#if NET8_0_OR_GREATER
        return ecdsa.VerifyHash(hash, signature, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
#else
        // .NET Framework providers may use either IEEE P1363 or DER.
        if (ecdsa.VerifyHash(hash, signature))
        {
            return true;
        }

        byte[] derSignature = IsDerEcdsaSignature(signature) ? signature : P1363ToDer(signature);
        return ecdsa.VerifyHash(hash, derSignature);
#endif
    }

    private static bool IsDerEcdsaSignature(byte[] signature)
    {
        try
        {
            int offset = 0;
            if (signature.Length < 8 || signature[offset++] != 0x30)
            {
                return false;
            }

            int sequenceLength = ReadDerLength(signature, ref offset);
            if (offset + sequenceLength != signature.Length)
            {
                return false;
            }

            _ = ReadDerInteger(signature, ref offset);
            _ = ReadDerInteger(signature, ref offset);
            return offset == signature.Length;
        }
        catch
        {
            return false;
        }
    }

    private static byte[] DerToP1363(byte[] derSignature, int keySizeBits)
    {
        int fieldSize = (keySizeBits + 7) / 8;
        int offset = 0;

        if (derSignature[offset++] != 0x30) throw new CryptographicException("Invalid DER signature.");
        int seqLength = ReadDerLength(derSignature, ref offset);
        if (offset + seqLength != derSignature.Length) throw new CryptographicException("Invalid DER sequence length.");

        byte[] r = ReadDerInteger(derSignature, ref offset);
        byte[] s = ReadDerInteger(derSignature, ref offset);

        byte[] p1363 = new byte[fieldSize * 2];
        CopyIntToFixed(r, p1363, 0, fieldSize);
        CopyIntToFixed(s, p1363, fieldSize, fieldSize);
        return p1363;
    }

    private static byte[] P1363ToDer(byte[] p1363Signature)
    {
        if ((p1363Signature.Length & 1) != 0) throw new CryptographicException("Invalid P1363 signature length.");

        int fieldSize = p1363Signature.Length / 2;
        byte[] r = new byte[fieldSize];
        byte[] s = new byte[fieldSize];
        Buffer.BlockCopy(p1363Signature, 0, r, 0, fieldSize);
        Buffer.BlockCopy(p1363Signature, fieldSize, s, 0, fieldSize);

        byte[] derR = EncodeDerInteger(r);
        byte[] derS = EncodeDerInteger(s);
        int contentLength = derR.Length + derS.Length;

        byte[] lengthEncoding = EncodeDerLength(contentLength);
        byte[] result = new byte[1 + lengthEncoding.Length + contentLength];
        int offset = 0;
        result[offset++] = 0x30;
        Buffer.BlockCopy(lengthEncoding, 0, result, offset, lengthEncoding.Length);
        offset += lengthEncoding.Length;
        Buffer.BlockCopy(derR, 0, result, offset, derR.Length);
        offset += derR.Length;
        Buffer.BlockCopy(derS, 0, result, offset, derS.Length);
        return result;
    }

    private static byte[] ReadDerInteger(byte[] data, ref int offset)
    {
        if (data[offset++] != 0x02) throw new CryptographicException("Invalid DER integer.");
        int length = ReadDerLength(data, ref offset);
        byte[] value = new byte[length];
        Buffer.BlockCopy(data, offset, value, 0, length);
        offset += length;
        return value;
    }

    private static int ReadDerLength(byte[] data, ref int offset)
    {
        int first = data[offset++];
        if ((first & 0x80) == 0)
        {
            return first;
        }

        int byteCount = first & 0x7F;
        if (byteCount == 0 || byteCount > 4) throw new CryptographicException("Invalid DER length.");

        int length = 0;
        for (int i = 0; i < byteCount; i++)
        {
            length = (length << 8) | data[offset++];
        }

        return length;
    }

    private static byte[] EncodeDerInteger(byte[] value)
    {
        int firstNonZero = 0;
        while (firstNonZero < value.Length - 1 && value[firstNonZero] == 0)
        {
            firstNonZero++;
        }

        int length = value.Length - firstNonZero;
        bool needsLeadingZero = (value[firstNonZero] & 0x80) != 0;
        int integerLength = length + (needsLeadingZero ? 1 : 0);

        byte[] lengthEncoding = EncodeDerLength(integerLength);
        byte[] result = new byte[1 + lengthEncoding.Length + integerLength];

        int offset = 0;
        result[offset++] = 0x02;
        Buffer.BlockCopy(lengthEncoding, 0, result, offset, lengthEncoding.Length);
        offset += lengthEncoding.Length;

        if (needsLeadingZero)
        {
            result[offset++] = 0x00;
        }

        Buffer.BlockCopy(value, firstNonZero, result, offset, length);
        return result;
    }

    private static byte[] EncodeDerLength(int length)
    {
        if (length < 0x80)
        {
            return new[] { (byte)length };
        }

        if (length <= 0xFF)
        {
            return new[] { (byte)0x81, (byte)length };
        }

        return new[] { (byte)0x82, (byte)(length >> 8), (byte)length };
    }

    private static void CopyIntToFixed(byte[] integerBytes, byte[] destination, int destinationOffset, int fieldSize)
    {
        int sourceOffset = 0;
        while (sourceOffset < integerBytes.Length - 1 && integerBytes[sourceOffset] == 0)
        {
            sourceOffset++;
        }

        int length = integerBytes.Length - sourceOffset;
        if (length > fieldSize)
        {
            sourceOffset += length - fieldSize;
            length = fieldSize;
        }

        Buffer.BlockCopy(integerBytes, sourceOffset, destination, destinationOffset + fieldSize - length, length);
    }

    [Test]
    public void ImportRejectsPrivateKeyOfAnotherKey()
    {
        using var platform = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        ECParameters mixed = platform.ExportParameters(false);
        mixed.D = other.ExportParameters(true).D;
        using var managed = Managed.ECDsa.Create();

        Assert.Throws<CryptographicException>(() => platform.ImportParameters(mixed));
        Assert.Throws<CryptographicException>(() => managed.ImportParameters(mixed));
    }
}
#endif

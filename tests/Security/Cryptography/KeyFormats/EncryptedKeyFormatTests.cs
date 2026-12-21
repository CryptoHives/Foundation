// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.KeyFormats;

using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.Dsa;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using NUnit.Framework;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Nist;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using AlgorithmIdentifier = Org.BouncyCastle.Asn1.X509.AlgorithmIdentifier;
using CH = CryptoHives.Foundation.Security.Cryptography;
using OS = System.Security.Cryptography;

/// <summary>
/// Password-based encryption tests for the PQC key formats.
/// </summary>
/// <remarks>
/// Covers the PBES2 matrix this library writes, the character-versus-byte password distinction,
/// and the legacy PKCS#12 schemes it only reads. The legacy blobs are produced by BouncyCastle
/// rather than checked in as opaque test data: a generated fixture states which scheme it is
/// exercising, and it doubles as an interop test against a real producer of those files.
/// </remarks>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class EncryptedKeyFormatTests
{
    private const string Pbes2 = "1.2.840.113549.1.5.13";

    // TripleDES with three and two keys, RC2 with 128 and 40 bits.
    private static readonly string[] _legacySchemes =
    [
        "1.2.840.113549.1.12.1.3",
        "1.2.840.113549.1.12.1.4",
        "1.2.840.113549.1.12.1.5",
        "1.2.840.113549.1.12.1.6",
    ];

    private static readonly string[] _allSchemes = [Pbes2, .. _legacySchemes];

    /// <summary>
    /// Gets every combination the exporter can express.
    /// </summary>
    /// <remarks>
    /// Exhaustive rather than sampled, and it can be: both axes are closed enums, so this is the
    /// entire matrix - twelve cases - not a selection from an open set.
    /// </remarks>
    public static IEnumerable<TestCaseData> Pbes2Combinations()
    {
        foreach (PbeEncryptionAlgorithm cipher in new[]
        {
            PbeEncryptionAlgorithm.Aes128Cbc,
            PbeEncryptionAlgorithm.Aes192Cbc,
            PbeEncryptionAlgorithm.Aes256Cbc,
        })
        {
            foreach (Pbkdf2Prf prf in new[]
            {
                Pbkdf2Prf.HmacSha1,
                Pbkdf2Prf.HmacSha256,
                Pbkdf2Prf.HmacSha384,
                Pbkdf2Prf.HmacSha512,
            })
            {
                yield return new TestCaseData(cipher, prf).SetName($"{cipher}_{prf}");
            }
        }
    }

    [Test]
    [TestCaseSource(nameof(Pbes2Combinations))]
    public void Pbes2_RoundTrips(PbeEncryptionAlgorithm cipher, Pbkdf2Prf prf)
    {
        var parameters = new PbeOptions(cipher, prf, 1024);
        using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44);

        byte[] encrypted = key.ExportEncryptedPkcs8PrivateKey("correct horse", parameters);
        KeyFormatAssert.IsPbes2(encrypted);

        using var imported = MLDsa.ImportEncryptedPkcs8PrivateKey("correct horse".AsSpan(), encrypted);
        Assert.That(imported.ExportMLDsaPrivateSeed(), Is.EqualTo(key.ExportMLDsaPrivateSeed()));
    }

    [Test]
    public void ByteAndCharacterPasswordsAreNotInterchangeable()
    {
        var parameters = new PbeOptions(
            PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 1024);
        using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44);

        // "abc" as characters is UTF-8 encoded before the KDF sees it; the byte overload passes
        // its input through untouched. For pure ASCII the two happen to coincide, so use a
        // password where the encodings genuinely differ.
        byte[] rawPassword = [0x00, 0xFF, 0x10];
        byte[] encrypted = key.ExportEncryptedPkcs8PrivateKey(rawPassword, parameters);

        using var roundTripped = MLDsa.ImportEncryptedPkcs8PrivateKey(rawPassword, encrypted);
        Assert.That(roundTripped.ExportMLDsaPrivateSeed(), Is.EqualTo(key.ExportMLDsaPrivateSeed()),
            "a byte password must round-trip through the byte overload");

        Assert.That(
            () => MLDsa.ImportEncryptedPkcs8PrivateKey("\u0000\u00ff\u0010".AsSpan(), encrypted),
            Throws.InstanceOf<OS.CryptographicException>(),
            "the same code points as characters are UTF-8 encoded, so they must not decrypt it");
    }

    [Test]
    public void AsciiPasswordWorksThroughEitherOverload()
    {
        var parameters = new PbeOptions(
            PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 1024);
        using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44);

        byte[] encrypted = key.ExportEncryptedPkcs8PrivateKey("abc", parameters);

        // UTF-8 of "abc" is the same three bytes, so this is not a contradiction of the test
        // above - it is the reason that test needed a non-ASCII password to make its point.
        using var viaBytes = MLDsa.ImportEncryptedPkcs8PrivateKey("abc"u8, encrypted);
        Assert.That(viaBytes.ExportMLDsaPrivateSeed(), Is.EqualTo(key.ExportMLDsaPrivateSeed()));
    }

    [Test]
    public void EmptyPasswordRoundTrips()
    {
        var parameters = new PbeOptions(
            PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 1024);
        using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44);

        byte[] encrypted = key.ExportEncryptedPkcs8PrivateKey(string.Empty, parameters);
        using var imported = MLDsa.ImportEncryptedPkcs8PrivateKey(string.Empty.AsSpan(), encrypted);

        Assert.That(imported.ExportMLDsaPrivateSeed(), Is.EqualTo(key.ExportMLDsaPrivateSeed()));
    }

    [Test]
    public void ConstructorRejectsWhatCannotBeEncoded()
    {
        // These used to be export-time CryptographicExceptions - one for TripleDes3KeyPkcs12, one
        // for an Unknown cipher, one for an unsupported PRF such as MD5. Two of those three can no
        // longer be written down at all, because neither enum offers the value, and the third now
        // fails where the mistake is made rather than several calls later.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                () => new PbeOptions(PbeEncryptionAlgorithm.Unknown, Pbkdf2Prf.HmacSha256, 1024),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(
                () => new PbeOptions(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.Unknown, 1024),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(
                () => new PbeOptions((PbeEncryptionAlgorithm)99, Pbkdf2Prf.HmacSha256, 1024),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(
                () => new PbeOptions(PbeEncryptionAlgorithm.Aes256Cbc, (Pbkdf2Prf)99, 1024),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(
                () => new PbeOptions(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 0),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
        }
    }

    [TestCaseSource(nameof(_legacySchemes))]
    public void LegacyPkcs12Scheme_IsReadable(string scheme)
    {
        using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44);

        using var imported = MLDsa.ImportEncryptedPkcs8PrivateKey("legacy-password".AsSpan(), EncryptLegacy(scheme, key));

        // Compare the public key rather than the seed: BouncyCastle re-encodes the PKCS#8 from its
        // own key object, and which arm of the CHOICE it picks is its business, not this test's.
        Assert.That(imported.ExportMLDsaPublicKey(), Is.EqualTo(key.ExportMLDsaPublicKey()));
    }

    public static IEnumerable<TestCaseData> LegacyFiles()
    {
        using Stream stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Cryptography.Tests.TestData.legacy-pkcs8.json")!;
        using JsonDocument document = JsonDocument.Parse(stream);
        foreach (JsonElement file in document.RootElement.GetProperty("files").EnumerateArray())
        {
            yield return new TestCaseData(
                file.GetProperty("password").GetString()!,
                file.GetProperty("encrypted").GetString()!,
                file.GetProperty("plain").GetString()!).SetArgDisplayNames(file.GetProperty("name").GetString()!);
        }
    }

    [TestCaseSource(nameof(LegacyFiles))]
    public void FileOfOtherSoftwareIsReadable(string password, string encrypted, string plain)
    {
        byte[] result = EncryptedPkcs8.Read(TestHelpers.FromHexString(encrypted), PbePassword.FromChars(password.AsSpan()));

        Assert.That(result, Is.EqualTo(TestHelpers.FromHexString(plain)));
    }

    [TestCaseSource(nameof(_legacySchemes))]
    public void LegacyPkcs12Scheme_EmptyPasswordOfBouncyCastleIsReadable(string scheme)
    {
        using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44);

        using var imported = MLDsa.ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char>.Empty, EncryptLegacy(scheme, key, ""));

        Assert.That(imported.ExportMLDsaPublicKey(), Is.EqualTo(key.ExportMLDsaPublicKey()));
    }

    [TestCaseSource(nameof(_legacySchemes))]
    public void LegacyPkcs12Scheme_EveryChangeOfThePadByteLooksTheSame(string scheme)
    {
        using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44);
        byte[] ciphertext = EncryptedPrivateKeyInfo.GetInstance(EncryptLegacy(scheme, key, iterations: 1)).GetEncryptedData();
        string expected = EncryptedPkcs8.DecryptionFailed().Message;

        using (Assert.EnterMultipleScope())
        {
            for (int change = 1; change <= 255; change++)
            {
                // CBC applies a change of the second last block to the last plaintext block.
                byte[] changed = (byte[])ciphertext.Clone();
                changed[^9] ^= (byte)change;

                Assert.That(
                    () => MLDsa.ImportEncryptedPkcs8PrivateKey("legacy-password".AsSpan(), EncodeLegacy(scheme, 1, changed)),
                    Throws.InstanceOf<OS.CryptographicException>().With.Message.EqualTo(expected), $"{change}");
            }

            for (int length = 8; length < ciphertext.Length; length += 8)
            {
                byte[] truncated = ciphertext.AsSpan(0, length).ToArray();
                Assert.That(
                    () => MLDsa.ImportEncryptedPkcs8PrivateKey("legacy-password".AsSpan(), EncodeLegacy(scheme, 1, truncated)),
                    Throws.InstanceOf<OS.CryptographicException>().With.Message.EqualTo(expected), $"{length} bytes");
            }
        }
    }

    [Test]
    public void LegacyPkcs12Scheme_InvalidLengthThrows(
        [ValueSource(nameof(_legacySchemes))] string scheme, [Values(0, 7, 9)] int length)
    {
        Assert.That(
            () => MLDsa.ImportEncryptedPkcs8PrivateKey("pw".AsSpan(), EncodeLegacy(scheme, 1, new byte[length])),
            Throws.InstanceOf<OS.CryptographicException>().With.Message.Contains("length"));
    }

    // The limit is shared by the blocks for the key and the one for the IV.
    [TestCase("1.2.840.113549.1.12.1.3", 3_333_334)]
    [TestCase("1.2.840.113549.1.12.1.6", 5_000_001)]
    [TestCase("1.2.840.113549.1.12.1.6", int.MaxValue)]
    [TestCase("1.2.840.113549.1.12.1.6", 0)]
    [TestCase("1.2.840.113549.1.12.1.6", -1)]
    public void LegacyPkcs12Scheme_InvalidIterationsThrow(string scheme, int iterations)
    {
        Assert.That(
            () => MLDsa.ImportEncryptedPkcs8PrivateKey("pw".AsSpan(), EncodeLegacy(scheme, iterations, new byte[8])),
            Throws.InstanceOf<OS.CryptographicException>().With.Message.Contains("iteration"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(10_000_001)]
    [TestCase(int.MaxValue)]
    public void Pbes2_InvalidIterationsThrow(int iterations)
    {
        var scheme = new PbeS2Parameters(
            new KeyDerivationFunc(
                PkcsObjectIdentifiers.IdPbkdf2,
                new Pbkdf2Params(new byte[8], iterations, new AlgorithmIdentifier(PkcsObjectIdentifiers.IdHmacWithSha256))),
            new EncryptionScheme(NistObjectIdentifiers.IdAes256Cbc, new DerOctetString(new byte[16])));
        byte[] encoded = new EncryptedPrivateKeyInfo(
            new AlgorithmIdentifier(PkcsObjectIdentifiers.IdPbeS2, scheme), new byte[16]).GetDerEncoded();

        Assert.That(
            () => MLDsa.ImportEncryptedPkcs8PrivateKey("pw".AsSpan(), encoded),
            Throws.InstanceOf<OS.CryptographicException>().With.Message.Contains("iteration"));
    }

    [Test]
    public void IterationBudgetIsSharedByDerivations()
    {
        int budget = 10_000_000;

        EncryptedPkcs8.SpendIterations(4_000_000, ref budget);
        EncryptedPkcs8.SpendIterations(2_000_000, ref budget, derivedBlocks: 2);
        Assert.That(budget, Is.EqualTo(2_000_000));

        Assert.Throws<OS.CryptographicException>(() => EncryptedPkcs8.SpendIterations(1_000_001, ref budget, derivedBlocks: 2));
        Assert.Throws<OS.CryptographicException>(() => EncryptedPkcs8.SpendIterations(0, ref budget));
        Assert.That(budget, Is.EqualTo(2_000_000));

        EncryptedPkcs8.SpendIterations(2_000_000, ref budget);
        Assert.That(budget, Is.Zero);
    }

    [TestCase(Pbkdf2Prf.HmacSha256, 10_000_001)]
    [TestCase(Pbkdf2Prf.HmacSha1, 5_000_001)]
    public void ExportThatCouldNotBeImportedThrows(Pbkdf2Prf prf, int iterations)
    {
        using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44);
        var options = new PbeOptions(PbeEncryptionAlgorithm.Aes256Cbc, prf, iterations);

        Assert.That(
            () => key.ExportEncryptedPkcs8PrivateKey("pw".AsSpan(), options),
            Throws.InstanceOf<OS.CryptographicException>().With.Message.Contains("iteration"));
    }

    [Test]
    public void EveryFailureAfterDecryptionLooksTheSame([ValueSource(nameof(_allSchemes))] string scheme)
    {
        using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44);
        byte[] encoded = scheme == Pbes2
            ? key.ExportEncryptedPkcs8PrivateKey(
                "legacy-password".AsSpan(), new PbeOptions(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 1))
            : EncryptLegacy(scheme, key);

        byte[] badPadding = (byte[])encoded.Clone();
        badPadding[^1] ^= 1;

        // A changed block early in the ciphertext leaves the padding intact.
        byte[] badContent = (byte[])encoded.Clone();
        EncryptedPrivateKeyInfo info = EncryptedPrivateKeyInfo.GetInstance(encoded);
        badContent[encoded.Length - info.GetEncryptedData().Length] ^= 1;

        OS.CryptographicException[] failures =
        [
            Assert.Catch<OS.CryptographicException>(
                () => MLDsa.ImportEncryptedPkcs8PrivateKey("wrong".AsSpan(), encoded))!,
            Assert.Catch<OS.CryptographicException>(
                () => MLDsa.ImportEncryptedPkcs8PrivateKey("legacy-password".AsSpan(), badPadding))!,
            Assert.Catch<OS.CryptographicException>(
                () => MLDsa.ImportEncryptedPkcs8PrivateKey("legacy-password".AsSpan(), badContent))!,
            Assert.Catch<OS.CryptographicException>(
                () => CH.Kem.MLKem.ImportEncryptedPkcs8PrivateKey("legacy-password".AsSpan(), encoded))!,
        ];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(failures, Has.All.Property(nameof(Exception.Message)).EqualTo(failures[0].Message));
            Assert.That(failures, Has.All.Property(nameof(Exception.InnerException)).Null);
        }
    }

    [Test]
    public void UnsupportedScheme_ReportsTheOid()
    {
        // A well-formed EncryptedPrivateKeyInfo whose scheme we do not implement: the message
        // should name it rather than failing as a generic parse error.
        var writer = new System.Formats.Asn1.AsnWriter(System.Formats.Asn1.AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier("1.2.840.113549.1.5.3"); // pbeWithMD5AndDES-CBC
            }

            writer.WriteOctetString([1, 2, 3, 4]);
        }

        Assert.That(
            () => MLDsa.ImportEncryptedPkcs8PrivateKey("pw".AsSpan(), writer.Encode()),
            Throws.InstanceOf<OS.CryptographicException>().With.Message.Contains("1.2.840.113549.1.5.3"));
    }

    private static byte[] EncryptLegacy(
        string scheme, MLDsa key, string password = "legacy-password", int iterations = 2048) =>
        EncryptedPrivateKeyInfoFactory.CreateEncryptedPrivateKeyInfo(
            new DerObjectIdentifier(scheme),
            password.ToCharArray(),
            salt: new byte[8],
            iterationCount: iterations,
            PrivateKeyFactory.CreateKey(key.ExportPkcs8PrivateKey())).GetDerEncoded();

    private static byte[] EncodeLegacy(string scheme, int iterations, byte[] ciphertext) =>
        new EncryptedPrivateKeyInfo(
            new AlgorithmIdentifier(new DerObjectIdentifier(scheme), new Pkcs12PbeParams(new byte[8], iterations)),
            ciphertext).GetDerEncoded();
}

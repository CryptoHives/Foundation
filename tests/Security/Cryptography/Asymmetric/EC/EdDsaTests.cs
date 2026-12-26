// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.EC;

using Cryptography.Tests.KeyFormats;
using CryptoHives.Foundation.Security.Cryptography;
using NUnit.Framework;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;
using Ed25519 = CryptoHives.Foundation.Security.Cryptography.Asymmetric.Ed25519;
using Ed448 = CryptoHives.Foundation.Security.Cryptography.Asymmetric.Ed448;
using PbeEncryptionAlgorithm = CryptoHives.Foundation.Security.Cryptography.PbeEncryptionAlgorithm;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class Ed25519Tests : EdDsaTests<Ed25519>
{
    protected override string Oid => "1.3.101.112";
    protected override int Size => 32;

    // y = 2 is not on the curve; p and p + 1 are not reduced; x = 0 has no negative.
    protected override string[] InvalidPoints => [
        "0200000000000000000000000000000000000000000000000000000000000000",
        "edffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f",
        "eeffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f",
        "0100000000000000000000000000000000000000000000000000000000000080"];

    protected override ISigner Signer => new Ed25519Signer();
    protected override Ed25519 Generate() => Ed25519.GenerateKey();
    protected override Ed25519 ImportPrivate(byte[] source) => Ed25519.ImportPrivateKey(source);
    protected override Ed25519 ImportPublic(byte[] source) => Ed25519.ImportPublicKey(source);
    protected override byte[] ExportPrivate(Ed25519 key) => key.ExportPrivateKey();
    protected override byte[] ExportPublic(Ed25519 key) => key.ExportPublicKey();
    protected override Ed25519 ImportSpki(byte[] source) => Ed25519.ImportSubjectPublicKeyInfo(source);
    protected override byte[] ExportSpki(Ed25519 key) => key.ExportSubjectPublicKeyInfo();
    protected override Ed25519 ImportPkcs8(byte[] source) => Ed25519.ImportPkcs8PrivateKey(source);
    protected override byte[] ExportPkcs8(Ed25519 key) => key.ExportPkcs8PrivateKey();
    protected override Ed25519 ImportEncrypted(byte[] source, string password) =>
        Ed25519.ImportEncryptedPkcs8PrivateKey(password.AsSpan(), source);
    protected override byte[] ExportEncrypted(Ed25519 key, string password) =>
        key.ExportEncryptedPkcs8PrivateKey(password.AsSpan(), Pbe);
    protected override Ed25519 ImportPem(string source) => Ed25519.ImportFromPem(source.AsSpan());
    protected override Ed25519 ImportEncryptedPem(string source, string password) =>
        Ed25519.ImportFromEncryptedPem(source.AsSpan(), password.AsSpan());
    protected override string ExportEncryptedPem(Ed25519 key, string password) =>
        key.ExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), Pbe);
    protected override string ExportPublicPem(Ed25519 key) => key.ExportSubjectPublicKeyInfoPem();
    protected override string ExportPrivatePem(Ed25519 key) =>
        KeyFormatAssert.PrivateKeyPem(key.GetPkcs8PrivateKeyPemSize(), key.TryExportPkcs8PrivateKeyPem);
    protected override void ExportPrivate(Ed25519 key, Span<byte> destination) => key.ExportPrivateKey(destination);
    protected override void ExportPublic(Ed25519 key, Span<byte> destination) => key.ExportPublicKey(destination);
    protected override bool TryExportSpki(Ed25519 key, Span<byte> destination, out int bytesWritten) =>
        key.TryExportSubjectPublicKeyInfo(destination, out bytesWritten);
    protected override bool TryExportPkcs8(Ed25519 key, Span<byte> destination, out int bytesWritten) =>
        key.TryExportPkcs8PrivateKey(destination, out bytesWritten);
    protected override int GetPublicPemSize(Ed25519 key) => key.GetSubjectPublicKeyInfoPemSize();
    protected override bool TryExportPublicPem(Ed25519 key, Span<char> destination, out int charsWritten) =>
        key.TryExportSubjectPublicKeyInfoPem(destination, out charsWritten);
    protected override Ed25519 ImportEncrypted(byte[] source, byte[] password) =>
        Ed25519.ImportEncryptedPkcs8PrivateKey(password, source);
    protected override byte[] ExportEncrypted(Ed25519 key, byte[] password) => key.ExportEncryptedPkcs8PrivateKey(password, Pbe);
    protected override Ed25519 ImportEncryptedPem(string source, byte[] password) =>
        Ed25519.ImportFromEncryptedPem(source, password);
    protected override string ExportEncryptedPem(Ed25519 key, byte[] password) => key.ExportEncryptedPkcs8PrivateKeyPem(password, Pbe);
    protected override bool TryExportEncrypted(Ed25519 key, string password, Span<byte> destination, out int bytesWritten) =>
        key.TryExportEncryptedPkcs8PrivateKey(password.AsSpan(), Pbe, destination, out bytesWritten);
    protected override bool TryExportEncrypted(Ed25519 key, byte[] password, Span<byte> destination, out int bytesWritten) =>
        key.TryExportEncryptedPkcs8PrivateKey(password, Pbe, destination, out bytesWritten);
    protected override bool TryExportEncryptedPem(Ed25519 key, string password, Span<char> destination, out int charsWritten) =>
        key.TryExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), Pbe, destination, out charsWritten);
    protected override bool TryExportEncryptedPem(Ed25519 key, byte[] password, Span<char> destination, out int charsWritten) =>
        key.TryExportEncryptedPkcs8PrivateKeyPem(password, Pbe, destination, out charsWritten);
    protected override byte[] Sign(Ed25519 key, byte[] data) => key.SignData(data);
    protected override void Sign(Ed25519 key, ReadOnlySpan<byte> data, Span<byte> destination) => key.SignData(data, destination);
    protected override bool Verify(Ed25519 key, byte[] data, byte[] signature) => key.VerifyData(data, signature);
    protected override bool VerifySpans(Ed25519 key, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature) => key.VerifyData(data, signature);
}

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class Ed448Tests : EdDsaTests<Ed448>
{
    protected override string Oid => "1.3.101.113";
    protected override int Size => 57;

    // p and p + 1 are not reduced; x = 0 has no negative; the last byte has only the sign.
    protected override string[] InvalidPoints => [
        "fffffffffffffffffffffffffffffffffffffffffffffffffffffffffeffffffffffffffffffffffffffffffffffffffffffffffffffffff00",
        "00000000000000000000000000000000000000000000000000000000ffffffffffffffffffffffffffffffffffffffffffffffffffffffff00",
        "010000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000080",
        "010000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000001"];

    protected override ISigner Signer => new Ed448Signer([]);
    protected override Ed448 Generate() => Ed448.GenerateKey();
    protected override Ed448 ImportPrivate(byte[] source) => Ed448.ImportPrivateKey(source);
    protected override Ed448 ImportPublic(byte[] source) => Ed448.ImportPublicKey(source);
    protected override byte[] ExportPrivate(Ed448 key) => key.ExportPrivateKey();
    protected override byte[] ExportPublic(Ed448 key) => key.ExportPublicKey();
    protected override Ed448 ImportSpki(byte[] source) => Ed448.ImportSubjectPublicKeyInfo(source);
    protected override byte[] ExportSpki(Ed448 key) => key.ExportSubjectPublicKeyInfo();
    protected override Ed448 ImportPkcs8(byte[] source) => Ed448.ImportPkcs8PrivateKey(source);
    protected override byte[] ExportPkcs8(Ed448 key) => key.ExportPkcs8PrivateKey();
    protected override Ed448 ImportEncrypted(byte[] source, string password) =>
        Ed448.ImportEncryptedPkcs8PrivateKey(password.AsSpan(), source);
    protected override byte[] ExportEncrypted(Ed448 key, string password) =>
        key.ExportEncryptedPkcs8PrivateKey(password.AsSpan(), Pbe);
    protected override Ed448 ImportPem(string source) => Ed448.ImportFromPem(source.AsSpan());
    protected override Ed448 ImportEncryptedPem(string source, string password) =>
        Ed448.ImportFromEncryptedPem(source.AsSpan(), password.AsSpan());
    protected override string ExportEncryptedPem(Ed448 key, string password) =>
        key.ExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), Pbe);
    protected override string ExportPublicPem(Ed448 key) => key.ExportSubjectPublicKeyInfoPem();
    protected override string ExportPrivatePem(Ed448 key) =>
        KeyFormatAssert.PrivateKeyPem(key.GetPkcs8PrivateKeyPemSize(), key.TryExportPkcs8PrivateKeyPem);
    protected override void ExportPrivate(Ed448 key, Span<byte> destination) => key.ExportPrivateKey(destination);
    protected override void ExportPublic(Ed448 key, Span<byte> destination) => key.ExportPublicKey(destination);
    protected override bool TryExportSpki(Ed448 key, Span<byte> destination, out int bytesWritten) =>
        key.TryExportSubjectPublicKeyInfo(destination, out bytesWritten);
    protected override bool TryExportPkcs8(Ed448 key, Span<byte> destination, out int bytesWritten) =>
        key.TryExportPkcs8PrivateKey(destination, out bytesWritten);
    protected override int GetPublicPemSize(Ed448 key) => key.GetSubjectPublicKeyInfoPemSize();
    protected override bool TryExportPublicPem(Ed448 key, Span<char> destination, out int charsWritten) =>
        key.TryExportSubjectPublicKeyInfoPem(destination, out charsWritten);
    protected override Ed448 ImportEncrypted(byte[] source, byte[] password) =>
        Ed448.ImportEncryptedPkcs8PrivateKey(password, source);
    protected override byte[] ExportEncrypted(Ed448 key, byte[] password) => key.ExportEncryptedPkcs8PrivateKey(password, Pbe);
    protected override Ed448 ImportEncryptedPem(string source, byte[] password) =>
        Ed448.ImportFromEncryptedPem(source, password);
    protected override string ExportEncryptedPem(Ed448 key, byte[] password) => key.ExportEncryptedPkcs8PrivateKeyPem(password, Pbe);
    protected override bool TryExportEncrypted(Ed448 key, string password, Span<byte> destination, out int bytesWritten) =>
        key.TryExportEncryptedPkcs8PrivateKey(password.AsSpan(), Pbe, destination, out bytesWritten);
    protected override bool TryExportEncrypted(Ed448 key, byte[] password, Span<byte> destination, out int bytesWritten) =>
        key.TryExportEncryptedPkcs8PrivateKey(password, Pbe, destination, out bytesWritten);
    protected override bool TryExportEncryptedPem(Ed448 key, string password, Span<char> destination, out int charsWritten) =>
        key.TryExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), Pbe, destination, out charsWritten);
    protected override bool TryExportEncryptedPem(Ed448 key, byte[] password, Span<char> destination, out int charsWritten) =>
        key.TryExportEncryptedPkcs8PrivateKeyPem(password, Pbe, destination, out charsWritten);
    protected override byte[] Sign(Ed448 key, byte[] data) => key.SignData(data);
    protected override void Sign(Ed448 key, ReadOnlySpan<byte> data, Span<byte> destination) => key.SignData(data, destination);
    protected override bool Verify(Ed448 key, byte[] data, byte[] signature) => key.VerifyData(data, signature);
    protected override bool VerifySpans(Ed448 key, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature) => key.VerifyData(data, signature);

    [Test]
    public void ContextIsPartOfTheSignature()
    {
        byte[] data = [1, 2, 3];
        using Ed448 key = Generate();
        foreach (int length in new[] { 0, 1, 255 })
        {
            byte[] context = new byte[length];
            byte[] other = new byte[length + 1];
            var verifier = new Ed448Signer(context);
            verifier.Init(false, PublicKeyFactory.CreateKey(key.ExportSubjectPublicKeyInfo()));
            verifier.BlockUpdate(data, 0, data.Length);

            byte[] signature = key.SignData(data, context);

            Assert.That(verifier.VerifySignature(signature), Is.True);
            Assert.That(key.VerifyData(data, signature, context), Is.True);
            if (length < 255) Assert.That(key.VerifyData(data, signature, other), Is.False);
        }
    }

    [Test]
    public void LongContextIsRejected()
    {
        byte[] data = [1, 2, 3];
        using Ed448 key = Generate();

        Assert.Throws<ArgumentException>(() => key.SignData(data, new byte[256]));
        Assert.Throws<ArgumentException>(() => key.VerifyData(data, new byte[Ed448.SignatureSizeInBytes], new byte[256]));
    }
}

/// <summary>
/// The tests of both signature types.
/// </summary>
/// <typeparam name="TKey">The key type.</typeparam>
public abstract class EdDsaTests<TKey> where TKey : class, IDisposable
{
    private const string Password = "pässwörd €";

    private protected static readonly PbeOptions Pbe = new(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 1000);

    protected abstract string Oid { get; }
    protected abstract int Size { get; }
    protected abstract string[] InvalidPoints { get; }
    protected abstract ISigner Signer { get; }

    protected abstract TKey Generate();
    protected abstract TKey ImportPrivate(byte[] source);
    protected abstract TKey ImportPublic(byte[] source);
    protected abstract byte[] ExportPrivate(TKey key);
    protected abstract byte[] ExportPublic(TKey key);
    protected abstract byte[] Sign(TKey key, byte[] data);
    protected abstract void Sign(TKey key, ReadOnlySpan<byte> data, Span<byte> destination);
    protected abstract bool Verify(TKey key, byte[] data, byte[] signature);
    protected abstract bool VerifySpans(TKey key, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature);
    protected abstract TKey ImportSpki(byte[] source);
    protected abstract byte[] ExportSpki(TKey key);
    protected abstract TKey ImportPkcs8(byte[] source);
    protected abstract byte[] ExportPkcs8(TKey key);
    protected abstract TKey ImportEncrypted(byte[] source, string password);
    protected abstract byte[] ExportEncrypted(TKey key, string password);
    protected abstract TKey ImportPem(string source);
    protected abstract TKey ImportEncryptedPem(string source, string password);
    protected abstract string ExportEncryptedPem(TKey key, string password);
    protected abstract string ExportPublicPem(TKey key);
    protected abstract string ExportPrivatePem(TKey key);
    protected abstract void ExportPrivate(TKey key, Span<byte> destination);
    protected abstract void ExportPublic(TKey key, Span<byte> destination);
    protected abstract bool TryExportSpki(TKey key, Span<byte> destination, out int bytesWritten);
    protected abstract bool TryExportPkcs8(TKey key, Span<byte> destination, out int bytesWritten);
    protected abstract int GetPublicPemSize(TKey key);
    protected abstract bool TryExportPublicPem(TKey key, Span<char> destination, out int charsWritten);
    protected abstract TKey ImportEncrypted(byte[] source, byte[] password);
    protected abstract byte[] ExportEncrypted(TKey key, byte[] password);
    protected abstract TKey ImportEncryptedPem(string source, byte[] password);
    protected abstract string ExportEncryptedPem(TKey key, byte[] password);
    protected abstract bool TryExportEncrypted(TKey key, string password, Span<byte> destination, out int bytesWritten);
    protected abstract bool TryExportEncrypted(TKey key, byte[] password, Span<byte> destination, out int bytesWritten);
    protected abstract bool TryExportEncryptedPem(TKey key, string password, Span<char> destination, out int charsWritten);
    protected abstract bool TryExportEncryptedPem(TKey key, byte[] password, Span<char> destination, out int charsWritten);

    [Test]
    public void InvalidPointsAreRejected()
    {
        foreach (string point in InvalidPoints)
        {
            Assert.Throws<CryptographicException>(() => ImportPublic(TestHelpers.FromHexString(point)), point);
        }
    }

    [Test]
    public void ChangedSignatureKeyOrDataIsRejected()
    {
        byte[] data = [1, 2, 3];
        using TKey key = Generate();
        using TKey other = Generate();
        byte[] signature = Sign(key, data);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Verify(key, data, signature), Is.True);
            Assert.That(Verify(other, data, signature), Is.False);
            Assert.That(Verify(key, [1, 2], signature), Is.False);
            Assert.That(Verify(key, data, [.. signature, 0]), Is.False);
            Assert.That(Verify(key, data, signature.AsSpan(1).ToArray()), Is.False);
            for (int i = 0; i < signature.Length; i++)
            {
                Assert.That(Verify(key, data, Change(signature, i)), Is.False, $"byte {i}");
            }
        }
    }

    [Test]
    public void OverlappingDestinationGivesTheSameSignature()
    {
        byte[] buffer = new byte[3 * Size];
        using TKey key = Generate();
        byte[] signature = Sign(key, buffer);

        Sign(key, buffer, buffer.AsSpan(1, 2 * Size));

        Assert.That(buffer.AsSpan(1, 2 * Size).ToArray(), Is.EqualTo(signature));
    }

    [Test]
    public void BouncyCastleAgrees()
    {
        using TKey key = Generate();
        AsymmetricKeyParameter privateKey = PrivateKeyFactory.CreateKey(ExportPkcs8(key));
        AsymmetricKeyParameter publicKey = PublicKeyFactory.CreateKey(ExportSpki(key));
        using TKey imported = ImportPkcs8(PrivateKeyInfoFactory.CreatePrivateKeyInfo(privateKey).GetDerEncoded());
        using TKey importedPublic = ImportSpki(SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(publicKey).GetDerEncoded());

        Assert.That(ExportPrivate(imported), Is.EqualTo(ExportPrivate(key)));
        Assert.That(ExportPublic(importedPublic), Is.EqualTo(ExportPublic(key)));
        for (int length = 0; length < 32; length++)
        {
            byte[] data = new byte[length];
            ISigner signer = Signer;
            signer.Init(true, privateKey);
            signer.BlockUpdate(data, 0, data.Length);
            byte[] signature = signer.GenerateSignature();

            Assert.That(Sign(key, data), Is.EqualTo(signature));
            Assert.That(Verify(importedPublic, data, signature), Is.True);
        }
    }

    [Test]
    public void EveryFormatRoundTrips()
    {
        using TKey key = Generate();
        byte[] privateKey = ExportPrivate(key);

        byte[] blob = KeyFormatAssert.IsPkcs8(ExportPkcs8(key), Oid);
        Assert.That(blob, Is.EqualTo((byte[])[0x04, (byte)Size, .. privateKey]));
        KeyFormatAssert.IsSpki(ExportSpki(key), Oid, ExportPublic(key));
        KeyFormatAssert.IsPem(ExportPublicPem(key), "PUBLIC KEY");
        KeyFormatAssert.IsPbes2(ExportEncrypted(key, Password));

        foreach (TKey imported in new[] {
            ImportPrivate(privateKey),
            ImportPkcs8(ExportPkcs8(key)),
            ImportPem(ExportPrivatePem(key)),
            ImportEncrypted(ExportEncrypted(key, Password), Password),
            ImportEncryptedPem(ExportEncryptedPem(key, Password), Password) })
        {
            Assert.That(ExportPrivate(imported), Is.EqualTo(privateKey));
            Assert.That(ExportPublic(imported), Is.EqualTo(ExportPublic(key)));
            imported.Dispose();
        }

        foreach (TKey imported in new[] { ImportSpki(ExportSpki(key)), ImportPem(ExportPublicPem(key)) })
        {
            Assert.That(ExportPublic(imported), Is.EqualTo(ExportPublic(key)));
            imported.Dispose();
        }
    }

    [Test]
    public void PublicKeyHasNoPrivateOperations()
    {
        using TKey key = Generate();
        using TKey publicKey = ImportPublic(ExportPublic(key));

        Assert.Throws<CryptographicException>(() => ExportPrivate(publicKey));
        Assert.Throws<CryptographicException>(() => ExportPkcs8(publicKey));
        Assert.Throws<CryptographicException>(() => ExportEncrypted(publicKey, Password));
        Assert.Throws<CryptographicException>(() => Sign(publicKey, [1]));
    }

    [Test]
    public void WrongLengthsAreRejected()
    {
        using TKey key = Generate();

        foreach (int length in new[] { 0, Size - 1, Size + 1 })
        {
            Assert.Throws<ArgumentException>(() => ImportPrivate(new byte[length]));
            Assert.Throws<ArgumentException>(() => ImportPublic(new byte[length]));
            Assert.Throws<ArgumentException>(() => Sign(key, new byte[1], new byte[length]));
        }

        Assert.Throws<ArgumentNullException>(() => ImportPrivate(null!));
        Assert.Throws<ArgumentNullException>(() => ImportPublic(null!));
        Assert.Throws<ArgumentNullException>(() => Sign(key, null!));
        Assert.Throws<ArgumentNullException>(() => Verify(key, null!, new byte[1]));
        Assert.Throws<ArgumentNullException>(() => Verify(key, new byte[1], null!));
        Assert.Throws<ArgumentNullException>(() => ImportSpki(null!));
        Assert.Throws<ArgumentNullException>(() => ImportPkcs8(null!));
    }

    [Test]
    public void SpanOverloadsMatchTheArrayOverloads()
    {
        byte[] data = [1, 2, 3];
        using TKey key = Generate();
        byte[] privateKey = new byte[Size];
        byte[] publicKey = new byte[Size];
        byte[] signature = new byte[2 * Size];

        ExportPrivate(key, privateKey);
        ExportPublic(key, publicKey);
        Sign(key, data, signature);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(privateKey, Is.EqualTo(ExportPrivate(key)));
            Assert.That(publicKey, Is.EqualTo(ExportPublic(key)));
            Assert.That(signature, Is.EqualTo(Sign(key, data)));
            Assert.That(VerifySpans(key, data, signature), Is.True);
            Assert.Throws<ArgumentException>(() => ExportPrivate(key, new byte[Size - 1]));
            Assert.Throws<ArgumentException>(() => ExportPublic(key, new byte[Size + 1]));
        }

        CryptographicOperations.ZeroMemory(privateKey);
    }

    [Test]
    public void TryExportsMatchTheAllocatingExports()
    {
        using TKey key = Generate();
        byte[] spki = ExportSpki(key);
        byte[] pkcs8 = ExportPkcs8(key);
        string publicPem = ExportPublicPem(key);
        byte[] buffer = new byte[pkcs8.Length + 16];
        char[] chars = new char[GetPublicPemSize(key)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TryExportSpki(key, buffer, out int written), Is.True);
            Assert.That(buffer.AsSpan(0, written).ToArray(), Is.EqualTo(spki));
            Assert.That(TryExportSpki(key, new byte[spki.Length - 1], out _), Is.False);
            Assert.That(TryExportPkcs8(key, buffer, out written), Is.True);
            Assert.That(buffer.AsSpan(0, written).ToArray(), Is.EqualTo(pkcs8));
            Assert.That(TryExportPkcs8(key, new byte[pkcs8.Length - 1], out _), Is.False);
            Assert.That(TryExportPublicPem(key, chars, out int charsWritten), Is.True);
            Assert.That(new string(chars, 0, charsWritten), Is.EqualTo(publicPem));
            Assert.That(TryExportPublicPem(key, new char[charsWritten - 1], out _), Is.False);
        }

        CryptographicOperations.ZeroMemory(buffer);
        CryptographicOperations.ZeroMemory(pkcs8);
    }

    [Test]
    public void BytePasswordsMatchCharacterPasswords()
    {
        byte[] password = Encoding.UTF8.GetBytes(Password);
        using TKey key = Generate();
        byte[] privateKey = ExportPrivate(key);

        foreach (TKey imported in new[] {
            ImportEncrypted(ExportEncrypted(key, password), Password),
            ImportEncrypted(ExportEncrypted(key, Password), password),
            ImportEncryptedPem(ExportEncryptedPem(key, password), Password),
            ImportEncryptedPem(ExportEncryptedPem(key, Password), password) })
        {
            Assert.That(ExportPrivate(imported), Is.EqualTo(privateKey));
            imported.Dispose();
        }

        string pem = ExportEncryptedPem(key, password);
        Assert.Throws<ArgumentNullException>(() => ImportEncryptedPem((string)null!, password));
        Assert.Throws<ArgumentNullException>(() => ImportEncryptedPem(pem, (byte[])null!));
        CryptographicOperations.ZeroMemory(privateKey);
    }

    [Test]
    public void TryEncryptedExportsRoundTrip()
    {
        byte[] password = Encoding.UTF8.GetBytes(Password);
        using TKey key = Generate();
        byte[] privateKey = ExportPrivate(key);
        byte[] buffer = new byte[4096];
        char[] chars = new char[8192];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TryExportEncrypted(key, Password, buffer, out int written), Is.True);
            Assert.That(Decrypt(buffer.AsSpan(0, written).ToArray()), Is.EqualTo(privateKey));
            Assert.That(TryExportEncrypted(key, password, buffer, out written), Is.True);
            Assert.That(Decrypt(buffer.AsSpan(0, written).ToArray()), Is.EqualTo(privateKey));
            Assert.That(TryExportEncrypted(key, Password, new byte[16], out _), Is.False);
            Assert.That(TryExportEncrypted(key, password, new byte[16], out _), Is.False);

            Assert.That(TryExportEncryptedPem(key, Password, chars, out int charsWritten), Is.True);
            Assert.That(DecryptPem(new string(chars, 0, charsWritten)), Is.EqualTo(privateKey));
            Assert.That(TryExportEncryptedPem(key, password, chars, out charsWritten), Is.True);
            Assert.That(DecryptPem(new string(chars, 0, charsWritten)), Is.EqualTo(privateKey));
            Assert.That(TryExportEncryptedPem(key, Password, new char[16], out _), Is.False);
            Assert.That(TryExportEncryptedPem(key, password, new char[16], out _), Is.False);
        }

        CryptographicOperations.ZeroMemory(privateKey);
    }

    [Test]
    public void MalformedEncodingsAreRejected()
    {
        using TKey key = Generate();
        byte[] pkcs8 = ExportPkcs8(key);
        byte[] spki = ExportSpki(key);

        // The last byte of the algorithm identifier, and the header of the private key
        Assert.Throws<CryptographicException>(() => ImportPkcs8(Change(pkcs8, pkcs8.Length - Size - 5)));
        Assert.Throws<CryptographicException>(() => ImportPkcs8(Change(pkcs8, pkcs8.Length - Size - 2)));
        Assert.Throws<CryptographicException>(() => ImportPkcs8(Change(pkcs8, pkcs8.Length - Size - 1)));
        Assert.Throws<CryptographicException>(() => ImportPkcs8([.. pkcs8, 0]));
        Assert.Throws<CryptographicException>(() => ImportSpki(Change(spki, spki.Length - Size - 4)));
        Assert.Throws<CryptographicException>(() => ImportSpki([.. spki, 0]));
        Assert.Throws<CryptographicException>(() => ImportSpki(pkcs8));
        Assert.Throws<CryptographicException>(() => ImportEncrypted(ExportEncrypted(key, Password), "other"));
    }

    [Test]
    public void PemLabelDecidesKind()
    {
        using TKey key = Generate();

        string mislabeled = ExportPrivatePem(key).Replace("PRIVATE KEY", "PUBLIC KEY");

        Assert.Throws<CryptographicException>(() => ImportPem(mislabeled));
        Assert.Throws<ArgumentException>(() => ImportPem(ExportEncryptedPem(key, Password)));
        Assert.Throws<ArgumentException>(() => ImportPem(ExportPublicPem(key) + "\n" + ExportPrivatePem(key)));
        Assert.Throws<ArgumentException>(() => ImportEncryptedPem(ExportPrivatePem(key), Password));
    }

    [Test]
    public void DisposedKeyCannotBeUsed()
    {
        TKey disposed = Generate();
        disposed.Dispose();
        disposed.Dispose();

        Assert.Throws<ObjectDisposedException>(() => ExportPrivate(disposed));
        Assert.Throws<ObjectDisposedException>(() => ExportPublic(disposed));
        Assert.Throws<ObjectDisposedException>(() => ExportPkcs8(disposed));
        Assert.Throws<ObjectDisposedException>(() => Sign(disposed, [1]));
        Assert.Throws<ObjectDisposedException>(() => Verify(disposed, [1], new byte[2 * Size]));
    }

    private byte[] Decrypt(byte[] encrypted)
    {
        using TKey key = ImportEncrypted(encrypted, Password);
        return ExportPrivate(key);
    }

    private byte[] DecryptPem(string pem)
    {
        using TKey key = ImportEncryptedPem(pem, Password);
        return ExportPrivate(key);
    }

    private static byte[] Change(byte[] source, int index)
    {
        byte[] changed = (byte[])source.Clone();
        changed[index] ^= 2;
        return changed;
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.EC;

using Cryptography.Tests.KeyFormats;
using CryptoHives.Foundation.Security.Cryptography;
using NUnit.Framework;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;
using PbeEncryptionAlgorithm = CryptoHives.Foundation.Security.Cryptography.PbeEncryptionAlgorithm;
using X25519DiffieHellman = CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC.X25519DiffieHellman;
using X448DiffieHellman = CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC.X448DiffieHellman;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class X25519DiffieHellmanTests : DiffieHellmanTests<X25519DiffieHellman>
{
    // RFC 7748 section 6.1
    protected override string Oid => "1.3.101.110";
    protected override int Size => 32;
    protected override string AlicePrivate => "77076d0a7318a57d3c16c17251b26645df4c2f87ebc0992ab177fba51db92c2a";
    protected override string AlicePublic => "8520f0098930a754748b7ddcb43ef75a0dbf3a0d26381af4eba4a98eaa9b4e6a";
    protected override string BobPrivate => "5dab087e624a8a4b79e17f8b83800ee66f3bb1292618b6fd1c2f8b27ff88e0eb";
    protected override string BobPublic => "de9edb7d7b7dc1b4d35b61c2ece435373f8343c85b78674dadfc7e146f882b4f";
    protected override string Secret => "4a5d9d5ba4ce2de1728e3bf480350f25e07e21c947d19e3376f09b3c1e161742";

    // 0, 1, p - 1, p, p + 1, and 0 with the bit that is ignored
    protected override string[] SmallOrderPoints => [
        "0000000000000000000000000000000000000000000000000000000000000000",
        "0100000000000000000000000000000000000000000000000000000000000000",
        "ecffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f",
        "edffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f",
        "eeffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f",
        "0000000000000000000000000000000000000000000000000000000000000080"];

    protected override IRawAgreement Agreement => new X25519Agreement();
    protected override X25519DiffieHellman Generate() => X25519DiffieHellman.GenerateKey();
    protected override X25519DiffieHellman ImportPrivate(byte[] source) => X25519DiffieHellman.ImportPrivateKey(source);
    protected override X25519DiffieHellman ImportPublic(byte[] source) => X25519DiffieHellman.ImportPublicKey(source);
    protected override byte[] ExportPrivate(X25519DiffieHellman key) => key.ExportPrivateKey();
    protected override byte[] ExportPublic(X25519DiffieHellman key) => key.ExportPublicKey();
    protected override byte[] Derive(X25519DiffieHellman key, X25519DiffieHellman other) => key.DeriveRawSecretAgreement(other);
    protected override byte[] Derive(X25519DiffieHellman key, byte[] other) => key.DeriveRawSecretAgreement(other);
    protected override void Derive(X25519DiffieHellman key, byte[] other, byte[] destination) =>
        key.DeriveRawSecretAgreement(other, destination);
    protected override X25519DiffieHellman ImportSpki(byte[] source) => X25519DiffieHellman.ImportSubjectPublicKeyInfo(source);
    protected override byte[] ExportSpki(X25519DiffieHellman key) => key.ExportSubjectPublicKeyInfo();
    protected override X25519DiffieHellman ImportPkcs8(byte[] source) => X25519DiffieHellman.ImportPkcs8PrivateKey(source);
    protected override byte[] ExportPkcs8(X25519DiffieHellman key) => key.ExportPkcs8PrivateKey();
    protected override X25519DiffieHellman ImportEncrypted(byte[] source, string password) =>
        X25519DiffieHellman.ImportEncryptedPkcs8PrivateKey(password.AsSpan(), source);
    protected override byte[] ExportEncrypted(X25519DiffieHellman key, string password) =>
        key.ExportEncryptedPkcs8PrivateKey(password.AsSpan(), Pbe);
    protected override X25519DiffieHellman ImportPem(string source) => X25519DiffieHellman.ImportFromPem(source.AsSpan());
    protected override X25519DiffieHellman ImportEncryptedPem(string source, string password) =>
        X25519DiffieHellman.ImportFromEncryptedPem(source.AsSpan(), password.AsSpan());
    protected override string ExportEncryptedPem(X25519DiffieHellman key, string password) =>
        key.ExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), Pbe);
    protected override string ExportPublicPem(X25519DiffieHellman key) => key.ExportSubjectPublicKeyInfoPem();
    protected override string ExportPrivatePem(X25519DiffieHellman key) =>
        KeyFormatAssert.PrivateKeyPem(key.GetPkcs8PrivateKeyPemSize(), key.TryExportPkcs8PrivateKeyPem);
    protected override void ExportPrivate(X25519DiffieHellman key, Span<byte> destination) => key.ExportPrivateKey(destination);
    protected override void ExportPublic(X25519DiffieHellman key, Span<byte> destination) => key.ExportPublicKey(destination);
    protected override void Derive(X25519DiffieHellman key, X25519DiffieHellman other, Span<byte> destination) => key.DeriveRawSecretAgreement(other, destination);
    protected override bool TryExportSpki(X25519DiffieHellman key, Span<byte> destination, out int bytesWritten) =>
        key.TryExportSubjectPublicKeyInfo(destination, out bytesWritten);
    protected override bool TryExportPkcs8(X25519DiffieHellman key, Span<byte> destination, out int bytesWritten) =>
        key.TryExportPkcs8PrivateKey(destination, out bytesWritten);
    protected override int GetPublicPemSize(X25519DiffieHellman key) => key.GetSubjectPublicKeyInfoPemSize();
    protected override bool TryExportPublicPem(X25519DiffieHellman key, Span<char> destination, out int charsWritten) =>
        key.TryExportSubjectPublicKeyInfoPem(destination, out charsWritten);
    protected override X25519DiffieHellman ImportEncrypted(byte[] source, byte[] password) =>
        X25519DiffieHellman.ImportEncryptedPkcs8PrivateKey(password, source);
    protected override byte[] ExportEncrypted(X25519DiffieHellman key, byte[] password) => key.ExportEncryptedPkcs8PrivateKey(password, Pbe);
    protected override X25519DiffieHellman ImportEncryptedPem(string source, byte[] password) =>
        X25519DiffieHellman.ImportFromEncryptedPem(source, password);
    protected override string ExportEncryptedPem(X25519DiffieHellman key, byte[] password) => key.ExportEncryptedPkcs8PrivateKeyPem(password, Pbe);
    protected override bool TryExportEncrypted(X25519DiffieHellman key, string password, Span<byte> destination, out int bytesWritten) =>
        key.TryExportEncryptedPkcs8PrivateKey(password.AsSpan(), Pbe, destination, out bytesWritten);
    protected override bool TryExportEncrypted(X25519DiffieHellman key, byte[] password, Span<byte> destination, out int bytesWritten) =>
        key.TryExportEncryptedPkcs8PrivateKey(password, Pbe, destination, out bytesWritten);
    protected override bool TryExportEncryptedPem(X25519DiffieHellman key, string password, Span<char> destination, out int charsWritten) =>
        key.TryExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), Pbe, destination, out charsWritten);
    protected override bool TryExportEncryptedPem(X25519DiffieHellman key, byte[] password, Span<char> destination, out int charsWritten) =>
        key.TryExportEncryptedPkcs8PrivateKeyPem(password, Pbe, destination, out charsWritten);

#if NET11_0_OR_GREATER
    [Test]
    public void PlatformAgrees()
    {
        if (!System.Security.Cryptography.X25519DiffieHellman.IsSupported) Assert.Ignore("The platform does not support X25519.");

        using X25519DiffieHellman key = Generate();
        using var platform = System.Security.Cryptography.X25519DiffieHellman.ImportPkcs8PrivateKey(key.ExportPkcs8PrivateKey());
        using var other = System.Security.Cryptography.X25519DiffieHellman.GenerateKey();
        using X25519DiffieHellman decrypted = ImportEncrypted(
            platform.ExportEncryptedPkcs8PrivateKey(
                "password",
                new PbeParameters(System.Security.Cryptography.PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000)),
            "password");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(platform.ExportPublicKey(), Is.EqualTo(key.ExportPublicKey()));
            Assert.That(platform.ExportPkcs8PrivateKey(), Is.EqualTo(key.ExportPkcs8PrivateKey()));
            Assert.That(platform.ExportPkcs8PrivateKeyPem(), Is.EqualTo(ExportPrivatePem(key)));
            Assert.That(platform.ExportSubjectPublicKeyInfoPem(), Is.EqualTo(key.ExportSubjectPublicKeyInfoPem()));
            Assert.That(decrypted.ExportPrivateKey(), Is.EqualTo(key.ExportPrivateKey()));
            Assert.That(key.DeriveRawSecretAgreement(other.ExportPublicKey()), Is.EqualTo(other.DeriveRawSecretAgreement(platform)));
        }
    }
#endif
}

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class X448DiffieHellmanTests : DiffieHellmanTests<X448DiffieHellman>
{
    // RFC 7748 section 6.2
    protected override string Oid => "1.3.101.111";
    protected override int Size => 56;
    protected override string AlicePrivate =>
        "9a8f4925d1519f5775cf46b04b5800d4ee9ee8bae8bc5565d498c28dd9c9baf574a9419744897391006382a6f127ab1d9ac2d8c0a598726b";
    protected override string AlicePublic =>
        "9b08f7cc31b7e3e67d22d5aea121074a273bd2b83de09c63faa73d2c22c5d9bbc836647241d953d40c5b12da88120d53177f80e532c41fa0";
    protected override string BobPrivate =>
        "1c306a7ac2a0e2e0990b294470cba339e6453772b075811d8fad0d1d6927c120bb5ee8972b0d3e21374c9c921b09d1b0366f10b65173992d";
    protected override string BobPublic =>
        "3eb7a829b0cd20f5bcfc0b599b6feccf6da4627107bdb0d4f345b43027d8b972fc3e34fb4232a13ca706dcb57aec3dae07bdc1c67bf33609";
    protected override string Secret =>
        "07fff4181ac6cc95ec1c16a94a0f74d12da232ce40a77552281d282bb60c0b56fd2464c335543936521c24403085d59a449a5037514a879d";

    // 0, 1, p - 1, p and p + 1
    protected override string[] SmallOrderPoints => [
        "0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000",
        "0100000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000",
        "fefffffffffffffffffffffffffffffffffffffffffffffffffffffffeffffffffffffffffffffffffffffffffffffffffffffffffffffff",
        "fffffffffffffffffffffffffffffffffffffffffffffffffffffffffeffffffffffffffffffffffffffffffffffffffffffffffffffffff",
        "00000000000000000000000000000000000000000000000000000000ffffffffffffffffffffffffffffffffffffffffffffffffffffffff"];

    protected override IRawAgreement Agreement => new X448Agreement();
    protected override X448DiffieHellman Generate() => X448DiffieHellman.GenerateKey();
    protected override X448DiffieHellman ImportPrivate(byte[] source) => X448DiffieHellman.ImportPrivateKey(source);
    protected override X448DiffieHellman ImportPublic(byte[] source) => X448DiffieHellman.ImportPublicKey(source);
    protected override byte[] ExportPrivate(X448DiffieHellman key) => key.ExportPrivateKey();
    protected override byte[] ExportPublic(X448DiffieHellman key) => key.ExportPublicKey();
    protected override byte[] Derive(X448DiffieHellman key, X448DiffieHellman other) => key.DeriveRawSecretAgreement(other);
    protected override byte[] Derive(X448DiffieHellman key, byte[] other) => key.DeriveRawSecretAgreement(other);
    protected override void Derive(X448DiffieHellman key, byte[] other, byte[] destination) =>
        key.DeriveRawSecretAgreement(other, destination);
    protected override X448DiffieHellman ImportSpki(byte[] source) => X448DiffieHellman.ImportSubjectPublicKeyInfo(source);
    protected override byte[] ExportSpki(X448DiffieHellman key) => key.ExportSubjectPublicKeyInfo();
    protected override X448DiffieHellman ImportPkcs8(byte[] source) => X448DiffieHellman.ImportPkcs8PrivateKey(source);
    protected override byte[] ExportPkcs8(X448DiffieHellman key) => key.ExportPkcs8PrivateKey();
    protected override X448DiffieHellman ImportEncrypted(byte[] source, string password) =>
        X448DiffieHellman.ImportEncryptedPkcs8PrivateKey(password.AsSpan(), source);
    protected override byte[] ExportEncrypted(X448DiffieHellman key, string password) =>
        key.ExportEncryptedPkcs8PrivateKey(password.AsSpan(), Pbe);
    protected override X448DiffieHellman ImportPem(string source) => X448DiffieHellman.ImportFromPem(source.AsSpan());
    protected override X448DiffieHellman ImportEncryptedPem(string source, string password) =>
        X448DiffieHellman.ImportFromEncryptedPem(source.AsSpan(), password.AsSpan());
    protected override string ExportEncryptedPem(X448DiffieHellman key, string password) =>
        key.ExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), Pbe);
    protected override string ExportPublicPem(X448DiffieHellman key) => key.ExportSubjectPublicKeyInfoPem();
    protected override string ExportPrivatePem(X448DiffieHellman key) =>
        KeyFormatAssert.PrivateKeyPem(key.GetPkcs8PrivateKeyPemSize(), key.TryExportPkcs8PrivateKeyPem);
    protected override void ExportPrivate(X448DiffieHellman key, Span<byte> destination) => key.ExportPrivateKey(destination);
    protected override void ExportPublic(X448DiffieHellman key, Span<byte> destination) => key.ExportPublicKey(destination);
    protected override void Derive(X448DiffieHellman key, X448DiffieHellman other, Span<byte> destination) => key.DeriveRawSecretAgreement(other, destination);
    protected override bool TryExportSpki(X448DiffieHellman key, Span<byte> destination, out int bytesWritten) =>
        key.TryExportSubjectPublicKeyInfo(destination, out bytesWritten);
    protected override bool TryExportPkcs8(X448DiffieHellman key, Span<byte> destination, out int bytesWritten) =>
        key.TryExportPkcs8PrivateKey(destination, out bytesWritten);
    protected override int GetPublicPemSize(X448DiffieHellman key) => key.GetSubjectPublicKeyInfoPemSize();
    protected override bool TryExportPublicPem(X448DiffieHellman key, Span<char> destination, out int charsWritten) =>
        key.TryExportSubjectPublicKeyInfoPem(destination, out charsWritten);
    protected override X448DiffieHellman ImportEncrypted(byte[] source, byte[] password) =>
        X448DiffieHellman.ImportEncryptedPkcs8PrivateKey(password, source);
    protected override byte[] ExportEncrypted(X448DiffieHellman key, byte[] password) => key.ExportEncryptedPkcs8PrivateKey(password, Pbe);
    protected override X448DiffieHellman ImportEncryptedPem(string source, byte[] password) =>
        X448DiffieHellman.ImportFromEncryptedPem(source, password);
    protected override string ExportEncryptedPem(X448DiffieHellman key, byte[] password) => key.ExportEncryptedPkcs8PrivateKeyPem(password, Pbe);
    protected override bool TryExportEncrypted(X448DiffieHellman key, string password, Span<byte> destination, out int bytesWritten) =>
        key.TryExportEncryptedPkcs8PrivateKey(password.AsSpan(), Pbe, destination, out bytesWritten);
    protected override bool TryExportEncrypted(X448DiffieHellman key, byte[] password, Span<byte> destination, out int bytesWritten) =>
        key.TryExportEncryptedPkcs8PrivateKey(password, Pbe, destination, out bytesWritten);
    protected override bool TryExportEncryptedPem(X448DiffieHellman key, string password, Span<char> destination, out int charsWritten) =>
        key.TryExportEncryptedPkcs8PrivateKeyPem(password.AsSpan(), Pbe, destination, out charsWritten);
    protected override bool TryExportEncryptedPem(X448DiffieHellman key, byte[] password, Span<char> destination, out int charsWritten) =>
        key.TryExportEncryptedPkcs8PrivateKeyPem(password, Pbe, destination, out charsWritten);
}

/// <summary>
/// The tests of both key agreement types.
/// </summary>
/// <typeparam name="TKey">The key type.</typeparam>
public abstract class DiffieHellmanTests<TKey> where TKey : class, IDisposable
{
    private const string Password = "pässwörd €";

    private protected static readonly PbeOptions Pbe = new(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 1000);

    protected abstract string Oid { get; }
    protected abstract int Size { get; }
    protected abstract string AlicePrivate { get; }
    protected abstract string AlicePublic { get; }
    protected abstract string BobPrivate { get; }
    protected abstract string BobPublic { get; }
    protected abstract string Secret { get; }
    protected abstract string[] SmallOrderPoints { get; }
    protected abstract IRawAgreement Agreement { get; }

    protected abstract TKey Generate();
    protected abstract TKey ImportPrivate(byte[] source);
    protected abstract TKey ImportPublic(byte[] source);
    protected abstract byte[] ExportPrivate(TKey key);
    protected abstract byte[] ExportPublic(TKey key);
    protected abstract byte[] Derive(TKey key, TKey other);
    protected abstract byte[] Derive(TKey key, byte[] other);
    protected abstract void Derive(TKey key, byte[] other, byte[] destination);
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
    protected abstract void Derive(TKey key, TKey other, Span<byte> destination);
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
    public void Rfc7748SharedSecret()
    {
        byte[] secret = TestHelpers.FromHexString(Secret);
        using TKey alice = ImportPrivate(TestHelpers.FromHexString(AlicePrivate));
        using TKey bob = ImportPrivate(TestHelpers.FromHexString(BobPrivate));
        using TKey bobPublic = ImportPublic(TestHelpers.FromHexString(BobPublic));

        Assert.That(ExportPublic(alice), Is.EqualTo(TestHelpers.FromHexString(AlicePublic)));
        Assert.That(ExportPublic(bob), Is.EqualTo(ExportPublic(bobPublic)));
        Assert.That(Derive(alice, bobPublic), Is.EqualTo(secret));
        Assert.That(Derive(bob, ExportPublic(alice)), Is.EqualTo(secret));
    }

    [Test]
    public void SmallOrderPointsAreRejected()
    {
        using TKey key = Generate();

        foreach (string point in SmallOrderPoints)
        {
            byte[] other = TestHelpers.FromHexString(point);
            using TKey imported = ImportPublic(other);
            Assert.Throws<CryptographicException>(() => Derive(key, other), point);
            Assert.Throws<CryptographicException>(() => Derive(key, imported), point);
        }
    }

    [Test]
    public void BouncyCastleAgrees()
    {
        using TKey key = Generate();
        using TKey other = Generate();

        AsymmetricKeyParameter privateKey = PrivateKeyFactory.CreateKey(ExportPkcs8(key));
        AsymmetricKeyParameter publicKey = PublicKeyFactory.CreateKey(ExportSpki(other));
        IRawAgreement agreement = Agreement;
        agreement.Init(privateKey);
        byte[] secret = new byte[agreement.AgreementSize];
        agreement.CalculateAgreement(publicKey, secret, 0);

        using TKey imported = ImportPkcs8(PrivateKeyInfoFactory.CreatePrivateKeyInfo(privateKey).GetDerEncoded());
        using TKey importedPublic = ImportSpki(SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(publicKey).GetDerEncoded());

        Assert.That(Derive(key, other), Is.EqualTo(secret));
        Assert.That(ExportPrivate(imported), Is.EqualTo(ExportPrivate(key)));
        Assert.That(ExportPublic(importedPublic), Is.EqualTo(ExportPublic(other)));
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
        Assert.Throws<CryptographicException>(() => Derive(publicKey, key));
    }

    [Test]
    public void WrongLengthsAreRejected()
    {
        using TKey key = Generate();
        byte[] publicKey = ExportPublic(key);

        foreach (int length in new[] { 0, Size - 1, Size + 1 })
        {
            Assert.Throws<ArgumentException>(() => ImportPrivate(new byte[length]));
            Assert.Throws<ArgumentException>(() => ImportPublic(new byte[length]));
            Assert.Throws<ArgumentException>(() => Derive(key, new byte[length]));
            Assert.Throws<ArgumentException>(() => Derive(key, publicKey, new byte[length]));
        }

        Assert.Throws<ArgumentNullException>(() => ImportPrivate(null!));
        Assert.Throws<ArgumentNullException>(() => ImportPublic(null!));
        Assert.Throws<ArgumentNullException>(() => Derive(key, (byte[])null!));
        Assert.Throws<ArgumentNullException>(() => Derive(key, (TKey)null!));
        Assert.Throws<ArgumentNullException>(() => Derive(key, (TKey)null!, new byte[Size]));
        Assert.Throws<ArgumentNullException>(() => ImportSpki(null!));
        Assert.Throws<ArgumentNullException>(() => ImportPkcs8(null!));
    }

    [Test]
    public void SpanOverloadsMatchTheArrayOverloads()
    {
        using TKey key = Generate();
        using TKey other = Generate();
        byte[] privateKey = new byte[Size];
        byte[] publicKey = new byte[Size];
        byte[] secret = new byte[Size];

        ExportPrivate(key, privateKey);
        ExportPublic(key, publicKey);
        Derive(key, other, secret);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(privateKey, Is.EqualTo(ExportPrivate(key)));
            Assert.That(publicKey, Is.EqualTo(ExportPublic(key)));
            Assert.That(secret, Is.EqualTo(Derive(other, key)));
            Assert.Throws<ArgumentException>(() => ExportPrivate(key, new byte[Size - 1]));
            Assert.Throws<ArgumentException>(() => ExportPublic(key, new byte[Size + 1]));
            Assert.Throws<ArgumentException>(() => Derive(key, other, new byte[Size - 1]));
        }

        CryptographicOperations.ZeroMemory(privateKey);
        CryptographicOperations.ZeroMemory(secret);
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
        using TKey key = Generate();
        TKey disposed = Generate();
        disposed.Dispose();
        disposed.Dispose();

        Assert.Throws<ObjectDisposedException>(() => ExportPrivate(disposed));
        Assert.Throws<ObjectDisposedException>(() => ExportPublic(disposed));
        Assert.Throws<ObjectDisposedException>(() => ExportPkcs8(disposed));
        Assert.Throws<ObjectDisposedException>(() => Derive(disposed, key));
        Assert.Throws<ObjectDisposedException>(() => Derive(key, disposed));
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

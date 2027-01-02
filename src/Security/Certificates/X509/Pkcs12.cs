// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asn1;
using CryptoHives.Foundation.Security.Cryptography.Kdf;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;
using CH = CryptoHives.Foundation.Security.Cryptography;

/// <summary>
/// Reads and writes a certificate with its private key as PKCS#12 (PFX), RFC 7292.
/// </summary>
/// <remarks>
/// The private key is encrypted with AES-256-CBC and PBKDF2, and a MAC with SHA-256 protects the file.
/// The certificates are not encrypted. Files with the older TripleDES and RC2 encryption and a SHA-1 MAC can be read.
/// </remarks>
public static class Pkcs12
{
    /// <summary>
    /// The default iteration count of the key derivations.
    /// </summary>
    /// <remarks>
    /// The .NET certificate loader rejects files with a higher count unless its limits are raised.
    /// </remarks>
    public const int DefaultIterations = 300_000;

    private const string OidData = "1.2.840.113549.1.7.1";
    private const string OidEncryptedData = "1.2.840.113549.1.7.6";
    private const string OidKeyBag = "1.2.840.113549.1.12.10.1.1";
    private const string OidShroudedKeyBag = "1.2.840.113549.1.12.10.1.2";
    private const string OidCertBag = "1.2.840.113549.1.12.10.1.3";
    private const string OidX509Certificate = "1.2.840.113549.1.9.22.1";
    private const string OidLocalKeyId = "1.2.840.113549.1.9.21";
    private const string OidSha1 = "1.3.14.3.2.26";
    private const string OidSha256 = "2.16.840.1.101.3.4.2.1";
    private const string OidSha384 = "2.16.840.1.101.3.4.2.2";
    private const string OidSha512 = "2.16.840.1.101.3.4.2.3";

    private const int MacSaltLength = 20;

    // Limits the time that a malicious file can take, over all its key derivations.
    private const int MaxTotalIterations = 10_000_000;

    private static readonly Asn1Tag _contextTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly byte[] _localKeyId = [1];

    /// <summary>
    /// Writes a certificate and its private key.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="privateKeyPkcs8">The private key of the certificate as unencrypted PKCS#8 <c>PrivateKeyInfo</c>.</param>
    /// <param name="password">The password.</param>
    /// <param name="otherCertificates">Further certificates, usually those of the issuers.</param>
    /// <param name="iterations">The iteration count, used for the encryption and for the MAC.</param>
    /// <returns>The encoded file.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> or one of the other certificates is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="privateKeyPkcs8"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="iterations"/> is less than 1 or more than 5,000,000.</exception>
    public static byte[] Export(
        X509Certificate certificate,
        ReadOnlySpan<byte> privateKeyPkcs8,
        ReadOnlySpan<char> password,
        IEnumerable<X509Certificate>? otherCertificates = null,
        int iterations = DefaultIterations)
    {
        if (certificate is null) throw new ArgumentNullException(nameof(certificate));
        if (privateKeyPkcs8.IsEmpty) throw new ArgumentException("The private key is empty.", nameof(privateKeyPkcs8));
        if (iterations is < 1 or > MaxTotalIterations / 2) throw new ArgumentOutOfRangeException(nameof(iterations));

        PbePassword encodedPassword = PbePassword.FromChars(password, terminatesEmpty: true);
        byte[] content = EncodeContent(certificate, otherCertificates, EncryptedPkcs8.Write(
            privateKeyPkcs8,
            encodedPassword,
            new CH.PbeOptions(CH.PbeEncryptionAlgorithm.Aes256Cbc, CH.Pbkdf2Prf.HmacSha256, iterations)));

        byte[] salt = new byte[MacSaltLength];
        CH.Rng.RandomNumberGenerator.Fill(salt);

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            writer.WriteInteger(3);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(OidData);
                using (writer.PushSequence(_contextTag)) writer.WriteOctetString(content);
            }

            using (writer.PushSequence())
            {
                using (writer.PushSequence())
                {
                    using (writer.PushSequence())
                    {
                        writer.WriteObjectIdentifier(OidSha256);
                        writer.WriteNull();
                    }

                    writer.WriteOctetString(ComputeMac(HashAlgorithmName.SHA256, encodedPassword, salt, iterations, content));
                }

                writer.WriteOctetString(salt);
                writer.WriteInteger(iterations);
            }
        }

        return writer.Encode();
    }

    /// <summary>
    /// Writes a certificate and its private key.
    /// </summary>
    /// <param name="certificate">The certificate with its key.</param>
    /// <param name="password">The password.</param>
    /// <param name="otherCertificates">Further certificates, usually those of the issuers.</param>
    /// <param name="iterations">The iteration count, used for the encryption and for the MAC.</param>
    /// <returns>The encoded file.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="certificate"/> or one of the other certificates is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="iterations"/> is less than 1 or more than 5,000,000.</exception>
    /// <exception cref="CryptographicException">The private key is not available, as for external keys.</exception>
    public static byte[] Export(
        CertificateWithKey certificate,
        ReadOnlySpan<char> password,
        IEnumerable<X509Certificate>? otherCertificates = null,
        int iterations = DefaultIterations)
    {
        if (certificate is null) throw new ArgumentNullException(nameof(certificate));

        byte[] privateKey = certificate.Key.ExportPkcs8PrivateKey();
        try
        {
            return Export(certificate.Certificate, privateKey, password, otherCertificates, iterations);
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(privateKey);
        }
    }

    /// <summary>
    /// Reads a certificate with its key, which is ready to sign.
    /// </summary>
    /// <param name="pfxData">The encoded file.</param>
    /// <param name="password">The password.</param>
    /// <returns>The certificate, which owns its key and must be disposed, and the other certificates in the file.</returns>
    /// <exception cref="CryptographicException">
    /// <see cref="Import"/> rejects the file, or <see cref="CertificateKey.ImportPkcs8PrivateKey"/> the key, or the key does not
    /// belong to the certificate.
    /// </exception>
    public static (CertificateWithKey Certificate, IReadOnlyList<X509Certificate> OtherCertificates) ImportWithKey(
        ReadOnlySpan<byte> pfxData,
        ReadOnlySpan<char> password)
    {
        (X509Certificate certificate, byte[] privateKey, IReadOnlyList<X509Certificate> otherCertificates) = Import(pfxData, password);
        CertificateKey key;
        try
        {
            key = CertificateKey.ImportPkcs8PrivateKey(privateKey);
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(privateKey);
        }

        try
        {
            return (new CertificateWithKey(certificate, key, ownsKey: true), otherCertificates);
        }
        catch (ArgumentException e)
        {
            key.Dispose();
            throw new CryptographicException("The private key in the PKCS#12 file does not belong to the certificate.", e);
        }
    }

    /// <summary>
    /// Reads a certificate and its private key.
    /// </summary>
    /// <param name="pfxData">The encoded file.</param>
    /// <param name="password">The password.</param>
    /// <returns>
    /// The certificate, its private key as unencrypted PKCS#8 <c>PrivateKeyInfo</c>, and the other certificates in the file.
    /// The caller must erase the private key.
    /// </returns>
    /// <exception cref="CryptographicException">
    /// The password is wrong, or the file is malformed, has no MAC, uses an unsupported algorithm or too many iterations,
    /// or does not contain exactly one private key with its certificate.
    /// </exception>
    public static (X509Certificate Certificate, byte[] PrivateKeyPkcs8, IReadOnlyList<X509Certificate> OtherCertificates) Import(
        ReadOnlySpan<byte> pfxData,
        ReadOnlySpan<char> password)
    {
        var bags = new SafeBags();
        byte[] encoded = pfxData.ToArray();
        byte[] content = [];
        try
        {
            // RFC 7292 allows BER, which some software writes.
            var reader = new AsnReader(encoded, AsnEncodingRules.BER);
            AsnReader pfx = reader.ReadSequence();
            DerGuard.NoTrailingData(reader);
            if (!pfx.TryReadInt32(out int version) || version != 3) throw new CryptographicException("The PKCS#12 version is not 3.");

            AsnReader contentInfo = pfx.ReadSequence();
            if (contentInfo.ReadObjectIdentifier() != OidData)
                throw new CryptographicException("PKCS#12 files that are protected by a signature are not supported.");

            content = contentInfo.ReadSequence(_contextTag).ReadOctetString();
            if (!pfx.HasData) throw new CryptographicException("The PKCS#12 file has no MAC.");

            int iterationBudget = MaxTotalIterations;
            PbePassword encodedPassword = VerifyMac(pfx.ReadSequence(), content, password, ref iterationBudget);
            DerGuard.NoTrailingData(pfx);

            AsnReader contents = new AsnReader(content, AsnEncodingRules.BER).ReadSequence();
            while (contents.HasData) ReadContentInfo(contents.ReadSequence(), encodedPassword, bags, ref iterationBudget);

            return bags.ToResult();
        }
        catch (Exception e)
        {
            if (bags.PrivateKey is not null) CH.CryptographicOperations.ZeroMemory(bags.PrivateKey);
            if (e is AsnContentException) throw new CryptographicException("The PKCS#12 file is malformed.", e);
            throw;
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(encoded);
            CH.CryptographicOperations.ZeroMemory(content);
        }
    }

    private static byte[] EncodeContent(
        X509Certificate certificate, IEnumerable<X509Certificate>? otherCertificates, byte[] encryptedPrivateKey)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(OidData);
                using (writer.PushSequence(_contextTag))
                using (writer.PushOctetString())
                using (writer.PushSequence())
                {
                    WriteCertBag(writer, certificate, hasKey: true);
                    foreach (X509Certificate other in otherCertificates ?? [])
                    {
                        if (other is null) throw new ArgumentNullException(nameof(otherCertificates));
                        WriteCertBag(writer, other, hasKey: false);
                    }
                }
            }

            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(OidData);
                using (writer.PushSequence(_contextTag))
                using (writer.PushOctetString())
                using (writer.PushSequence())
                using (writer.PushSequence())
                {
                    writer.WriteObjectIdentifier(OidShroudedKeyBag);
                    using (writer.PushSequence(_contextTag)) writer.WriteEncodedValue(encryptedPrivateKey);
                    WriteLocalKeyId(writer);
                }
            }
        }

        return writer.Encode();
    }

    private static void WriteCertBag(AsnWriter writer, X509Certificate certificate, bool hasKey)
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(OidCertBag);
            using (writer.PushSequence(_contextTag))
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(OidX509Certificate);
                using (writer.PushSequence(_contextTag)) writer.WriteOctetString(certificate.RawDer.Span);
            }

            if (hasKey) WriteLocalKeyId(writer);
        }
    }

    private static void WriteLocalKeyId(AsnWriter writer)
    {
        using (writer.PushSetOf())
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(OidLocalKeyId);
            using (writer.PushSetOf()) writer.WriteOctetString(_localKeyId);
        }
    }

    /// <summary>
    /// Verifies the MAC and returns the password in the encoding that the file uses.
    /// </summary>
    private static PbePassword VerifyMac(
        AsnReader macData, ReadOnlySpan<byte> content, ReadOnlySpan<char> password, ref int iterationBudget)
    {
        AsnReader digestInfo = macData.ReadSequence();
        AsnReader algorithm = digestInfo.ReadSequence();
        string oid = algorithm.ReadObjectIdentifier();
        HashAlgorithmName hash = oid switch {
            OidSha1 => HashAlgorithmName.SHA1,
            OidSha256 => HashAlgorithmName.SHA256,
            OidSha384 => HashAlgorithmName.SHA384,
            OidSha512 => HashAlgorithmName.SHA512,
            _ => throw new CryptographicException($"Unsupported PKCS#12 MAC algorithm: {oid}."),
        };

        byte[] expected = digestInfo.ReadOctetString();
        byte[] salt = macData.ReadOctetString();
        int iterations = 1;
        if (macData.HasData && !macData.TryReadInt32(out iterations)) iterations = 0;
        DerGuard.NoTrailingData(macData);

        PbePassword encodedPassword = PbePassword.FromChars(password, terminatesEmpty: true);
        EncryptedPkcs8.SpendIterations(iterations, ref iterationBudget);
        if (CH.CryptographicOperations.FixedTimeEquals(ComputeMac(hash, encodedPassword, salt, iterations, content), expected))
            return encodedPassword;

        // Software disagrees on whether an empty password has a terminator.
        if (password.IsEmpty)
        {
            encodedPassword = PbePassword.FromChars(password);
            EncryptedPkcs8.SpendIterations(iterations, ref iterationBudget);
            if (CH.CryptographicOperations.FixedTimeEquals(ComputeMac(hash, encodedPassword, salt, iterations, content), expected))
                return encodedPassword;
        }

        throw new CryptographicException("The password is incorrect, or the PKCS#12 file was changed.");
    }

    private static byte[] ComputeMac(
        HashAlgorithmName hash, PbePassword password, ReadOnlySpan<byte> salt, int iterations, ReadOnlySpan<byte> content)
    {
#pragma warning disable CS0618 // SHA-1 is only used to read older files.
        (int length, HmacFactory factory) = hash.Name switch {
            "SHA1" => (20, static key => new HmacSha1(key)),
            "SHA256" => (32, static key => new HmacSha256(key)),
            "SHA384" => (48, static key => new HmacSha384(key)),
            _ => (64, (HmacFactory)(static key => new HmacSha512(key))),
        };
#pragma warning restore CS0618

        byte[] passwordBytes = password.ForPkcs12Kdf();
        byte[] key = new byte[length];
        try
        {
            Pkcs12Kdf.DeriveKey(hash, passwordBytes, salt, iterations, Pkcs12Kdf.MacMaterialId, key);
            using IMac hmac = factory(key);
            hmac.Update(content);
            byte[] mac = new byte[length];
            hmac.Finalize(mac);
            return mac;
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(passwordBytes);
            CH.CryptographicOperations.ZeroMemory(key);
        }
    }

    private static void ReadContentInfo(AsnReader contentInfo, PbePassword password, SafeBags bags, ref int iterationBudget)
    {
        string oid = contentInfo.ReadObjectIdentifier();
        AsnReader content = contentInfo.ReadSequence(_contextTag);
        byte[] safeContents;
        if (oid == OidData)
        {
            safeContents = content.ReadOctetString();
        }
        else if (oid == OidEncryptedData)
        {
            AsnReader encryptedData = content.ReadSequence();
            encryptedData.ReadInteger();
            AsnReader encryptedContent = encryptedData.ReadSequence();
            encryptedContent.ReadObjectIdentifier();
            AsnReader algorithm = encryptedContent.ReadSequence();
            byte[] ciphertext = encryptedContent.ReadOctetString(X509DerEncoding.ContextTag(0));
            safeContents = EncryptedPkcs8.Decrypt(algorithm, ciphertext, password, ref iterationBudget);
        }
        else
        {
            throw new CryptographicException($"Unsupported PKCS#12 content type: {oid}.");
        }

        try
        {
            AsnReader reader = new AsnReader(safeContents, AsnEncodingRules.BER).ReadSequence();
            while (reader.HasData) ReadSafeBag(reader.ReadSequence(), password, bags, ref iterationBudget);
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(safeContents);
        }
    }

    private static void ReadSafeBag(AsnReader bag, PbePassword password, SafeBags bags, ref int iterationBudget)
    {
        string oid = bag.ReadObjectIdentifier();
        AsnReader value = bag.ReadSequence(_contextTag);
        byte[]? localKeyId = bag.HasData ? ReadLocalKeyId(bag.ReadSetOf()) : null;

        if (oid == OidCertBag)
        {
            AsnReader certBag = value.ReadSequence();
            if (certBag.ReadObjectIdentifier() != OidX509Certificate) return;

            X509Certificate certificate = X509CertificateParser.ParseDer(certBag.ReadSequence(_contextTag).ReadOctetString());
            bags.Certificates.Add((certificate, localKeyId));
        }
        else if (oid is OidKeyBag or OidShroudedKeyBag)
        {
            if (bags.PrivateKey is not null) throw new CryptographicException("The PKCS#12 file contains more than one private key.");

            bags.LocalKeyId = localKeyId;
            if (oid == OidKeyBag)
            {
                bags.PrivateKey = value.ReadEncodedValue().ToArray();
            }
            else
            {
                AsnReader info = value.ReadSequence();
                AsnReader algorithm = info.ReadSequence();
                bags.PrivateKey = EncryptedPkcs8.Decrypt(algorithm, info.ReadOctetString(), password, ref iterationBudget);
            }
        }
    }

    private static byte[]? ReadLocalKeyId(AsnReader attributes)
    {
        while (attributes.HasData)
        {
            AsnReader attribute = attributes.ReadSequence();
            if (attribute.ReadObjectIdentifier() == OidLocalKeyId) return attribute.ReadSetOf().ReadOctetString();
        }

        return null;
    }

    private sealed class SafeBags
    {
        public List<(X509Certificate Certificate, byte[]? LocalKeyId)> Certificates { get; } = [];

        public byte[]? PrivateKey { get; set; }

        public byte[]? LocalKeyId { get; set; }

        public (X509Certificate, byte[], IReadOnlyList<X509Certificate>) ToResult()
        {
            if (PrivateKey is null) throw new CryptographicException("The PKCS#12 file contains no private key.");

            int index = FindCertificate();
            var others = new List<X509Certificate>();
            for (int i = 0; i < Certificates.Count; i++)
            {
                if (i != index) others.Add(Certificates[i].Certificate);
            }

            return (Certificates[index].Certificate, PrivateKey, others);
        }

        private int FindCertificate()
        {
            if (LocalKeyId is not null)
            {
                int index = Certificates.FindIndex(c => c.LocalKeyId is not null && c.LocalKeyId.AsSpan().SequenceEqual(LocalKeyId));
                if (index >= 0) return index;
            }

            if (Certificates.Count == 1) return 0;

            int endEntity = Certificates.FindIndex(IsEndEntity);
            if (endEntity < 0 || endEntity != Certificates.FindLastIndex(IsEndEntity))
                throw new CryptographicException("The PKCS#12 file does not tell which certificate belongs to the private key.");

            return endEntity;
        }

        private static bool IsEndEntity((X509Certificate Certificate, byte[]? LocalKeyId) item) =>
            item.Certificate.Extensions.Get<X509BasicConstraintsExtension>()?.CertificateAuthority != true;
    }
}

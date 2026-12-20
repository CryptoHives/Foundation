// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.KeyFormats;

using CryptoHives.Foundation.Security.Cryptography.Asn1;
using CryptoHives.Foundation.Security.Cryptography.Cipher;
using CryptoHives.Foundation.Security.Cryptography.Kdf;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using System;
using System.Formats.Asn1;
using OS = System.Security.Cryptography;

/// <summary>
/// Reads and writes PKCS#8 <c>EncryptedPrivateKeyInfo</c> (RFC 5958 §3).
/// </summary>
/// <remarks>
/// <para>
/// <code>
/// EncryptedPrivateKeyInfo ::= SEQUENCE {
///     encryptionAlgorithm  AlgorithmIdentifier,
///     encryptedData        OCTET STRING }
/// </code>
/// </para>
/// <para>
/// <b>Writing</b> always produces PBES2 (RFC 8018 §6.2) with PBKDF2 and AES-CBC, which is what
/// .NET 10 emits. <b>Reading</b> additionally accepts the legacy PKCS#12 password-based schemes
/// (RFC 7292 Appendix C), because that is what older OpenSSL and Windows tooling wrote and the
/// in-box readers still open them. Those schemes are reachable only by reading a file that uses
/// one - <see cref="PbeEncryptionAlgorithm"/> does not offer them, so writing one is not something
/// a caller can ask for.
/// </para>
/// <para>
/// Passwords arrive as <see cref="PbePassword"/>, which owns the encoding difference between the
/// two families: PBES2 derives from the UTF-8 form, the PKCS#12 schemes from big-endian UTF-16
/// with a NUL terminator. Mixing them up does not throw - it silently derives a different key and
/// reports a wrong password - so neither path encodes anything itself.
/// </para>
/// </remarks>
internal static class EncryptedPkcs8
{
    private const int SaltLength = 16;
    private const int AesBlockLength = 16;
    private const int Sha1Length = 20;

    // Counted over all blocks that a file derives.
    private const int MaxTotalIterations = 10_000_000;

    /// <summary>
    /// Encrypts a PKCS#8 <c>PrivateKeyInfo</c> into an <c>EncryptedPrivateKeyInfo</c>.
    /// </summary>
    /// <param name="pkcs8">The plaintext PKCS#8 encoding.</param>
    /// <param name="password">The password.</param>
    /// <param name="pbeOptions">Selects the cipher, pseudorandom function and iteration count.</param>
    /// <returns>The DER encoding.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pbeOptions"/> is null.</exception>
    /// <exception cref="OS.CryptographicException">The iteration count is higher than <see cref="Read"/> accepts.</exception>
    public static byte[] Write(
        ReadOnlySpan<byte> pkcs8,
        PbePassword password,
        PbeOptions pbeOptions)
    {
        if (pbeOptions is null)
        {
            throw new ArgumentNullException(nameof(pbeOptions));
        }

        // Both switches are total. PbeOptions validates its enums in its constructor, so there is
        // no unrepresentable combination left to reject here.
        (string cipherOid, int keyLength) = pbeOptions.EncryptionAlgorithm switch {
            PbeEncryptionAlgorithm.Aes128Cbc => (PbeOids.Aes128Cbc, 16),
            PbeEncryptionAlgorithm.Aes192Cbc => (PbeOids.Aes192Cbc, 24),
            _ => (PbeOids.Aes256Cbc, 32),
        };

        string prfOid = PrfOidFor(pbeOptions.Prf);
        int iterationBudget = MaxTotalIterations;
        SpendIterations(pbeOptions.IterationCount, ref iterationBudget, Pbkdf2Blocks(prfOid, keyLength));

        byte[] salt = new byte[SaltLength];
        byte[] iv = new byte[AesBlockLength];

        Rng.RandomNumberGenerator.Fill(salt);
        Rng.RandomNumberGenerator.Fill(iv);

        byte[] passwordBytes = password.ForPbkdf2();
        byte[] key = new byte[keyLength];

        try
        {
            Pbkdf2.DeriveKey(HmacFactoryFor(prfOid), passwordBytes, salt, pbeOptions.IterationCount, key);
            byte[] ciphertext = AesCbcEncrypt(key, iv, pkcs8);

            using var pooled = PooledAsnWriter.Get();
            AsnWriter writer = pooled.Writer;
            using (writer.PushSequence())
            {
                WritePbes2AlgorithmIdentifier(writer, salt, pbeOptions.IterationCount, prfOid, cipherOid, iv);
                writer.WriteOctetString(ciphertext);
            }

            return writer.Encode();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    /// <summary>
    /// Decrypts an <c>EncryptedPrivateKeyInfo</c>.
    /// </summary>
    /// <param name="source">The DER encoding.</param>
    /// <param name="password">The password.</param>
    /// <returns>The plaintext PKCS#8 encoding.</returns>
    /// <exception cref="OS.CryptographicException">
    /// The structure is malformed, uses an unsupported scheme or too many iterations, or the password is wrong.
    /// </exception>
    public static byte[] Read(ReadOnlySpan<byte> source, PbePassword password)
    {
        try
        {
            var reader = new AsnReader(source.ToArray(), AsnEncodingRules.DER);
            AsnReader info = reader.ReadSequence();
            DerGuard.NoTrailingData(reader);

            AsnReader algorithm = info.ReadSequence();
            byte[] ciphertext = info.ReadOctetString();
            DerGuard.NoTrailingData(info);

            int iterationBudget = MaxTotalIterations;
            return Decrypt(algorithm, ciphertext, password, ref iterationBudget);
        }
        catch (AsnContentException e)
        {
            throw new OS.CryptographicException(
                "The PKCS#8 EncryptedPrivateKeyInfo structure is malformed.", e);
        }
    }

    /// <summary>
    /// Decrypts data that is encrypted with a password.
    /// </summary>
    /// <param name="algorithm">The content of the <c>AlgorithmIdentifier</c>.</param>
    /// <param name="ciphertext">The encrypted data, which may be overwritten.</param>
    /// <param name="password">The password.</param>
    /// <param name="iterationBudget">The iterations that may still be used, which is reduced by those of this call.</param>
    /// <returns>The plaintext, which the caller must zero.</returns>
    /// <exception cref="AsnContentException">The algorithm parameters are malformed.</exception>
    /// <exception cref="OS.CryptographicException">
    /// The scheme is unsupported, uses too many iterations, or the password is wrong.
    /// </exception>
    public static byte[] Decrypt(AsnReader algorithm, byte[] ciphertext, PbePassword password, ref int iterationBudget)
    {
        string schemeOid = algorithm.ReadObjectIdentifier();
        return schemeOid switch {
            PbeOids.Pbes2 => ReadPbes2(algorithm, ciphertext, password, ref iterationBudget),
            PbeOids.PbeWithShaAnd3KeyTripleDesCbc or
            PbeOids.PbeWithShaAnd2KeyTripleDesCbc or
            PbeOids.PbeWithShaAnd128BitRc2Cbc or
            PbeOids.PbeWithShaAnd40BitRc2Cbc =>
                ReadPkcs12Pbe(schemeOid, algorithm, ciphertext, password, ref iterationBudget),
            _ => throw new OS.CryptographicException(
                $"Unsupported password-based encryption scheme: {schemeOid}."),
        };
    }

    /// <summary>
    /// Takes the iterations of a key derivation from the budget, which limits the time that a malicious file can take.
    /// </summary>
    /// <param name="iterations">The iteration count.</param>
    /// <param name="iterationBudget">The iterations that may still be used.</param>
    /// <param name="derivedBlocks">The number of blocks that are derived with this count.</param>
    /// <exception cref="OS.CryptographicException">The count is less than 1 or exceeds the budget.</exception>
    public static void SpendIterations(int iterations, ref int iterationBudget, int derivedBlocks = 1)
    {
        if (iterations < 1 || iterations > iterationBudget / derivedBlocks)
            throw new OS.CryptographicException("The iteration count is invalid or too high.");

        iterationBudget -= iterations * derivedBlocks;
    }

    /// <summary>
    /// Creates the one error for everything that fails after decryption.
    /// </summary>
    /// <remarks>
    /// The encryption is not authenticated: an error that tells wrong padding from wrong content is a padding oracle.
    /// </remarks>
    public static OS.CryptographicException DecryptionFailed() =>
        new("The password is incorrect, or the encrypted key is corrupt or of another type.");

    /// <summary>
    /// Decrypts one of the legacy PKCS#12 password-based schemes (RFC 7292 Appendix C).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Read-only: RC2 and TripleDES are implemented for decryption alone, to open what older OpenSSL
    /// and Windows tooling wrote. Exports are always PBES2.
    /// </para>
    /// <para>
    /// <code>
    /// PBEParameter ::= SEQUENCE { salt OCTET STRING, iterations INTEGER }
    /// </code>
    /// The key and IV both come from the PKCS#12 KDF over the same salt and iteration count,
    /// distinguished only by the ID byte.
    /// </para>
    /// </remarks>
    private static byte[] ReadPkcs12Pbe(
        string schemeOid,
        AsnReader algorithm,
        byte[] ciphertext,
        PbePassword password,
        ref int iterationBudget)
    {
        AsnReader parameters = algorithm.ReadSequence();
        DerGuard.NoTrailingData(algorithm);

        byte[] salt = parameters.ReadOctetString();
        if (!parameters.TryReadInt32(out int iterations))
        {
            throw new OS.CryptographicException("The PKCS#12 PBE iteration count is invalid.");
        }

        DerGuard.NoTrailingData(parameters);

        // Key size in bytes, and whether the cipher is TripleDES. The IV is always 8 bytes -
        // both TripleDES and RC2 are 64-bit block ciphers.
        (int keyLength, bool tripleDes) = schemeOid switch {
            PbeOids.PbeWithShaAnd3KeyTripleDesCbc => (24, true),
            PbeOids.PbeWithShaAnd2KeyTripleDesCbc => (16, true),
            PbeOids.PbeWithShaAnd128BitRc2Cbc => (16, false),
            PbeOids.PbeWithShaAnd40BitRc2Cbc => (5, false),
            _ => throw new OS.CryptographicException(
                $"Unsupported PKCS#12 encryption scheme: {schemeOid}."),
        };

        // The IV is one more block, and an empty password is tried twice.
        int derivedBlocks = ((keyLength + Sha1Length - 1) / Sha1Length) + 1;
        SpendIterations(iterations, ref iterationBudget, password.IsEmptyText ? 2 * derivedBlocks : derivedBlocks);

        if (password.IsEmptyText)
        {
            try
            {
                byte[] plaintext = DecryptPkcs12Pbe(
                    tripleDes, keyLength, salt, iterations, (byte[])ciphertext.Clone(), PbePassword.FromChars(default, terminatesEmpty: true));
                if (IsSequence(plaintext))
                {
                    return plaintext;
                }

                CryptographicOperations.ZeroMemory(plaintext);
            }
            catch (OS.CryptographicException)
            {
                // The file may have been written without the terminator.
            }
        }

        return DecryptPkcs12Pbe(tripleDes, keyLength, salt, iterations, ciphertext, password);
    }

    private static bool IsSequence(byte[] encoded)
    {
        try
        {
            var reader = new AsnReader(encoded, AsnEncodingRules.DER);
            reader.ReadSequence();
            return !reader.HasData;
        }
        catch (AsnContentException)
        {
            return false;
        }
    }

    private static byte[] DecryptPkcs12Pbe(
        bool tripleDes, int keyLength, byte[] salt, int iterations, byte[] ciphertext, PbePassword password)
    {
        byte[] key = new byte[keyLength];
        byte[] iv = new byte[8];
        byte[] passwordBytes = password.ForPkcs12Kdf();

        try
        {
            Pkcs12Kdf.DeriveKey(OS.HashAlgorithmName.SHA1, passwordBytes, salt, iterations, Pkcs12Kdf.KeyMaterialId, key);
            Pkcs12Kdf.DeriveKey(OS.HashAlgorithmName.SHA1, passwordBytes, salt, iterations, Pkcs12Kdf.IvMaterialId, iv);

            return DecryptLegacyCbc(tripleDes, key, iv, ciphertext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(iv);
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    private static byte[] DecryptLegacyCbc(bool tripleDes, byte[] key, byte[] iv, byte[] data)
    {
        if (data.Length == 0 || data.Length % iv.Length != 0)
        {
            throw new OS.CryptographicException("The length of the encrypted data is invalid.");
        }

        try
        {
            if (tripleDes)
            {
                TripleDesCore.DecryptCbc(key, iv, data, data);
            }
            else
            {
                Rc2Core.DecryptCbc(key, key.Length * 8, iv, data, data);
            }

            int paddingLength = BlockPadding.GetPaddingLength(data.AsSpan(data.Length - iv.Length), PaddingMode.PKCS7);
            return data.AsSpan(0, data.Length - paddingLength).ToArray();
        }
        catch (OS.CryptographicException)
        {
            throw DecryptionFailed();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(data);
        }
    }

    private static int Pbkdf2Blocks(string prfOid, int keyLength) =>
        prfOid == PbeOids.HmacWithSha1 ? (keyLength + Sha1Length - 1) / Sha1Length : 1;

    private static byte[] ReadPbes2(
        AsnReader algorithm,
        byte[] ciphertext,
        PbePassword password,
        ref int iterationBudget)
    {
        AsnReader parameters = algorithm.ReadSequence();
        DerGuard.NoTrailingData(algorithm);

        // keyDerivationFunc
        AsnReader kdf = parameters.ReadSequence();
        string kdfOid = kdf.ReadObjectIdentifier();
        if (kdfOid != PbeOids.Pbkdf2)
        {
            throw new OS.CryptographicException(
                $"Unsupported PBES2 key derivation function: {kdfOid}.");
        }

        AsnReader pbkdf2 = kdf.ReadSequence();
        byte[] salt = pbkdf2.ReadOctetString();

        if (!pbkdf2.TryReadInt32(out int iterations))
        {
            throw new OS.CryptographicException("The PBKDF2 iteration count is invalid.");
        }

        int? keyLengthHint = null;
        string prfOid = PbeOids.HmacWithSha1;

        while (pbkdf2.HasData)
        {
            Asn1Tag next = pbkdf2.PeekTag();
            if (next.TagClass == TagClass.Universal && next.TagValue == (int)UniversalTagNumber.Integer)
            {
                if (!pbkdf2.TryReadInt32(out int declaredKeyLength))
                {
                    throw new OS.CryptographicException("The PBKDF2 key length is invalid.");
                }

                keyLengthHint = declaredKeyLength;
            }
            else
            {
                AsnReader prf = pbkdf2.ReadSequence();
                prfOid = prf.ReadObjectIdentifier();

                // The PRF AlgorithmIdentifier conventionally carries an explicit NULL here.
                while (prf.HasData)
                {
                    prf.ReadEncodedValue();
                }
            }
        }

        // encryptionScheme
        AsnReader scheme = parameters.ReadSequence();
        string cipherOid = scheme.ReadObjectIdentifier();
        byte[] iv = scheme.ReadOctetString();

        int keyLength = cipherOid switch {
            PbeOids.Aes128Cbc => 16,
            PbeOids.Aes192Cbc => 24,
            PbeOids.Aes256Cbc => 32,
            _ => throw new OS.CryptographicException(
                $"Unsupported PBES2 encryption scheme: {cipherOid}."),
        };

        if (keyLengthHint is int hint && hint != keyLength)
        {
            throw new OS.CryptographicException(
                "The PBKDF2 key length does not match the encryption scheme.");
        }

        SpendIterations(iterations, ref iterationBudget, Pbkdf2Blocks(prfOid, keyLength));

        byte[] passwordBytes = password.ForPbkdf2();
        byte[] key = new byte[keyLength];

        try
        {
            Pbkdf2.DeriveKey(HmacFactoryFor(prfOid), passwordBytes, salt, iterations, key);
            return AesCbcDecrypt(key, iv, ciphertext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    private static void WritePbes2AlgorithmIdentifier(
        AsnWriter writer,
        byte[] salt,
        int iterations,
        string prfOid,
        string cipherOid,
        byte[] iv)
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(PbeOids.Pbes2);

            using (writer.PushSequence())
            {
                // keyDerivationFunc
                using (writer.PushSequence())
                {
                    writer.WriteObjectIdentifier(PbeOids.Pbkdf2);

                    using (writer.PushSequence())
                    {
                        writer.WriteOctetString(salt);
                        writer.WriteInteger(iterations);

                        // The PRF is optional and defaults to HMAC-SHA-1. Write it explicitly for
                        // anything else; omitting it for SHA-1 keeps the encoding canonical.
                        if (prfOid != PbeOids.HmacWithSha1)
                        {
                            using (writer.PushSequence())
                            {
                                writer.WriteObjectIdentifier(prfOid);
                                writer.WriteNull();
                            }
                        }
                    }
                }

                // encryptionScheme
                using (writer.PushSequence())
                {
                    writer.WriteObjectIdentifier(cipherOid);
                    writer.WriteOctetString(iv);
                }
            }
        }
    }

    /// <summary>
    /// Maps a pseudorandom function to the OID PBES2 records for it.
    /// </summary>
    /// <remarks>
    /// Total by construction: <see cref="PbeOptions"/> only admits values that have an OID, which
    /// is the whole reason it takes an enum rather than a hash name.
    /// </remarks>
    private static string PrfOidFor(Pbkdf2Prf prf) => prf switch {
        Pbkdf2Prf.HmacSha1 => PbeOids.HmacWithSha1,
        Pbkdf2Prf.HmacSha384 => PbeOids.HmacWithSha384,
        Pbkdf2Prf.HmacSha512 => PbeOids.HmacWithSha512,
        _ => PbeOids.HmacWithSha256,
    };

    private static HmacFactory HmacFactoryFor(string prfOid) => prfOid switch {
#pragma warning disable CS0618 // HMAC-SHA-1 is the RFC 8018 default PRF; legacy files rely on it.
        PbeOids.HmacWithSha256 => static key => new HmacSha256(key),
        PbeOids.HmacWithSha384 => static key => new HmacSha384(key),
        PbeOids.HmacWithSha512 => static key => new HmacSha512(key),
        PbeOids.HmacWithSha1 => static key => new HmacSha1(key),
        _ => throw new OS.CryptographicException(
            $"Unsupported PBKDF2 pseudorandom function: {prfOid}."),
#pragma warning restore CS0618
    };

    private static byte[] AesCbcEncrypt(byte[] key, byte[] iv, ReadOnlySpan<byte> plaintext)
    {
        using SymmetricCipher aes = CreateAes(key.Length);
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        return aes.Encrypt(plaintext);
    }

    private static byte[] AesCbcDecrypt(byte[] key, byte[] iv, ReadOnlySpan<byte> ciphertext)
    {
        if (iv.Length != AesBlockLength)
        {
            throw new OS.CryptographicException("The AES-CBC initialization vector must be 16 bytes.");
        }

        using SymmetricCipher aes = CreateAes(key.Length);
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        try
        {
            return aes.Decrypt(ciphertext);
        }
        catch (OS.CryptographicException)
        {
            throw DecryptionFailed();
        }
    }

    private static SymmetricCipher CreateAes(int keyLength) => keyLength switch {
        16 => Aes128.Create(),
        24 => Aes192.Create(),
        32 => Aes256.Create(),
        _ => throw new OS.CryptographicException($"Unsupported AES key length: {keyLength}."),
    };

}

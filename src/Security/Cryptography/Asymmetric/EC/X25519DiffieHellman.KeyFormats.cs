// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using OS = System.Security.Cryptography;

/// <content>
/// The PKCS#8, SubjectPublicKeyInfo and PEM members (RFC 8410).
/// </content>
public sealed partial class X25519DiffieHellman
{
    private static readonly int Pkcs8PemSize =
        PemFormat.GetEncodedSize(CurvePrivateKey.GetPkcs8Length(AlgorithmOid, PrivateKeySizeInBytes), PemLabels.Pkcs8PrivateKey);

    private const string AlgorithmOid = "1.3.101.110";

    /// <summary>
    /// Imports a public key from a <c>SubjectPublicKeyInfo</c>.
    /// </summary>
    /// <param name="source">The DER encoding.</param>
    /// <returns>The key without a private part.</returns>
    /// <exception cref="OS.CryptographicException">The encoding is malformed, or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportSubjectPublicKeyInfo(ReadOnlySpan<byte> source) =>
        KeyFormat.ImportSpki(source, FromSpki);

    /// <summary>
    /// Imports a public key from a <c>SubjectPublicKeyInfo</c>.
    /// </summary>
    /// <param name="source">The DER encoding.</param>
    /// <returns>The key without a private part.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="OS.CryptographicException">The encoding is malformed, or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportSubjectPublicKeyInfo(byte[] source)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return ImportSubjectPublicKeyInfo(new ReadOnlySpan<byte>(source));
    }

    /// <summary>
    /// Exports the public key as <c>SubjectPublicKeyInfo</c>.
    /// </summary>
    /// <returns>The DER encoding.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public byte[] ExportSubjectPublicKeyInfo() =>
        KeyFormat.ExportSpki(AlgorithmOid, GetPublicKey());

    /// <summary>
    /// Exports the public key as <c>SubjectPublicKeyInfo</c> in PEM.
    /// </summary>
    /// <returns>The PEM text.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public string ExportSubjectPublicKeyInfoPem() =>
        KeyFormat.ExportSpkiPem(AlgorithmOid, GetPublicKey());

    /// <summary>
    /// Writes the public key as <c>SubjectPublicKeyInfo</c> into a buffer.
    /// </summary>
    /// <param name="destination">The buffer.</param>
    /// <param name="bytesWritten">The number of bytes written.</param>
    /// <returns><see langword="false"/> if the buffer is too small.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public bool TryExportSubjectPublicKeyInfo(Span<byte> destination, out int bytesWritten) =>
        KeyFormat.TryExportSpki(AlgorithmOid, GetPublicKey(), destination, out bytesWritten);

    /// <summary>
    /// Returns the number of characters that <see cref="TryExportSubjectPublicKeyInfoPem"/> writes.
    /// </summary>
    /// <returns>The number of characters.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public int GetSubjectPublicKeyInfoPemSize() =>
        KeyFormat.GetSpkiPemSize(AlgorithmOid, GetPublicKey());

    /// <summary>
    /// Writes the public key as PEM into a buffer.
    /// </summary>
    /// <param name="destination">The buffer.</param>
    /// <param name="charsWritten">The number of characters written.</param>
    /// <returns><see langword="false"/> if the buffer is too small.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    public bool TryExportSubjectPublicKeyInfoPem(Span<char> destination, out int charsWritten) =>
        KeyFormat.TryExportSpkiPem(AlgorithmOid, GetPublicKey(), destination, out charsWritten);

    /// <summary>
    /// Imports a private key from PKCS#8 <c>PrivateKeyInfo</c> (RFC 8410 section 7).
    /// </summary>
    /// <param name="source">The DER encoding.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="OS.CryptographicException">The encoding is malformed, or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportPkcs8PrivateKey(ReadOnlySpan<byte> source) =>
        KeyFormat.ImportPkcs8(source, FromPkcs8);

    /// <summary>
    /// Imports a private key from PKCS#8 <c>PrivateKeyInfo</c> (RFC 8410 section 7).
    /// </summary>
    /// <param name="source">The DER encoding.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="OS.CryptographicException">The encoding is malformed, or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportPkcs8PrivateKey(byte[] source)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return ImportPkcs8PrivateKey(new ReadOnlySpan<byte>(source));
    }

    /// <summary>
    /// Exports the private key as PKCS#8 <c>PrivateKeyInfo</c>.
    /// </summary>
    /// <returns>The DER encoding, which the caller must erase.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public byte[] ExportPkcs8PrivateKey() => CurvePrivateKey.WritePkcs8(AlgorithmOid, GetPrivateKey());

    /// <summary>
    /// Writes the private key as PKCS#8 <c>PrivateKeyInfo</c> into a buffer, which the caller must erase.
    /// </summary>
    /// <param name="destination">The buffer.</param>
    /// <param name="bytesWritten">The number of bytes written.</param>
    /// <returns><see langword="false"/> if the buffer is too small.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public bool TryExportPkcs8PrivateKey(Span<byte> destination, out int bytesWritten) =>
        CurvePrivateKey.TryWritePkcs8(AlgorithmOid, GetPrivateKey(), destination, out bytesWritten);

    /// <summary>
    /// Returns the number of characters that <see cref="TryExportPkcs8PrivateKeyPem"/> writes.
    /// </summary>
    /// <returns>The number of characters.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public int GetPkcs8PrivateKeyPemSize()
    {
        _ = GetPrivateKey();
        return Pkcs8PemSize;
    }

    /// <summary>
    /// Writes the private key as PKCS#8 in PEM into a buffer, which the caller must erase.
    /// </summary>
    /// <param name="destination">The buffer.</param>
    /// <param name="charsWritten">The number of characters written.</param>
    /// <returns><see langword="false"/> if the buffer is too small.</returns>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public bool TryExportPkcs8PrivateKeyPem(Span<char> destination, out int charsWritten)
    {
        byte[] encoded = CurvePrivateKey.WritePkcs8(AlgorithmOid, GetPrivateKey());
        try
        {
            return PemFormat.TryEncode(encoded, PemLabels.Pkcs8PrivateKey, destination, out charsWritten);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(encoded);
        }
    }

    /// <summary>
    /// Imports a private key from PKCS#8 <c>EncryptedPrivateKeyInfo</c>.
    /// </summary>
    /// <param name="password">The password, used as it is for the key derivation.</param>
    /// <param name="source">The DER encoding.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="OS.CryptographicException">The password is wrong, or the encoding is malformed or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, ReadOnlySpan<byte> source) =>
        KeyFormat.ImportEncryptedPkcs8(PbePassword.FromBytes(password), source, FromPkcs8);

    /// <summary>
    /// Imports a private key from PKCS#8 <c>EncryptedPrivateKeyInfo</c>.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="source">The DER encoding.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="OS.CryptographicException">The password is wrong, or the encoding is malformed or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source) =>
        KeyFormat.ImportEncryptedPkcs8(PbePassword.FromChars(password), source, FromPkcs8);

    /// <summary>
    /// Exports the private key as PKCS#8 <c>EncryptedPrivateKeyInfo</c>.
    /// </summary>
    /// <param name="password">The password, used as it is for the key derivation.</param>
    /// <param name="pbeOptions">The encryption algorithm, the pseudorandom function and the iteration count.</param>
    /// <returns>The DER encoding.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pbeOptions"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<byte> password, PbeOptions pbeOptions) =>
        ExportEncrypted(PbePassword.FromBytes(password), pbeOptions);

    /// <summary>
    /// Exports the private key as PKCS#8 <c>EncryptedPrivateKeyInfo</c>.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="pbeOptions">The encryption algorithm, the pseudorandom function and the iteration count.</param>
    /// <returns>The DER encoding.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pbeOptions"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeOptions pbeOptions) =>
        ExportEncrypted(PbePassword.FromChars(password), pbeOptions);

    /// <summary>
    /// Exports the private key as PKCS#8 <c>EncryptedPrivateKeyInfo</c> in PEM.
    /// </summary>
    /// <param name="password">The password, used as it is for the key derivation.</param>
    /// <param name="pbeOptions">The encryption algorithm, the pseudorandom function and the iteration count.</param>
    /// <returns>The PEM text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pbeOptions"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<byte> password, PbeOptions pbeOptions) =>
        PemFormat.EncodePublic(ExportEncrypted(PbePassword.FromBytes(password), pbeOptions), PemLabels.EncryptedPkcs8PrivateKey);

    /// <summary>
    /// Exports the private key as PKCS#8 <c>EncryptedPrivateKeyInfo</c> in PEM.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="pbeOptions">The encryption algorithm, the pseudorandom function and the iteration count.</param>
    /// <returns>The PEM text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pbeOptions"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeOptions pbeOptions) =>
        PemFormat.EncodePublic(ExportEncrypted(PbePassword.FromChars(password), pbeOptions), PemLabels.EncryptedPkcs8PrivateKey);

    /// <summary>
    /// Writes the private key as PKCS#8 <c>EncryptedPrivateKeyInfo</c> into a buffer.
    /// </summary>
    /// <param name="password">The password, used as it is for the key derivation.</param>
    /// <param name="pbeOptions">The encryption algorithm, the pseudorandom function and the iteration count.</param>
    /// <param name="destination">The buffer.</param>
    /// <param name="bytesWritten">The number of bytes written.</param>
    /// <returns><see langword="false"/> if the buffer is too small.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pbeOptions"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public bool TryExportEncryptedPkcs8PrivateKey(
        ReadOnlySpan<byte> password, PbeOptions pbeOptions, Span<byte> destination, out int bytesWritten) =>
        KeyFormat.TryWrite(ExportEncrypted(PbePassword.FromBytes(password), pbeOptions), destination, out bytesWritten);

    /// <summary>
    /// Writes the private key as PKCS#8 <c>EncryptedPrivateKeyInfo</c> into a buffer.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="pbeOptions">The encryption algorithm, the pseudorandom function and the iteration count.</param>
    /// <param name="destination">The buffer.</param>
    /// <param name="bytesWritten">The number of bytes written.</param>
    /// <returns><see langword="false"/> if the buffer is too small.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pbeOptions"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public bool TryExportEncryptedPkcs8PrivateKey(
        ReadOnlySpan<char> password, PbeOptions pbeOptions, Span<byte> destination, out int bytesWritten) =>
        KeyFormat.TryWrite(ExportEncrypted(PbePassword.FromChars(password), pbeOptions), destination, out bytesWritten);

    /// <summary>
    /// Writes the private key as PKCS#8 <c>EncryptedPrivateKeyInfo</c> in PEM into a buffer.
    /// </summary>
    /// <param name="password">The password, used as it is for the key derivation.</param>
    /// <param name="pbeOptions">The encryption algorithm, the pseudorandom function and the iteration count.</param>
    /// <param name="destination">The buffer.</param>
    /// <param name="charsWritten">The number of characters written.</param>
    /// <returns><see langword="false"/> if the buffer is too small.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pbeOptions"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public bool TryExportEncryptedPkcs8PrivateKeyPem(
        ReadOnlySpan<byte> password, PbeOptions pbeOptions, Span<char> destination, out int charsWritten) =>
        PemFormat.TryEncode(
            ExportEncrypted(PbePassword.FromBytes(password), pbeOptions), PemLabels.EncryptedPkcs8PrivateKey, destination, out charsWritten);

    /// <summary>
    /// Writes the private key as PKCS#8 <c>EncryptedPrivateKeyInfo</c> in PEM into a buffer.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="pbeOptions">The encryption algorithm, the pseudorandom function and the iteration count.</param>
    /// <param name="destination">The buffer.</param>
    /// <param name="charsWritten">The number of characters written.</param>
    /// <returns><see langword="false"/> if the buffer is too small.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pbeOptions"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">The key has been disposed.</exception>
    /// <exception cref="OS.CryptographicException">The key has no private part.</exception>
    public bool TryExportEncryptedPkcs8PrivateKeyPem(
        ReadOnlySpan<char> password, PbeOptions pbeOptions, Span<char> destination, out int charsWritten) =>
        PemFormat.TryEncode(
            ExportEncrypted(PbePassword.FromChars(password), pbeOptions), PemLabels.EncryptedPkcs8PrivateKey, destination, out charsWritten);

    /// <summary>
    /// Imports a key from a PEM text with one <c>PUBLIC KEY</c> or <c>PRIVATE KEY</c> block. Other blocks are ignored.
    /// </summary>
    /// <param name="source">The PEM text.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentException">There is no such block, more than one, or it is not valid base64.</exception>
    /// <exception cref="OS.CryptographicException">The encoding is malformed, or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportFromPem(ReadOnlySpan<char> source) =>
        KeyFormat.ImportFromPem(source, FromSpki, FromPkcs8);

    /// <summary>
    /// Imports a key from a PEM text with one <c>ENCRYPTED PRIVATE KEY</c> block. Other blocks are ignored.
    /// </summary>
    /// <param name="source">The PEM text.</param>
    /// <param name="password">The password.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentException">There is no such block, more than one, or it is not valid base64.</exception>
    /// <exception cref="OS.CryptographicException">The password is wrong, or the encoding is malformed or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password) =>
        KeyFormat.ImportFromEncryptedPem(source, PbePassword.FromChars(password), FromPkcs8);

    /// <summary>
    /// Imports a key from a PEM text with one <c>ENCRYPTED PRIVATE KEY</c> block. Other blocks are ignored.
    /// </summary>
    /// <param name="source">The PEM text.</param>
    /// <param name="passwordBytes">The password, used as it is for the key derivation.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentException">There is no such block, more than one, or it is not valid base64.</exception>
    /// <exception cref="OS.CryptographicException">The password is wrong, or the encoding is malformed or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<byte> passwordBytes) =>
        KeyFormat.ImportFromEncryptedPem(source, PbePassword.FromBytes(passwordBytes), FromPkcs8);

    /// <summary>
    /// Imports a key from a PEM text with one <c>ENCRYPTED PRIVATE KEY</c> block. Other blocks are ignored.
    /// </summary>
    /// <param name="source">The PEM text.</param>
    /// <param name="passwordBytes">The password, used as it is for the key derivation.</param>
    /// <returns>The key with its private part.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">There is no such block, more than one, or it is not valid base64.</exception>
    /// <exception cref="OS.CryptographicException">The password is wrong, or the encoding is malformed or not an X25519 key.</exception>
    public static X25519DiffieHellman ImportFromEncryptedPem(string source, byte[] passwordBytes)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        if (passwordBytes is null) throw new ArgumentNullException(nameof(passwordBytes));
        return ImportFromEncryptedPem(source.AsSpan(), new ReadOnlySpan<byte>(passwordBytes));
    }

    private static X25519DiffieHellman FromSpki(string algorithmOid, ReadOnlySpan<byte> publicKey)
    {
        CheckAlgorithm(algorithmOid);
        DerGuard.KeyLength(publicKey.Length, PublicKeySizeInBytes, "public key", "X25519");
        return ImportPublicKey(publicKey);
    }

    private static X25519DiffieHellman FromPkcs8(string algorithmOid, ReadOnlySpan<byte> privateKey)
    {
        CheckAlgorithm(algorithmOid);
        return ImportPrivateKey(CurvePrivateKey.Read(privateKey, PrivateKeySizeInBytes));
    }

    private static void CheckAlgorithm(string algorithmOid)
    {
        if (algorithmOid != AlgorithmOid) throw new OS.CryptographicException($"The key algorithm '{algorithmOid}' is not X25519.");
    }

    private byte[] ExportEncrypted(PbePassword password, PbeOptions pbeOptions)
    {
        byte[] encoded = CurvePrivateKey.WritePkcs8(AlgorithmOid, GetPrivateKey());
        try
        {
            return EncryptedPkcs8.Write(encoded, password, pbeOptions);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(encoded);
        }
    }
}

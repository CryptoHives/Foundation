// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using System;
using System.Globalization;
using System.Security.Cryptography;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;

/// <summary>
/// Identifies the key of a certificate (RFC 5280 §4.2.1.2).
/// </summary>
public sealed class X509SubjectKeyIdentifierExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.14";

    private const int HashLength = 20;
    private const int ShortHashLength = 8;

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="subjectKeyIdentifier">The key identifier.</param>
    /// <param name="critical">Whether the extension is critical, which RFC 5280 does not allow.</param>
    /// <exception cref="ArgumentNullException"><paramref name="subjectKeyIdentifier"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="subjectKeyIdentifier"/> is empty.</exception>
    public X509SubjectKeyIdentifierExtension(byte[] subjectKeyIdentifier, bool critical)
        : this((ReadOnlySpan<byte>)(subjectKeyIdentifier ?? throw new ArgumentNullException(nameof(subjectKeyIdentifier))), critical)
    {
    }

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="subjectKeyIdentifier">The key identifier.</param>
    /// <param name="critical">Whether the extension is critical, which RFC 5280 does not allow.</param>
    /// <exception cref="ArgumentException"><paramref name="subjectKeyIdentifier"/> is empty.</exception>
    public X509SubjectKeyIdentifierExtension(ReadOnlySpan<byte> subjectKeyIdentifier, bool critical = false)
        : this(Encode(subjectKeyIdentifier, critical))
    {
    }

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="subjectKeyIdentifier">The key identifier in hexadecimal digits.</param>
    /// <param name="critical">Whether the extension is critical, which RFC 5280 does not allow.</param>
    /// <exception cref="ArgumentNullException"><paramref name="subjectKeyIdentifier"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="subjectKeyIdentifier"/> is empty or not hexadecimal.</exception>
    public X509SubjectKeyIdentifierExtension(string subjectKeyIdentifier, bool critical)
        : this(ParseHex(subjectKeyIdentifier), critical)
    {
    }

    /// <summary>
    /// Creates the extension with the first 20 bytes of the SHA-256 hash of the key (RFC 7093 §2, method 1).
    /// </summary>
    /// <param name="key">The key of the certificate.</param>
    /// <param name="critical">Whether the extension is critical, which RFC 5280 does not allow.</param>
    /// <remarks>.NET uses SHA-1 if no algorithm is given.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    public X509SubjectKeyIdentifierExtension(CertificatePublicKey key, bool critical = false)
        : this(key, X509SubjectKeyIdentifierHashAlgorithm.ShortSha256, critical)
    {
    }

    /// <summary>
    /// Creates the extension with a hash of the key.
    /// </summary>
    /// <param name="key">The key of the certificate.</param>
    /// <param name="algorithm">How to compute the key identifier.</param>
    /// <param name="critical">Whether the extension is critical, which RFC 5280 does not allow.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="algorithm"/> is unknown.</exception>
    public X509SubjectKeyIdentifierExtension(CertificatePublicKey key, X509SubjectKeyIdentifierHashAlgorithm algorithm, bool critical)
        : this(ComputeKeyIdentifier(key, algorithm), critical)
    {
    }

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="encodedSubjectKeyIdentifier">The DER encoding of the value. Its OID can be <c>null</c>.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="ArgumentNullException"><paramref name="encodedSubjectKeyIdentifier"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="encodedSubjectKeyIdentifier"/> has another OID.</exception>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509SubjectKeyIdentifierExtension(AsnEncodedData encodedSubjectKeyIdentifier, bool critical)
        : this(FromEncodedData(_oid, encodedSubjectKeyIdentifier, critical, nameof(encodedSubjectKeyIdentifier)))
    {
    }

    private X509SubjectKeyIdentifierExtension(X509Extension source) : base(source) =>
        SubjectKeyIdentifierBytes = Read(static reader => reader.ReadOctets());

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509SubjectKeyIdentifierExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509SubjectKeyIdentifierExtension(e));

    /// <summary>
    /// Gets the key identifier in uppercase hexadecimal digits.
    /// </summary>
    [Obsolete("This creates a new string on each read. Use SubjectKeyIdentifierBytes instead.")]
    public string SubjectKeyIdentifier => BitConverter.ToString(SubjectKeyIdentifierBytes.ToArray()).Replace("-", "");

    /// <summary>
    /// Gets the key identifier.
    /// </summary>
    public ReadOnlyMemory<byte> SubjectKeyIdentifierBytes { get => Checked(field); }

    private static ReadOnlySpan<byte> ComputeKeyIdentifier(CertificatePublicKey key, X509SubjectKeyIdentifierHashAlgorithm algorithm)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));

        return algorithm switch {
            X509SubjectKeyIdentifierHashAlgorithm.Sha1 => Hash(HashAlgorithmName.SHA1),
            X509SubjectKeyIdentifierHashAlgorithm.ShortSha1 => Shorten(Hash(HashAlgorithmName.SHA1)),
            X509SubjectKeyIdentifierHashAlgorithm.CapiSha1 => HashInfo(HashAlgorithmName.SHA1),
            X509SubjectKeyIdentifierHashAlgorithm.Sha256 => HashInfo(HashAlgorithmName.SHA256),
            X509SubjectKeyIdentifierHashAlgorithm.Sha384 => HashInfo(HashAlgorithmName.SHA384),
            X509SubjectKeyIdentifierHashAlgorithm.Sha512 => HashInfo(HashAlgorithmName.SHA512),
            X509SubjectKeyIdentifierHashAlgorithm.ShortSha256 => Hash(HashAlgorithmName.SHA256).Slice(0, HashLength),
            X509SubjectKeyIdentifierHashAlgorithm.ShortSha384 => Hash(HashAlgorithmName.SHA384).Slice(0, HashLength),
            X509SubjectKeyIdentifierHashAlgorithm.ShortSha512 => Hash(HashAlgorithmName.SHA512).Slice(0, HashLength),
            _ => throw new ArgumentOutOfRangeException(nameof(algorithm))
        };

        Span<byte> Hash(HashAlgorithmName name) => CryptoHelper.HashData(name, key.KeyBits.Span);

        Span<byte> HashInfo(HashAlgorithmName name) => CryptoHelper.HashData(name, key.SubjectPublicKeyInfo.Span);

        static Span<byte> Shorten(Span<byte> hash)
        {
            Span<byte> result = hash.Slice(HashLength - ShortHashLength);
            result[0] = (byte)(0x40 | (result[0] & 0x0F));
            return result;
        }
    }

    private static byte[] ParseHex(string subjectKeyIdentifier)
    {
        if (subjectKeyIdentifier is null) throw new ArgumentNullException(nameof(subjectKeyIdentifier));
        if (subjectKeyIdentifier.Length % 2 != 0) throw new ArgumentException("The number of digits is odd.", nameof(subjectKeyIdentifier));

        byte[] result = new byte[subjectKeyIdentifier.Length / 2];
        for (int i = 0; i < result.Length; i++)
        {
            if (!byte.TryParse(subjectKeyIdentifier.Substring(i * 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out result[i]))
                throw new ArgumentException("The key identifier is not hexadecimal.", nameof(subjectKeyIdentifier));
        }

        return result;
    }

    private static X509Extension Encode(ReadOnlySpan<byte> subjectKeyIdentifier, bool critical)
    {
        if (subjectKeyIdentifier.IsEmpty) throw new ArgumentException("The key identifier is empty.", nameof(subjectKeyIdentifier));

        byte[] value = subjectKeyIdentifier.ToArray();
        return Create(_oid, critical, writer => writer.WriteOctetString(value));
    }
}

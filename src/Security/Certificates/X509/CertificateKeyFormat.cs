// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asn1;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;
using System.Security.Cryptography;
using MLDsa = CryptoHives.Foundation.Security.Cryptography.Dsa.MLDsa;
using MLKem = CryptoHives.Foundation.Security.Cryptography.Kem.MLKem;
using SlhDsa = CryptoHives.Foundation.Security.Cryptography.Dsa.SlhDsa;
using X25519DiffieHellman = CryptoHives.Foundation.Security.Cryptography.Asymmetric.X25519DiffieHellman;
using X448DiffieHellman = CryptoHives.Foundation.Security.Cryptography.Asymmetric.X448DiffieHellman;

/// <summary>
/// Reads and writes the private keys of <see cref="CertificateKey"/> as PKCS#8 (RFC 5958).
/// </summary>
internal static class CertificateKeyFormat
{
    private const string OidRsa = "1.2.840.113549.1.1.1";
    private const string OidRsaPss = "1.2.840.113549.1.1.10";
    private const string OidECPublicKey = "1.2.840.10045.2.1";
    private const string OidEd25519 = "1.3.101.112";
    private const string OidEd448 = "1.3.101.113";
    private const string OidX25519 = "1.3.101.110";
    private const string OidX448 = "1.3.101.111";

    private const AsnEncodingRules Der = AsnEncodingRules.DER;

    private static readonly Asn1Tag _curveTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _publicKeyTag = X509DerEncoding.ContextTag(1, isConstructed: true);

    /// <summary>
    /// Reads a <c>PrivateKeyInfo</c>.
    /// </summary>
    /// <param name="source">The encoding.</param>
    /// <exception cref="CryptographicException">The key is malformed, not valid or not supported.</exception>
    public static CertificateKey Read(ReadOnlySpan<byte> source)
    {
        ReadOnlySpan<byte> content = Pkcs8.Read(source, out string oid, out byte[] parameters);
        try
        {
            switch (oid)
            {
                case OidRsa:
                    if (parameters.Length != 0 && !parameters.AsSpan().SequenceEqual(X509DerEncoding.Null)) throw InvalidParameters();
                    return ReadRsa(content, KnownOids.RsaEncryption, X509DerEncoding.Null);
                case OidRsaPss:
                    return ReadRsa(content, KnownOids.RsaPss, parameters);
                case OidECPublicKey:
                    return ReadECDsa(content, parameters);
                case OidEd25519:
                    if (parameters.Length != 0) throw InvalidParameters();
                    return CertificateKey.CreateEd25519(ReadOctets(content));
                case OidEd448:
                    if (parameters.Length != 0) throw InvalidParameters();
                    return CertificateKey.CreateEd448(ReadOctets(content));
                case OidX25519:
                    var x25519 = X25519DiffieHellman.ImportPkcs8PrivateKey(source);
                    return new KeyEstablishmentCertificateKey(x25519.ExportSubjectPublicKeyInfo(), x25519.ExportPkcs8PrivateKey, x25519);
                case OidX448:
                    var x448 = X448DiffieHellman.ImportPkcs8PrivateKey(source);
                    return new KeyEstablishmentCertificateKey(x448.ExportSubjectPublicKeyInfo(), x448.ExportPkcs8PrivateKey, x448);
                default:
                    return ReadPqc(source, oid);
            }
        }
        catch (Exception e) when (e is AsnContentException or ArgumentException or NotSupportedException)
        {
            throw new CryptographicException("The private key is not valid or not supported.", e);
        }
    }

    /// <summary>
    /// Writes an RSA key (RFC 8017 Appendix A.1.2) with the algorithm of its public key.
    /// </summary>
    /// <param name="publicKey">The public key.</param>
    /// <param name="key">The private key.</param>
    public static byte[] WriteRsa(CertificatePublicKey publicKey, RSAKeyParameters key)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            Pkcs8.WriteHeader(
                writer, publicKey.Algorithm == CertificateKeyAlgorithm.RsaPss ? OidRsaPss : OidRsa, publicKey.AlgorithmParameters.Span);
            using (writer.PushOctetString())
            using (writer.PushSequence())
            {
                writer.WriteInteger(0);
                WriteInteger(writer, key.Modulus);
                WriteInteger(writer, key.PublicExponent);
                WriteInteger(writer, key.PrivateExponent!);
                WriteInteger(writer, key.P!);
                WriteInteger(writer, key.Q!);
                WriteInteger(writer, key.Dp!);
                WriteInteger(writer, key.Dq!);
                WriteInteger(writer, key.QInv!);
            }
        }

        return writer.Encode();
    }

    /// <summary>
    /// Writes an EC key (RFC 5915) with its public key.
    /// </summary>
    /// <param name="publicKey">The public key.</param>
    /// <param name="privateKey">The private value.</param>
    public static byte[] WriteECDsa(CertificatePublicKey publicKey, ReadOnlySpan<byte> privateKey)
    {
        using var pooledCurve = PooledAsnWriter.Get();
        pooledCurve.Writer.WriteObjectIdentifier(KnownOids.ForCurve(publicKey.Curve!));

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            Pkcs8.WriteHeader(writer, OidECPublicKey, pooledCurve.Writer.Encode());
            using (writer.PushOctetString())
            using (writer.PushSequence())
            {
                writer.WriteInteger(1);
                writer.WriteOctetString(privateKey);
                using (writer.PushSequence(_publicKeyTag)) writer.WriteBitString(publicKey.KeyBits.Span);
            }
        }

        return writer.Encode();
    }

    /// <summary>
    /// Writes an Ed25519 or Ed448 key (RFC 8410 §7).
    /// </summary>
    /// <param name="algorithm">The key algorithm.</param>
    /// <param name="seed">The private key.</param>
    public static byte[] WriteEdDsa(CertificateKeyAlgorithm algorithm, ReadOnlySpan<byte> seed)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            Pkcs8.WriteHeader(writer, algorithm == CertificateKeyAlgorithm.Ed25519 ? OidEd25519 : OidEd448, default);
            using (writer.PushOctetString()) writer.WriteOctetString(seed);
        }

        return writer.Encode();
    }

    /// <summary>
    /// Decodes the only PEM block with a given label.
    /// </summary>
    /// <param name="source">The PEM text. Blocks with other labels are ignored.</param>
    /// <param name="label">The label.</param>
    /// <returns>The decoded data, which the caller must erase if it is secret.</returns>
    /// <exception cref="ArgumentException">There is no such block, more than one, or it is malformed.</exception>
    public static byte[] DecodePem(ReadOnlySpan<char> source, string label)
    {
        PemBlock found = default;
        int position = 0;
        while (PemFormat.TryFindBlock(source, ref position, out PemBlock block))
        {
            if (!block.LabelIs(source, label)) continue;
            if (found.Found) throw new ArgumentException($"The PEM text has more than one '{label}' block.", nameof(source));
            found = block;
        }

        if (!found.Found) throw new ArgumentException($"The PEM text has no '{label}' block.", nameof(source));

        try
        {
            return PemFormat.Decode(source, found);
        }
        catch (FormatException e)
        {
            throw new ArgumentException("The PEM text is malformed.", nameof(source), e);
        }
    }

    private static RsaCertificateKey ReadRsa(ReadOnlySpan<byte> content, ReadOnlySpan<byte> oid, ReadOnlySpan<byte> parameters)
    {
        ReadOnlySpan<byte> sequence = ReadSequence(content);
        if (!AsnDecoder.TryReadInt32(sequence, Der, out int version, out int consumed) || version != 0)
            throw new CryptographicException("RSA keys with more than two primes are not supported.");

        sequence = sequence.Slice(consumed);
        byte[] modulus = ReadUnsignedInteger(ref sequence).ToArray();
        byte[] exponent = ReadUnsignedInteger(ref sequence).ToArray();
        CertificatePublicKey publicKey = CertificatePublicKey.FromRsa(oid, parameters, modulus, exponent);
        if (publicKey.KeySizeBits < CertificatePublicKey.MinRsaSigningBits)
            throw new CryptographicException($"An RSA key needs at least {CertificatePublicKey.MinRsaSigningBits} bits to sign.");

        int primeLength = (modulus.Length + 1) / 2;
        var key = new RSAKeyParameters(
            modulus,
            exponent,
            new byte[modulus.Length],
            new byte[primeLength],
            new byte[primeLength],
            new byte[primeLength],
            new byte[primeLength],
            new byte[primeLength]);
        bool read = false;
        try
        {
            ReadPrivateInteger(ref sequence, key.PrivateExponent!);
            ReadPrivateInteger(ref sequence, key.P!);
            ReadPrivateInteger(ref sequence, key.Q!);
            ReadPrivateInteger(ref sequence, key.Dp!);
            ReadPrivateInteger(ref sequence, key.Dq!);
            ReadPrivateInteger(ref sequence, key.QInv!);
            NoTrailingData(sequence);
            read = true;
        }
        finally
        {
            if (!read) key.Dispose();
        }

        return RsaCertificateKey.Create(publicKey, key, allowLegacy: false);
    }

    private static void ReadPrivateInteger(scoped ref ReadOnlySpan<byte> sequence, byte[] destination)
    {
        ReadOnlySpan<byte> integer = ReadUnsignedInteger(ref sequence);
        if (integer.Length > destination.Length) throw new CryptographicException("The RSA private key is not valid.");
        integer.CopyTo(destination.AsSpan(destination.Length - integer.Length));
    }

    private static ECDsaCertificateKey ReadECDsa(ReadOnlySpan<byte> content, byte[] parameters)
    {
        var parameterReader = new AsnReader(parameters, Der);
        string curve = parameterReader.ReadObjectIdentifier();
        parameterReader.ThrowIfNotEmpty();

        ReadOnlySpan<byte> sequence = ReadSequence(content);
        if (!AsnDecoder.TryReadInt32(sequence, Der, out int version, out int consumed) || version != 1)
            throw new CryptographicException("The version of the EC private key is not 1.");

        sequence = sequence.Slice(consumed);
        ReadOnlySpan<byte> privateKey = ReadOctetString(ref sequence);
        if (IsNext(sequence, _curveTag) && !ReadExplicit(ref sequence, _curveTag).SequenceEqual(parameters))
            throw new CryptographicException("The EC private key names two curves.");

        bool hasPoint = IsNext(sequence, _publicKeyTag);
        ReadOnlySpan<byte> point = default;
        if (hasPoint)
        {
            ReadOnlySpan<byte> field = ReadExplicit(ref sequence, _publicKeyTag);
            if (!AsnDecoder.TryReadPrimitiveBitString(field, Der, out int unusedBitCount, out point, out consumed) || unusedBitCount != 0)
                throw new AsnContentException("The bit string is malformed.");

            NoTrailingData(field.Slice(consumed));
        }

        NoTrailingData(sequence);
        return hasPoint
            ? ECDsaCertificateKey.Import(curve, privateKey, point)
            : ECDsaCertificateKey.Import(curve, privateKey);
    }

    private static CertificateKey ReadPqc(ReadOnlySpan<byte> source, string oid)
    {
        ReadOnlySpan<byte> content = ObjectIdentifier.FromString(oid).Content;
        if (PqcOids.GetMLDsa(content) is not null) return new MLDsaCertificateKey(MLDsa.ImportPkcs8PrivateKey(source), ownsKey: true);
        if (PqcOids.GetSlhDsa(content) is not null) return new SlhDsaCertificateKey(SlhDsa.ImportPkcs8PrivateKey(source), ownsKey: true);
        if (PqcOids.GetMLKem(content) is not null)
        {
            var mlKem = MLKem.ImportPkcs8PrivateKey(source);
            return new KeyEstablishmentCertificateKey(mlKem.ExportSubjectPublicKeyInfo(), mlKem.ExportPkcs8PrivateKey, mlKem);
        }

        throw new CryptographicException($"The private key algorithm {oid} is not supported.");
    }

    private static ReadOnlySpan<byte> ReadSequence(ReadOnlySpan<byte> content)
    {
        AsnDecoder.ReadSequence(content, Der, out int offset, out int length, out int consumed);
        NoTrailingData(content.Slice(consumed));
        return content.Slice(offset, length);
    }

    private static ReadOnlySpan<byte> ReadOctets(ReadOnlySpan<byte> content)
    {
        ReadOnlySpan<byte> value = ReadOctetString(ref content);
        NoTrailingData(content);
        return value;
    }

    private static ReadOnlySpan<byte> ReadOctetString(scoped ref ReadOnlySpan<byte> source)
    {
        if (!AsnDecoder.TryReadPrimitiveOctetString(source, Der, out ReadOnlySpan<byte> value, out int consumed))
            throw new AsnContentException("The octet string is malformed.");

        source = source.Slice(consumed);
        return value;
    }

    private static ReadOnlySpan<byte> ReadUnsignedInteger(scoped ref ReadOnlySpan<byte> source)
    {
        ReadOnlySpan<byte> value = AsnDecoder.ReadIntegerBytes(source, Der, out int consumed);
        source = source.Slice(consumed);
        if ((value[0] & 0x80) != 0) throw new AsnContentException("The integer must not be negative.");

        return value.Length > 1 && value[0] == 0 ? value.Slice(1) : value;
    }

    private static ReadOnlySpan<byte> ReadExplicit(scoped ref ReadOnlySpan<byte> source, Asn1Tag tag)
    {
        AsnDecoder.ReadSequence(source, Der, out int offset, out int length, out int consumed, tag);
        ReadOnlySpan<byte> content = source.Slice(offset, length);
        source = source.Slice(consumed);
        return content;
    }

    private static bool IsNext(ReadOnlySpan<byte> source, Asn1Tag tag) =>
        Asn1Tag.TryDecode(source, out Asn1Tag next, out _) && next == tag;

    private static void NoTrailingData(ReadOnlySpan<byte> rest)
    {
        if (!rest.IsEmpty) throw new AsnContentException("The value is followed by unexpected data.");
    }

    private static void WriteInteger(AsnWriter writer, byte[] value) =>
        writer.WriteIntegerUnsigned(X509DerEncoding.TrimLeadingZeros(value));

    private static CryptographicException InvalidParameters() => new("The parameters of the private key algorithm are not valid.");
}

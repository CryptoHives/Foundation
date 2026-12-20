// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asn1;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Rsa;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;
using System.Security.Cryptography;
using CH = CryptoHives.Foundation.Security.Cryptography;
using MLDsa = CryptoHives.Foundation.Security.Cryptography.Dsa.MLDsa;
using MLKem = CryptoHives.Foundation.Security.Cryptography.Kem.MLKem;
using SlhDsa = CryptoHives.Foundation.Security.Cryptography.Dsa.SlhDsa;
using X25519DiffieHellman = CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC.X25519DiffieHellman;
using X448DiffieHellman = CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC.X448DiffieHellman;

/// <summary>
/// Reads and writes the private keys of <see cref="CertificateKey"/> as PKCS#8 (RFC 5958).
/// </summary>
internal static class CertificateKeyFormat
{
    private const string OidRsa = "1.2.840.113549.1.1.1";
    private const string OidECPublicKey = "1.2.840.10045.2.1";
    private const string OidEd25519 = "1.3.101.112";
    private const string OidEd448 = "1.3.101.113";
    private const string OidX25519 = "1.3.101.110";
    private const string OidX448 = "1.3.101.111";

    private static readonly Asn1Tag _curveTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _publicKeyTag = X509DerEncoding.ContextTag(1, isConstructed: true);

    /// <summary>
    /// Reads a <c>PrivateKeyInfo</c>.
    /// </summary>
    /// <param name="source">The encoding.</param>
    /// <exception cref="CryptographicException">The key is malformed, not valid or not supported.</exception>
    public static CertificateKey Read(ReadOnlySpan<byte> source)
    {
        byte[] content = Pkcs8.Read(source, out string oid, out byte[] parameters);
        try
        {
            switch (oid)
            {
                case OidRsa:
                    if (parameters.Length != 0 && !parameters.AsSpan().SequenceEqual(X509DerEncoding.Null)) throw InvalidParameters();
                    return ReadRsa(content);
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
        finally
        {
            CH.CryptographicOperations.ZeroMemory(content);
        }
    }

    /// <summary>
    /// Writes an RSA key (RFC 8017 Appendix A.1.2).
    /// </summary>
    /// <param name="key">The private key.</param>
    public static byte[] Write(RsaKeyParameters key)
    {
        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            Pkcs8.WriteHeader(writer, OidRsa, X509DerEncoding.Null);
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

    private static RsaCertificateKey ReadRsa(byte[] content)
    {
        AsnReader sequence = ReadSequence(content);
        if (!sequence.TryReadInt32(out int version) || version != 0)
            throw new CryptographicException("RSA keys with more than two primes are not supported.");

        byte[] modulus = sequence.ReadUnsignedInteger().ToArray();
        byte[] exponent = sequence.ReadUnsignedInteger().ToArray();
        CertificatePublicKey publicKey = CertificatePublicKey.FromRsa(modulus, exponent);
        if (publicKey.KeySizeBits < CertificatePublicKey.MinRsaSigningBits)
            throw new CryptographicException($"An RSA key needs at least {CertificatePublicKey.MinRsaSigningBits} bits to sign.");

        int primeLength = (modulus.Length + 1) / 2;
        var key = new RsaKeyParameters(
            modulus,
            exponent,
            new byte[modulus.Length],
            new byte[primeLength],
            new byte[primeLength],
            new byte[primeLength],
            new byte[primeLength],
            new byte[primeLength]);
        try
        {
            foreach (byte[]? value in new[] { key.PrivateExponent, key.P, key.Q, key.Dp, key.Dq, key.QInv })
            {
                ReadOnlySpan<byte> integer = sequence.ReadUnsignedInteger().Span;
                if (integer.Length > value!.Length) throw new CryptographicException("The RSA private key is not valid.");
                integer.CopyTo(value.AsSpan(value.Length - integer.Length));
            }

            sequence.ThrowIfNotEmpty();
        }
        catch
        {
            key.Dispose();
            throw;
        }

        return RsaCertificateKey.Create(publicKey, key, allowLegacy: false);
    }

    private static ECDsaCertificateKey ReadECDsa(byte[] content, byte[] parameters)
    {
        var parameterReader = new AsnReader(parameters, AsnEncodingRules.DER);
        string curve = parameterReader.ReadObjectIdentifier();
        parameterReader.ThrowIfNotEmpty();

        AsnReader sequence = ReadSequence(content);
        if (!sequence.TryReadInt32(out int version) || version != 1) throw new CryptographicException("The version of the EC private key is not 1.");

        ReadOnlyMemory<byte> privateKey = sequence.ReadOctets();
        if (sequence.IsNext(_curveTag) && !sequence.ReadSequence(_curveTag).ReadEncodedValue().Span.SequenceEqual(parameters))
            throw new CryptographicException("The EC private key names two curves.");

        ReadOnlyMemory<byte>? publicKey = null;
        if (sequence.IsNext(_publicKeyTag)) publicKey = sequence.ReadSequence(_publicKeyTag).ReadBitStringBytes();
        sequence.ThrowIfNotEmpty();

        return publicKey is { } point
            ? ECDsaCertificateKey.Import(curve, privateKey.Span, point.Span)
            : ECDsaCertificateKey.Import(curve, privateKey.Span);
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

    private static AsnReader ReadSequence(byte[] content)
    {
        var reader = new AsnReader(content, AsnEncodingRules.DER);
        AsnReader sequence = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        return sequence;
    }

    private static ReadOnlySpan<byte> ReadOctets(byte[] content)
    {
        var reader = new AsnReader(content, AsnEncodingRules.DER);
        ReadOnlyMemory<byte> value = reader.ReadOctets();
        reader.ThrowIfNotEmpty();
        return value.Span;
    }

    private static void WriteInteger(AsnWriter writer, byte[] value) =>
        writer.WriteIntegerUnsigned(X509DerEncoding.TrimLeadingZeros(value));

    private static CryptographicException InvalidParameters() => new("The parameters of the private key algorithm are not valid.");
}

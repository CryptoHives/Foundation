// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Rsa;
using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Verifies the signatures of certificates, requests, CRLs and OCSP responses.
/// </summary>
internal static class SignatureVerifier
{
    // The RSA code works on the stack, so the size of an untrusted key must be limited.
    private const int MaxRsaModulusBytes = 2048;
    private const int MaxRsaExponentBytes = 8;

    /// <summary>
    /// Verifies a signature.
    /// </summary>
    /// <param name="data">The signed data.</param>
    /// <param name="signature">The signature.</param>
    /// <param name="algorithmOid">The signature algorithm.</param>
    /// <param name="subjectPublicKeyInfo">The encoded public key.</param>
    /// <returns><c>true</c> if the signature is valid; <c>false</c> if it is not, or if the key or signature is malformed,
    /// not supported or does not fit the algorithm.</returns>
    public static bool Verify(
        ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, string algorithmOid, ReadOnlySpan<byte> subjectPublicKeyInfo)
    {
        try
        {
            byte[] key = Spki.Read(subjectPublicKeyInfo, out string keyOid, out byte[] parameters);
            return SignatureAlgorithm.GetKeyAlgorithm(algorithmOid) switch {
                "RSA" => keyOid == KeyEncoding.OidRsa && parameters is [5, 0] && VerifyRsa(data, signature, algorithmOid, key),
                "ECDSA" => keyOid == KeyEncoding.OidEcPublicKey && VerifyECDsa(data, signature, algorithmOid, key, parameters),
                "Ed25519" => keyOid == algorithmOid && parameters.Length == 0 && Ed25519.Verify(key, data, signature),
                "Ed448" => keyOid == algorithmOid && parameters.Length == 0 && Ed448.Verify(key, data, signature),
                _ => false
            };
        }
        catch (Exception e) when (e is AsnContentException or CryptographicException or ArgumentException)
        {
            return false;
        }
    }

    private static bool VerifyRsa(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, string algorithmOid, byte[] encodedKey)
    {
        using RsaKeyParameters key = KeyEncoding.ImportRsaPublicKey(encodedKey);
        if (key.Modulus.Length > MaxRsaModulusBytes || key.PublicExponent.Length > MaxRsaExponentBytes) return false;

        string hashName = SignatureAlgorithm.GetHashAlgorithm(algorithmOid)!;
        byte[] hash = CryptoHelper.HashData(X509DerEncoding.ToHashAlgorithmName(hashName), data);
        using var rsa = new RsaCipher(key);
        return algorithmOid == SignatureAlgorithm.OidRsaPss
            ? rsa.VerifyPss(hash, signature.ToArray(), hashName)
            : rsa.VerifyPkcs1(hash, signature.ToArray(), hashName);
    }

    private static bool VerifyECDsa(
        ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, string algorithmOid, byte[] point, byte[] parameters)
    {
        string curveOid = AsnDecoder.ReadObjectIdentifier(parameters, AsnEncodingRules.DER, out _);
        WeierstrassCurve curve = EcDsaCipher.ResolveCurve(curveOid);
        int fieldSize = curve.FieldSize;
        if (point.Length != 1 + (2 * fieldSize) || point[0] != 0x04) return false;

        byte[] x = point.AsSpan(1, fieldSize).ToArray();
        byte[] y = point.AsSpan(1 + fieldSize, fieldSize).ToArray();
        if (!new EcMath(curve).IsOnCurve(x, y)) return false;

        var reader = new AsnReader(signature.ToArray(), AsnEncodingRules.DER);
        AsnReader sequence = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        ReadOnlyMemory<byte> r = sequence.ReadUnsignedInteger();
        ReadOnlyMemory<byte> s = sequence.ReadUnsignedInteger();
        sequence.ThrowIfNotEmpty();
        if (r.Length > fieldSize || s.Length > fieldSize) return false;

        string hashName = SignatureAlgorithm.GetHashAlgorithm(algorithmOid)!;
        byte[] hash = CryptoHelper.HashData(X509DerEncoding.ToHashAlgorithmName(hashName), data);
        return EcDsaCore.Verify(hash, PadLeft(r.Span, fieldSize), PadLeft(s.Span, fieldSize), x, y, curve);
    }

    private static byte[] PadLeft(ReadOnlySpan<byte> value, int length)
    {
        byte[] padded = new byte[length];
        value.CopyTo(padded.AsSpan(length - value.Length));
        return padded;
    }
}

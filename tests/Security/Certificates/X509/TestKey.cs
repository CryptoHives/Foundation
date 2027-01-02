// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Asymmetric = CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using BC = Org.BouncyCastle;
using Dsa = CryptoHives.Foundation.Security.Cryptography.Dsa;
using Kem = CryptoHives.Foundation.Security.Cryptography.Kem;
using RSA = System.Security.Cryptography.RSA;
using RSAParameters = System.Security.Cryptography.RSAParameters;

/// <summary>
/// A key for one test.
/// </summary>
internal sealed class TestKey : IDisposable
{
    public static readonly string[] Names = ["RSA", "RSA-PSS", "P-256", "P-384", "P-521", "Ed25519", "Ed448", "ML-DSA", "SLH-DSA"];

    private static readonly Dictionary<string, RSAParameters> _rsaParameters = new() {
        ["RSA"] = CreateRsaParameters(2048),
        ["RSA 1024"] = CreateRsaParameters(1024)
    };

    private readonly IDisposable? _owned;

    public TestKey(string name)
    {
        switch (name)
        {
            case "RSA":
                using (RSA rsa = ImportRsa(name)) Key = CertificateKey.Create(rsa);
                break;
            case "RSA-PSS":
                using (RSA rsa = ImportRsa("RSA")) Key = CertificateKey.CreateRsaPss(rsa, CertificateSignatureAlgorithm.RsaPssSha256);
                break;
            case "Ed25519":
                Key = CertificateKey.CreateEd25519(new byte[32]);
                break;
            case "Ed448":
                Key = CertificateKey.CreateEd448(new byte[57]);
                break;
            case "ML-DSA":
                var mlDsa = Dsa.MLDsa.GenerateKey(Dsa.MLDsaAlgorithm.MLDsa44);
                _owned = mlDsa;
                Key = CertificateKey.Create(mlDsa);
                break;
            case "SLH-DSA":
                var slhDsa = Dsa.SlhDsa.GenerateKey(Dsa.SlhDsaAlgorithm.SlhDsaSha2_128f);
                _owned = slhDsa;
                Key = CertificateKey.Create(slhDsa);
                break;
            default:
                Key = CertificateKey.GenerateECDsa(name);
                break;
        }
    }

    public CertificateKey Key { get; }

    public static CertificatePublicKey GetPublicKey(ECDsaKey cipher)
    {
        (byte[] x, byte[] y) = cipher.ExportPublicKey();
        WeierstrassCurve curve = cipher.KeySizeBits switch {
            256 => WeierstrassCurve.P256,
            384 => WeierstrassCurve.P384,
            _ => WeierstrassCurve.P521
        };
        return CertificatePublicKey.FromPoint(curve, x, y);
    }

    public static CertificateKey CreateNonSigning(CertificateKeyAlgorithm algorithm, out IDisposable owned)
    {
        switch (algorithm)
        {
            case CertificateKeyAlgorithm.X25519:
                var x25519 = Asymmetric.X25519DiffieHellman.GenerateKey();
                owned = x25519;
                return CertificateKey.Create(x25519);
            case CertificateKeyAlgorithm.X448:
                var x448 = Asymmetric.X448DiffieHellman.GenerateKey();
                owned = x448;
                return CertificateKey.Create(x448);
            default:
                var mlKem = Kem.MLKem.GenerateKey(Kem.MLKemAlgorithm.MLKem512);
                owned = mlKem;
                return CertificateKey.Create(mlKem);
        }
    }

    /// <summary>Issues a certificate with a signature that our keys may not create.</summary>
    public static X509Certificate IssueWithBouncyCastle(
        string subject, CertificatePublicKey publicKey, string issuer, CertificateKey issuerKey, string signatureName)
    {
        var generator = new BC.X509.X509V3CertificateGenerator();
        generator.SetSerialNumber(BC.Math.BigInteger.One);
        generator.SetSubjectDN(new BC.Asn1.X509.X509Name(subject));
        generator.SetIssuerDN(new BC.Asn1.X509.X509Name(issuer));
        generator.SetNotBefore(DateTime.UtcNow.AddDays(-1));
        generator.SetNotAfter(DateTime.UtcNow.AddDays(1));
        generator.SetSubjectPublicKeyInfo(BC.Asn1.X509.SubjectPublicKeyInfo.GetInstance(publicKey.SubjectPublicKeyInfo.ToArray()));
        var signer = new BC.Crypto.Operators.Asn1SignatureFactory(
            signatureName, BC.Security.PrivateKeyFactory.CreateKey(issuerKey.ExportPkcs8PrivateKey()));
        return X509CertificateParser.ParseDer(generator.Generate(signer).GetEncoded());
    }

    public void Dispose()
    {
        Key.Dispose();
        _owned?.Dispose();
    }

    private static RSAParameters CreateRsaParameters(int bits)
    {
        using RSA rsa = CreateRsa(bits);
        return rsa.ExportParameters(true);
    }

    private static RSA CreateRsa(int bits)
    {
#if NETFRAMEWORK
        return new RSACng(bits);
#else
        return RSA.Create(bits);
#endif
    }

    // The platform objects are not thread-safe, so each test imports its own.
    public static RSA ImportRsa(string name)
    {
        RSA rsa = CreateRsa(2048);
        rsa.ImportParameters(_rsaParameters[name]);
        return rsa;
    }
}

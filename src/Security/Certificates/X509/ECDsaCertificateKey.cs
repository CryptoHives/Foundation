// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using System;
using System.Security.Cryptography;
using CH = CryptoHives.Foundation.Security.Cryptography;
using ECDsa = System.Security.Cryptography.ECDsa;
using HashAlgorithmName = System.Security.Cryptography.HashAlgorithmName;
#if !NET462
using ECParameters = System.Security.Cryptography.ECParameters;
#endif

/// <summary>
/// An ECDSA key that signs with managed code.
/// </summary>
internal sealed class ECDsaCertificateKey : CertificateKey
{
    private readonly byte[] _privateKey;

    private ECDsaCertificateKey(CertificatePublicKey publicKey, byte[] privateKey) : base(publicKey) => _privateKey = privateKey;

    /// <inheritdoc/>
    public override bool CanSign => true;

    /// <inheritdoc/>
    public override CertificateSignatureAlgorithm? DefaultSignatureAlgorithm => CertificateSignatureAlgorithm.GetDefault(PublicKey);

    private protected override bool ChecksSignatures => true;

    /// <summary>
    /// Generates a key.
    /// </summary>
    /// <param name="curveName">The curve name or OID.</param>
    public static ECDsaCertificateKey Generate(string curveName)
    {
        WeierstrassCurve curve = ResolveCurve(curveName, nameof(curveName));
        (byte[] d, byte[] x, byte[] y) = ECMath.GenerateKeyPair(curve);
        return new ECDsaCertificateKey(CertificatePublicKey.FromPoint(curve, x, y), d);
    }

    /// <summary>
    /// Copies and checks the parameters of an ECDSA key.
    /// </summary>
    /// <param name="key">The platform key.</param>
    public static ECDsaCertificateKey Import(ECDsa key)
    {
#if !NET462
        ECParameters source;
        try
        {
            source = key.ExportParameters(includePrivateParameters: true);
        }
        catch (Exception e) when (e is CryptographicException or NotSupportedException or NotImplementedException)
        {
            throw RsaCertificateKey.NotExportable(e);
        }

        if (source.D is null) throw RsaCertificateKey.NotExportable(null);

        byte[] privateKey = [];
        try
        {
            if (!source.Curve.IsNamed) throw new ArgumentException("The key has to use a named curve.", nameof(key));

            WeierstrassCurve curve = ResolveCurve(source.Curve.Oid.Value ?? source.Curve.Oid.FriendlyName ?? string.Empty, nameof(key));
            if (source.D.Length > curve.FieldSize) throw new CryptographicException("The private key is too long.");

            privateKey = new byte[curve.FieldSize];
            source.D.CopyTo(privateKey, privateKey.Length - source.D.Length);
            return Create(curve, privateKey, source.Q.X, source.Q.Y);
        }
        finally
        {
            CH.CryptographicOperations.ZeroMemory(privateKey);
            CH.CryptographicOperations.ZeroMemory(source.D);
        }
#else
        throw new PlatformNotSupportedException(
            $"This target framework cannot export the parameters of an ECDsa key. Use {nameof(GenerateECDsa)} or {nameof(CreateECDsa)}.");
#endif
    }

    /// <summary>
    /// Creates a key from its private value.
    /// </summary>
    /// <param name="curveName">The curve name or OID.</param>
    /// <param name="privateKey">The private value.</param>
    public static ECDsaCertificateKey Import(string curveName, ReadOnlySpan<byte> privateKey)
    {
        WeierstrassCurve curve = ResolveCurve(curveName, nameof(curveName));
        if (privateKey.Length != curve.FieldSize)
            throw new ArgumentException($"The private key for {curve.Name} needs {curve.FieldSize} bytes.", nameof(privateKey));

        return Create(curve, privateKey, null, null);
    }

    /// <summary>
    /// Creates a key from its private value and checks the public key.
    /// </summary>
    /// <param name="curveName">The curve name or OID.</param>
    /// <param name="privateKey">The private value.</param>
    /// <param name="point">The encoded public key, which can be compressed.</param>
    public static ECDsaCertificateKey Import(string curveName, ReadOnlySpan<byte> privateKey, ReadOnlySpan<byte> point)
    {
        ECDsaCertificateKey key = Import(curveName, privateKey);
        ReadOnlySpan<byte> expected = key.PublicKey.KeyBits.Span;
        int coordinateLength = expected.Length / 2;
        bool matches = point.SequenceEqual(expected)
            || (point.Length == coordinateLength + 1
                && point[0] == 2 + (expected[^1] & 1)
                && point.Slice(1).SequenceEqual(expected.Slice(1, coordinateLength)));
        if (matches) return key;

        key.Dispose();
        throw new CryptographicException("The EC public key does not belong to the private key.");
    }

    /// <inheritdoc/>
    protected override byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm)
    {
        HashAlgorithmName hash = algorithm.HashAlgorithm!.Value;
        byte[] digest = CryptoHelper.HashData(hash, data);
        (byte[] r, byte[] s) = ECDsaCore.Sign(digest, _privateKey, PublicKey.Curve!, hash);
        return X509DerEncoding.EncodeEcdsaSignature(r, s);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing) => CH.CryptographicOperations.ZeroMemory(_privateKey);

    private protected override byte[] EncodePkcs8() => CertificateKeyFormat.WriteECDsa(PublicKey, _privateKey);

    private static ECDsaCertificateKey Create(WeierstrassCurve curve, ReadOnlySpan<byte> privateKey, byte[]? expectedX, byte[]? expectedY)
    {
        byte[] x = new byte[curve.FieldSize];
        byte[] y = new byte[curve.FieldSize];
        if (!ECMath.TryDerivePublicKey(curve, privateKey, x, y)) throw new CryptographicException("The EC private key is out of range.");

        if ((expectedX is not null && !x.AsSpan().SequenceEqual(expectedX)) || (expectedY is not null && !y.AsSpan().SequenceEqual(expectedY)))
            throw new CryptographicException("The EC public key does not belong to the private key.");

        return new ECDsaCertificateKey(CertificatePublicKey.FromPoint(curve, x, y), privateKey.ToArray());
    }

    private static WeierstrassCurve ResolveCurve(string name, string parameterName)
    {
        WeierstrassCurve curve;
        try
        {
            curve = ECDsaKey.ResolveCurve(name);
        }
        catch (CryptographicException e)
        {
            throw new ArgumentException("The curve is not supported.", parameterName, e);
        }

        if (curve != WeierstrassCurve.P256 && curve != WeierstrassCurve.P384 && curve != WeierstrassCurve.P521)
            throw new ArgumentException($"Signing with {curve.Name} is not supported.", parameterName);

        return curve;
    }
}

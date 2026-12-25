// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if NET462 || NETSTANDARD2_0
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using System;
using System.Security.Cryptography;
using System.Text;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;

/// <summary>
/// A fully managed ECDH implementation that inherits from <see cref="ECDiffieHellman"/>
/// for drop-in compatibility with the .NET BCL cryptography API.
/// </summary>
public sealed class EcDhManaged : ECDiffieHellman
{
    private WeierstrassCurve? _curve;
    private byte[]? _privateKey;
    private byte[]? _publicKeyX;
    private byte[]? _publicKeyY;

    /// <summary>
    /// Initializes a new <see cref="EcDhManaged"/> with P-256.
    /// </summary>
    public EcDhManaged()
    {
        GenerateKeyPair(WeierstrassCurve.P256);
    }

#if NETSTANDARD2_0
    /// <summary>
    /// Initializes a new <see cref="EcDhManaged"/> with the specified curve.
    /// </summary>
    /// <param name="curve">The elliptic curve to use.</param>
    public EcDhManaged(ECCurve curve)
    {
        GenerateKey(curve);
    }
#endif

    /// <inheritdoc />
    public override string KeyExchangeAlgorithm => "ECDH";

    /// <inheritdoc />
    public override string SignatureAlgorithm => "ECDH";

    /// <inheritdoc />
    public override ECDiffieHellmanPublicKey PublicKey
    {
        get
        {
            EnsurePublicKey();
            return new EcDhManagedPublicKey((byte[])_publicKeyX!.Clone(), (byte[])_publicKeyY!.Clone(), _curve!.Name);
        }
    }

#if NETSTANDARD2_0
    /// <inheritdoc />
    public override void GenerateKey(ECCurve curve)
    {
        GenerateKeyPair(ResolveCurve(curve));
    }
#endif

    /// <inheritdoc />
    public override byte[] DeriveKeyMaterial(ECDiffieHellmanPublicKey otherPartyPublicKey)
    {
        return DeriveSharedSecret(otherPartyPublicKey);
    }

    /// <inheritdoc />
    public override byte[] DeriveKeyFromHash(
        ECDiffieHellmanPublicKey otherPartyPublicKey,
        HashAlgorithmName hashAlgorithm,
        byte[]? secretPrepend,
        byte[]? secretAppend)
    {
        byte[] secret = DeriveSharedSecret(otherPartyPublicKey);
        using var secretBuffer = new SecretBuffer<byte>(secret);
        byte[] data = Concat(secretPrepend, secret, secretAppend);
        using var dataBuffer = new SecretBuffer<byte>(data);

        return CryptoHelper.HashData(hashAlgorithm, data);
    }

    /// <inheritdoc />
    public override byte[] DeriveKeyFromHmac(
        ECDiffieHellmanPublicKey otherPartyPublicKey,
        HashAlgorithmName hashAlgorithm,
        byte[]? hmacKey,
        byte[]? secretPrepend,
        byte[]? secretAppend)
    {
        byte[] secret = DeriveSharedSecret(otherPartyPublicKey);
        using var secretBuffer = new SecretBuffer<byte>(secret);
        byte[] data = Concat(secretPrepend, secret, secretAppend);
        using var dataBuffer = new SecretBuffer<byte>(data);

        return CryptoHelper.HmacCompute(hashAlgorithm, hmacKey ?? [], data);
    }

    /// <inheritdoc />
    public override byte[] DeriveKeyTls(ECDiffieHellmanPublicKey otherPartyPublicKey, byte[] prfLabel, byte[] prfSeed)
    {
        if (prfLabel is null) throw new ArgumentNullException(nameof(prfLabel));
        if (prfSeed is null) throw new ArgumentNullException(nameof(prfSeed));

        byte[] secret = DeriveSharedSecret(otherPartyPublicKey);
        using var secretBuffer = new SecretBuffer<byte>(secret);
        return PHash(secret, Concat(prfLabel, prfSeed), 48);
    }

#if NETSTANDARD2_0
    /// <summary>
    /// Derives the raw shared secret from the private key and the other party's public key.
    /// </summary>
    /// <param name="otherPartyPublicKey">The other party's public key parameters.</param>
    /// <returns>The shared secret X coordinate (big-endian bytes).</returns>
    public byte[] DeriveRawSecretAgreement(ECParameters otherPartyPublicKey)
    {
        return DeriveRawSecretAgreement(otherPartyPublicKey.Q.X!, otherPartyPublicKey.Q.Y!);
    }
#endif

    /// <summary>
    /// Derives the raw shared secret from the private key and the other party's public key coordinates.
    /// </summary>
    /// <param name="otherPublicKeyX">The other party's public key X coordinate.</param>
    /// <param name="otherPublicKeyY">The other party's public key Y coordinate.</param>
    /// <returns>The shared secret X coordinate (big-endian bytes).</returns>
    public byte[] DeriveRawSecretAgreement(byte[] otherPublicKeyX, byte[] otherPublicKeyY)
    {
        if (otherPublicKeyX is null) throw new ArgumentNullException(nameof(otherPublicKeyX));
        if (otherPublicKeyY is null) throw new ArgumentNullException(nameof(otherPublicKeyY));
        if (_privateKey is null || _curve is null)
            throw new CryptographicException("Private key required.");

        return EcMath.DeriveSharedSecret(_curve, _privateKey, otherPublicKeyX, otherPublicKeyY);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing) ErasePrivateKey();

        base.Dispose(disposing);
    }

    private void GenerateKeyPair(WeierstrassCurve curve)
    {
        ErasePrivateKey();
        (_privateKey, _publicKeyX, _publicKeyY) = EcMath.GenerateKeyPair(curve);
        _curve = curve;
        KeySizeValue = curve.FieldBits;
    }

    private void ErasePrivateKey()
    {
        if (_privateKey is not null) CryptographicOperations.ZeroMemory(_privateKey);
        _privateKey = null;
    }

    private byte[] DeriveSharedSecret(ECDiffieHellmanPublicKey otherPartyPublicKey)
    {
        if (otherPartyPublicKey is null) throw new ArgumentNullException(nameof(otherPartyPublicKey));
        if (_privateKey is null || _curve is null)
            throw new CryptographicException("Private key required.");

        if (otherPartyPublicKey is not EcDhManagedPublicKey key)
            throw new CryptographicException("Unsupported public key type.");

        if (!string.Equals(key.CurveName, _curve.Name, StringComparison.Ordinal))
            throw new CryptographicException("Curve mismatch.");

        return DeriveRawSecretAgreement(key.X, key.Y);
    }

#if NETSTANDARD2_0
    private static WeierstrassCurve ResolveCurve(ECCurve curve)
    {
        string? oid = curve.Oid?.Value;
        return oid switch
        {
            "1.2.840.10045.3.1.7" => WeierstrassCurve.P256,
            "1.3.132.0.34" => WeierstrassCurve.P384,
            "1.3.132.0.35" => WeierstrassCurve.P521,
            "1.3.132.0.10" => WeierstrassCurve.Secp256k1,
            "1.3.36.3.3.2.8.1.1.7" => WeierstrassCurve.BrainpoolP256r1,
            "1.3.36.3.3.2.8.1.1.11" => WeierstrassCurve.BrainpoolP384r1,
            "1.3.36.3.3.2.8.1.1.13" => WeierstrassCurve.BrainpoolP512r1,
            _ => ResolveCurveByName(curve)
        };
    }

    private static WeierstrassCurve ResolveCurveByName(ECCurve curve)
    {
        string? name = curve.Oid?.FriendlyName;
        return name switch
        {
            "nistP256" or "ECDH_P256" or "ECDSA_P256" => WeierstrassCurve.P256,
            "nistP384" or "ECDH_P384" or "ECDSA_P384" => WeierstrassCurve.P384,
            "nistP521" or "ECDH_P521" or "ECDSA_P521" => WeierstrassCurve.P521,
            "secP256k1" => WeierstrassCurve.Secp256k1,
            "brainpoolP256r1" => WeierstrassCurve.BrainpoolP256r1,
            "brainpoolP384r1" => WeierstrassCurve.BrainpoolP384r1,
            "brainpoolP512r1" => WeierstrassCurve.BrainpoolP512r1,
            _ => throw new CryptographicException($"Unsupported curve: {name}")
        };
    }
#endif

    private void EnsurePublicKey()
    {
        if (_publicKeyX is null || _publicKeyY is null || _curve is null)
            throw new CryptographicException("No key has been generated.");
    }

    private static byte[] Concat(byte[]? a, byte[] b, byte[]? c = null)
    {
        int al = a?.Length ?? 0;
        int cl = c?.Length ?? 0;
        byte[] result = new byte[al + b.Length + cl];
        if (a is not null) Buffer.BlockCopy(a, 0, result, 0, al);
        Buffer.BlockCopy(b, 0, result, al, b.Length);
        if (c is not null) Buffer.BlockCopy(c, 0, result, al + b.Length, cl);
        return result;
    }

    private static byte[] PHash(byte[] secret, byte[] seed, int outputLength)
    {
        byte[] result = new byte[outputLength];

        using var hmac = new HmacSha256(secret);
        byte[] a = hmac.ComputeHash(seed);

        int offset = 0;
        while (offset < outputLength)
        {
            byte[] input = Concat(a, seed);
            byte[] block = hmac.ComputeHash(input);
            int toCopy = Math.Min(block.Length, outputLength - offset);
            Buffer.BlockCopy(block, 0, result, offset, toCopy);
            offset += toCopy;
            a = hmac.ComputeHash(a);
        }

        return result;
    }

    private sealed class EcDhManagedPublicKey : ECDiffieHellmanPublicKey
    {
        public EcDhManagedPublicKey(byte[] x, byte[] y, string curveName) : base(EncodeBlob(x, y, curveName))
        {
            X = x;
            Y = y;
            CurveName = curveName;
        }

        public byte[] X { get; }

        public byte[] Y { get; }

        public string CurveName { get; }

        public override byte[] ToByteArray()
        {
            return EncodeBlob(X, Y, CurveName);
        }

        public override string ToXmlString()
        {
            return Convert.ToBase64String(ToByteArray());
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
        }

        private static byte[] EncodeBlob(byte[] x, byte[] y, string curveName)
        {
            byte[] curveBytes = Encoding.ASCII.GetBytes(curveName);
            byte[] blob = new byte[4 + curveBytes.Length + 4 + x.Length + 4 + y.Length];
            int o = 0;

            WriteInt(blob, ref o, curveBytes.Length);
            Buffer.BlockCopy(curveBytes, 0, blob, o, curveBytes.Length);
            o += curveBytes.Length;

            WriteInt(blob, ref o, x.Length);
            Buffer.BlockCopy(x, 0, blob, o, x.Length);
            o += x.Length;

            WriteInt(blob, ref o, y.Length);
            Buffer.BlockCopy(y, 0, blob, o, y.Length);

            return blob;
        }

        private static void WriteInt(byte[] buffer, ref int offset, int value)
        {
            buffer[offset++] = (byte)(value >> 24);
            buffer[offset++] = (byte)(value >> 16);
            buffer[offset++] = (byte)(value >> 8);
            buffer[offset++] = (byte)value;
        }
    }
}
#else
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric.EC;

using System;
using System.Security.Cryptography;
using CryptographicOperations = CryptoHives.Foundation.Security.Cryptography.CryptographicOperations;

/// <summary>
/// A fully managed ECDH implementation that inherits from <see cref="ECDiffieHellman"/>
/// for drop-in compatibility with the .NET BCL cryptography API.
/// </summary>
public sealed class EcDhManaged : ECDiffieHellman
{
    private ECParameters? _params;
    private WeierstrassCurve? _curve;

    /// <summary>
    /// Initializes a new <see cref="EcDhManaged"/> with P-256.
    /// </summary>
    public EcDhManaged() : this(ECCurve.NamedCurves.nistP256)
    {
    }

    /// <summary>
    /// Initializes a new <see cref="EcDhManaged"/> with the specified curve.
    /// </summary>
    /// <param name="curve">The elliptic curve to use.</param>
    public EcDhManaged(ECCurve curve)
    {
        _curve = ResolveCurve(curve);
        KeySizeValue = _curve.FieldBits;
    }

    /// <inheritdoc />
    public override ECParameters ExportParameters(bool includePrivateParameters)
    {
        if (_params is null)
            throw new CryptographicException("No key has been imported.");

        return Copy(_params.Value, includePrivateParameters);
    }

    /// <inheritdoc />
    public override void ImportParameters(ECParameters parameters)
    {
        _curve = ResolveCurve(parameters.Curve);
        EraseKey();
        _params = Copy(parameters, includePrivateKey: true);
        KeySizeValue = _curve.FieldBits;
    }

    /// <inheritdoc />
    public override void GenerateKey(ECCurve curve)
    {
        WeierstrassCurve resolved = ResolveCurve(curve);
        var (d, x, y) = EcMath.GenerateKeyPair(resolved);
        EraseKey();
        _curve = resolved;
        _params = new ECParameters { Curve = curve, Q = new ECPoint { X = x, Y = y }, D = d };
        KeySizeValue = resolved.FieldBits;
    }

    /// <inheritdoc />
    public override ECDiffieHellmanPublicKey PublicKey =>
        throw new NotSupportedException("Use ExportParameters(false) instead.");

    /// <summary>
    /// Derives the raw shared secret from the private key and the other party's public key.
    /// </summary>
    /// <param name="otherPartyPublicKey">The other party's public key parameters.</param>
    /// <returns>The shared secret X coordinate (big-endian bytes).</returns>
    public byte[] DeriveRawSecretAgreement(ECParameters otherPartyPublicKey)
    {
        if (_params is null || _params.Value.D is null)
            throw new CryptographicException("Private key required.");

        return EcMath.DeriveSharedSecret(_curve!, _params.Value.D, otherPartyPublicKey.Q.X, otherPartyPublicKey.Q.Y);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing) EraseKey();

        base.Dispose(disposing);
    }

    private static ECParameters Copy(ECParameters source, bool includePrivateKey) => new() {
        Curve = source.Curve,
        Q = new ECPoint { X = (byte[]?)source.Q.X?.Clone(), Y = (byte[]?)source.Q.Y?.Clone() },
        D = includePrivateKey ? (byte[]?)source.D?.Clone() : null
    };

    private void EraseKey()
    {
        if (_params?.D is byte[] d) CryptographicOperations.ZeroMemory(d);
        _params = null;
    }

    private static WeierstrassCurve ResolveCurve(ECCurve curve)
    {
        string? oid = curve.Oid?.Value;
        return oid switch
        {
            "1.2.840.10045.3.1.7" => WeierstrassCurve.P256,
            "1.3.132.0.34" => WeierstrassCurve.P384,
            "1.3.132.0.35" => WeierstrassCurve.P521,
            "1.3.132.0.10" => WeierstrassCurve.Secp256k1,
            "1.3.36.3.3.2.8.1.1.7" => WeierstrassCurve.BrainpoolP256r1,
            "1.3.36.3.3.2.8.1.1.11" => WeierstrassCurve.BrainpoolP384r1,
            "1.3.36.3.3.2.8.1.1.13" => WeierstrassCurve.BrainpoolP512r1,
            _ => ResolveCurveByName(curve)
        };
    }

    private static WeierstrassCurve ResolveCurveByName(ECCurve curve)
    {
        string? name = curve.Oid?.FriendlyName;
        return name switch
        {
            "nistP256" or "ECDSA_P256" => WeierstrassCurve.P256,
            "nistP384" or "ECDSA_P384" => WeierstrassCurve.P384,
            "nistP521" or "ECDSA_P521" => WeierstrassCurve.P521,
            "secP256k1" => WeierstrassCurve.Secp256k1,
            "brainpoolP256r1" => WeierstrassCurve.BrainpoolP256r1,
            "brainpoolP384r1" => WeierstrassCurve.BrainpoolP384r1,
            "brainpoolP512r1" => WeierstrassCurve.BrainpoolP512r1,
            _ => throw new CryptographicException($"Unsupported curve: {name}")
        };
    }
}
#endif

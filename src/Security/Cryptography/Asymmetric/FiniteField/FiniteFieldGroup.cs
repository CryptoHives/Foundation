// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using System;

/// <summary>
/// A named group for finite-field Diffie-Hellman, with a safe prime p and the generator 2.
/// </summary>
/// <remarks>
/// There is no way to use other parameters, because weak ones are hard to recognize.
/// </remarks>
public sealed class FiniteFieldGroup
{
    private readonly ulong[] _largestPublicKey;   // p - 2
    private readonly int _privateKeyTopBits;

    /// <summary>
    /// Initializes a new <see cref="FiniteFieldGroup"/>.
    /// </summary>
    /// <param name="name">The name of the group.</param>
    /// <param name="prime">The big-endian safe prime, without leading zeros.</param>
    /// <param name="privateKeySizeInBits">The size of the private keys, less than the size of the prime.</param>
    internal FiniteFieldGroup(string name, ReadOnlySpan<byte> prime, int privateKeySizeInBits)
    {
        Name = name;
        PublicKeySizeInBytes = prime.Length;
        PrivateKeySizeInBits = privateKeySizeInBits;
        _privateKeyTopBits = ((privateKeySizeInBits - 1) % 8) + 1;

        ulong[] modulus = new ulong[(prime.Length + sizeof(ulong) - 1) / sizeof(ulong)];
        BigUInt.FromBigEndianBytes(prime, modulus);
        Context = new MontgomeryContext(modulus);
        _largestPublicKey = new ulong[modulus.Length];
        BigUInt.SubWord(modulus, 2, _largestPublicKey);
    }

    /// <summary>
    /// Gets the group ffdhe3072 of RFC 7919, with a security of about 125 bits.
    /// </summary>
    public static FiniteFieldGroup Ffdhe3072 { get; } = new(
        "ffdhe3072",
        WeierstrassCurve.HexToBytes(
            "FFFFFFFFFFFFFFFFADF85458A2BB4A9AAFDC5620273D3CF1D8B9C583CE2D3695A9E13641146433FBCC939DCE249B3EF9" +
            "7D2FE363630C75D8F681B202AEC4617AD3DF1ED5D5FD65612433F51F5F066ED0856365553DED1AF3B557135E7F57C935" +
            "984F0C70E0E68B77E2A689DAF3EFE8721DF158A136ADE73530ACCA4F483A797ABC0AB182B324FB61D108A94BB2C8E3FB" +
            "B96ADAB760D7F4681D4F42A3DE394DF4AE56EDE76372BB190B07A7C8EE0A6D709E02FCE1CDF7E2ECC03404CD28342F61" +
            "9172FE9CE98583FF8E4F1232EEF28183C3FE3B1B4C6FAD733BB5FCBC2EC22005C58EF1837D1683B2C6F34A26C1B2EFFA" +
            "886B4238611FCFDCDE355B3B6519035BBC34F4DEF99C023861B46FC9D6E6C9077AD91D2691F7F7EE598CB0FAC186D91C" +
            "AEFE130985139270B4130C93BC437944F4FD4452E2D74DD364F2E21E71F54BFF5CAE82AB9C9DF69EE86D2BC522363A0D" +
            "ABC521979B0DEADA1DBF9A42D5C4484E0ABCD06BFA53DDEF3C1B20EE3FD59D7C25E41D2B66C62E37FFFFFFFFFFFFFFFF"),
        privateKeySizeInBits: 275);

    /// <summary>
    /// Gets the name of the group, for example <c>ffdhe3072</c>.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the size of a private key in bytes.
    /// </summary>
    public int PrivateKeySizeInBytes => (PrivateKeySizeInBits + 7) / 8;

    /// <summary>
    /// Gets the size of a public key in bytes.
    /// </summary>
    public int PublicKeySizeInBytes { get; }

    /// <summary>
    /// Gets the size of the shared secret in bytes.
    /// </summary>
    public int SecretAgreementSizeInBytes => PublicKeySizeInBytes;

    internal int PrivateKeySizeInBits { get; }

    internal MontgomeryContext Context { get; }

    /// <inheritdoc/>
    public override string ToString() => Name;

    /// <summary>
    /// Turns random bytes into a private key of the full size, as RFC 7919 section 5.2 describes.
    /// </summary>
    /// <param name="privateKey">The random bytes, which are changed.</param>
    internal void FormatPrivateKey(Span<byte> privateKey)
    {
        int topBit = 1 << (_privateKeyTopBits - 1);
        privateKey[0] = (byte)((privateKey[0] & (topBit - 1)) | topBit);
    }

    /// <summary>
    /// Checks that a private key is not zero and not larger than the size of the private keys.
    /// </summary>
    /// <param name="privateKey">The big-endian private key of <see cref="PrivateKeySizeInBytes"/> bytes.</param>
    /// <returns><see langword="true"/> if the key is valid.</returns>
    internal bool IsValidPrivateKey(ReadOnlySpan<byte> privateKey) =>
        (privateKey[0] >> _privateKeyTopBits) == 0 && !CryptographicOperations.FixedTimeEquals(privateKey, 0);

    /// <summary>
    /// Checks that a public key is greater than 1 and less than p - 1.
    /// </summary>
    /// <param name="publicKey">The big-endian public key of <see cref="PublicKeySizeInBytes"/> bytes.</param>
    /// <returns><see langword="true"/> if the key is valid.</returns>
    internal bool IsValidPublicKey(ReadOnlySpan<byte> publicKey)
    {
        Span<ulong> value = stackalloc ulong[Context.LimbCount];
        BigUInt.FromBigEndianBytes(publicKey, value);
        return BigUInt.BitLength(value) > 1 && BigUInt.Compare(value, _largestPublicKey) <= 0;
    }

    /// <summary>
    /// Computes the public key of a private key.
    /// </summary>
    /// <param name="privateKey">The big-endian private key.</param>
    /// <param name="publicKey">Receives the big-endian public key.</param>
    internal void ComputePublicKey(ReadOnlySpan<byte> privateKey, Span<byte> publicKey)
    {
        Span<ulong> generator = stackalloc ulong[Context.LimbCount];
        BigUInt.SetWord(generator, 2);
        Power(generator, privateKey, publicKey);
    }

    /// <summary>
    /// Computes the shared secret.
    /// </summary>
    /// <param name="privateKey">The big-endian private key.</param>
    /// <param name="publicKey">The big-endian public key of the other party, which must be valid.</param>
    /// <param name="secret">Receives the big-endian secret.</param>
    internal void ComputeSecret(ReadOnlySpan<byte> privateKey, ReadOnlySpan<byte> publicKey, Span<byte> secret)
    {
        Span<ulong> value = stackalloc ulong[Context.LimbCount];
        BigUInt.FromBigEndianBytes(publicKey, value);
        Power(value, privateKey, secret);
    }

    private void Power(ReadOnlySpan<ulong> value, ReadOnlySpan<byte> privateKey, Span<byte> destination)
    {
        int exponentLimbs = (PrivateKeySizeInBytes + sizeof(ulong) - 1) / sizeof(ulong);
        using var secrets = new SecretBuffer<ulong>(stackalloc ulong[exponentLimbs + Context.LimbCount]);
        Span<ulong> exponent = secrets.Take(exponentLimbs);
        Span<ulong> result = secrets.Take(Context.LimbCount);

        BigUInt.FromBigEndianBytes(privateKey, exponent);
        Context.ModExp(value, exponent, PrivateKeySizeInBits, result);
        BigUInt.ToBigEndianBytes(result, destination);
    }
}

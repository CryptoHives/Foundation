// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using System;

/// <summary>
/// The DER content bytes of the object identifiers that this library knows.
/// </summary>
internal static class KnownOids
{
    // Name attribute types (RFC 4519, RFC 2985)

    /// <summary>2.5.4.3</summary>
    public static ReadOnlySpan<byte> CommonName => [0x55, 0x04, 0x03];

    /// <summary>2.5.4.5</summary>
    public static ReadOnlySpan<byte> SerialNumber => [0x55, 0x04, 0x05];

    /// <summary>2.5.4.6</summary>
    public static ReadOnlySpan<byte> Country => [0x55, 0x04, 0x06];

    /// <summary>2.5.4.7</summary>
    public static ReadOnlySpan<byte> Locality => [0x55, 0x04, 0x07];

    /// <summary>2.5.4.8</summary>
    public static ReadOnlySpan<byte> StateOrProvince => [0x55, 0x04, 0x08];

    /// <summary>2.5.4.9</summary>
    public static ReadOnlySpan<byte> Street => [0x55, 0x04, 0x09];

    /// <summary>2.5.4.10</summary>
    public static ReadOnlySpan<byte> Organization => [0x55, 0x04, 0x0A];

    /// <summary>2.5.4.11</summary>
    public static ReadOnlySpan<byte> OrganizationalUnit => [0x55, 0x04, 0x0B];

    /// <summary>0.9.2342.19200300.100.1.1</summary>
    public static ReadOnlySpan<byte> UserId => [0x09, 0x92, 0x26, 0x89, 0x93, 0xF2, 0x2C, 0x64, 0x01, 0x01];

    /// <summary>0.9.2342.19200300.100.1.25</summary>
    public static ReadOnlySpan<byte> DomainComponent => [0x09, 0x92, 0x26, 0x89, 0x93, 0xF2, 0x2C, 0x64, 0x01, 0x19];

    /// <summary>1.2.840.113549.1.9.1</summary>
    public static ReadOnlySpan<byte> EmailAddress => [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x09, 0x01];

    /// <summary>2.5.4.4</summary>
    public static ReadOnlySpan<byte> Surname => [0x55, 0x04, 0x04];

    /// <summary>2.5.4.15</summary>
    public static ReadOnlySpan<byte> BusinessCategory => [0x55, 0x04, 0x0F];

    /// <summary>2.5.4.42</summary>
    public static ReadOnlySpan<byte> GivenName => [0x55, 0x04, 0x2A];

    /// <summary>2.5.4.65</summary>
    public static ReadOnlySpan<byte> Pseudonym => [0x55, 0x04, 0x41];

    /// <summary>2.5.4.97</summary>
    public static ReadOnlySpan<byte> OrganizationIdentifier => [0x55, 0x04, 0x61];

    /// <summary>1.3.6.1.4.1.311.60.2.1.1</summary>
    public static ReadOnlySpan<byte> JurisdictionLocality => [0x2B, 0x06, 0x01, 0x04, 0x01, 0x82, 0x37, 0x3C, 0x02, 0x01, 0x01];

    /// <summary>1.3.6.1.4.1.311.60.2.1.2</summary>
    public static ReadOnlySpan<byte> JurisdictionStateOrProvince => [0x2B, 0x06, 0x01, 0x04, 0x01, 0x82, 0x37, 0x3C, 0x02, 0x01, 0x02];

    /// <summary>1.3.6.1.4.1.311.60.2.1.3</summary>
    public static ReadOnlySpan<byte> JurisdictionCountry => [0x2B, 0x06, 0x01, 0x04, 0x01, 0x82, 0x37, 0x3C, 0x02, 0x01, 0x03];

    // Other names in a GeneralName

    /// <summary>1.3.6.1.4.1.311.20.2.3</summary>
    public static ReadOnlySpan<byte> UserPrincipalName => [0x2B, 0x06, 0x01, 0x04, 0x01, 0x82, 0x37, 0x14, 0x02, 0x03];

    /// <summary>Gets the CRL entry extension reasonCode (2.5.29.21).</summary>
    public static ReadOnlySpan<byte> CrlReason => [0x55, 0x1D, 0x15];

    // Keys (RFC 4055, RFC 5480, RFC 8410)

    /// <summary>1.2.840.113549.1.1.1</summary>
    public static ReadOnlySpan<byte> RsaEncryption => [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x01];

    /// <summary>1.2.840.10045.2.1</summary>
    public static ReadOnlySpan<byte> ECPublicKey => [0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x02, 0x01];

    /// <summary>1.3.101.110</summary>
    public static ReadOnlySpan<byte> X25519 => [0x2B, 0x65, 0x6E];

    /// <summary>1.3.101.111</summary>
    public static ReadOnlySpan<byte> X448 => [0x2B, 0x65, 0x6F];

    /// <summary>1.3.101.112</summary>
    public static ReadOnlySpan<byte> Ed25519 => [0x2B, 0x65, 0x70];

    /// <summary>1.3.101.113</summary>
    public static ReadOnlySpan<byte> Ed448 => [0x2B, 0x65, 0x71];

    // Curves (RFC 5480, RFC 5639, SEC 2)

    /// <summary>1.2.840.10045.3.1.7</summary>
    public static ReadOnlySpan<byte> P256 => [0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x03, 0x01, 0x07];

    /// <summary>1.3.132.0.34</summary>
    public static ReadOnlySpan<byte> P384 => [0x2B, 0x81, 0x04, 0x00, 0x22];

    /// <summary>1.3.132.0.35</summary>
    public static ReadOnlySpan<byte> P521 => [0x2B, 0x81, 0x04, 0x00, 0x23];

    /// <summary>1.3.132.0.10</summary>
    public static ReadOnlySpan<byte> Secp256k1 => [0x2B, 0x81, 0x04, 0x00, 0x0A];

    /// <summary>1.3.36.3.3.2.8.1.1.7</summary>
    public static ReadOnlySpan<byte> BrainpoolP256r1 => [0x2B, 0x24, 0x03, 0x03, 0x02, 0x08, 0x01, 0x01, 0x07];

    /// <summary>1.3.36.3.3.2.8.1.1.11</summary>
    public static ReadOnlySpan<byte> BrainpoolP384r1 => [0x2B, 0x24, 0x03, 0x03, 0x02, 0x08, 0x01, 0x01, 0x0B];

    /// <summary>1.3.36.3.3.2.8.1.1.13</summary>
    public static ReadOnlySpan<byte> BrainpoolP512r1 => [0x2B, 0x24, 0x03, 0x03, 0x02, 0x08, 0x01, 0x01, 0x0D];

    // Signatures (RFC 4055, RFC 5758, RFC 3279, RFC 9688)

    /// <summary>1.2.840.113549.1.1.5</summary>
    public static ReadOnlySpan<byte> Sha1WithRsa => [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x05];

    /// <summary>1.2.840.113549.1.1.14</summary>
    public static ReadOnlySpan<byte> Sha224WithRsa => [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x0E];

    /// <summary>1.2.840.113549.1.1.11</summary>
    public static ReadOnlySpan<byte> Sha256WithRsa => [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x0B];

    /// <summary>1.2.840.113549.1.1.12</summary>
    public static ReadOnlySpan<byte> Sha384WithRsa => [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x0C];

    /// <summary>1.2.840.113549.1.1.13</summary>
    public static ReadOnlySpan<byte> Sha512WithRsa => [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x0D];

    /// <summary>2.16.840.1.101.3.4.3.14</summary>
    public static ReadOnlySpan<byte> Sha3_256WithRsa => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x03, 0x0E];

    /// <summary>2.16.840.1.101.3.4.3.15</summary>
    public static ReadOnlySpan<byte> Sha3_384WithRsa => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x03, 0x0F];

    /// <summary>2.16.840.1.101.3.4.3.16</summary>
    public static ReadOnlySpan<byte> Sha3_512WithRsa => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x03, 0x10];

    /// <summary>1.2.840.113549.1.1.10</summary>
    public static ReadOnlySpan<byte> RsaPss => [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x0A];

    /// <summary>1.2.840.113549.1.1.8</summary>
    public static ReadOnlySpan<byte> Mgf1 => [0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x08];

    /// <summary>1.2.840.10045.4.1</summary>
    public static ReadOnlySpan<byte> ECDsaWithSha1 => [0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x04, 0x01];

    /// <summary>1.2.840.10045.4.3.1</summary>
    public static ReadOnlySpan<byte> ECDsaWithSha224 => [0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x04, 0x03, 0x01];

    /// <summary>1.2.840.10045.4.3.2</summary>
    public static ReadOnlySpan<byte> ECDsaWithSha256 => [0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x04, 0x03, 0x02];

    /// <summary>1.2.840.10045.4.3.3</summary>
    public static ReadOnlySpan<byte> ECDsaWithSha384 => [0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x04, 0x03, 0x03];

    /// <summary>1.2.840.10045.4.3.4</summary>
    public static ReadOnlySpan<byte> ECDsaWithSha512 => [0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x04, 0x03, 0x04];

    /// <summary>2.16.840.1.101.3.4.3.10</summary>
    public static ReadOnlySpan<byte> ECDsaWithSha3_256 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x03, 0x0A];

    /// <summary>2.16.840.1.101.3.4.3.11</summary>
    public static ReadOnlySpan<byte> ECDsaWithSha3_384 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x03, 0x0B];

    /// <summary>2.16.840.1.101.3.4.3.12</summary>
    public static ReadOnlySpan<byte> ECDsaWithSha3_512 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x03, 0x0C];

    // Hashes (RFC 4055, RFC 9688)

    /// <summary>1.3.14.3.2.26</summary>
    public static ReadOnlySpan<byte> Sha1 => [0x2B, 0x0E, 0x03, 0x02, 0x1A];

    /// <summary>2.16.840.1.101.3.4.2.4</summary>
    public static ReadOnlySpan<byte> Sha224 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x04];

    /// <summary>2.16.840.1.101.3.4.2.1</summary>
    public static ReadOnlySpan<byte> Sha256 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01];

    /// <summary>2.16.840.1.101.3.4.2.2</summary>
    public static ReadOnlySpan<byte> Sha384 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x02];

    /// <summary>2.16.840.1.101.3.4.2.3</summary>
    public static ReadOnlySpan<byte> Sha512 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x03];

    /// <summary>2.16.840.1.101.3.4.2.8</summary>
    public static ReadOnlySpan<byte> Sha3_256 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x08];

    /// <summary>2.16.840.1.101.3.4.2.9</summary>
    public static ReadOnlySpan<byte> Sha3_384 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x09];

    /// <summary>2.16.840.1.101.3.4.2.10</summary>
    public static ReadOnlySpan<byte> Sha3_512 => [0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x0A];

    /// <summary>Returns the curve, or <c>null</c> if it is not known.</summary>
    /// <param name="oid">The DER content bytes.</param>
    public static WeierstrassCurve? GetCurve(ReadOnlySpan<byte> oid)
    {
        if (oid.SequenceEqual(P256)) return WeierstrassCurve.P256;
        if (oid.SequenceEqual(P384)) return WeierstrassCurve.P384;
        if (oid.SequenceEqual(P521)) return WeierstrassCurve.P521;
        if (oid.SequenceEqual(Secp256k1)) return WeierstrassCurve.Secp256k1;
        if (oid.SequenceEqual(BrainpoolP256r1)) return WeierstrassCurve.BrainpoolP256r1;
        if (oid.SequenceEqual(BrainpoolP384r1)) return WeierstrassCurve.BrainpoolP384r1;
        if (oid.SequenceEqual(BrainpoolP512r1)) return WeierstrassCurve.BrainpoolP512r1;
        return null;
    }

    /// <summary>Returns the dotted-decimal OID of a curve.</summary>
    /// <param name="curve">The curve.</param>
    public static string ForCurve(WeierstrassCurve curve) => curve switch {
        _ when curve == WeierstrassCurve.P256 => "1.2.840.10045.3.1.7",
        _ when curve == WeierstrassCurve.P384 => "1.3.132.0.34",
        _ when curve == WeierstrassCurve.P521 => "1.3.132.0.35",
        _ => throw new ArgumentException("The curve is not supported.", nameof(curve))
    };
}

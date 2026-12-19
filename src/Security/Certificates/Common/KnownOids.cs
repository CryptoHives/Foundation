// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates;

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

    // Other names in a GeneralName

    /// <summary>1.3.6.1.4.1.311.20.2.3</summary>
    public static ReadOnlySpan<byte> UserPrincipalName => [0x2B, 0x06, 0x01, 0x04, 0x01, 0x82, 0x37, 0x14, 0x02, 0x03];

    /// <summary>Gets the CRL entry extension reasonCode (2.5.29.21).</summary>
    public static ReadOnlySpan<byte> CrlReason => [0x55, 0x1D, 0x15];
}

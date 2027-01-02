// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// The kinds of <see cref="X509GeneralName"/>, with the tag numbers of RFC 5280 §4.2.1.6.
/// </summary>
public enum X509GeneralNameType
{
    /// <summary>A name of a type given by an object identifier, such as a user principal name.</summary>
    OtherName = 0,

    /// <summary>An e-mail address.</summary>
    Email = 1,

    /// <summary>A DNS name.</summary>
    DnsName = 2,

    /// <summary>An X.400 address, available only in its encoded form.</summary>
    X400Address = 3,

    /// <summary>A distinguished name.</summary>
    DirectoryName = 4,

    /// <summary>An EDI party name, available only in its encoded form.</summary>
    EdiPartyName = 5,

    /// <summary>A URI.</summary>
    Uri = 6,

    /// <summary>An IPv4 or IPv6 address.</summary>
    IPAddress = 7,

    /// <summary>An object identifier.</summary>
    RegisteredId = 8
}

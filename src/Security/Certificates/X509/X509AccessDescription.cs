// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;

/// <summary>
/// A service and its address (RFC 5280 §4.2.2).
/// </summary>
public sealed class X509AccessDescription
{
    /// <summary>OID of the OCSP service of an issuer.</summary>
    public const string OidOcsp = "1.3.6.1.5.5.7.48.1";

    /// <summary>OID of the certificates of an issuer.</summary>
    public const string OidCaIssuers = "1.3.6.1.5.5.7.48.2";

    /// <summary>OID of a time stamping service.</summary>
    public const string OidTimeStamping = "1.3.6.1.5.5.7.48.3";

    /// <summary>OID of the place where a CA publishes its certificates and CRLs.</summary>
    public const string OidCaRepository = "1.3.6.1.5.5.7.48.5";

    /// <summary>
    /// Creates a description.
    /// </summary>
    /// <param name="method">The dotted-decimal OID of the kind of service.</param>
    /// <param name="location">The address.</param>
    /// <exception cref="ArgumentNullException">A parameter is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="method"/> is not an object identifier.</exception>
    public X509AccessDescription(string method, X509GeneralName location)
    {
        if (method is null) throw new ArgumentNullException(nameof(method));
        if (location is null) throw new ArgumentNullException(nameof(location));

        Method = ObjectIdentifier.FromString(method).ToString();
        Location = location;
    }

    /// <summary>
    /// Gets the dotted-decimal OID of the kind of service.
    /// </summary>
    public string Method { get; }

    /// <summary>
    /// Gets the address.
    /// </summary>
    public X509GeneralName Location { get; }

    internal static X509AccessDescription Read(AsnReader reader)
    {
        AsnReader sequence = reader.ReadSequence();
        string method = ObjectIdentifier.Read(sequence).ToString();
        X509GeneralName location = X509GeneralName.Read(sequence);
        sequence.ThrowIfNotEmpty();
        return new X509AccessDescription(method, location);
    }

    internal void WriteTo(AsnWriter writer)
    {
        using (writer.PushSequence())
        {
            writer.WriteOid(Method);
            Location.WriteTo(writer);
        }
    }
}

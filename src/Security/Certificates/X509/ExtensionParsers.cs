// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Net;

/// <summary>
/// Specifies the type of a Subject Alternative Name entry.
/// </summary>
public enum SanType
{
    /// <summary>DNS name.</summary>
    DnsName,

    /// <summary>Email (rfc822Name).</summary>
    Email,

    /// <summary>IP address.</summary>
    IpAddress,

    /// <summary>URI.</summary>
    Uri,
}

/// <summary>
/// Provides parsers for well-known X.509 extensions.
/// </summary>
public static class ExtensionParsers
{
    /// <summary>
    /// Provides parsing for the Basic Constraints extension (OID 2.5.29.19).
    /// </summary>
    public static class BasicConstraints
    {
        /// <summary>
        /// Parses a Basic Constraints extension value.
        /// </summary>
        /// <param name="value">The raw extension value bytes.</param>
        /// <returns>A tuple of isCA flag and optional path length constraint.</returns>
        public static (bool IsCA, int? PathLenConstraint) Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            bool isCA = false;
            int? pathLen = null;

            if (seq.HasData && seq.PeekTag().HasSameClassAndValue(new Asn1Tag(UniversalTagNumber.Boolean)))
            {
                isCA = seq.ReadBoolean();
            }

            if (seq.HasData && seq.PeekTag().HasSameClassAndValue(new Asn1Tag(UniversalTagNumber.Integer)))
            {
                pathLen = (int)seq.ReadInteger();
            }

            seq.ThrowIfNotEmpty();
            return (isCA, pathLen);
        }
    }

    /// <summary>
    /// Provides parsing for the Key Usage extension (OID 2.5.29.15).
    /// </summary>
    public static class KeyUsage
    {
        /// <summary>
        /// Parses a Key Usage extension value.
        /// </summary>
        /// <param name="value">The raw extension value bytes.</param>
        /// <returns>The key usage flags.</returns>
        public static X509KeyUsageFlags Parse(ReadOnlyMemory<byte> value) =>
            X509KeyUsageExtension.Decode(new X509Extension(X509KeyUsageExtension.ExtensionOid, value.Span, true)).KeyUsages;
    }

    /// <summary>
    /// Provides parsing for the Extended Key Usage extension (OID 2.5.29.37).
    /// </summary>
    public static class ExtendedKeyUsage
    {
        /// <summary>OID for server authentication.</summary>
        public const string OidServerAuth = "1.3.6.1.5.5.7.3.1";

        /// <summary>OID for client authentication.</summary>
        public const string OidClientAuth = "1.3.6.1.5.5.7.3.2";

        /// <summary>OID for code signing.</summary>
        public const string OidCodeSigning = "1.3.6.1.5.5.7.3.3";

        /// <summary>OID for email protection.</summary>
        public const string OidEmailProtection = "1.3.6.1.5.5.7.3.4";

        /// <summary>OID for time stamping.</summary>
        public const string OidTimeStamping = "1.3.6.1.5.5.7.3.8";

        /// <summary>OID for signing OCSP responses.</summary>
        public const string OidOcspSigning = "1.3.6.1.5.5.7.3.9";

        /// <summary>
        /// Parses an Extended Key Usage extension value.
        /// </summary>
        /// <param name="value">The raw extension value bytes.</param>
        /// <returns>The list of EKU OIDs.</returns>
        public static IReadOnlyList<string> Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            var oids = new List<string>();
            while (seq.HasData)
            {
                oids.Add(seq.ReadObjectIdentifier());
            }

            return oids.AsReadOnly();
        }
    }

    /// <summary>
    /// Provides parsing for the Subject Alternative Name extension (OID 2.5.29.17).
    /// </summary>
    public static class SubjectAlternativeName
    {
        /// <summary>
        /// Parses a Subject Alternative Name extension value.
        /// </summary>
        /// <param name="value">The raw extension value bytes.</param>
        /// <returns>A list of SAN entries.</returns>
        public static IReadOnlyList<(SanType Type, string Value)> Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            var entries = new List<(SanType, string)>();
            while (seq.HasData)
            {
                Asn1Tag tag = seq.PeekTag();
                if (tag.TagClass != TagClass.ContextSpecific)
                {
                    seq.ReadEncodedValue();
                    continue;
                }

                switch (tag.TagValue)
                {
                    case 1: // rfc822Name
                        entries.Add((SanType.Email, seq.ReadCharacterString(
                            UniversalTagNumber.IA5String, new Asn1Tag(TagClass.ContextSpecific, 1))));
                        break;
                    case 2: // dNSName
                        entries.Add((SanType.DnsName, seq.ReadCharacterString(
                            UniversalTagNumber.IA5String, new Asn1Tag(TagClass.ContextSpecific, 2))));
                        break;
                    case 6: // uniformResourceIdentifier
                        entries.Add((SanType.Uri, seq.ReadCharacterString(
                            UniversalTagNumber.IA5String, new Asn1Tag(TagClass.ContextSpecific, 6))));
                        break;
                    case 7: // iPAddress
                        byte[] ipBytes = seq.ReadOctetString(new Asn1Tag(TagClass.ContextSpecific, 7));
                        entries.Add((SanType.IpAddress, new IPAddress(ipBytes).ToString()));
                        break;
                    default:
                        seq.ReadEncodedValue();
                        break;
                }
            }

            return entries.AsReadOnly();
        }
    }

    /// <summary>
    /// Provides parsing for the Subject Key Identifier extension (OID 2.5.29.14).
    /// </summary>
    public static class SubjectKeyIdentifier
    {
        /// <summary>
        /// Parses a Subject Key Identifier extension value.
        /// </summary>
        /// <param name="value">The raw extension value bytes.</param>
        /// <returns>The key identifier bytes.</returns>
        public static byte[] Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            byte[] ski = reader.ReadOctetString();
            reader.ThrowIfNotEmpty();
            return ski;
        }
    }

    /// <summary>
    /// Provides parsing for the Authority Key Identifier extension (OID 2.5.29.35).
    /// </summary>
    public static class AuthorityKeyIdentifier
    {
        /// <summary>
        /// Parses an Authority Key Identifier extension value.
        /// </summary>
        /// <param name="value">The raw extension value bytes.</param>
        /// <returns>A tuple of optional key identifier, issuer name, and serial number.</returns>
        public static (byte[]? KeyId, X509Name? Issuer, byte[]? SerialNumber) Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            byte[]? keyId = null;
            X509Name? issuer = null;
            byte[]? serialNumber = null;

            while (seq.HasData)
            {
                Asn1Tag tag = seq.PeekTag();
                if (tag.TagClass != TagClass.ContextSpecific)
                {
                    seq.ReadEncodedValue();
                    continue;
                }

                switch (tag.TagValue)
                {
                    case 0:
                        keyId = seq.ReadOctetString(new Asn1Tag(TagClass.ContextSpecific, 0));
                        break;
                    default:
                        seq.ReadEncodedValue();
                        break;
                }
            }

            return (keyId, issuer, serialNumber);
        }
    }

    /// <summary>
    /// Provides parsing for the CRL Distribution Points extension (OID 2.5.29.31).
    /// </summary>
    public static class CrlDistributionPoints
    {
        /// <summary>
        /// Parses a CRL Distribution Points extension value, extracting URI distribution points.
        /// </summary>
        /// <param name="value">The raw extension value bytes.</param>
        /// <returns>A list of distribution point URIs.</returns>
        public static IReadOnlyList<string> Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            var uris = new List<string>();
            while (seq.HasData)
            {
                var dp = seq.ReadSequence(); // DistributionPoint
                if (dp.HasData && dp.PeekTag().HasSameClassAndValue(
                    new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)))
                {
                    var dpName = dp.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true));
                    if (dpName.HasData && dpName.PeekTag().HasSameClassAndValue(
                        new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)))
                    {
                        var fullName = dpName.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true));
                        while (fullName.HasData)
                        {
                            Asn1Tag tag = fullName.PeekTag();
                            if (tag.TagClass == TagClass.ContextSpecific && tag.TagValue == 6)
                            {
                                uris.Add(fullName.ReadCharacterString(
                                    UniversalTagNumber.IA5String, new Asn1Tag(TagClass.ContextSpecific, 6)));
                            }
                            else
                            {
                                fullName.ReadEncodedValue();
                            }
                        }
                    }
                }
                // Skip remaining fields (reasons, cRLIssuer)
            }

            return uris.AsReadOnly();
        }
    }

    /// <summary>
    /// Provides parsing for the Authority Information Access extension (OID 1.3.6.1.5.5.7.1.1).
    /// </summary>
    public static class AuthorityInfoAccess
    {
        /// <summary>OID for OCSP access method.</summary>
        public const string OidOcsp = "1.3.6.1.5.5.7.48.1";

        /// <summary>OID for CA Issuers access method.</summary>
        public const string OidCaIssuers = "1.3.6.1.5.5.7.48.2";

        /// <summary>
        /// Parses an Authority Information Access extension value.
        /// </summary>
        /// <param name="value">The raw extension value bytes.</param>
        /// <returns>A list of (accessMethod OID, accessLocation URI) tuples.</returns>
        public static IReadOnlyList<(string Method, string Location)> Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            var entries = new List<(string, string)>();
            while (seq.HasData)
            {
                var desc = seq.ReadSequence(); // AccessDescription
                string method = desc.ReadObjectIdentifier();
                Asn1Tag tag = desc.PeekTag();
                if (tag.TagClass == TagClass.ContextSpecific && tag.TagValue == 6)
                {
                    string uri = desc.ReadCharacterString(
                        UniversalTagNumber.IA5String, new Asn1Tag(TagClass.ContextSpecific, 6));
                    entries.Add((method, uri));
                }
                else
                {
                    desc.ReadEncodedValue(); // skip non-URI forms
                }
                desc.ThrowIfNotEmpty();
            }

            return entries.AsReadOnly();
        }
    }

    /// <summary>
    /// Provides parsing for the Certificate Policies extension (OID 2.5.29.32).
    /// </summary>
    public static class CertificatePolicies
    {
        /// <summary>
        /// Parses Certificate Policies extension value and returns policy OIDs.
        /// </summary>
        public static IReadOnlyList<string> Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            var policies = new List<string>();
            while (seq.HasData)
            {
                var policyInfo = seq.ReadSequence();
                policies.Add(policyInfo.ReadObjectIdentifier());
                while (policyInfo.HasData)
                {
                    policyInfo.ReadEncodedValue();
                }
            }

            return policies.AsReadOnly();
        }
    }

    /// <summary>
    /// Provides parsing for the Name Constraints extension (OID 2.5.29.30).
    /// </summary>
    public static class NameConstraints
    {
        /// <summary>
        /// Parses Name Constraints and returns permitted and excluded DNS subtrees.
        /// </summary>
        public static (IReadOnlyList<string> PermittedDns, IReadOnlyList<string> ExcludedDns) Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            var permitted = new List<string>();
            var excluded = new List<string>();

            while (seq.HasData)
            {
                Asn1Tag tag = seq.PeekTag();
                if (tag.TagClass != TagClass.ContextSpecific)
                {
                    seq.ReadEncodedValue();
                    continue;
                }

                if (tag.TagValue == 0 || tag.TagValue == 1)
                {
                    var target = tag.TagValue == 0 ? permitted : excluded;
                    var gs = seq.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, tag.TagValue, isConstructed: true));
                    while (gs.HasData)
                    {
                        var subtree = gs.ReadSequence();
                        if (subtree.HasData)
                        {
                            Asn1Tag baseTag = subtree.PeekTag();
                            if (baseTag.TagClass == TagClass.ContextSpecific && baseTag.TagValue == 2)
                            {
                                target.Add(subtree.ReadCharacterString(UniversalTagNumber.IA5String, new Asn1Tag(TagClass.ContextSpecific, 2)));
                            }
                            else
                            {
                                subtree.ReadEncodedValue();
                            }
                        }
                        while (subtree.HasData)
                        {
                            subtree.ReadEncodedValue();
                        }
                    }
                }
                else
                {
                    seq.ReadEncodedValue();
                }
            }

            return (permitted.AsReadOnly(), excluded.AsReadOnly());
        }
    }

    /// <summary>
    /// Provides parsing for the Policy Constraints extension (OID 2.5.29.36).
    /// </summary>
    public static class PolicyConstraints
    {
        /// <summary>
        /// Parses policy constraints values.
        /// </summary>
        public static (int? RequireExplicitPolicy, int? InhibitPolicyMapping) Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            int? requireExplicitPolicy = null;
            int? inhibitPolicyMapping = null;

            while (seq.HasData)
            {
                Asn1Tag tag = seq.PeekTag();
                if (tag.TagClass == TagClass.ContextSpecific && tag.TagValue == 0)
                {
                    requireExplicitPolicy = (int)seq.ReadInteger(new Asn1Tag(TagClass.ContextSpecific, 0));
                }
                else if (tag.TagClass == TagClass.ContextSpecific && tag.TagValue == 1)
                {
                    inhibitPolicyMapping = (int)seq.ReadInteger(new Asn1Tag(TagClass.ContextSpecific, 1));
                }
                else
                {
                    seq.ReadEncodedValue();
                }
            }

            return (requireExplicitPolicy, inhibitPolicyMapping);
        }
    }

    /// <summary>
    /// Provides parsing for the Inhibit AnyPolicy extension (OID 2.5.29.54).
    /// </summary>
    public static class InhibitAnyPolicy
    {
        /// <summary>
        /// Parses skipCerts value.
        /// </summary>
        public static int Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            int skip = (int)reader.ReadInteger();
            reader.ThrowIfNotEmpty();
            return skip;
        }
    }

    /// <summary>
    /// Provides parsing for the Issuing Distribution Point extension (OID 2.5.29.28).
    /// </summary>
    public static class IssuingDistributionPoint
    {
        /// <summary>
        /// Parses URI distribution points and indirectCRL flag.
        /// </summary>
        public static (IReadOnlyList<string> Uris, bool IndirectCrl) Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            var uris = new List<string>();
            bool indirect = false;

            while (seq.HasData)
            {
                Asn1Tag tag = seq.PeekTag();
                if (tag.TagClass == TagClass.ContextSpecific && tag.TagValue == 0)
                {
                    var dpName = seq.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true));
                    if (dpName.HasData && dpName.PeekTag().HasSameClassAndValue(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)))
                    {
                        var fullName = dpName.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true));
                        while (fullName.HasData)
                        {
                            Asn1Tag t = fullName.PeekTag();
                            if (t.TagClass == TagClass.ContextSpecific && t.TagValue == 6)
                            {
                                uris.Add(fullName.ReadCharacterString(UniversalTagNumber.IA5String, new Asn1Tag(TagClass.ContextSpecific, 6)));
                            }
                            else
                            {
                                fullName.ReadEncodedValue();
                            }
                        }
                    }
                }
                else if (tag.TagClass == TagClass.ContextSpecific && tag.TagValue == 4)
                {
                    indirect = seq.ReadBoolean(new Asn1Tag(TagClass.ContextSpecific, 4));
                }
                else
                {
                    seq.ReadEncodedValue();
                }
            }

            return (uris.AsReadOnly(), indirect);
        }
    }

    /// <summary>
    /// Provides parsing for the Delta CRL Indicator extension (OID 2.5.29.27).
    /// </summary>
    public static class DeltaCrlIndicator
    {
        /// <summary>
        /// Parses base CRL number.
        /// </summary>
        public static long Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            long number = (long)reader.ReadInteger();
            reader.ThrowIfNotEmpty();
            return number;
        }
    }

    /// <summary>
    /// Provides parsing for the Freshest CRL extension (OID 2.5.29.46).
    /// </summary>
    public static class FreshestCrl
    {
        /// <summary>
        /// Parses URI distribution points.
        /// </summary>
        public static IReadOnlyList<string> Parse(ReadOnlyMemory<byte> value)
        {
            return CrlDistributionPoints.Parse(value);
        }
    }

    /// <summary>
    /// Provides parsing for the Private Key Usage Period extension (OID 2.5.29.16).
    /// </summary>
    public static class PrivateKeyUsagePeriod
    {
        /// <summary>
        /// Parses notBefore and notAfter values.
        /// </summary>
        public static (DateTimeOffset? NotBefore, DateTimeOffset? NotAfter) Parse(ReadOnlyMemory<byte> value)
        {
            var extension = X509PrivateKeyUsagePeriodExtension.Decode(
                new X509Extension(X509PrivateKeyUsagePeriodExtension.ExtensionOid, value.Span, false));
            return (extension.NotBefore, extension.NotAfter);
        }
    }

    /// <summary>
    /// Provides parsing for the OCSP No Check extension (OID 1.3.6.1.5.5.7.48.1.5).
    /// </summary>
    public static class OcspNoCheck
    {
        /// <summary>
        /// Parses and validates the NULL body.
        /// </summary>
        public static void Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            reader.ReadNull();
            reader.ThrowIfNotEmpty();
        }
    }

    /// <summary>
    /// Provides parsing for the TLS Feature extension (OID 1.3.6.1.5.5.7.1.24).
    /// </summary>
    public static class TlsFeature
    {
        /// <summary>
        /// Parses TLS feature identifiers.
        /// </summary>
        public static IReadOnlyList<int> Parse(ReadOnlyMemory<byte> value)
        {
            var reader = new AsnReader(value, AsnEncodingRules.DER);
            var seq = reader.ReadSequence();
            reader.ThrowIfNotEmpty();

            var features = new List<int>();
            while (seq.HasData)
            {
                features.Add((int)seq.ReadInteger());
            }

            return features.AsReadOnly();
        }
    }
}

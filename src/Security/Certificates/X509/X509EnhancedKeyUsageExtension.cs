// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Lists the purposes of the key of a certificate (RFC 5280 §4.2.1.12).
/// </summary>
public sealed class X509EnhancedKeyUsageExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.37";

    /// <summary>OID for TLS servers.</summary>
    public const string OidServerAuthentication = "1.3.6.1.5.5.7.3.1";

    /// <summary>OID for TLS clients.</summary>
    public const string OidClientAuthentication = "1.3.6.1.5.5.7.3.2";

    /// <summary>OID for signing code.</summary>
    public const string OidCodeSigning = "1.3.6.1.5.5.7.3.3";

    /// <summary>OID for protecting e-mail.</summary>
    public const string OidEmailProtection = "1.3.6.1.5.5.7.3.4";

    /// <summary>OID for signing time stamps.</summary>
    public const string OidTimeStamping = "1.3.6.1.5.5.7.3.8";

    /// <summary>OID for signing OCSP responses.</summary>
    public const string OidOcspSigning = "1.3.6.1.5.5.7.3.9";

    /// <summary>OID for signing documents (RFC 9336).</summary>
    public const string OidDocumentSigning = "1.3.6.1.5.5.7.3.36";

    /// <summary>OID for logging on to Windows with a smart card.</summary>
    public const string OidSmartCardLogon = "1.3.6.1.4.1.311.20.2.2";

    /// <summary>OID for Kerberos clients (RFC 4556).</summary>
    public const string OidKerberosClient = "1.3.6.1.5.2.3.4";

    /// <summary>OID for Kerberos key distribution centers (RFC 4556).</summary>
    public const string OidKerberosKdc = "1.3.6.1.5.2.3.5";

    /// <summary>OID for any purpose.</summary>
    public const string OidAnyExtendedKeyUsage = "2.5.29.37.0";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="purposes">The dotted-decimal OIDs of the purposes.</param>
    /// <param name="critical">Whether the certificate can only be used for these purposes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="purposes"/> or one of its elements is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="purposes"/> is empty, has an invalid OID, or allows any purpose
    /// although the extension is critical.</exception>
    public X509EnhancedKeyUsageExtension(IEnumerable<string> purposes, bool critical = false)
        : this(Create(_oid, critical, writer => Write(writer, purposes, critical)))
    {
    }

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="enhancedKeyUsages">The OIDs of the purposes.</param>
    /// <param name="critical">Whether the certificate can only be used for these purposes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="enhancedKeyUsages"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="enhancedKeyUsages"/> is empty, has an invalid OID, or allows any
    /// purpose although the extension is critical.</exception>
    public X509EnhancedKeyUsageExtension(OidCollection enhancedKeyUsages, bool critical)
        : this(ToStrings(enhancedKeyUsages), critical)
    {
    }

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="encodedEnhancedKeyUsages">The DER encoding of the value. Its OID can be <c>null</c>.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="ArgumentNullException"><paramref name="encodedEnhancedKeyUsages"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="encodedEnhancedKeyUsages"/> has another OID.</exception>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509EnhancedKeyUsageExtension(AsnEncodedData encodedEnhancedKeyUsages, bool critical)
        : this(FromEncodedData(_oid, encodedEnhancedKeyUsages, critical, nameof(encodedEnhancedKeyUsages)))
    {
    }

    private X509EnhancedKeyUsageExtension(X509Extension source) : base(source) =>
        Purposes = Read(static reader => reader.ReadList(static r => ObjectIdentifier.Read(r).ToString()));

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509EnhancedKeyUsageExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509EnhancedKeyUsageExtension(e));

    /// <summary>
    /// Gets the dotted-decimal OIDs of the purposes.
    /// </summary>
    public IReadOnlyList<string> Purposes { get => Checked(field); }

    /// <summary>
    /// Gets the OIDs of the purposes.
    /// </summary>
    [Obsolete("This creates a new collection on each read. Use Purposes instead.")]
    public OidCollection EnhancedKeyUsages
    {
        get
        {
            var result = new OidCollection();
            foreach (string purpose in Purposes) result.Add(new Oid(purpose, null));
            return result;
        }
    }

    private static string[] ToStrings(OidCollection enhancedKeyUsages)
    {
        if (enhancedKeyUsages is null) throw new ArgumentNullException(nameof(enhancedKeyUsages));

        string[] result = new string[enhancedKeyUsages.Count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = enhancedKeyUsages[i].Value ?? throw new ArgumentException("An OID has no value.", nameof(enhancedKeyUsages));
        }

        return result;
    }

    private static void Write(AsnWriter writer, IEnumerable<string> purposes, bool critical) =>
        writer.WriteList(purposes, nameof(purposes), (w, oid) => {
            if (critical && oid == OidAnyExtendedKeyUsage)
                throw new ArgumentException("The extension must not be critical if it allows any purpose.", nameof(critical));

            w.WriteOid(oid);
        });
}

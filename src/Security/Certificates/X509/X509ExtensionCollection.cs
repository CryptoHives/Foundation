// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// A read-only collection of <see cref="X509Extension"/> instances with lookup helpers.
/// </summary>
/// <remarks>
/// Extensions that this library knows have their own type, such as <see cref="X509KeyUsageExtension"/>. The properties of
/// such an extension throw a <see cref="CryptographicException"/> if it is malformed. An extension without properties,
/// such as <see cref="X509OcspNoCheckExtension"/>, is only checked by <see cref="Get{T}"/>.
/// </remarks>
public sealed class X509ExtensionCollection : IReadOnlyList<X509Extension>
{
    /// <summary>OID for Basic Constraints extension.</summary>
    public const string OidBasicConstraints = "2.5.29.19";

    /// <summary>OID for Key Usage extension.</summary>
    public const string OidKeyUsage = "2.5.29.15";

    /// <summary>OID for Extended Key Usage extension.</summary>
    public const string OidExtendedKeyUsage = "2.5.29.37";

    /// <summary>OID for Subject Alternative Name extension.</summary>
    public const string OidSubjectAlternativeName = "2.5.29.17";

    /// <summary>OID for Subject Key Identifier extension.</summary>
    public const string OidSubjectKeyIdentifier = "2.5.29.14";

    /// <summary>OID for Authority Key Identifier extension.</summary>
    public const string OidAuthorityKeyIdentifier = "2.5.29.35";

    /// <summary>OID for CRL Distribution Points extension.</summary>
    public const string OidCrlDistributionPoints = "2.5.29.31";

    /// <summary>OID for Authority Information Access extension.</summary>
    public const string OidAuthorityInfoAccess = "1.3.6.1.5.5.7.1.1";

    /// <summary>OID for Certificate Policies extension.</summary>
    public const string OidCertificatePolicies = "2.5.29.32";

    /// <summary>OID for Name Constraints extension.</summary>
    public const string OidNameConstraints = "2.5.29.30";

    /// <summary>OID for Policy Constraints extension.</summary>
    public const string OidPolicyConstraints = "2.5.29.36";

    /// <summary>OID for Inhibit AnyPolicy extension.</summary>
    public const string OidInhibitAnyPolicy = "2.5.29.54";

    /// <summary>OID for Issuing Distribution Point extension.</summary>
    public const string OidIssuingDistributionPoint = "2.5.29.28";

    /// <summary>OID for Delta CRL Indicator extension.</summary>
    public const string OidDeltaCrlIndicator = "2.5.29.27";

    /// <summary>OID for Freshest CRL extension.</summary>
    public const string OidFreshestCrl = "2.5.29.46";

    /// <summary>OID for Private Key Usage Period extension.</summary>
    public const string OidPrivateKeyUsagePeriod = "2.5.29.16";

    /// <summary>OID for OCSP No Check extension.</summary>
    public const string OidOcspNoCheck = "1.3.6.1.5.5.7.48.1.5";

    /// <summary>OID for TLS Feature extension.</summary>
    public const string OidTlsFeature = "1.3.6.1.5.5.7.1.24";

    /// <summary>
    /// An empty extension collection.
    /// </summary>
    public static readonly X509ExtensionCollection Empty = new([]);

    private readonly X509Extension[] _extensions;

    /// <summary>
    /// Initializes a new <see cref="X509ExtensionCollection"/>.
    /// </summary>
    /// <param name="extensions">The extensions, which are copied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="extensions"/> or one of its elements is <c>null</c>.</exception>
    public X509ExtensionCollection(IReadOnlyList<X509Extension> extensions)
    {
        if (extensions is null) throw new ArgumentNullException(nameof(extensions));

        _extensions = new X509Extension[extensions.Count];
        for (int i = 0; i < _extensions.Length; i++)
        {
            _extensions[i] = X509ExtensionType.ToKnownType(extensions[i] ?? throw new ArgumentNullException(nameof(extensions)));
        }
    }

    /// <inheritdoc />
    public int Count => _extensions.Length;

    /// <inheritdoc />
    public X509Extension this[int index] => _extensions[index];

    /// <summary>
    /// Gets the first extension with an OID, or <c>null</c> if there is none.
    /// </summary>
    /// <param name="oid">The dotted-decimal OID.</param>
    public X509Extension? this[string oid] => GetExtension(oid);

    /// <summary>
    /// Finds an extension without creating OID strings.
    /// </summary>
    /// <param name="oid">The DER content bytes of the extension OID.</param>
    internal X509Extension? Find(ReadOnlySpan<byte> oid)
    {
        for (int i = 0; i < Count; i++)
        {
            if (this[i].HasOid(oid)) return this[i];
        }

        return null;
    }

    /// <summary>
    /// Gets the first extension matching the specified OID, or <c>null</c> if not found.
    /// </summary>
    /// <param name="oid">The extension OID to search for.</param>
    /// <returns>The matching extension, or <c>null</c>.</returns>
    public X509Extension? GetExtension(string oid)
    {
        foreach (var ext in _extensions)
        {
            if (ext.OidValue == oid)
            {
                return ext;
            }
        }
        return null;
    }

    /// <summary>
    /// Finds an extension of this library, such as <see cref="X509KeyUsageExtension"/>.
    /// </summary>
    /// <typeparam name="T">The type of the extension.</typeparam>
    /// <returns>The extension, or <c>null</c> if the collection does not have it.</returns>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    /// <exception cref="NotSupportedException"><typeparamref name="T"/> is not a type of this library.</exception>
    public T? Get<T>() where T : X509Extension
    {
        X509ExtensionType type = X509ExtensionType.Get(typeof(T));
        for (int i = 0; i < Count; i++)
        {
            if (type.Matches(this[i])) return (T)type.Decoder(this[i]);
        }

        return null;
    }

    /// <summary>
    /// Gets the critical extensions that a verifier does not process. If there are any, it must reject the certificate or
    /// CRL (RFC 5280 §4.2, §5.2).
    /// </summary>
    /// <param name="processedOids">The OIDs of the extensions that the verifier processes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="processedOids"/> is <c>null</c>.</exception>
    public IReadOnlyList<X509Extension> GetCriticalExtensionsExcept(params string[] processedOids)
    {
        if (processedOids is null) throw new ArgumentNullException(nameof(processedOids));

        var result = new List<X509Extension>();
        foreach (X509Extension extension in _extensions)
        {
            if (extension.Critical && Array.IndexOf(processedOids, extension.OidValue) < 0) result.Add(extension);
        }

        return result.AsReadOnly();
    }

    /// <summary>
    /// Determines whether an extension with the specified OID exists.
    /// </summary>
    /// <param name="oid">The extension OID to search for.</param>
    /// <returns><c>true</c> if the extension exists; otherwise, <c>false</c>.</returns>
    public bool HasExtension(string oid) => GetExtension(oid) is not null;

    /// <inheritdoc />
    public IEnumerator<X509Extension> GetEnumerator() => ((IEnumerable<X509Extension>)_extensions).GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

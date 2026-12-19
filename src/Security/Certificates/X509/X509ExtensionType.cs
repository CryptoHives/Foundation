// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;

/// <summary>
/// The OIDs and the decoder of a type that derives from <see cref="X509Extension"/>.
/// </summary>
internal sealed class X509ExtensionType
{
    private static readonly Dictionary<Type, X509ExtensionType> _types = CreateTypes();
    private static readonly Dictionary<ObjectIdentifier, X509ExtensionType> _typesByOid = CreateTypesByOid();

    private readonly ObjectIdentifier[] _oids;

    private X509ExtensionType(Func<X509Extension, X509Extension> decode, ObjectIdentifier[] oids)
    {
        Decoder = decode;
        _oids = oids;
    }

    /// <summary>
    /// Gets the known types.
    /// </summary>
    public static IReadOnlyCollection<Type> KnownTypes => _types.Keys;

    /// <summary>
    /// Gets the function that decodes an extension.
    /// </summary>
    public Func<X509Extension, X509Extension> Decoder { get; }

    /// <summary>
    /// Gets the entry of a type.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <exception cref="NotSupportedException">The type is not known.</exception>
    public static X509ExtensionType Get(Type type) =>
        _types.TryGetValue(type, out X509ExtensionType? result)
            ? result
            : throw new NotSupportedException($"{type.Name} is not an extension of this library.");

    /// <summary>
    /// Converts an extension to the known type for its OID, if there is one. The properties of a malformed extension throw.
    /// </summary>
    /// <param name="extension">The extension.</param>
    public static X509Extension ToKnownType(X509Extension extension) =>
        extension.GetType() == typeof(X509Extension) && _typesByOid.TryGetValue(extension.EncodedOid, out X509ExtensionType? type)
            ? type.Decoder(extension.KeepMalformed())
            : extension;

    /// <summary>
    /// Converts an extension to the known type for its OID, if there is one, and checks it.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The extension is malformed.</exception>
    public static X509Extension Decode(X509Extension extension) =>
        _typesByOid.TryGetValue(extension.EncodedOid, out X509ExtensionType? type) ? type.Decoder(extension) : extension;

    /// <summary>
    /// Returns whether an extension has one of the OIDs.
    /// </summary>
    /// <param name="extension">The extension.</param>
    public bool Matches(X509Extension extension)
    {
        foreach (ObjectIdentifier oid in _oids)
        {
            if (extension.HasOid(oid.Content)) return true;
        }

        return false;
    }

    private static Dictionary<ObjectIdentifier, X509ExtensionType> CreateTypesByOid()
    {
        var types = new Dictionary<ObjectIdentifier, X509ExtensionType>();
        foreach (X509ExtensionType type in _types.Values)
        {
            foreach (ObjectIdentifier oid in type._oids) types.Add(oid, type);
        }

        return types;
    }

    private static Dictionary<Type, X509ExtensionType> CreateTypes()
    {
        var types = new Dictionary<Type, X509ExtensionType>();
        Add(X509AuthorityKeyIdentifierExtension.Decode, X509AuthorityKeyIdentifierExtension.ExtensionOid);
        Add(X509SubjectKeyIdentifierExtension.Decode, X509SubjectKeyIdentifierExtension.ExtensionOid);
        Add(X509KeyUsageExtension.Decode, X509KeyUsageExtension.ExtensionOid);
        Add(X509PrivateKeyUsagePeriodExtension.Decode, X509PrivateKeyUsagePeriodExtension.ExtensionOid);
        Add(X509CertificatePoliciesExtension.Decode, X509CertificatePoliciesExtension.ExtensionOid);
        Add(X509PolicyMappingsExtension.Decode, X509PolicyMappingsExtension.ExtensionOid);
        Add(X509SubjectAlternativeNameExtension.Decode, X509SubjectAlternativeNameExtension.ExtensionOid);
        Add(X509IssuerAlternativeNameExtension.Decode, X509IssuerAlternativeNameExtension.ExtensionOid);
        Add(X509BasicConstraintsExtension.Decode, X509BasicConstraintsExtension.ExtensionOid);
        Add(X509NameConstraintsExtension.Decode, X509NameConstraintsExtension.ExtensionOid);
        Add(X509PolicyConstraintsExtension.Decode, X509PolicyConstraintsExtension.ExtensionOid);
        Add(X509InhibitAnyPolicyExtension.Decode, X509InhibitAnyPolicyExtension.ExtensionOid);
        Add(X509EnhancedKeyUsageExtension.Decode, X509EnhancedKeyUsageExtension.ExtensionOid);
        Add(X509CrlDistributionPointsExtension.Decode, X509CrlDistributionPointsExtension.ExtensionOid);
        Add(X509FreshestCrlExtension.Decode, X509FreshestCrlExtension.ExtensionOid);
        Add(X509AuthorityInformationAccessExtension.Decode, X509AuthorityInformationAccessExtension.ExtensionOid);
        Add(X509SubjectInformationAccessExtension.Decode, X509SubjectInformationAccessExtension.ExtensionOid);
        Add(X509TlsFeatureExtension.Decode, X509TlsFeatureExtension.ExtensionOid);
        Add(X509OcspNoCheckExtension.Decode, X509OcspNoCheckExtension.ExtensionOid);
        Add(X509NoRevocationAvailableExtension.Decode, X509NoRevocationAvailableExtension.ExtensionOid);
        Add(X509PrecertificatePoisonExtension.Decode, X509PrecertificatePoisonExtension.ExtensionOid);
        Add(X509SignedCertificateTimestampsExtension.Decode, X509SignedCertificateTimestampsExtension.ExtensionOid, X509SignedCertificateTimestampsExtension.OcspExtensionOid);
        Add(X509CrlNumberExtension.Decode, X509CrlNumberExtension.ExtensionOid);
        Add(X509DeltaCrlIndicatorExtension.Decode, X509DeltaCrlIndicatorExtension.ExtensionOid);
        Add(X509IssuingDistributionPointExtension.Decode, X509IssuingDistributionPointExtension.ExtensionOid);
        Add(X509CrlReasonExtension.Decode, X509CrlReasonExtension.ExtensionOid);
        Add(X509InvalidityDateExtension.Decode, X509InvalidityDateExtension.ExtensionOid);
        Add(X509CertificateIssuerExtension.Decode, X509CertificateIssuerExtension.ExtensionOid);
        Add(OcspNonceExtension.Decode, OcspNonceExtension.ExtensionOid);
        Add(OcspCrlReferencesExtension.Decode, OcspCrlReferencesExtension.ExtensionOid);
        Add(OcspAcceptableResponsesExtension.Decode, OcspAcceptableResponsesExtension.ExtensionOid);
        Add(OcspArchiveCutoffExtension.Decode, OcspArchiveCutoffExtension.ExtensionOid);
        Add(OcspServiceLocatorExtension.Decode, OcspServiceLocatorExtension.ExtensionOid);
        Add(OcspPreferredSignatureAlgorithmsExtension.Decode, OcspPreferredSignatureAlgorithmsExtension.ExtensionOid);
        Add(OcspExtendedRevokedExtension.Decode, OcspExtendedRevokedExtension.ExtensionOid);
        return types;

        void Add<T>(Func<X509Extension, T> decode, params string[] oids) where T : X509Extension =>
            types.Add(typeof(T), new X509ExtensionType(decode, Array.ConvertAll(oids, ObjectIdentifier.FromString)));
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Tells where a CRL is published and which certificates it covers (RFC 5280 §5.2.5). It is critical.
/// </summary>
public sealed class X509IssuingDistributionPointExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.28";

    private static readonly Asn1Tag _onlyEndEntitiesTag = X509DerEncoding.ContextTag(1);
    private static readonly Asn1Tag _onlyAuthoritiesTag = X509DerEncoding.ContextTag(2);
    private static readonly Asn1Tag _onlySomeReasonsTag = X509DerEncoding.ContextTag(3);
    private static readonly Asn1Tag _isIndirectTag = X509DerEncoding.ContextTag(4);
    private static readonly Asn1Tag _onlyAttributesTag = X509DerEncoding.ContextTag(5);
    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="fullName">The names of the place where the CRL is published, or <c>null</c>.</param>
    /// <param name="scope">The kinds of certificates that the CRL covers.</param>
    /// <param name="onlySomeReasons">The reasons that the CRL covers, or <c>null</c> for all.</param>
    /// <param name="isIndirect">Whether the CRL has certificates of other issuers.</param>
    /// <exception cref="ArgumentNullException">An element of <paramref name="fullName"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">All parameters have their default, the names are empty, or the reasons have no or an
    /// unknown flag.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scope"/> is unknown.</exception>
    public X509IssuingDistributionPointExtension(
        IEnumerable<X509GeneralName>? fullName = null,
        X509CrlScope scope = X509CrlScope.All,
        CrlReasons? onlySomeReasons = null,
        bool isIndirect = false)
        : this(Create(_oid, critical: true, writer => Write(writer, fullName, scope, onlySomeReasons, isIndirect)))
    {
    }

    private X509IssuingDistributionPointExtension(X509Extension source) : base(source) =>
        (FullName, RelativeName, Scope, OnlySomeReasons, IsIndirect) = ReadSequence(static reader => {
            if (!reader.HasData) throw new AsnContentException("The issuing distribution point is empty.");

            (IReadOnlyList<X509GeneralName> fullName, IReadOnlyList<X509NameAttribute> relativeName) = X509DistributionPoint.ReadName(reader);
            bool onlyEndEntities = ReadFlag(reader, _onlyEndEntitiesTag);
            bool onlyAuthorities = ReadFlag(reader, _onlyAuthoritiesTag);
            CrlReasons? reasons = reader.IsNext(_onlySomeReasonsTag) ? reader.ReadNamedBitListValue<CrlReasons>(_onlySomeReasonsTag) : null;
            bool isIndirect = ReadFlag(reader, _isIndirectTag);
            bool onlyAttributes = ReadFlag(reader, _onlyAttributesTag);

            X509CrlScope scope = (onlyEndEntities, onlyAuthorities, onlyAttributes) switch {
                (false, false, false) => X509CrlScope.All,
                (true, false, false) => X509CrlScope.EndEntities,
                (false, true, false) => X509CrlScope.Authorities,
                (false, false, true) => X509CrlScope.AttributeCertificates,
                _ => throw new AsnContentException("The CRL is limited to more than one kind of certificate.")
            };
            return (fullName, relativeName, scope, reasons, isIndirect);
        });

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509IssuingDistributionPointExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509IssuingDistributionPointExtension(e));

    /// <summary>
    /// Gets the names of the place where the CRL is published. Empty if they are absent.
    /// </summary>
    public IReadOnlyList<X509GeneralName> FullName { get => Checked(field); }

    /// <summary>
    /// Gets the attributes to add to the name of the CRL issuer to get the name of the place. Empty if they are absent.
    /// </summary>
    public IReadOnlyList<X509NameAttribute> RelativeName { get => Checked(field); }

    /// <summary>
    /// Gets the kinds of certificates that the CRL covers.
    /// </summary>
    public X509CrlScope Scope { get => Checked(field); }

    /// <summary>
    /// Gets the reasons that the CRL covers, or <c>null</c> for all.
    /// </summary>
    public CrlReasons? OnlySomeReasons { get => Checked(field); }

    /// <summary>
    /// Gets a value indicating whether the CRL has certificates of other issuers.
    /// </summary>
    public bool IsIndirect { get => Checked(field); }

    private static bool ReadFlag(AsnReader reader, Asn1Tag tag) => reader.IsNext(tag) && reader.ReadBoolean(tag);

    private static void Write(
        AsnWriter writer, IEnumerable<X509GeneralName>? fullName, X509CrlScope scope, CrlReasons? onlySomeReasons, bool isIndirect)
    {
        if (scope is < X509CrlScope.All or > X509CrlScope.AttributeCertificates) throw new ArgumentOutOfRangeException(nameof(scope));
        if (fullName is null && scope == X509CrlScope.All && onlySomeReasons is null && !isIndirect)
            throw new ArgumentException("The issuing distribution point is empty.");

        using (writer.PushSequence())
        {
            if (fullName is not null) X509DistributionPoint.WriteName(writer, fullName);
            if (scope == X509CrlScope.EndEntities) writer.WriteBoolean(true, _onlyEndEntitiesTag);
            if (scope == X509CrlScope.Authorities) writer.WriteBoolean(true, _onlyAuthoritiesTag);
            if (onlySomeReasons is not null)
                X509DistributionPoint.WriteReasons(writer, onlySomeReasons.Value, nameof(onlySomeReasons), _onlySomeReasonsTag);
            if (isIndirect) writer.WriteBoolean(true, _isIndirectTag);
            if (scope == X509CrlScope.AttributeCertificates) writer.WriteBoolean(true, _onlyAttributesTag);
        }
    }
}

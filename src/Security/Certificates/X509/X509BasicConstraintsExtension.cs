// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;
using System.Security.Cryptography;

/// <summary>
/// Tells whether a certificate belongs to a CA, and how long a path below it can be (RFC 5280 §4.2.1.9).
/// </summary>
public sealed class X509BasicConstraintsExtension : X509Extension
{
    /// <summary>The OID of the extension.</summary>
    public const string ExtensionOid = "2.5.29.19";

    private static readonly ObjectIdentifier _oid = ObjectIdentifier.FromString(ExtensionOid);

    /// <summary>
    /// Creates the extension.
    /// </summary>
    /// <param name="certificateAuthority">Whether the certificate belongs to a CA.</param>
    /// <param name="hasPathLengthConstraint">Whether the number of CA certificates below this one is limited.</param>
    /// <param name="pathLengthConstraint">The highest number of CA certificates between this and the end-entity certificate.
    /// It is ignored if <paramref name="hasPathLengthConstraint"/> is <c>false</c>.</param>
    /// <param name="critical">Whether the extension is critical, which it must be for a CA.</param>
    /// <exception cref="ArgumentException">There is a path length without a CA, or a CA without <paramref name="critical"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pathLengthConstraint"/> is negative.</exception>
    public X509BasicConstraintsExtension(bool certificateAuthority, bool hasPathLengthConstraint, int pathLengthConstraint, bool critical)
        : this(Create(
            _oid,
            critical,
            writer => Write(writer, certificateAuthority, hasPathLengthConstraint ? pathLengthConstraint : null, critical)))
    {
    }

    /// <summary>
    /// Creates the extension from its encoded value.
    /// </summary>
    /// <param name="encodedBasicConstraints">The DER encoding of the value. Its OID can be <c>null</c>.</param>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <exception cref="ArgumentNullException"><paramref name="encodedBasicConstraints"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="encodedBasicConstraints"/> has another OID.</exception>
    /// <exception cref="CryptographicException">The value is malformed.</exception>
    public X509BasicConstraintsExtension(AsnEncodedData encodedBasicConstraints, bool critical)
        : this(FromEncodedData(_oid, encodedBasicConstraints, critical, nameof(encodedBasicConstraints)))
    {
    }

    private X509BasicConstraintsExtension(X509Extension source) : base(source) =>
        (CertificateAuthority, HasPathLengthConstraint, PathLengthConstraint) = ReadSequence(static reader => {
            // Many certificates encode the default value FALSE, which DER does not allow.
            bool certificateAuthority = reader.IsNext(Asn1Tag.Boolean) && reader.ReadBoolean();
            int? pathLengthConstraint = reader.HasData ? reader.ReadNonNegativeInt32() : null;
            return (certificateAuthority, pathLengthConstraint is not null, pathLengthConstraint.GetValueOrDefault());
        });

    /// <summary>
    /// Creates the critical extension of a CA certificate.
    /// </summary>
    /// <param name="pathLengthConstraint">The highest number of CA certificates between this and the end-entity certificate, or
    /// <c>null</c> for no limit.</param>
    /// <returns>The extension.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pathLengthConstraint"/> is negative.</exception>
    public static X509BasicConstraintsExtension CreateForCertificateAuthority(int? pathLengthConstraint = null) =>
        new(true, pathLengthConstraint is not null, pathLengthConstraint.GetValueOrDefault(), critical: true);

    /// <summary>
    /// Creates the extension of an end-entity certificate.
    /// </summary>
    /// <param name="critical">Whether the extension is critical.</param>
    /// <returns>The extension.</returns>
    public static X509BasicConstraintsExtension CreateForEndEntity(bool critical = false) => new(false, false, 0, critical);

    /// <summary>
    /// Decodes the extension.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The decoded extension, or <paramref name="extension"/> itself if it has this type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extension"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The extension has another OID.</exception>
    /// <exception cref="CryptographicException">The extension is malformed.</exception>
    public static X509BasicConstraintsExtension Decode(X509Extension extension) =>
        DecodeAs(extension, _oid, static e => new X509BasicConstraintsExtension(e));

    /// <summary>
    /// Gets a value indicating whether the certificate belongs to a CA.
    /// </summary>
    public bool CertificateAuthority { get => Checked(field); }

    /// <summary>
    /// Gets a value indicating whether the number of CA certificates below this one is limited.
    /// </summary>
    public bool HasPathLengthConstraint { get => Checked(field); }

    /// <summary>
    /// Gets the highest number of CA certificates between this and the end-entity certificate. It has no meaning without
    /// <see cref="CertificateAuthority"/> and <see cref="HasPathLengthConstraint"/>.
    /// </summary>
    public int PathLengthConstraint { get => Checked(field); }

    private static void Write(AsnWriter writer, bool certificateAuthority, int? pathLengthConstraint, bool critical)
    {
        if (certificateAuthority && !critical) throw new ArgumentException("The extension must be critical for a CA.", nameof(critical));
        if (!certificateAuthority && pathLengthConstraint is not null)
            throw new ArgumentException("Only a CA can have a path length.", nameof(pathLengthConstraint));

        if (pathLengthConstraint < 0) throw new ArgumentOutOfRangeException(nameof(pathLengthConstraint));

        using (writer.PushSequence())
        {
            if (certificateAuthority) writer.WriteBoolean(true);
            if (pathLengthConstraint is not null) writer.WriteInteger(pathLengthConstraint.Value);
        }
    }
}

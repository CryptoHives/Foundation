// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RandomNumberGenerator = CryptoHives.Foundation.Security.Cryptography.Rng.RandomNumberGenerator;

/// <summary>
/// The options of a certificate that is being built. It checks and encodes them.
/// </summary>
internal sealed class CertificateContent
{
    private const int Version3 = 2;
    private const int SerialNumberLength = 16;
    private const int MaxSerialNumberLength = 20;

    private static readonly Asn1Tag _versionTag = X509DerEncoding.ContextTag(0, isConstructed: true);
    private static readonly Asn1Tag _extensionsTag = X509DerEncoding.ContextTag(3, isConstructed: true);

    private readonly X509Name _subject;
    private readonly CertificateValidity _validity;
    private readonly List<X509Extension> _extensions = [];
    private byte[]? _serialNumber;

    public CertificateContent(X509Name subject, CertificateValidity validity)
    {
        _subject = subject;
        _validity = validity;
    }

    public CertificateContent(CertificateContent source) : this(source._subject, source._validity)
    {
        _extensions.AddRange(source._extensions);
        _serialNumber = source._serialNumber;
        Names.AddRange(source.Names);
        DistributionPoints.AddRange(source.DistributionPoints);
        AuthorityInformation.AddRange(source.AuthorityInformation);
        BasicConstraints = source.BasicConstraints;
        KeyUsage = source.KeyUsage;
        ExtendedKeyUsage = source.ExtendedKeyUsage;
        NameConstraints = source.NameConstraints;
        HasSubjectKeyIdentifier = source.HasSubjectKeyIdentifier;
        HasRevocationInformation = source.HasRevocationInformation;
        Algorithm = source.Algorithm;
        Profile = source.Profile;
    }

    public List<X509GeneralName> Names { get; } = [];

    public List<X509DistributionPoint> DistributionPoints { get; } = [];

    public List<X509AccessDescription> AuthorityInformation { get; } = [];

    /// <summary>
    /// Gets the extension of a CA, or <c>null</c> for an end entity.
    /// </summary>
    public X509BasicConstraintsExtension? BasicConstraints { get; set; }

    public X509KeyUsageExtension? KeyUsage { get; set; }

    public X509EnhancedKeyUsageExtension? ExtendedKeyUsage { get; set; }

    public X509NameConstraintsExtension? NameConstraints { get; set; }

    public bool HasSubjectKeyIdentifier { get; set; } = true;

    public bool HasRevocationInformation { get; set; } = true;

    public CertificateSignatureAlgorithm? Algorithm { get; set; }

    /// <summary>
    /// Gets or sets the kind of certificate whose rules apply too.
    /// </summary>
    public CertificateProfile Profile { get; set; }

    private bool IsAuthority => BasicConstraints is not null;

    public void SetSerialNumber(ReadOnlySpan<byte> value, string name) => _serialNumber = CheckSerialNumber(value, name);

    /// <summary>
    /// Removes redundant zero bytes from a serial number and checks it.
    /// </summary>
    /// <param name="value">The big-endian two's complement integer.</param>
    /// <param name="name">The name of the parameter of the caller.</param>
    /// <exception cref="ArgumentException">The number is zero, negative or too long.</exception>
    public static byte[] CheckSerialNumber(ReadOnlySpan<byte> value, string name)
    {
        while (value.Length > 1 && value[0] == 0 && value[1] < 0x80) value = value.Slice(1);
        if (value.Length is 0 or > MaxSerialNumberLength || value[0] >= 0x80 || (value.Length == 1 && value[0] == 0))
            throw new ArgumentException("A serial number is positive and has at most 20 bytes, including a leading zero byte if the first bit is set.", name);

        return value.ToArray();
    }

    public void AddExtension(X509Extension extension)
    {
        extension = CertificateExtensionRules.DecodeArgument(extension);
        CertificateExtensionRules.CheckArgument(extension);
        _extensions.Add(extension);
    }

    /// <summary>
    /// Creates the certificate.
    /// </summary>
    /// <param name="key">The key of the certificate.</param>
    /// <param name="issuer">The certificate of the CA, or <c>null</c> if the certificate is signed with its own key.</param>
    /// <param name="signer">The key that signs.</param>
    /// <param name="asyncMethod">The name of the asynchronous method of the caller.</param>
    public X509Certificate Sign(CertificatePublicKey key, X509Certificate? issuer, CertificateKey signer, string asyncMethod)
    {
        SignedData.CheckSynchronous(signer, asyncMethod);
        CertificateSignatureAlgorithm algorithm = SignedData.GetAlgorithm(signer, Algorithm);
        return X509CertificateParser.Parse(SignedData.Sign(Encode(key, issuer, algorithm), signer, algorithm));
    }

    /// <summary>
    /// Creates the certificate asynchronously. Nothing is read from this instance after the first suspension.
    /// </summary>
    /// <param name="key">The key of the certificate.</param>
    /// <param name="issuer">The certificate of the CA, or <c>null</c> if the certificate is signed with its own key.</param>
    /// <param name="signer">The key that signs.</param>
    /// <param name="cancellationToken">The token for the signer.</param>
    public async Task<X509Certificate> SignAsync(
        CertificatePublicKey key, X509Certificate? issuer, CertificateKey signer, CancellationToken cancellationToken)
    {
        CertificateSignatureAlgorithm algorithm = SignedData.GetAlgorithm(signer, Algorithm);
        byte[] encoded = await SignedData.SignAsync(Encode(key, issuer, algorithm), signer, algorithm, cancellationToken).ConfigureAwait(false);
        return X509CertificateParser.Parse(encoded);
    }

    private byte[] Encode(CertificatePublicKey key, X509Certificate? issuer, CertificateSignatureAlgorithm algorithm)
    {
        List<X509Extension> extensions = CreateExtensions(key, issuer);
        CertificateExtensionRules.Check(extensions, _subject, key, IsAuthority, issuer);
        CertificateExtensionRules.CheckProfile(Profile, _subject, Names);
        (DateTimeOffset notBefore, DateTimeOffset notAfter) = _validity.Get();

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            using (writer.PushSequence(_versionTag)) writer.WriteInteger(Version3);
            writer.WriteInteger(_serialNumber ?? CreateSerialNumber());
            writer.WriteEncodedValue(algorithm.EncodedAlgorithmIdentifier.Span);
            (issuer?.Subject ?? _subject).WriteTo(writer);
            using (writer.PushSequence())
            {
                writer.WriteTime(notBefore);
                writer.WriteTime(notAfter);
            }

            _subject.WriteTo(writer);
            writer.WriteEncodedValue(key.SubjectPublicKeyInfo.Span);
            using (writer.PushSequence(_extensionsTag))
            {
                writer.WriteList(extensions, nameof(extensions), static (w, extension) => extension.WriteTo(w));
            }
        }

        return writer.Encode();
    }

    private List<X509Extension> CreateExtensions(CertificatePublicKey key, X509Certificate? issuer)
    {
        var result = new List<X509Extension>();
        AddOption(BasicConstraints);
        AddOption(KeyUsage);
        if (KeyUsage is null) AddDefault(X509KeyUsageExtension.ExtensionOid, () => new X509KeyUsageExtension(GetDefaultKeyUsage(key, isSelfSigned: issuer is null)));
        AddOption(ExtendedKeyUsage);
        if (HasSubjectKeyIdentifier)
        {
            AddDefault(X509SubjectKeyIdentifierExtension.ExtensionOid, () => new X509SubjectKeyIdentifierExtension(key));
        }
        else if (IsAuthority || HasExtension(X509SubjectKeyIdentifierExtension.ExtensionOid))
        {
            throw new InvalidOperationException("The subject key identifier is left out, but the certificate needs it or sets it.");
        }

        if (issuer is not null)
            AddDefault(X509AuthorityKeyIdentifierExtension.ExtensionOid, () => CertificateExtensionRules.CreateAuthorityKeyIdentifier(issuer));
        if (issuer is null && Profile is (CertificateProfile.OpcUaApplication or CertificateProfile.OpcUaAuthority))
            AddDefault(X509AuthorityKeyIdentifierExtension.ExtensionOid, CreateOwnKeyIdentifier);
        if (Names.Count > 0) AddOption(new X509SubjectAlternativeNameExtension(Names, critical: _subject.RelativeNames.Count == 0));
        AddOption(NameConstraints);
        if (DistributionPoints.Count > 0) AddOption(new X509CrlDistributionPointsExtension(DistributionPoints));
        if (AuthorityInformation.Count > 0) AddOption(new X509AuthorityInformationAccessExtension(AuthorityInformation));
        if (!HasRevocationInformation) AddOption(new X509NoRevocationAvailableExtension());
        result.AddRange(_extensions);
        return result;

        void AddOption(X509Extension? extension)
        {
            if (extension is not null) result.Add(extension);
        }

        void AddDefault(string oid, Func<X509Extension> create)
        {
            if (!HasExtension(oid)) result.Add(create());
        }

        bool HasExtension(string oid) => _extensions.Any(e => e.OidValue == oid);

        X509Extension CreateOwnKeyIdentifier() => X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier(
            CertificateExtensionRules.Find<X509SubjectKeyIdentifierExtension>([.. result, .. _extensions]) ?? new X509SubjectKeyIdentifierExtension(key));
    }

    private X509KeyUsageFlags GetDefaultKeyUsage(CertificatePublicKey key, bool isSelfSigned) => Profile switch {
        CertificateProfile.OpcUaApplication => KeyUsageRules.GetOpcUaApplicationDefault(key.Algorithm, isSelfSigned),
        CertificateProfile.Email => KeyUsageRules.GetEmailDefault(key.Algorithm),
        _ => KeyUsageRules.GetDefault(key.Algorithm, IsAuthority)
    };

    private static byte[] CreateSerialNumber()
    {
        byte[] result = new byte[SerialNumberLength];
        do
        {
            RandomNumberGenerator.Fill(result);
            result[0] &= 0x7F;
        }
        while (result[0] == 0);

        return result;
    }
}

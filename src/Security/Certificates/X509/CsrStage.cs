// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The options of a request.
/// </summary>
internal sealed class CsrStage(X509Name subject) : ICsrStage
{
    private const int Version1 = 0;

    private static readonly Asn1Tag _attributesTag = X509DerEncoding.ContextTag(0, isConstructed: true);

    private readonly List<X509GeneralName> _names = [];
    private readonly List<X509Extension> _extensions = [];
    private X509KeyUsageExtension? _keyUsage;
    private X509EnhancedKeyUsageExtension? _extendedKeyUsage;
    private CertificateSignatureAlgorithm? _algorithm;

    /// <inheritdoc/>
    public ICsrStage WithDnsName(string name) => WithName(X509GeneralName.FromDnsName(name));

    /// <inheritdoc/>
    public ICsrStage WithIPAddress(IPAddress address) => WithName(X509GeneralName.FromIPAddress(address));

    /// <inheritdoc/>
    public ICsrStage WithUri(string uri) => WithName(X509GeneralName.FromUri(uri));

    /// <inheritdoc/>
    public ICsrStage WithEmail(string address) => WithName(X509GeneralName.FromEmail(address));

    /// <inheritdoc/>
    public ICsrStage WithKeyUsage(X509KeyUsageFlags usage)
    {
        _keyUsage = new X509KeyUsageExtension(usage);
        return this;
    }

    /// <inheritdoc/>
    public ICsrStage WithExtendedKeyUsage(params string[] oids)
    {
        _extendedKeyUsage = new X509EnhancedKeyUsageExtension(oids);
        return this;
    }

    /// <inheritdoc/>
    public ICsrStage WithExtension(X509Extension extension)
    {
        extension = CertificateExtensionRules.DecodeArgument(extension);
        CertificateExtensionRules.CheckArgument(extension);
        _extensions.Add(extension);
        return this;
    }

    /// <inheritdoc/>
    public ICsrStage SignedWith(CertificateSignatureAlgorithm algorithm)
    {
        _algorithm = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
        return this;
    }

    /// <inheritdoc/>
    public X509CertificateSigningRequest Sign(CertificateKey key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));

        SignedData.CheckSynchronous(key, nameof(SignAsync));
        CertificateSignatureAlgorithm algorithm = SignedData.GetAlgorithm(key, _algorithm);
        return CsrParser.ParseDer(SignedData.Sign(Encode(key.PublicKey), key, algorithm));
    }

    /// <inheritdoc/>
    public async Task<X509CertificateSigningRequest> SignAsync(CertificateKey key, CancellationToken cancellationToken = default)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));

        CertificateSignatureAlgorithm algorithm = SignedData.GetAlgorithm(key, _algorithm);
        return CsrParser.ParseDer(await SignedData.SignAsync(Encode(key.PublicKey), key, algorithm, cancellationToken).ConfigureAwait(false));
    }

    private CsrStage WithName(X509GeneralName name)
    {
        _names.Add(name);
        return this;
    }

    private byte[] Encode(CertificatePublicKey key)
    {
        List<X509Extension> extensions = CreateExtensions();
        CertificateExtensionRules.CheckUnique(extensions);
        if (CertificateExtensionRules.Find<X509KeyUsageExtension>(extensions) is { } usage)
        {
            CertificateExtensionRules.Require(
                KeyUsageRules.Fits(key.Algorithm, usage.KeyUsages, canSignCertificates: true),
                $"The key usage {usage.KeyUsages} does not fit the {key.Algorithm} key.");
        }

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            writer.WriteInteger(Version1);
            subject.WriteTo(writer);
            writer.WriteEncodedValue(key.SubjectPublicKeyInfo.Span);
            using (writer.PushSequence(_attributesTag))
            {
                if (extensions.Count > 0) WriteExtensions(writer, extensions);
            }
        }

        return writer.Encode();
    }

    private List<X509Extension> CreateExtensions()
    {
        var result = new List<X509Extension>();
        if (_keyUsage is not null) result.Add(_keyUsage);
        if (_extendedKeyUsage is not null) result.Add(_extendedKeyUsage);
        if (_names.Count > 0) result.Add(new X509SubjectAlternativeNameExtension(_names, critical: subject.RelativeNames.Count == 0));
        result.AddRange(_extensions);
        return result;
    }

    private static void WriteExtensions(AsnWriter writer, List<X509Extension> extensions)
    {
        using (writer.PushSequence())
        {
            writer.WriteOid(CsrParser.OidExtensionRequest);
            using (writer.PushSetOf())
            {
                writer.WriteList(extensions, nameof(extensions), static (w, extension) => extension.WriteTo(w));
            }
        }
    }
}

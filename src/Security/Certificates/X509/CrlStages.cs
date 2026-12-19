// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The first stage of the CRL builder.
/// </summary>
internal sealed class CrlValidityStage(X509CrlNumberExtension number) : ICrlValidityStage
{
    // A single second would end when it starts, as the end is inclusive.
    private static readonly TimeSpan _minDuration = TimeSpan.FromSeconds(2);

    public ICrlStage ValidFor(int days)
    {
        if (days <= 0) throw new ArgumentOutOfRangeException(nameof(days));
        return new CrlStage(number, CertificateValidity.FromNow(start => start.AddDays(days), TimeSpan.Zero));
    }

    public ICrlStage ValidFor(TimeSpan duration)
    {
        if (duration < _minDuration) throw new ArgumentOutOfRangeException(nameof(duration));
        return new CrlStage(number, CertificateValidity.FromNow(start => start + duration, TimeSpan.Zero));
    }

    public ICrlStage ValidBetween(DateTimeOffset thisUpdate, DateTimeOffset nextUpdate)
    {
        var validity = CertificateValidity.Between(thisUpdate, nextUpdate, nameof(thisUpdate), nameof(nextUpdate));
        (DateTimeOffset start, DateTimeOffset end) = validity.Get();
        if (end <= start) throw new ArgumentException("The next update is not after this one.", nameof(nextUpdate));

        return new CrlStage(number, validity);
    }
}

/// <summary>
/// The options of a CRL that is being built. It checks and encodes them.
/// </summary>
internal sealed class CrlStage(X509CrlNumberExtension number, CertificateValidity validity) : ICrlStage
{
    private const int Version2 = 1;

    private static readonly Asn1Tag _extensionsTag = X509DerEncoding.ContextTag(0, isConstructed: true);

    private readonly List<X509CrlEntry> _entries = [];
    private readonly List<X509Extension> _extensions = [];
    private CertificateSignatureAlgorithm? _algorithm;

    public ICrlStage Revoke(X509Certificate certificate, DateTimeOffset revokedAt, X509RevocationReason reason = X509RevocationReason.Unspecified) =>
        Revoke(new X509CrlEntry(certificate, revokedAt, CreateExtensions(reason)));

    public ICrlStage Revoke(ReadOnlySpan<byte> serialNumber, DateTimeOffset revokedAt, X509RevocationReason reason = X509RevocationReason.Unspecified) =>
        Revoke(new X509CrlEntry(serialNumber, revokedAt, CreateExtensions(reason)));

    public ICrlStage Revoke(X509CrlEntry entry)
    {
        _entries.Add(entry ?? throw new ArgumentNullException(nameof(entry)));
        return this;
    }

    public ICrlStage WithEntriesFrom(X509Crl previous, Func<X509CrlEntry, bool>? filter = null)
    {
        if (previous is null) throw new ArgumentNullException(nameof(previous));

        _entries.AddRange(filter is null ? previous.RevokedCertificates : previous.RevokedCertificates.Where(filter));
        return this;
    }

    public ICrlStage AsDeltaOf(BigInteger baseCrlNumber) => WithExtension(new X509DeltaCrlIndicatorExtension(baseCrlNumber));

    public ICrlStage WithIssuingDistributionPoint(X509IssuingDistributionPointExtension extension) => WithExtension(extension);

    public ICrlStage WithExtension(X509Extension extension)
    {
        extension = CertificateExtensionRules.DecodeArgument(extension);
        CrlExtensionRules.CheckArgument(extension);
        _extensions.Add(extension);
        return this;
    }

    public ICrlStage SignedWith(CertificateSignatureAlgorithm algorithm)
    {
        _algorithm = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
        return this;
    }

    public X509Crl IssueFrom(CertificateWithKey issuer)
    {
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));

        SignedData.CheckSynchronous(issuer.Key, nameof(IssueFromAsync));
        CertificateSignatureAlgorithm algorithm = SignedData.GetAlgorithm(issuer.Key, _algorithm);
        return X509CrlParser.Parse(SignedData.Sign(Encode(issuer.Certificate, algorithm), issuer.Key, algorithm));
    }

    public async Task<X509Crl> IssueFromAsync(CertificateWithKey issuer, CancellationToken cancellationToken = default)
    {
        if (issuer is null) throw new ArgumentNullException(nameof(issuer));

        CertificateSignatureAlgorithm algorithm = SignedData.GetAlgorithm(issuer.Key, _algorithm);
        byte[] content = Encode(issuer.Certificate, algorithm);
        return X509CrlParser.Parse(await SignedData.SignAsync(content, issuer.Key, algorithm, cancellationToken).ConfigureAwait(false));
    }

    private static X509Extension[] CreateExtensions(X509RevocationReason reason) =>
        reason == X509RevocationReason.Unspecified ? [] : [new X509CrlReasonExtension(reason)];

    private static void Require(bool condition, string message) => CertificateExtensionRules.Require(condition, message);

    private static bool IsSameIssuer(IReadOnlyList<X509GeneralName> x, IReadOnlyList<X509GeneralName> y) =>
        ReferenceEquals(x, y) || x.Any(y.Contains);

    private byte[] Encode(X509Certificate issuer, CertificateSignatureAlgorithm algorithm)
    {
        CertificateExtensionRules.CheckIssuerUsage(issuer, X509KeyUsageFlags.CrlSign);
        List<X509Extension> extensions = CreateExtensions(issuer);
        CertificateExtensionRules.CheckUnique(extensions);
        X509DeltaCrlIndicatorExtension? delta = CertificateExtensionRules.Find<X509DeltaCrlIndicatorExtension>(extensions);
        Require(delta is null || delta.BaseCrlNumber < number.Number, "The number of the base CRL must be lower than the one of the delta CRL.");
        Require(
            delta is null || CertificateExtensionRules.Find<X509FreshestCrlExtension>(extensions) is null,
            "A delta CRL must not have the address of another delta CRL.");

        bool isIndirect = CertificateExtensionRules.Find<X509IssuingDistributionPointExtension>(extensions) is { IsIndirect: true };
        IReadOnlyList<X509GeneralName> crlIssuer = [X509GeneralName.FromDirectoryName(issuer.Subject)];
        CheckEntries(crlIssuer, isIndirect, isDelta: delta is not null);
        (DateTimeOffset thisUpdate, DateTimeOffset nextUpdate) = validity.Get();

        using var pooled = PooledAsnWriter.Get();
        AsnWriter writer = pooled.Writer;
        using (writer.PushSequence())
        {
            writer.WriteInteger(Version2);
            writer.WriteEncodedValue(algorithm.EncodedAlgorithmIdentifier.Span);
            issuer.Subject.WriteTo(writer);
            writer.WriteTime(thisUpdate);
            writer.WriteTime(nextUpdate);
            if (_entries.Count > 0) WriteEntries(writer, crlIssuer);
            using (writer.PushSequence(_extensionsTag))
            {
                writer.WriteList(extensions, nameof(extensions), static (w, extension) => extension.WriteTo(w));
            }
        }

        return writer.Encode();
    }

    private List<X509Extension> CreateExtensions(X509Certificate issuer)
    {
        var result = new List<X509Extension>();
        if (CertificateExtensionRules.Find<X509AuthorityKeyIdentifierExtension>(_extensions) is null)
            result.Add(CertificateExtensionRules.CreateAuthorityKeyIdentifier(issuer));
        result.Add(number);
        result.AddRange(_extensions);
        return result;
    }

    private void CheckEntries(IReadOnlyList<X509GeneralName> crlIssuer, bool isIndirect, bool isDelta)
    {
        var index = new CrlEntryIndex(_entries);
        for (int i = 0; i < _entries.Count; i++)
        {
            X509CrlEntry entry = _entries[i];
            Require(
                isIndirect || IsSameIssuer(GetIssuer(entry), crlIssuer),
                "A revoked certificate has another issuer, which needs an issuing distribution point for an indirect CRL.");
            Require(isDelta || entry.Reason != X509RevocationReason.RemoveFromCrl, "Only a delta CRL can remove a certificate.");
            Require(!index.IsRepeated(i, (x, y) => IsSameIssuer(GetIssuer(x), GetIssuer(y))), "A certificate is revoked twice.");
        }

        IReadOnlyList<X509GeneralName> GetIssuer(X509CrlEntry entry) => entry.CertificateIssuer.Count > 0 ? entry.CertificateIssuer : crlIssuer;
    }

    private void WriteEntries(AsnWriter writer, IReadOnlyList<X509GeneralName> crlIssuer)
    {
        IReadOnlyList<X509GeneralName> current = crlIssuer;
        using (writer.PushSequence())
        {
            foreach (X509CrlEntry entry in _entries)
            {
                IReadOnlyList<X509GeneralName> names = entry.CertificateIssuer.Count > 0 ? entry.CertificateIssuer : crlIssuer;
                bool isChanged = !IsSameIssuer(names, current);
                if (isChanged) current = names;
                entry.WriteTo(writer, isChanged ? names : null);
            }
        }
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// What a CRL says about a certificate.
/// </summary>
internal readonly struct CrlLookup
{
    public CrlLookup(X509CrlEntry? entry, CrlReasons reasons, bool isRemoved = false)
    {
        IsCovered = true;
        Entry = entry;
        Reasons = reasons;
        IsRemoved = isRemoved;
    }

    /// <summary>Gets a value indicating whether the CRL is about the certificate.</summary>
    public bool IsCovered { get; }

    /// <summary>Gets the entry that revokes the certificate, or <c>null</c>.</summary>
    public X509CrlEntry? Entry { get; }

    /// <summary>Gets the reasons for which the certificate is known not to be revoked if there is no entry.</summary>
    public CrlReasons Reasons { get; }

    /// <summary>Gets a value indicating whether a delta CRL has removed the certificate.</summary>
    public bool IsRemoved { get; }

    /// <summary>
    /// Gets the status, if there is no other CRL.
    /// </summary>
    public CertificateRevocationStatus ToStatus()
    {
        if (Entry is not null) return new(CertificateRevocationState.Revoked, Entry);
        return Reasons == CrlCoverage.AllReasons ? new(CertificateRevocationState.NotRevoked) : default;
    }
}

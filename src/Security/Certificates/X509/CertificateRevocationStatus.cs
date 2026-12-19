// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The result of looking up a certificate in a CRL.
/// </summary>
public readonly struct CertificateRevocationStatus : IEquatable<CertificateRevocationStatus>
{
    internal CertificateRevocationStatus(CertificateRevocationState state, X509CrlEntry? entry = null)
    {
        State = state;
        Entry = entry;
    }

    /// <summary>
    /// Gets what the CRL says about the certificate.
    /// </summary>
    public CertificateRevocationState State { get; }

    /// <summary>
    /// Gets the entry of the certificate, or <c>null</c> if it is not revoked or not covered.
    /// </summary>
    public X509CrlEntry? Entry { get; }

    /// <summary>
    /// Compares two results.
    /// </summary>
    /// <param name="left">The first result.</param>
    /// <param name="right">The second result.</param>
    /// <returns><c>true</c> if they are equal.</returns>
    public static bool operator ==(CertificateRevocationStatus left, CertificateRevocationStatus right) => left.Equals(right);

    /// <summary>
    /// Compares two results.
    /// </summary>
    /// <param name="left">The first result.</param>
    /// <param name="right">The second result.</param>
    /// <returns><c>true</c> if they are not equal.</returns>
    public static bool operator !=(CertificateRevocationStatus left, CertificateRevocationStatus right) => !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(CertificateRevocationStatus other) => State == other.State && ReferenceEquals(Entry, other.Entry);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is CertificateRevocationStatus other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(State, Entry);

    /// <inheritdoc/>
    public override string ToString() => Entry is null ? State.ToString() : $"{State}: {Entry.Reason}";
}

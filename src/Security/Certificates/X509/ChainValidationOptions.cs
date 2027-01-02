// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;

/// <summary>
/// The options of <see cref="X509ChainValidator.Validate"/>.
/// </summary>
/// <remarks>
/// They are created for a purpose, so that it is not forgotten. The certificate stores of the system are never used.
/// </remarks>
public sealed class ChainValidationOptions
{
    private const int DefaultMaxPathLength = 10;

    private ChainValidationOptions(string? purpose, string? hostname = null)
    {
        Purpose = purpose;
        Hostname = hostname;
    }

    /// <summary>
    /// Gets the dotted-decimal OID of the extended key usage, or <c>null</c> if the purpose is not checked.
    /// </summary>
    public string? Purpose { get; }

    /// <summary>
    /// Gets the DNS name or IP address of the server, or <c>null</c> if it is not checked.
    /// </summary>
    public string? Hostname { get; }

    /// <summary>
    /// Gets or sets the certificates that are trusted. They do not have to be self-signed.
    /// </summary>
    /// <remarks>Their dates and constraints are checked too.</remarks>
    /// <exception cref="ArgumentNullException">The value is <c>null</c>.</exception>
    public IReadOnlyList<X509Certificate> TrustAnchors
    {
        get;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];

    /// <summary>
    /// Gets or sets other certificates that may be needed for the path, in any order. They are not trusted.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <c>null</c>.</exception>
    public IReadOnlyList<X509Certificate> Intermediates
    {
        get;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];

    /// <summary>
    /// Gets or sets the time at which the certificate is used, or <c>null</c> for now.
    /// </summary>
    public DateTimeOffset? Time { get; set; }

    /// <summary>
    /// Gets or sets how much the clocks of the CAs and the verifier may differ. The default is zero.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan ClockTolerance
    {
        get;
        set => field = value >= TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>
    /// Gets or sets whether the revocation status must be known. The default is <see cref="RevocationRequirement.Required"/>.
    /// </summary>
    /// <remarks>Nothing is downloaded, so this needs <see cref="Crls"/> or <see cref="OcspResponses"/>.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public RevocationRequirement Revocation
    {
        get;
        set => field = value is RevocationRequirement.Required or RevocationRequirement.WhenKnown or RevocationRequirement.None
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the CRLs, in any order. Delta CRLs are used together with the complete ones.
    /// </summary>
    /// <remarks>A CRL is ignored if it is not valid, or if its issuer has no valid path to the same trust anchor.</remarks>
    /// <exception cref="ArgumentNullException">The value is <c>null</c>.</exception>
    public IReadOnlyList<X509Crl> Crls
    {
        get;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];

    /// <summary>
    /// Gets or sets the OCSP responses, such as the one that a TLS server has sent.
    /// </summary>
    /// <remarks>A response is ignored if it is not valid. A nonce is not checked, use <see cref="OcspResponse.Verify"/> for it.</remarks>
    /// <exception cref="ArgumentNullException">The value is <c>null</c>.</exception>
    public IReadOnlyList<OcspResponse> OcspResponses
    {
        get;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];

    /// <summary>
    /// Gets or sets the certificates of OCSP responders that are trusted although the CA has not authorized them.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <c>null</c>.</exception>
    public IReadOnlyList<X509Certificate> TrustedResponders
    {
        get;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];

    /// <summary>
    /// Gets or sets the highest lifetime with which an end entity needs no revocation status, or <c>null</c> if all need it.
    /// </summary>
    /// <remarks>The lifetime is the whole time from the start to the end. If the certificate is known to be revoked, it is still rejected.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan? MaxLifetimeWithoutRevocation
    {
        get;
        set => field = value is null || value >= TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>
    /// Gets or sets whether signatures with SHA-1 or SHA-224 and RSA keys from 1024 to 2047 bits are accepted, for older devices.
    /// </summary>
    public bool AllowLegacyAlgorithms { get; set; }

    /// <summary>
    /// Gets or sets the dotted-decimal OIDs of certificate policies, of which one must be valid for the whole path, or <c>null</c>
    /// if the caller requires none.
    /// </summary>
    /// <remarks>
    /// With <see cref="X509PolicyInformation.OidAnyPolicy"/>, the path needs a policy, but it does not matter which one. A CA can
    /// require a policy too.
    /// </remarks>
    /// <exception cref="ArgumentException">The value is empty, or an element is <c>null</c> or not an object identifier.</exception>
    public IReadOnlyList<string>? AcceptedPolicies
    {
        get;
        set => field = value is null ? null : GetPolicies(value);
    }

    /// <summary>
    /// Gets or sets whether the policies of one CA cannot be mapped to those of another one.
    /// </summary>
    public bool InhibitPolicyMapping { get; set; }

    /// <summary>
    /// Gets or sets whether <see cref="X509PolicyInformation.OidAnyPolicy"/> in a certificate does not stand for any policy.
    /// </summary>
    public bool InhibitAnyPolicy { get; set; }

    /// <summary>
    /// Gets or sets the highest number of certificates in a path, with the trust anchor. The default is 10. A longer path is
    /// not found.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than one.</exception>
    public int MaxPathLength
    {
        get;
        set => field = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = DefaultMaxPathLength;

    /// <summary>
    /// Creates options to validate the certificate of a TLS server.
    /// </summary>
    /// <param name="hostname">The DNS name or IP address that the client connects to.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="hostname"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="hostname"/> is neither a DNS name nor an IP address.</exception>
    public static ChainValidationOptions ForTlsServer(string hostname)
    {
        HostName.CheckArgument(hostname);
        return new ChainValidationOptions(X509EnhancedKeyUsageExtension.OidServerAuthentication, hostname);
    }

    /// <summary>
    /// Creates options to validate the certificate of a TLS client.
    /// </summary>
    /// <returns>The options.</returns>
    public static ChainValidationOptions ForTlsClient() => new(X509EnhancedKeyUsageExtension.OidClientAuthentication);

    /// <summary>
    /// Creates options to validate a certificate for an extended key usage.
    /// </summary>
    /// <param name="oid">The dotted-decimal OID, such as <see cref="X509EnhancedKeyUsageExtension.OidCodeSigning"/>.</param>
    /// <returns>The options.</returns>
    /// <remarks>No host name is checked. For a TLS server, use <see cref="ForTlsServer"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="oid"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="oid"/> is not an object identifier, or it stands for any purpose.</exception>
    public static ChainValidationOptions ForPurpose(string oid)
    {
        if (oid is null) throw new ArgumentNullException(nameof(oid));

        string purpose = ObjectIdentifier.FromString(oid).ToString();
        if (purpose == X509EnhancedKeyUsageExtension.OidAnyExtendedKeyUsage)
            throw new ArgumentException($"Use {nameof(WithoutPurpose)} to accept any purpose.", nameof(oid));

        return new ChainValidationOptions(purpose);
    }

    /// <summary>
    /// Creates options that do not check what the certificate is for. The caller has to check it.
    /// </summary>
    /// <returns>The options.</returns>
    public static ChainValidationOptions WithoutPurpose() => new(purpose: null);

    private static IReadOnlyList<string> GetPolicies(IReadOnlyList<string> oids)
    {
        if (oids.Count == 0) throw new ArgumentException("There must be at least one policy.", nameof(oids));

        var policies = new string[oids.Count];
        for (int i = 0; i < policies.Length; i++)
        {
            if (oids[i] is null) throw new ArgumentException("A policy is null.", nameof(oids));
            policies[i] = ObjectIdentifier.FromString(oids[i]).ToString();
        }

        return Array.AsReadOnly(policies);
    }
}

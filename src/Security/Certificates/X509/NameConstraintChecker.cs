// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;

/// <summary>
/// Checks names against the name constraints of the CAs above a certificate (RFC 5280 §4.2.1.10).
/// </summary>
/// <remarks>
/// A name must meet the constraints of every CA. If it cannot be told whether a name matches a constraint, the name is rejected.
/// </remarks>
internal sealed class NameConstraintChecker
{
    private const string OidSmtpUtf8Mailbox = "1.3.6.1.5.5.7.8.9";

    private readonly List<X509NameConstraintsExtension> _constraints = [];
    private readonly ValidationLimits _limits;

    /// <summary>
    /// Creates a checker without constraints.
    /// </summary>
    /// <param name="limits">The limits of the validation.</param>
    public NameConstraintChecker(ValidationLimits limits) => _limits = limits;

    /// <summary>
    /// Adds the constraints of a CA.
    /// </summary>
    /// <param name="constraints">The constraints.</param>
    public void Add(X509NameConstraintsExtension constraints) => _constraints.Add(constraints);

    /// <summary>
    /// Checks the names of a certificate.
    /// </summary>
    /// <param name="subject">The subject.</param>
    /// <param name="alternativeNames">The subject alternative names, or <c>null</c> if the certificate does not have the extension.</param>
    /// <returns>Whether the constraints allow all names.</returns>
    public NameConstraintResult Check(X509Name subject, IReadOnlyList<X509GeneralName>? alternativeNames)
    {
        if (_constraints.Count == 0) return NameConstraintResult.Allowed;

        if (subject.RelativeNames.Count > 0)
        {
            NameConstraintResult result = Check(X509GeneralNameType.DirectoryName, constraint => subject.StartsWith(constraint.DirectoryName!));
            if (result != NameConstraintResult.Allowed) return result;
        }

        if (alternativeNames is null) return CheckEmailOfSubject(subject);

        foreach (X509GeneralName name in alternativeNames)
        {
            NameConstraintResult result = Check(name);
            if (result != NameConstraintResult.Allowed) return result;
        }

        return NameConstraintResult.Allowed;
    }

    // Older certificates have the e-mail address in the subject.
    private NameConstraintResult CheckEmailOfSubject(X509Name subject)
    {
        foreach (IReadOnlyList<X509NameAttribute> attributes in subject.RelativeNames)
        {
            foreach (X509NameAttribute attribute in attributes)
            {
                if (attribute.Oid != X509Name.OidE) continue;

                string address = attribute.Value ?? "";
                NameConstraintResult result = Check(X509GeneralNameType.Email, constraint => IsEmailMatch(address, constraint.Text!));
                if (result != NameConstraintResult.Allowed) return result;
            }
        }

        return NameConstraintResult.Allowed;
    }

    private NameConstraintResult Check(X509GeneralName name)
    {
        switch (name.Type)
        {
            case X509GeneralNameType.DirectoryName:
                return Check(name.Type, constraint => name.DirectoryName!.StartsWith(constraint.DirectoryName!));

            case X509GeneralNameType.Email:
                return Check(name.Type, constraint => IsEmailMatch(name.Text!, constraint.Text!));

            case X509GeneralNameType.Uri:
                string? host = GetHost(name.Text!);
                return Check(name.Type, constraint => IsHostMatch(host, constraint.Text!));

            case X509GeneralNameType.IPAddress:
                byte[] address = name.IPAddress!.GetAddressBytes();
                return Check(name.Type, constraint => IsInNetwork(address, constraint));

            case X509GeneralNameType.DnsName:
                return Check(
                    name.Type,
                    constraint => IsDnsMatch(name.Text!, constraint.Text!, matchAny: false),
                    constraint => IsDnsMatch(name.Text!, constraint.Text!, matchAny: true));

            case X509GeneralNameType.OtherName when name.Oid == OidSmtpUtf8Mailbox:
                NameConstraintResult result = Check(name.Type, static _ => null);
                return result == NameConstraintResult.Allowed ? Check(X509GeneralNameType.Email, static _ => null) : result;

            default:
                return Check(name.Type, static _ => null);
        }
    }

    // The delegates return null if it cannot be told whether the name matches.
    private NameConstraintResult Check(
        X509GeneralNameType type,
        Func<X509NameConstraint, bool?> isPermitted,
        Func<X509NameConstraint, bool?>? isExcluded = null)
    {
        isExcluded ??= isPermitted;
        foreach (X509NameConstraintsExtension constraints in _constraints)
        {
            foreach (X509NameConstraint constraint in constraints.Excluded)
            {
                if (!_limits.TryUseComparison()) return NameConstraintResult.LimitExceeded;
                if (constraint.Type == type && isExcluded(constraint) != false) return NameConstraintResult.Forbidden;
            }

            bool hasPermitted = false;
            bool isMatch = false;
            foreach (X509NameConstraint constraint in constraints.Permitted)
            {
                if (!_limits.TryUseComparison()) return NameConstraintResult.LimitExceeded;
                if (constraint.Type != type) continue;

                hasPermitted = true;
                isMatch = isPermitted(constraint) == true;
                if (isMatch) break;
            }

            if (hasPermitted && !isMatch) return NameConstraintResult.Forbidden;
        }

        return NameConstraintResult.Allowed;
    }

    // A wildcard stands for many names: either all of them have to match, or any of them.
    private static bool? IsDnsMatch(string name, string constraint, bool matchAny)
    {
        bool hasWildcard = HostName.TryRemoveWildcard(name.AsSpan(), out ReadOnlySpan<char> dnsName);
        bool isDomainOnly = TryRemoveDot(constraint, out ReadOnlySpan<char> domain);
        if (!HostName.IsDnsName(dnsName)) return null;
        if (constraint.Length == 0) return true;
        if (!HostName.IsDnsName(domain)) return null;

        if (HostName.IsBelow(dnsName, domain)) return true;
        if (HostName.AreEqual(dnsName, domain)) return hasWildcard || !isDomainOnly;

        return matchAny && hasWildcard && !isDomainOnly && HostName.AreEqual(domain.Slice(domain.IndexOf('.') + 1), dnsName);
    }

    private static bool? IsEmailMatch(string address, string constraint)
    {
        int separator = address.LastIndexOf('@');
        if (separator <= 0) return null;

        string host = address.Substring(separator + 1);
        int constraintSeparator = constraint.LastIndexOf('@');
        if (constraintSeparator < 0) return IsHostMatch(host, constraint);

        // A quoted mailbox can be written in more than one way.
        bool isQuoted = address.IndexOf('"') >= 0 || constraint.IndexOf('"') >= 0;
        string constraintHost = constraint.Substring(constraintSeparator + 1);
        if (constraintSeparator == 0 || !HostName.IsDnsName(constraintHost.AsSpan())) return null;

        bool? isSameHost = IsHostMatch(host, constraintHost);
        if (isSameHost != true) return isSameHost;

        return isQuoted
            ? null
            : address.AsSpan(0, separator).SequenceEqual(constraint.AsSpan(0, constraintSeparator));
    }

    private static bool? IsHostMatch(string? host, string constraint)
    {
        if (host is null || !HostName.IsDnsName(host.AsSpan())) return null;
        if (constraint.Length == 0) return true;

        bool isDomain = TryRemoveDot(constraint, out ReadOnlySpan<char> expected);
        if (!HostName.IsDnsName(expected)) return null;

        return isDomain ? HostName.IsBelow(host.AsSpan(), expected) : HostName.AreEqual(host.AsSpan(), expected);
    }

    private static bool? IsInNetwork(byte[] address, X509NameConstraint constraint)
    {
        byte[] network = constraint.NetworkAddress!.GetAddressBytes();
        byte[] mask = constraint.NetworkMask!.GetAddressBytes();
        if (address.Length != network.Length) return false;

        for (int i = 0; i < address.Length; i++)
        {
            if (((address[i] ^ network[i]) & mask[i]) != 0) return false;
        }

        return true;
    }

    private static bool TryRemoveDot(string constraint, out ReadOnlySpan<char> domain)
    {
        bool hasDot = constraint.Length > 0 && constraint[0] == '.';
        domain = constraint.AsSpan(hasDot ? 1 : 0);
        return hasDot;
    }

    // Not with the Uri class, which changes hosts and accepts strings that are no valid URI.
    private static string? GetHost(string uri)
    {
        int start = uri.IndexOf(':') + 1;
        if (start == 0 || string.CompareOrdinal(uri, start, "//", 0, 2) != 0) return null;

        start += 2;
        int end = uri.IndexOfAny(['/', '?', '#'], start);
        string authority = end < 0 ? uri.Substring(start) : uri.Substring(start, end - start);
        string host = authority.Substring(authority.LastIndexOf('@') + 1);
        int port = host.IndexOf(':');
        if (port >= 0) host = host.Substring(0, port);
        return host.EndsWith(".", StringComparison.Ordinal) ? host.Substring(0, host.Length - 1) : host;
    }
}

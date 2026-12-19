// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Searches a valid path from a certificate to a trust anchor.
/// </summary>
internal sealed class PathSearch
{
    private readonly ChainValidationOptions _options;
    private readonly CertificatePool _certificates;
    private readonly PathValidator _validator;
    private readonly RevocationChecker _revocation;
    private readonly ValidationLimits _limits;
    private readonly PathCertificate? _anchor;
    private readonly List<PathCertificate> _path = [];

    private Candidate? _best;
    private PathCertificate[] _longestIncompletePath = [];

    /// <summary>
    /// Prepares a search.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="certificates">The certificates of the options.</param>
    /// <param name="validator">Checks a path.</param>
    /// <param name="revocation">Checks whether the certificates of a path are revoked.</param>
    /// <param name="limits">The limits of the validation.</param>
    /// <param name="anchor">The only trust anchor to use for the issuer of a CRL, or <c>null</c> to validate a certificate for the
    /// caller.</param>
    public PathSearch(
        ChainValidationOptions options,
        CertificatePool certificates,
        PathValidator validator,
        RevocationChecker revocation,
        ValidationLimits limits,
        PathCertificate? anchor = null)
    {
        _options = options;
        _certificates = certificates;
        _validator = validator;
        _revocation = revocation;
        _limits = limits;
        _anchor = anchor;
    }

    /// <summary>
    /// Searches a path and describes the best one.
    /// </summary>
    /// <param name="certificate">The certificate at the start of the path.</param>
    public ChainValidationResult Run(X509Certificate certificate)
    {
        _path.Add(_certificates.Get(certificate));
        Search();

        Candidate best = _best ?? Check(_longestIncompletePath.Length > 0 ? _longestIncompletePath : [.. _path]);
        PathCertificate last = best.Path[^1];
        if (!last.IsAnchor) best.Status[^1] |= ChainValidationStatus.UntrustedRoot;
        if (_limits.IsExceeded) best.Status[0] |= ChainValidationStatus.LimitExceeded;

        ChainElement[] elements = [.. best.Path.Select((element, i) => new ChainElement(element.Certificate, best.Status[i], best.Revocation[i]))];
        return new ChainValidationResult(Array.AsReadOnly(elements), last.IsAnchor ? last.Certificate : null, best.Policies);
    }

    /// <summary>
    /// Returns whether there is a valid path.
    /// </summary>
    /// <param name="certificate">The certificate at the start of the path.</param>
    public bool HasValidPath(PathCertificate certificate)
    {
        if (certificate.IsAnchor) return ReferenceEquals(certificate, _anchor);

        _path.Add(certificate);
        Search();
        return _best is { IsValid: true } && !_limits.IsExceeded;
    }

    // Returns true to stop, because the path is valid or a limit is exceeded.
    private bool Search()
    {
        if (!_limits.TryUseStep()) return true;

        PathCertificate last = _path[^1];
        if (last.IsAnchor) return CheckPath();

        bool hasIssuer = false;
        if (_path.Count < _options.MaxPathLength)
        {
            foreach (PathCertificate issuer in _certificates.GetIssuers(last.Certificate))
            {
                if (_path.Contains(issuer) || (issuer.IsAnchor && _anchor is not null && issuer != _anchor)) continue;

                hasIssuer = true;
                _path.Add(issuer);
                if (Search()) return true;
                _path.RemoveAt(_path.Count - 1);
            }
        }

        if (!hasIssuer && _path.Count > _longestIncompletePath.Length) _longestIncompletePath = [.. _path];
        return false;
    }

    private bool CheckPath()
    {
        Candidate candidate = Check([.. _path]);
        if (_best is null || candidate.CountProblems() < _best.CountProblems()) _best = candidate;
        return _limits.IsExceeded || candidate.IsValid;
    }

    private Candidate Check(PathCertificate[] path)
    {
        ChainValidationStatus[] status = _validator.Validate(path, out IReadOnlyList<string> policies);
        return new Candidate(path, status, _revocation.CheckPath(path, status, isForCaller: _anchor is null), policies);
    }

    private sealed class Candidate(
        PathCertificate[] path, ChainValidationStatus[] status, RevocationInformation[] revocation, IReadOnlyList<string> policies)
    {
        public PathCertificate[] Path => path;

        public ChainValidationStatus[] Status => status;

        public RevocationInformation[] Revocation => revocation;

        public IReadOnlyList<string> Policies => policies;

        public bool IsValid => Array.TrueForAll(status, static s => s == ChainValidationStatus.Valid);

        // Below a wrong signature nothing is checked, so it is worse than any number of other problems.
        public int CountProblems()
        {
            int count = 0;
            foreach (ChainValidationStatus element in status)
            {
                if ((element & ChainValidationStatus.InvalidSignature) != 0) return int.MaxValue;
                for (int flags = (int)element; flags != 0; flags &= flags - 1) count++;
            }

            return count;
        }
    }
}

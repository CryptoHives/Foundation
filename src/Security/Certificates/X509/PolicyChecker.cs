// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;

/// <summary>
/// Finds the policies that are valid for a path, with the graph of RFC 9618 §5.
/// </summary>
/// <remarks>The anchor comes first, then the other certificates down to the leaf.</remarks>
internal sealed class PolicyChecker
{
    private const string AnyPolicy = X509PolicyInformation.OidAnyPolicy;

    private readonly ValidationLimits _limits;

    // The policies that the caller and the anchor accept, or null for any.
    private HashSet<string>? _accepted;

    // The number of certificates until a rule applies. Self-issued ones do not count.
    private int _untilPolicyRequired = int.MaxValue;
    private int _untilMappingInhibited = int.MaxValue;
    private int _untilAnyPolicyInhibited = int.MaxValue;

    // The nodes of the last certificate by the policies they expect in the next one, or null if no policy is valid.
    private Dictionary<string, List<Node>>? _expected = new() { [AnyPolicy] = [new Node(AnyPolicy, [])] };
    private bool _isViolated;

    /// <summary>
    /// Starts a path.
    /// </summary>
    /// <param name="options">The options with the policies that the caller requires, or <c>null</c> if it requires none.</param>
    /// <param name="limits">The limits of the validation.</param>
    public PolicyChecker(ChainValidationOptions? options, ValidationLimits limits)
    {
        _limits = limits;
        if (options is null) return;

        if (options.AcceptedPolicies is { } accepted)
        {
            _untilPolicyRequired = 0;
            Accept(accepted);
        }

        if (options.InhibitPolicyMapping) _untilMappingInhibited = 0;
        if (options.InhibitAnyPolicy) _untilAnyPolicyInhibited = 0;
    }

    /// <summary>
    /// Gets the valid policies after the leaf was checked.
    /// </summary>
    public IReadOnlyList<string> Policies { get; private set; } = [];

    /// <summary>
    /// Applies the policies of the trust anchor. Its constraints are in force at once, whatever their number is (RFC 5937 §3.2).
    /// </summary>
    /// <param name="anchor">The trust anchor.</param>
    public void AddAnchor(PathCertificate anchor)
    {
        if (anchor.Policies is { } policies)
        {
            var oids = new List<string>(policies.Policies.Count);
            foreach (X509PolicyInformation policy in policies.Policies)
            {
                if (!_limits.TryUseComparison()) return;
                oids.Add(policy.Oid);
            }

            Accept(oids);
        }

        if (anchor.PolicyConstraints?.RequireExplicitPolicy is not null) _untilPolicyRequired = 0;
        if (anchor.PolicyConstraints?.InhibitPolicyMapping is not null) _untilMappingInhibited = 0;
        if (anchor.InhibitAnyPolicy is not null) _untilAnyPolicyInhibited = 0;
    }

    /// <summary>
    /// Processes a CA certificate below the anchor.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="isSelfIssued">Whether the subject is also the issuer.</param>
    /// <returns>The problem. It is reported only once for a path.</returns>
    public ChainValidationStatus CheckAuthority(PathCertificate certificate, bool isSelfIssued)
    {
        Dictionary<string, Node>? nodes = CreateNodes(certificate, allowsAnyPolicy: _untilAnyPolicyInhibited > 0 || isSelfIssued);
        ChainValidationStatus status = CheckRequired(isValid: nodes is not null);
        _expected = nodes is null ? null : Map(nodes, certificate.PolicyMappings);

        if (!isSelfIssued)
        {
            Decrement(ref _untilPolicyRequired);
            Decrement(ref _untilMappingInhibited);
            Decrement(ref _untilAnyPolicyInhibited);
        }

        Lower(ref _untilPolicyRequired, certificate.PolicyConstraints?.RequireExplicitPolicy);
        Lower(ref _untilMappingInhibited, certificate.PolicyConstraints?.InhibitPolicyMapping);
        Lower(ref _untilAnyPolicyInhibited, certificate.InhibitAnyPolicy?.SkipCertificates);
        return status;
    }

    /// <summary>
    /// Processes the last certificate and sets <see cref="Policies"/>.
    /// </summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The problem. It is reported only once for a path.</returns>
    public ChainValidationStatus CheckLeaf(PathCertificate certificate)
    {
        Dictionary<string, Node>? nodes = CreateNodes(certificate, allowsAnyPolicy: _untilAnyPolicyInhibited > 0);
        ChainValidationStatus status = CheckRequired(isValid: nodes is not null);

        Decrement(ref _untilPolicyRequired);
        if (certificate.PolicyConstraints?.RequireExplicitPolicy == 0) _untilPolicyRequired = 0;
        if (nodes is not null) Policies = GetAccepted(GetAuthorityPolicies(nodes.Values));
        return status | CheckRequired(isValid: Policies.Count > 0);
    }

    // An intersection with the policies that are accepted already.
    private void Accept(IReadOnlyList<string> policies)
    {
        var accepted = new HashSet<string>(policies);
        if (accepted.Contains(AnyPolicy)) return;

        if (_accepted is not null) accepted.IntersectWith(_accepted);
        _accepted = accepted;
    }

    // RFC 9618 §5.3, steps d and e. Nodes without children stay, but are never reached from the leaf.
    private Dictionary<string, Node>? CreateNodes(PathCertificate certificate, bool allowsAnyPolicy)
    {
        if (_expected is null || certificate.Policies is null) return null;

        var nodes = new Dictionary<string, Node>();
        bool hasAnyPolicy = false;
        foreach (X509PolicyInformation policy in certificate.Policies.Policies)
        {
            if (!_limits.TryUseComparison()) return null;

            if (policy.Oid == AnyPolicy) hasAnyPolicy = true;
            else if (_expected.TryGetValue(policy.Oid, out List<Node>? parents) || _expected.TryGetValue(AnyPolicy, out parents))
                nodes.Add(policy.Oid, new Node(policy.Oid, parents));
        }

        if (hasAnyPolicy && allowsAnyPolicy)
        {
            foreach (KeyValuePair<string, List<Node>> expected in _expected)
            {
                if (!_limits.TryUseComparison()) return null;
                if (!nodes.ContainsKey(expected.Key)) nodes.Add(expected.Key, new Node(expected.Key, expected.Value));
            }
        }

        return nodes.Count > 0 ? nodes : null;
    }

    // RFC 9618 §5.4.
    private Dictionary<string, List<Node>>? Map(Dictionary<string, Node> nodes, X509PolicyMappingsExtension? extension)
    {
        var mappings = new Dictionary<string, HashSet<string>>();
        foreach (X509PolicyMapping mapping in extension?.Mappings ?? [])
        {
            if (!_limits.TryUseComparison()) return null;

            if (_untilMappingInhibited == 0)
            {
                nodes.Remove(mapping.IssuerPolicy);
                continue;
            }

            if (!nodes.ContainsKey(mapping.IssuerPolicy))
            {
                if (!nodes.TryGetValue(AnyPolicy, out Node? any)) continue;
                nodes.Add(mapping.IssuerPolicy, new Node(mapping.IssuerPolicy, any.Parents));
            }

            if (!mappings.TryGetValue(mapping.IssuerPolicy, out HashSet<string>? subjectPolicies))
                mappings.Add(mapping.IssuerPolicy, subjectPolicies = []);
            subjectPolicies.Add(mapping.SubjectPolicy);
        }

        var expected = new Dictionary<string, List<Node>>();
        foreach (Node node in nodes.Values)
        {
            if (!mappings.TryGetValue(node.Policy, out HashSet<string>? subjectPolicies))
            {
                Add(node.Policy, node);
                continue;
            }

            foreach (string policy in subjectPolicies) Add(policy, node);
        }

        return expected.Count > 0 ? expected : null;

        void Add(string policy, Node node)
        {
            if (!expected.TryGetValue(policy, out List<Node>? expecting)) expected.Add(policy, expecting = []);
            expecting.Add(node);
        }
    }

    // RFC 9618 §5.5, steps g.2 to g.4: the policies as the highest CA that names them calls them.
    private static HashSet<string> GetAuthorityPolicies(IEnumerable<Node> leaves)
    {
        var policies = new HashSet<string>();
        var seen = new HashSet<Node>();
        var remaining = new Stack<Node>(leaves);
        while (remaining.Count > 0)
        {
            Node node = remaining.Pop();
            if (!seen.Add(node)) continue;

            if (node.Policy == AnyPolicy || node.Parents[0].Policy == AnyPolicy)
            {
                policies.Add(node.Policy);
                continue;
            }

            foreach (Node parent in node.Parents) remaining.Push(parent);
        }

        return policies;
    }

    private IReadOnlyList<string> GetAccepted(HashSet<string> policies)
    {
        if (_accepted is not null)
        {
            if (policies.Contains(AnyPolicy)) policies = _accepted;
            else policies.IntersectWith(_accepted);
        }

        var result = new string[policies.Count];
        policies.CopyTo(result);
        return Array.AsReadOnly(result);
    }

    private ChainValidationStatus CheckRequired(bool isValid)
    {
        if (isValid || _isViolated || _untilPolicyRequired > 0 || _limits.IsExceeded) return ChainValidationStatus.Valid;

        _isViolated = true;
        return ChainValidationStatus.PolicyViolation;
    }

    private static void Decrement(ref int count)
    {
        if (count > 0) count--;
    }

    private static void Lower(ref int count, int? limit)
    {
        if (limit < count) count = limit.Value;
    }

    private sealed class Node(string policy, List<Node> parents)
    {
        public string Policy => policy;

        // Either one node with any policy, or only others.
        public List<Node> Parents => parents;
    }
}

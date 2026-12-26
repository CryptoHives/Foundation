// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using BC = Org.BouncyCastle;

/// <summary>
/// The policies of a path, see also <see cref="PkitsTests.PolicyValidation"/>.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class CertificatePolicyTests : IDisposable
{
    private const string Any = X509PolicyInformation.OidAnyPolicy;
    private const string Gold = "1.2.1";
    private const string Silver = "1.2.2";
    private const string Bronze = "1.2.3";

    private static readonly string[] _oids = [Any, Gold, Silver, Bronze];
    private static readonly X509Extension _ca = X509BasicConstraintsExtension.CreateForCertificateAuthority();

    private readonly List<TestKey> _keys = [];
    private readonly List<X509Certificate> _certificates = [];

    /// <inheritdoc/>
    public void Dispose() => _keys.ForEach(key => key.Dispose());

    /// <summary>Gets the policies of the root, the CA and the leaf, the accepted ones, and the valid ones or <c>null</c>.</summary>
    public static IEnumerable<TestCaseData> AnchorPolicies() => [
        new(new[] { Gold }, new[] { Gold, Silver }, null, new[] { Gold }),
        new(new[] { Gold }, new[] { Silver }, null, Array.Empty<string>()),
        new(new[] { Gold }, new[] { Silver }, new[] { Silver }, null),
        new(new[] { Gold }, new[] { Silver }, new[] { Any }, null),
        new(new[] { Gold }, new[] { Any }, new[] { Any }, new[] { Gold }),
        new(new[] { Gold, Silver }, new[] { Any }, new[] { Silver, Bronze }, new[] { Silver }),
        new(new[] { Any }, new[] { Gold, Silver }, new[] { Silver, Bronze }, new[] { Silver })
    ];

    [TestCaseSource(nameof(AnchorPolicies))]
    public void PoliciesOfAnchorAreAccepted(string[] root, string[] others, string[]? accepted, string[]? expected)
    {
        CertificateWithKey anchor = Add("CN=Root", null, _ca, Policies(root));
        Add("CN=leaf", Add("CN=CA", anchor, _ca, Policies(others)), Policies(others));

        ChainValidationResult result = Validate(options => options.AcceptedPolicies = accepted);

        Assert.That(result.Status, Is.EqualTo(expected is null ? ChainValidationStatus.PolicyViolation : ChainValidationStatus.Valid));
        Assert.That(result.Policies, Is.EquivalentTo(expected ?? []));
    }

    [Test]
    public void ConstraintsOfAnchorApplyAtOnce()
    {
        CertificateWithKey anchor = Add("CN=Root", null, _ca, new X509PolicyConstraintsExtension(null, 5), new X509InhibitAnyPolicyExtension(5));
        CertificateWithKey ca = Add("CN=CA", anchor, _ca, Policies(Any, Gold, Silver), Mappings((Gold, Bronze)));
        Add("CN=leaf", ca, Policies(Silver, Bronze, "1.2.4"));

        Assert.That(Validate(_ => { }).Policies, Is.EquivalentTo(new[] { Silver }));
    }

    [Test]
    public void PoliciesOfTrustedLeafAreChecked()
    {
        Add("CN=leaf", null, Policies(Gold));

        Assert.That(Validate(options => options.AcceptedPolicies = [Gold]).Policies, Is.EqualTo(new[] { Gold }));
        Assert.That(Validate(options => options.AcceptedPolicies = [Silver]).Status, Is.EqualTo(ChainValidationStatus.PolicyViolation));
    }

    [Test]
    public void InvalidPathHasNoPolicies()
    {
        CertificateWithKey root = Add("CN=Root", null, _ca);
        Add("CN=leaf", root, Policies(Gold), new X509Extension("1.2.3.4", [5, 0], critical: true));

        ChainValidationResult result = Validate(options => options.AcceptedPolicies = [Gold]);

        Assert.That(result.Status, Is.EqualTo(ChainValidationStatus.UnknownCriticalExtension));
        Assert.That(result.Policies, Is.Empty);
    }

    [Test]
    [CancelAfter(60_000)]
    public void MappingsDoNotGrowExponentially()
    {
        X509Extension policies = Policies(Gold, Silver);
        X509Extension mappings = Mappings((Gold, Gold), (Gold, Silver), (Silver, Gold), (Silver, Silver));
        CertificateWithKey issuer = Add("CN=Root", null, _ca);
        for (int i = 0; i < 60; i++) issuer = Add($"CN=CA {i}", issuer, _ca, policies, mappings);
        Add("CN=leaf", issuer, policies);

        ChainValidationResult result = Validate(options => {
            options.AcceptedPolicies = [Any];
            options.MaxPathLength = 100;
        });

        Assert.That(result.Status, Is.EqualTo(ChainValidationStatus.Valid));
        Assert.That(result.Policies, Is.EquivalentTo(new[] { Gold, Silver }));
    }

    [Test]
    [CancelAfter(60_000)]
    public void WorkIsLimited()
    {
        CertificateWithKey root = Add("CN=Root", null, _ca);
        X509Extension policies = Policies([.. Enumerable.Range(0, 10_000).Select(i => $"1.2.{i}")]);
        CertificateWithKey ca = Add("CN=CA", root, _ca, policies);
        for (int i = 0; i < 30; i++)
            _certificates.Add(UncheckedCertificate.Issue("CN=CA", ca.Key, root, _ca, policies, new X509Extension("1.2.3.4", [4, 1, (byte)i], critical: false)));
        Add("CN=leaf", ca);

        Assert.That(
            Validate(options => options.AcceptedPolicies = [Any]).Status,
            Is.EqualTo(ChainValidationStatus.LimitExceeded));
    }

    /// <summary>The tree of RFC 5280 gives the same policies as the graph, but can grow exponentially.</summary>
    [Test]
    public void RandomPathsMatchTree() => CompareRandomPaths(hasAllFeatures: true, GetPoliciesWithTree);

    /// <summary>BouncyCastle has other results than RFC 5280 for some mappings, and if any policy is accepted but one is required.</summary>
    [Test]
    public void RandomPathsMatchBouncyCastle() => CompareRandomPaths(hasAllFeatures: false, GetPoliciesWithBouncyCastle);

    private void CompareRandomPaths(bool hasAllFeatures, Func<string[]?, bool, bool, HashSet<string>?> getExpected)
    {
        for (int seed = 0; seed < 600; seed++)
        {
            CreateRandomPath(new Random(seed), hasAllFeatures, out string[]? accepted, out bool inhibitsMapping, out bool inhibitsAnyPolicy);

            ChainValidationResult result = Validate(options => {
                options.AcceptedPolicies = accepted;
                options.InhibitPolicyMapping = inhibitsMapping;
                options.InhibitAnyPolicy = inhibitsAnyPolicy;
            });
            HashSet<string>? expected = getExpected(accepted, inhibitsMapping, inhibitsAnyPolicy);

            Assert.That(result.Status, Is.EqualTo(expected is null ? ChainValidationStatus.PolicyViolation : ChainValidationStatus.Valid), $"Seed {seed}");
            Assert.That(result.Policies, Is.EquivalentTo(expected ?? []), $"Seed {seed}");
        }
    }

    private void CreateRandomPath(Random random, bool hasAllFeatures, out string[]? accepted, out bool inhibitsMapping, out bool inhibitsAnyPolicy)
    {
        _certificates.Clear();
        CertificateWithKey issuer = Add("CN=Root", null, _ca);
        int count = random.Next(1, 5);
        string subject = "CN=Root";
        for (int i = 0; i < count; i++)
        {
            if (random.Next(5) > 0) subject = $"CN=CA {i}";
            var extensions = new List<X509Extension> { _ca };
            if (random.Next(12) > 0) extensions.Add(RandomPolicies(random));
            if (hasAllFeatures && random.Next(2) == 0)
                extensions.Add(Mappings([.. Enumerable.Range(0, random.Next(1, 4)).Select(_ => (_oids[random.Next(1, 4)], _oids[random.Next(1, 4)]))]));
            if (random.Next(4) == 0)
            {
                int? required = random.Next(2) == 0 ? random.Next(4) : null;
                int? inhibited = required is null || random.Next(2) == 0 ? random.Next(4) : null;
                extensions.Add(new X509PolicyConstraintsExtension(required, inhibited));
            }

            if (random.Next(4) == 0) extensions.Add(new X509InhibitAnyPolicyExtension(random.Next(3)));
            issuer = Add(subject, issuer, [.. extensions]);
        }

        Add("CN=leaf", issuer, random.Next(12) > 0 ? RandomPolicies(random) : _ca);
        accepted = random.Next(3) switch {
            0 => null,
            1 when hasAllFeatures => [Any],
            _ => [_oids[random.Next(1, 4)], _oids[random.Next(1, 4)]]
        };
        inhibitsMapping = random.Next(8) == 0;
        inhibitsAnyPolicy = random.Next(8) == 0;
    }

    private static X509Extension RandomPolicies(Random random)
    {
        int set = random.Next(1, 16);
        return Policies([.. _oids.Where((_, i) => (set & (1 << i)) != 0)]);
    }

    private HashSet<string>? GetPoliciesWithBouncyCastle(string[]? accepted, bool inhibitsMapping, bool inhibitsAnyPolicy)
    {
        BC.X509.X509Certificate[] certificates = [.. _certificates.Select(c => new BC.X509.X509Certificate(c.RawDer.ToArray()))];
        var parameters = new BC.Pkix.PkixParameters(new HashSet<BC.Pkix.TrustAnchor> { new(certificates[0], null) }) {
            IsRevocationEnabled = false,
            IsExplicitPolicyRequired = accepted is not null,
            IsPolicyMappingInhibited = inhibitsMapping,
            IsAnyPolicyInhibited = inhibitsAnyPolicy
        };
        parameters.SetInitialPolicies(new HashSet<string>(accepted ?? [Any]));

        BC.Pkix.PkixPolicyNode? root;
        try
        {
            root = new BC.Pkix.PkixCertPathValidator()
                .Validate(new BC.Pkix.PkixCertPath([.. Enumerable.Reverse(certificates.Skip(1))]), parameters).PolicyTree;
        }
        catch (BC.Pkix.PkixCertPathValidatorException)
        {
            return null;
        }

        var policies = new HashSet<string>();
        if (root is not null) Collect(root);

        // BouncyCastle leaves this step of RFC 5280 §6.1.5 to the caller.
        if (accepted is not null && !accepted.Contains(Any) && policies.Remove(Any)) policies.UnionWith(accepted);
        return policies;

        void Collect(BC.Pkix.PkixPolicyNode node)
        {
            if (node.ValidPolicy == Any ? node.Depth == certificates.Length - 1 : node.Parent?.ValidPolicy == Any) policies.Add(node.ValidPolicy);
            foreach (BC.Pkix.PkixPolicyNode child in node.Children.Cast<BC.Pkix.PkixPolicyNode>()) Collect(child);
        }
    }

    // RFC 5280 §6.1.2 to §6.1.5, as written there.
    private HashSet<string>? GetPoliciesWithTree(string[]? accepted, bool inhibitsMapping, bool inhibitsAnyPolicy)
    {
        int count = _certificates.Count - 1;
        int explicitPolicy = accepted is null ? count + 1 : 0;
        int policyMapping = inhibitsMapping ? 0 : count + 1;
        int inhibitAnyPolicy = inhibitsAnyPolicy ? 0 : count + 1;
        List<TreeNode> nodes = [new(Any, null)];
        for (int i = 1; i <= count; i++)
        {
            X509Certificate certificate = _certificates[i];
            bool isSelfIssued = certificate.Subject.Equals(certificate.Issuer);
            string[] policies = [.. certificate.Extensions.Get<X509CertificatePoliciesExtension>()?.Policies.Select(policy => policy.Oid) ?? []];
            var children = new List<TreeNode>();
            foreach (string policy in policies.Where(policy => policy != Any))
            {
                TreeNode[] parents = [.. nodes.Where(node => node.Expected.Contains(policy))];
                if (parents.Length == 0) parents = [.. nodes.Where(node => node.Policy == Any)];
                children.AddRange(parents.Select(parent => new TreeNode(policy, parent)));
            }

            if (policies.Contains(Any) && (inhibitAnyPolicy > 0 || (i < count && isSelfIssued)))
            {
                TreeNode[] existing = [.. children];
                children.AddRange(nodes.SelectMany(parent => parent.Expected
                    .Where(policy => !existing.Any(child => child.Parent == parent && child.Policy == policy))
                    .Select(policy => new TreeNode(policy, parent))));
            }

            nodes = children;
            if (explicitPolicy == 0 && nodes.Count == 0) return null;
            if (i == count) break;

            foreach (IGrouping<string, X509PolicyMapping> mapping in
                (certificate.Extensions.Get<X509PolicyMappingsExtension>()?.Mappings ?? []).GroupBy(mapping => mapping.IssuerPolicy))
            {
                if (policyMapping == 0)
                {
                    nodes.RemoveAll(node => node.Policy == mapping.Key);
                    continue;
                }

                if (!nodes.Exists(node => node.Policy == mapping.Key) && nodes.Find(node => node.Policy == Any) is { } any)
                    nodes.Add(new TreeNode(mapping.Key, any.Parent));
                foreach (TreeNode node in nodes.Where(node => node.Policy == mapping.Key)) node.Expected = [.. mapping.Select(m => m.SubjectPolicy)];
            }

            if (!isSelfIssued)
            {
                explicitPolicy = Math.Max(explicitPolicy - 1, 0);
                policyMapping = Math.Max(policyMapping - 1, 0);
                inhibitAnyPolicy = Math.Max(inhibitAnyPolicy - 1, 0);
            }

            X509PolicyConstraintsExtension? constraints = certificate.Extensions.Get<X509PolicyConstraintsExtension>();
            explicitPolicy = Math.Min(explicitPolicy, constraints?.RequireExplicitPolicy ?? int.MaxValue);
            policyMapping = Math.Min(policyMapping, constraints?.InhibitPolicyMapping ?? int.MaxValue);
            inhibitAnyPolicy = Math.Min(inhibitAnyPolicy, certificate.Extensions.Get<X509InhibitAnyPolicyExtension>()?.SkipCertificates ?? int.MaxValue);
        }

        var valid = new HashSet<string>();
        foreach (TreeNode leaf in nodes)
        {
            TreeNode node = leaf;
            while (node.Policy != Any && node.Parent!.Policy != Any) node = node.Parent;
            valid.Add(node.Policy);
        }

        if (accepted is not null && !accepted.Contains(Any))
        {
            if (valid.Contains(Any)) valid.UnionWith(accepted);
            valid.IntersectWith(accepted);
        }

        return valid.Count == 0 && explicitPolicy <= 1 ? null : valid;
    }

    private sealed class TreeNode(string policy, TreeNode? parent)
    {
        public string Policy => policy;

        public TreeNode? Parent => parent;

        public HashSet<string> Expected { get; set; } = [policy];
    }

    private static X509Extension Policies(params string[] oids) =>
        new X509CertificatePoliciesExtension(oids.Select(oid => new X509PolicyInformation(oid)));

    private static X509Extension Mappings(params (string Issuer, string Subject)[] mappings) =>
        new X509PolicyMappingsExtension(mappings.Select(mapping => new X509PolicyMapping(mapping.Issuer, mapping.Subject)));

    private CertificateWithKey Add(string subject, CertificateWithKey? issuer, params X509Extension[] extensions)
    {
        int index = _certificates.Count;
        while (index >= _keys.Count) _keys.Add(new TestKey("P-256"));
        CertificateKey key = _keys[index].Key;
        issuer ??= X509CertificateBuilder.ForSubject(subject).ValidFor(days: 1).AsAuthority().SelfSign(key);
        X509Certificate certificate = UncheckedCertificate.Issue(subject, key, issuer, extensions);
        _certificates.Add(certificate);
        return certificate.WithKey(key);
    }

    private ChainValidationResult Validate(Action<ChainValidationOptions> configure)
    {
        ChainValidationOptions options = ChainValidationOptions.WithoutPurpose();
        options.TrustAnchors = [_certificates[0]];
        options.Intermediates = _certificates;
        options.Revocation = RevocationRequirement.None;
        configure(options);
        return X509ChainValidator.Validate(_certificates[^1], options);
    }
}

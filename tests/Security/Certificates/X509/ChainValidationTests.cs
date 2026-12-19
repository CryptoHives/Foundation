// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ChainValidationTests
{
    private static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

    [Test]
    public void ValidTwoLevelChain()
    {
        using var rootKey = new TestKey("P-256");
        CertificateWithKey root = CreateRoot(rootKey);
        X509Certificate leaf = CreateLeaf(root);

        ChainValidationResult result = X509ChainValidator.Validate(leaf, [], [root.Certificate]);

        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Chain, Has.Count.EqualTo(2));
        Assert.That(result.Chain[0].Subject, Is.EqualTo(leaf.Subject));
        Assert.That(result.Chain[1].Subject, Is.EqualTo(root.Certificate.Subject));
    }

    [Test]
    public void ValidThreeLevelChain()
    {
        using var rootKey = new TestKey("RSA");
        using var intermediateKey = new TestKey("P-256");
        CertificateWithKey root = CreateRoot(rootKey, maxIntermediates: 1);
        CertificateWithKey intermediate = CreateIntermediate(intermediateKey, root);

        ChainValidationResult result = X509ChainValidator.Validate(CreateLeaf(intermediate), [intermediate.Certificate], [root.Certificate]);

        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Chain, Has.Count.EqualTo(3));
    }

    [Test]
    public void ExpiredLeafReturnsNotTimeValid()
    {
        using var rootKey = new TestKey("P-256");
        CertificateWithKey root = CreateRoot(rootKey);
        X509Certificate leaf = CreateLeaf(root, _now.AddDays(-30), _now.AddDays(-20));

        ChainValidationResult result = X509ChainValidator.Validate(leaf, [], [root.Certificate]);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Status.HasFlag(ChainValidationStatus.NotTimeValid), Is.True);
        Assert.That(result.Errors[0], Does.Contain("not time-valid"));
    }

    [Test]
    public void ValidationTimeCanBeSet()
    {
        using var rootKey = new TestKey("P-256");
        CertificateWithKey root = CreateRoot(rootKey);
        X509Certificate leaf = CreateLeaf(root, _now.AddDays(-30), _now.AddDays(-20));

        ChainValidationResult result = X509ChainValidator.Validate(leaf, [], [root.Certificate], validationTime: _now.AddDays(-25));

        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public void UntrustedRootReturnsUntrustedRoot()
    {
        using var rootKey = new TestKey("P-256");
        using var otherKey = new TestKey("P-256");
        CertificateWithKey other = X509CertificateBuilder.ForSubject("CN=Other Root").ValidFor(years: 1).AsAuthority().SelfSign(otherKey.Key);

        ChainValidationResult result = X509ChainValidator.Validate(CreateLeaf(CreateRoot(rootKey)), [], [other.Certificate]);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Status.HasFlag(ChainValidationStatus.UntrustedRoot), Is.True);
    }

    [Test]
    public void MissingIntermediateReturnsUntrustedRoot()
    {
        using var rootKey = new TestKey("P-256");
        using var intermediateKey = new TestKey("P-256");
        CertificateWithKey root = CreateRoot(rootKey);
        X509Certificate leaf = CreateLeaf(CreateIntermediate(intermediateKey, root));

        ChainValidationResult result = X509ChainValidator.Validate(leaf, [], [root.Certificate]);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Status.HasFlag(ChainValidationStatus.UntrustedRoot), Is.True);
    }

    [Test]
    public void NonCaIntermediateReturnsInvalidBasicConstraints()
    {
        using var rootKey = new TestKey("P-256");
        using var fakeKey = new TestKey("P-256");
        using var leafKey = new TestKey("P-256");
        CertificateWithKey root = CreateRoot(rootKey);
        X509BasicConstraintsExtension endEntity = X509BasicConstraintsExtension.CreateForEndEntity();
        X509Certificate fake = X509CertificateBuilder.ForSubject("CN=Fake CA").ValidBetween(_now.AddDays(-1), _now.AddDays(30))
            .WithExtension(endEntity).WithKey(fakeKey.Key.PublicKey).IssueFrom(root);
        X509Certificate leaf = UncheckedCertificate.Issue("CN=leaf", leafKey.Key, fake.WithKey(fakeKey.Key), endEntity);

        ChainValidationResult result = X509ChainValidator.Validate(leaf, [fake], [root.Certificate]);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Status.HasFlag(ChainValidationStatus.InvalidBasicConstraints), Is.True);
    }

    [Test]
    public void PathLengthExceeded()
    {
        using var rootKey = new TestKey("P-256");
        using var intermediateKey = new TestKey("P-256");
        CertificateWithKey root = CreateRoot(rootKey, maxIntermediates: 0);
        CertificateWithKey intermediate = UncheckedCertificate.Issue(
            "CN=Intermediate",
            intermediateKey.Key,
            root,
            X509BasicConstraintsExtension.CreateForCertificateAuthority(),
            new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign)).WithKey(intermediateKey.Key);

        ChainValidationResult result = X509ChainValidator.Validate(CreateLeaf(intermediate), [intermediate.Certificate], [root.Certificate]);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Status.HasFlag(ChainValidationStatus.PathLengthExceeded), Is.True);
    }

    [Test]
    public void RevokedCertReturnsRevoked()
    {
        using var rootKey = new TestKey("P-256");
        CertificateWithKey root = CreateRoot(rootKey);
        X509Certificate leaf = CreateLeaf(root);
        X509Crl crl = X509CrlBuilder.WithNumber(1).ValidBetween(_now.AddDays(-1), _now.AddDays(30))
            .Revoke(leaf, _now.AddHours(-1), X509RevocationReason.KeyCompromise).IssueFrom(root);

        ChainValidationResult result = X509ChainValidator.Validate(leaf, [], [root.Certificate], [crl]);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Status.HasFlag(ChainValidationStatus.Revoked), Is.True);
    }

    private static CertificateWithKey CreateRoot(TestKey key, int? maxIntermediates = null) =>
        X509CertificateBuilder.ForSubject("CN=Root").ValidBetween(_now.AddDays(-60), _now.AddDays(365))
            .AsAuthority(maxIntermediates).SelfSign(key.Key);

    private static CertificateWithKey CreateIntermediate(TestKey key, CertificateWithKey issuer) =>
        X509CertificateBuilder.ForSubject("CN=Intermediate").ValidBetween(_now.AddDays(-60), _now.AddDays(365))
            .AsAuthority(0).WithKey(key.Key.PublicKey).IssueFrom(issuer).WithKey(key.Key);

    private static X509Certificate CreateLeaf(CertificateWithKey issuer, DateTimeOffset? notBefore = null, DateTimeOffset? notAfter = null)
    {
        using var key = new TestKey("P-256");
        return X509CertificateBuilder.ForSubject("CN=leaf").ValidBetween(notBefore ?? _now.AddDays(-1), notAfter ?? _now.AddDays(30))
            .WithKey(key.Key.PublicKey).IssueFrom(issuer);
    }
}

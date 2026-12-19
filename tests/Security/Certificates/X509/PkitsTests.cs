// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

/// <summary>
/// Path validation with the NIST Public Key Interoperability Test Suite.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class PkitsTests
{
    /// <summary>The certificates with a wrong signature that is also malformed, so that they cannot be parsed.</summary>
    private static readonly string[] _malformedCertificates = ["BadSignedCACert", "InvalidDSASignatureTest6EE"];

    /// <summary>The certificates end in 2030.</summary>
    private static readonly DateTimeOffset _time = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the end entity certificates of the tests and what is wrong with their path.</summary>
    public static IEnumerable<TestCaseData> Paths() => [
        // 4.1 Signature verification
        .. Cases(ChainValidationStatus.Valid, "ValidCertificatePathTest1"),
        .. Cases(ChainValidationStatus.InvalidSignature, "InvalidEESignatureTest3"),

        // DSA is not supported.
        .. Cases(
            ChainValidationStatus.InvalidSignature | ChainValidationStatus.WeakAlgorithm,
            "ValidDSASignaturesTest4", "ValidDSAParameterInheritanceTest5"),

        // The CA certificate of this test cannot be parsed, so it is missing.
        .. Cases(ChainValidationStatus.UntrustedRoot, "InvalidCASignatureTest2"),

        // 4.2 Validity periods
        .. Cases(
            ChainValidationStatus.NotTimeValid,
            "InvalidCAnotBeforeDateTest1", "InvalidEEnotBeforeDateTest2", "InvalidCAnotAfterDateTest5", "InvalidEEnotAfterDateTest6",
            "Invalidpre2000UTCEEnotAfterDateTest7"),
        .. Cases(
            ChainValidationStatus.Valid,
            "Validpre2000UTCnotBeforeDateTest3", "ValidGeneralizedTimenotBeforeDateTest4", "ValidGeneralizedTimenotAfterDateTest8"),

        // 4.3 Verifying name chaining
        .. Cases(ChainValidationStatus.UntrustedRoot, "InvalidNameChainingTest1", "InvalidNameChainingOrderTest2"),
        .. Cases(
            ChainValidationStatus.Valid,
            "ValidNameChainingWhitespaceTest3", "ValidNameChainingWhitespaceTest4", "ValidNameChainingCapitalizationTest5",
            "ValidNameUIDsTest6", "ValidRFC3280MandatoryAttributeTypesTest7", "ValidRFC3280OptionalAttributeTypesTest8",
            "ValidUTF8StringEncodedNamesTest9", "ValidRolloverfromPrintableStringtoUTF8StringTest10",
            "ValidUTF8StringCaseInsensitiveMatchTest11"),

        // 4.5 Verifying paths with self-issued certificates
        .. Cases(
            ChainValidationStatus.Valid,
            "ValidBasicSelfIssuedOldWithNewTest1", "ValidBasicSelfIssuedNewWithOldTest3", "ValidBasicSelfIssuedNewWithOldTest4",
            "ValidBasicSelfIssuedCRLSigningKeyTest6"),

        // 4.6 Verifying basic constraints
        .. Cases(
            ChainValidationStatus.InvalidBasicConstraints, "InvalidMissingbasicConstraintsTest1", "InvalidcAFalseTest2", "InvalidcAFalseTest3"),
        .. Cases(
            ChainValidationStatus.Valid,
            "ValidbasicConstraintsNotCriticalTest4", "ValidpathLenConstraintTest7", "ValidpathLenConstraintTest8",
            "ValidpathLenConstraintTest13", "ValidpathLenConstraintTest14", "ValidSelfIssuedpathLenConstraintTest15",
            "ValidSelfIssuedpathLenConstraintTest17"),
        .. Cases(
            ChainValidationStatus.PathLengthExceeded,
            "InvalidpathLenConstraintTest5", "InvalidpathLenConstraintTest6", "InvalidpathLenConstraintTest9",
            "InvalidpathLenConstraintTest10", "InvalidpathLenConstraintTest11", "InvalidpathLenConstraintTest12",
            "InvalidSelfIssuedpathLenConstraintTest16"),

        // 4.7 Key usage
        .. Cases(
            ChainValidationStatus.InvalidKeyUsage, "InvalidkeyUsageCriticalkeyCertSignFalseTest1", "InvalidkeyUsageNotCriticalkeyCertSignFalseTest2"),
        .. Cases(ChainValidationStatus.Valid, "ValidkeyUsageNotCriticalTest3"),

        // 4.13 Name constraints
        .. Cases(
            ChainValidationStatus.Valid,
            "ValidDNnameConstraintsTest1", "ValidDNnameConstraintsTest4", "ValidDNnameConstraintsTest5", "ValidDNnameConstraintsTest6",
            "ValidDNnameConstraintsTest11", "ValidDNnameConstraintsTest14", "ValidDNnameConstraintsTest18", "ValidDNnameConstraintsTest19",
            "ValidRFC822nameConstraintsTest21", "ValidRFC822nameConstraintsTest23", "ValidRFC822nameConstraintsTest25",
            "ValidDNandRFC822nameConstraintsTest27", "ValidDNSnameConstraintsTest30", "ValidDNSnameConstraintsTest32",
            "ValidURInameConstraintsTest34", "ValidURInameConstraintsTest36"),
        .. Cases(
            ChainValidationStatus.NameConstraintViolation,
            "InvalidDNnameConstraintsTest2", "InvalidDNnameConstraintsTest3", "InvalidDNnameConstraintsTest7", "InvalidDNnameConstraintsTest8",
            "InvalidDNnameConstraintsTest9", "InvalidDNnameConstraintsTest10", "InvalidDNnameConstraintsTest12", "InvalidDNnameConstraintsTest13",
            "InvalidDNnameConstraintsTest15", "InvalidDNnameConstraintsTest16", "InvalidDNnameConstraintsTest17", "InvalidDNnameConstraintsTest20",
            "InvalidRFC822nameConstraintsTest22", "InvalidRFC822nameConstraintsTest24", "InvalidRFC822nameConstraintsTest26",
            "InvalidDNandRFC822nameConstraintsTest28", "InvalidDNandRFC822nameConstraintsTest29", "InvalidDNSnameConstraintsTest31",
            "InvalidDNSnameConstraintsTest33", "InvalidDNSnameConstraintsTest38", "InvalidURInameConstraintsTest35",
            "InvalidURInameConstraintsTest37"),

        // 4.16 Private certificate extensions
        .. Cases(ChainValidationStatus.Valid, "ValidUnknownNotCriticalCertificateExtensionTest1"),
        .. Cases(ChainValidationStatus.UnknownCriticalExtension, "InvalidUnknownCriticalCertificateExtensionTest2")
    ];

    [TestCaseSource(nameof(Paths))]
    public async Task PathValidation(string name, ChainValidationStatus expected)
    {
        PkitsFiles files = await PkitsFiles.Get().ConfigureAwait(false);
        Dictionary<string, X509Certificate> certificates = files.Certificates
            .Where(file => !_malformedCertificates.Contains(file.Key))
            .ToDictionary(file => file.Key, file => X509CertificateParser.ParseDer(file.Value));
        ChainValidationOptions options = ChainValidationOptions.WithoutPurpose();
        options.TrustAnchors = [certificates["TrustAnchorRootCertificate"]];
        options.Intermediates = [.. certificates.Values];
        options.Time = _time;
        options.Revocation = RevocationRequirement.None;

        ChainValidationResult result = X509ChainValidator.Validate(certificates[name + "EE"], options);

        Assert.That(result.Status, Is.EqualTo(expected), () => string.Join(", ", result.Elements.Select(e => $"{e.Certificate.Subject}: {e.Status}")));
    }

    [TestCaseSource(nameof(_malformedCertificates))]
    public async Task MalformedSignatureIsRejectedByParser(string name)
    {
        PkitsFiles files = await PkitsFiles.Get().ConfigureAwait(false);

        Assert.Throws<CryptographicException>(() => X509CertificateParser.ParseDer(files.Certificates[name]));
    }

    private static IEnumerable<TestCaseData> Cases(ChainValidationStatus expected, params string[] names) =>
        names.Select(name => new TestCaseData(name, expected).SetArgDisplayNames(name));
}

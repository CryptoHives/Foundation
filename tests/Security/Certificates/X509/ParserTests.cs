// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ParserTests
{
    private const string OidEd25519 = "1.3.101.112";
    private const string OidUnknown = "1.3.6.1.4.1.99999.1";

    private static readonly DateTimeOffset _time = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Test]
    public void InnerAlgorithmMustMatchOuter()
    {
        Assert.DoesNotThrow(() => X509CertificateParser.ParseDer(EncodeCertificate()));
        Assert.Throws<CryptographicException>(() => X509CertificateParser.ParseDer(EncodeCertificate(innerAlgorithm: OidUnknown)));
        Assert.Throws<CryptographicException>(() => X509CertificateParser.ParseDer(EncodeCertificate(innerNull: true)));
    }

    [Test]
    public void CrlInnerAlgorithmMustMatchOuter()
    {
        Assert.DoesNotThrow(() => X509CrlParser.ParseDer(EncodeCrl(OidEd25519)));
        Assert.Throws<CryptographicException>(() => X509CrlParser.ParseDer(EncodeCrl(OidUnknown)));
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void UniqueIdentifiersDoNotHideExtensions(bool issuerId, bool subjectId)
    {
        X509Certificate certificate = X509CertificateParser.ParseDer(EncodeCertificate(writeOptional: writer => {
            if (issuerId) writer.WriteBitString([1, 2], 0, new Asn1Tag(TagClass.ContextSpecific, 1));
            if (subjectId) writer.WriteBitString([3, 4], 0, new Asn1Tag(TagClass.ContextSpecific, 2));
            WriteExtensions(writer, X509ExtensionCollection.OidKeyUsage);
        }));

        Assert.That(certificate.Extensions.Select(e => e.OidValue), Is.EqualTo(new[] { X509ExtensionCollection.OidKeyUsage }));
    }

    [Test]
    public void DuplicateExtensionsAreRejected()
    {
        byte[] encoded = EncodeCertificate(writeOptional: writer =>
            WriteExtensions(writer, X509ExtensionCollection.OidKeyUsage, OidUnknown, X509ExtensionCollection.OidKeyUsage));

        Assert.Throws<CryptographicException>(() => X509CertificateParser.ParseDer(encoded));
    }

    [Test]
    public void DataAfterTheLastFieldIsRejected()
    {
        Assert.Throws<CryptographicException>(
            () => X509CertificateParser.ParseDer(EncodeCertificate(writeOptional: writer => writer.WriteNull())));
        Assert.Throws<CryptographicException>(() => X509CertificateParser.ParseDer([.. EncodeCertificate(), 5, 0]));
    }

    [TestCase(new byte[] { 0 })]
    [TestCase(new byte[] { 0xFF })]
    [TestCase(new byte[] { 0x80, 0x01 })]
    [TestCase(new byte[] { 0x00, 0x80 })]
    public void UnusualSerialNumbersAreKept(byte[] serialNumber)
    {
        X509Certificate certificate = X509CertificateParser.ParseDer(EncodeCertificate(serialNumber: serialNumber));

        Assert.That(certificate.SerialNumber.ToArray(), Is.EqualTo(serialNumber));
    }

    [Test]
    public void UnknownAlgorithmsParseButDoNotVerify()
    {
        X509Certificate certificate = X509CertificateParser.ParseDer(
            EncodeCertificate(innerAlgorithm: OidUnknown, outerAlgorithm: OidUnknown, keyAlgorithm: OidUnknown));

        Assert.That(certificate.SignatureAlgorithmOid, Is.EqualTo(OidUnknown));
        Assert.That(certificate.SubjectPublicKeyAlgorithmOid, Is.EqualTo(OidUnknown));
        Assert.That(certificate.VerifySignature(certificate), Is.False);
    }

    [Test]
    public void NegativeEcdsaValuesDoNotVerify()
    {
        for (long serial = 1; ; serial++)
        {
            X509Certificate certificate = X509CertificateBuilder.CreateForEcDsa("P-256")
                .SetSubject(X509Name.FromString("CN=Test"))
                .SetSerialNumber(serial)
                .SetValidity(_time, _time.AddDays(1))
                .BuildSelfSigned();

            AsnReader signature = new AsnReader(certificate.SignatureValue, AsnEncodingRules.DER).ReadSequence();
            byte[] r = signature.ReadIntegerBytes().ToArray();
            byte[] s = signature.ReadIntegerBytes().ToArray();

            // Without its leading zero byte such a value is a valid encoding of a negative number, unless 0xFF is redundant too.
            if (r[0] != 0 || s[0] != 0 || r[1] == 0xFF || s[1] == 0xFF) continue;

            byte[] negativeR = r.AsSpan(1).ToArray();
            byte[] negativeS = s.AsSpan(1).ToArray();
            Assert.That(VerifyWith(certificate, r, s), Is.True);
            Assert.That(VerifyWith(certificate, negativeR, s), Is.False);
            Assert.That(VerifyWith(certificate, r, negativeS), Is.False);
            return;
        }

        static bool VerifyWith(X509Certificate certificate, byte[] r, byte[] s)
        {
            var signature = new AsnWriter(AsnEncodingRules.DER);
            signature.PushSequence();
            signature.WriteInteger(r);
            signature.WriteInteger(s);
            signature.PopSequence();

            AsnReader fields = new AsnReader(certificate.RawDer, AsnEncodingRules.DER).ReadSequence();
            var writer = new AsnWriter(AsnEncodingRules.DER);
            writer.PushSequence();
            writer.WriteEncodedValue(fields.ReadEncodedValue().Span);
            writer.WriteEncodedValue(fields.ReadEncodedValue().Span);
            writer.WriteBitString(signature.Encode());
            writer.PopSequence();

            X509Certificate changed = X509CertificateParser.ParseDer(writer.Encode());
            return changed.VerifySignature(changed);
        }
    }

    [Test]
    public void MalformedCertificateThrowsCryptographicException() => AssertMalformedInputIsHandled(
        EncodeCertificate(writeOptional: writer => WriteExtensions(writer, X509ExtensionCollection.OidKeyUsage)),
        der => _ = X509CertificateParser.ParseDer(der).SignatureAlgorithmOid);

    [Test]
    public void MalformedCrlThrowsCryptographicException() => AssertMalformedInputIsHandled(
        EncodeCrl(OidEd25519), der => _ = X509CrlParser.ParseDer(der).SignatureAlgorithmOid);

    [TestCase("")]
    [TestCase("-----BEGIN CERTIFICATE-----\nnot base64\n-----END CERTIFICATE-----")]
    [TestCase("-----BEGIN CERTIFICATE-----\nAAAA\n-----END CERTIFICATE-----")]
    [TestCase("-----BEGIN PUBLIC KEY-----\nAAAA\n-----END PUBLIC KEY-----")]
    public void MalformedPemThrowsCryptographicException(string pem)
    {
        Assert.Throws<CryptographicException>(() => X509CertificateParser.ParsePem(pem));
        Assert.Throws<CryptographicException>(() => X509CertificateParser.ParsePem(pem.AsSpan()));
        Assert.Throws<CryptographicException>(() => X509CrlParser.ParsePem(pem));
        Assert.Throws<CryptographicException>(() => CsrParser.ParsePem(pem));
    }

    [Test]
    public void PemBlocksWithOtherLabelsAreSkipped()
    {
        X509Certificate certificate = X509CertificateParser.ParseDer(EncodeCertificate());
        string pem = PemHelper.Encode([1, 2, 3], "PUBLIC KEY") + "\n" + certificate.ExportPem();

        Assert.That(X509CertificateParser.ParsePem(pem).RawDer.ToArray(), Is.EqualTo(certificate.ExportDer()));
    }

    [Test]
    public void InputIsCopied()
    {
        byte[] encoded = EncodeCertificate();
        X509Certificate certificate = X509CertificateParser.ParseDer(encoded);
        byte[] expected = (byte[])encoded.Clone();
        encoded.AsSpan().Fill(0xAA);

        Assert.That(certificate.ExportDer(), Is.EqualTo(expected));
    }

#if NET8_0_OR_GREATER
    [Test]
    public void FindingAnExtensionDoesNotAllocate()
    {
        X509ExtensionCollection extensions = X509CertificateParser.ParseDer(
            EncodeCertificate(writeOptional: writer => WriteExtensions(writer, OidUnknown, "2.5.29.21"))).Extensions;
        _ = extensions.Find(KnownOids.CrlReason);

        long before = GC.GetAllocatedBytesForCurrentThread();
        X509Extension? extension = extensions.Find(KnownOids.CrlReason);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(extension, Is.SameAs(extensions[1]));
        Assert.That(allocated, Is.Zero);
    }
#endif

    /// <summary>
    /// Changes and truncates the input at every position. The parser may accept the result, but must not throw anything
    /// else than <see cref="CryptographicException"/>.
    /// </summary>
    internal static void AssertMalformedInputIsHandled(byte[] encoded, Action<byte[]> parse)
    {
        Assert.DoesNotThrow(() => parse(encoded));

        for (int i = 0; i < encoded.Length; i++)
        {
            Assert.Throws<CryptographicException>(() => parse(encoded.AsSpan(0, i).ToArray()), $"length {i}");

            foreach (byte value in new byte[] { 0x00, 0x01, 0x7F, 0x80, 0xFF, (byte)(encoded[i] ^ 0x01), (byte)(encoded[i] ^ 0x20) })
            {
                byte[] changed = (byte[])encoded.Clone();
                changed[i] = value;
                try
                {
                    parse(changed);
                }
                catch (CryptographicException)
                {
                }
                catch (Exception e)
                {
                    Assert.Fail($"0x{value:X2} at {i}: {e}");
                }
            }
        }
    }

    private static byte[] EncodeCertificate(
        byte[]? serialNumber = null,
        string innerAlgorithm = OidEd25519,
        string outerAlgorithm = OidEd25519,
        string keyAlgorithm = OidEd25519,
        bool innerNull = false,
        Action<AsnWriter>? writeOptional = null)
    {
        X509Name name = X509Name.FromString("CN=Test");
        var versionTag = new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true);
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.PushSequence();
        writer.PushSequence();
        writer.PushSequence(versionTag);
        writer.WriteInteger(2);
        writer.PopSequence(versionTag);
        writer.WriteInteger(serialNumber ?? [1]);
        WriteAlgorithm(writer, innerAlgorithm, innerNull);
        name.WriteTo(writer);
        writer.PushSequence();
        writer.WriteUtcTime(_time);
        writer.WriteUtcTime(_time.AddDays(1));
        writer.PopSequence();
        name.WriteTo(writer);
        writer.PushSequence();
        WriteAlgorithm(writer, keyAlgorithm);
        writer.WriteBitString(new byte[32]);
        writer.PopSequence();
        writeOptional?.Invoke(writer);
        writer.PopSequence();
        WriteAlgorithm(writer, outerAlgorithm);
        writer.WriteBitString(new byte[64]);
        writer.PopSequence();
        return writer.Encode();
    }

    private static byte[] EncodeCrl(string innerAlgorithm)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.PushSequence();
        writer.PushSequence();
        writer.WriteInteger(1);
        WriteAlgorithm(writer, innerAlgorithm);
        X509Name.FromString("CN=Test").WriteTo(writer);
        writer.WriteUtcTime(_time);
        writer.WriteUtcTime(_time.AddDays(1));
        writer.PushSequence();
        writer.PushSequence();
        writer.WriteInteger(5);
        writer.WriteUtcTime(_time);
        writer.PushSequence();
        WriteExtension(writer, "2.5.29.21", [10, 1, 1]);
        writer.PopSequence();
        writer.PopSequence();
        writer.PopSequence();
        writer.PopSequence();
        WriteAlgorithm(writer, OidEd25519);
        writer.WriteBitString(new byte[64]);
        writer.PopSequence();
        return writer.Encode();
    }

    private static void WriteAlgorithm(AsnWriter writer, string oid, bool writeNull = false)
    {
        writer.PushSequence();
        writer.WriteObjectIdentifier(oid);
        if (writeNull) writer.WriteNull();
        writer.PopSequence();
    }

    private static void WriteExtensions(AsnWriter writer, params string[] oids)
    {
        var tag = new Asn1Tag(TagClass.ContextSpecific, 3, isConstructed: true);
        writer.PushSequence(tag);
        writer.PushSequence();
        foreach (string oid in oids) WriteExtension(writer, oid, [5, 0]);
        writer.PopSequence();
        writer.PopSequence(tag);
    }

    private static void WriteExtension(AsnWriter writer, string oid, byte[] value)
    {
        writer.PushSequence();
        writer.WriteObjectIdentifier(oid);
        writer.WriteOctetString(value);
        writer.PopSequence();
    }
}

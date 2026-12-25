// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.KeyFormats;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using NUnit.Framework;
using System.Formats.Asn1;
using OS = System.Security.Cryptography;

/// <summary>
/// Tests the <c>CurvePrivateKey</c> encoding of RFC 8410.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class CurvePrivateKeyTests
{
    private const string Oid = "1.3.101.110";

    [TestCase(32)]
    [TestCase(56)]
    [TestCase(57)]
    public void WritePkcs8MatchesAsnWriterAndReadsBack(int size)
    {
        byte[] key = new byte[size];
        for (int i = 0; i < size; i++) key[i] = (byte)(i + 1);

        var inner = new AsnWriter(AsnEncodingRules.DER);
        inner.WriteOctetString(key);
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteInteger(0);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(Oid);
            }

            writer.WriteOctetString(inner.Encode());
        }

        byte[] expected = writer.Encode();
        byte[] encoded = CurvePrivateKey.WritePkcs8(Oid, key);
        byte[] buffer = new byte[expected.Length];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(encoded, Is.EqualTo(expected));
            Assert.That(CurvePrivateKey.GetPkcs8Length(Oid, size), Is.EqualTo(expected.Length));
            Assert.That(CurvePrivateKey.TryWritePkcs8(Oid, key, buffer, out int written), Is.True);
            Assert.That(written, Is.EqualTo(expected.Length));
            Assert.That(buffer, Is.EqualTo(expected));
            Assert.That(CurvePrivateKey.TryWritePkcs8(Oid, key, new byte[expected.Length - 1], out written), Is.False);
            Assert.That(written, Is.Zero);
            Assert.That(CurvePrivateKey.Read(Pkcs8.Read(encoded, out string oid), size).ToArray(), Is.EqualTo(key));
            Assert.That(oid, Is.EqualTo(Oid));
        }
    }

    [TestCase(new byte[] { 0x04, 0x02, 1 }, TestName = "Truncated")]
    [TestCase(new byte[] { 0x04, 0x02, 1, 2, 3 }, TestName = "TrailingData")]
    [TestCase(new byte[] { 0x03, 0x02, 1, 2 }, TestName = "WrongTag")]
    [TestCase(new byte[] { 0x04, 0x03, 1, 2 }, TestName = "WrongLength")]
    [TestCase(new byte[] { 0x04, 0x03, 1, 2, 3 }, TestName = "WrongSize")]
    [TestCase(new byte[] { 0x04 }, TestName = "NoLength")]
    public void MalformedEncodingThrows(byte[] encoded)
    {
        Assert.Throws<OS.CryptographicException>(() => CurvePrivateKey.Read(encoded, 2));
    }
}

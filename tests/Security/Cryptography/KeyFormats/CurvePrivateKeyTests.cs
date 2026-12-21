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
    [TestCase(32)]
    [TestCase(56)]
    [TestCase(57)]
    public void WriteMatchesAsnWriterAndReadsBack(int size)
    {
        byte[] key = new byte[size];
        for (int i = 0; i < size; i++) key[i] = (byte)(i + 1);

        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.WriteOctetString(key);
        byte[] encoded = CurvePrivateKey.Write(key);

        Assert.That(encoded, Is.EqualTo(writer.Encode()));
        Assert.That(CurvePrivateKey.Read(encoded, size).ToArray(), Is.EqualTo(key));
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

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.KeyFormats;

using CryptoHives.Foundation.Security.Cryptography.KeyFormats;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

/// <summary>
/// Tests for the pool of ASN.1 writers, which also write private keys.
/// </summary>
/// <remarks>
/// Not parallel, as other tests would take the writers that are checked here.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class PooledAsnWriterTests
{
    private static readonly byte[] _secret = [.. Enumerable.Repeat((byte)0xA5, 200)];

    [Test]
    public void ResetErasesBuffer()
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.WriteOctetString(_secret);
        byte[] buffer = GetBuffer(writer);
        Assert.That(buffer, Does.Contain((byte)0xA5));

        writer.Reset();

        Assert.That(buffer, Is.All.Zero);
    }

    [Test]
    public void GrowthErasesOldBuffer()
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        writer.WriteOctetString(_secret);
        byte[] buffer = GetBuffer(writer);

        writer.WriteOctetString(new byte[buffer.Length * 2]);

        Assert.That(GetBuffer(writer), Is.Not.SameAs(buffer));
        Assert.That(buffer, Is.All.Zero);
    }

    [Test]
    public void WriterIsErasedAndReused()
    {
        AsnWriter first;
        byte[] buffer;
        using (var pooled = PooledAsnWriter.Get())
        {
            first = pooled.Writer;
            first.WriteOctetString(_secret);
            buffer = GetBuffer(first);
        }

        Assert.That(buffer, Is.All.Zero);
        using var next = PooledAsnWriter.Get();
        Assert.That(next.Writer, Is.SameAs(first));
        Assert.That(next.Writer.GetEncodedLength(), Is.Zero);
    }

    [Test]
    public void WriterIsErasedAfterException([Values] bool isOpen)
    {
        byte[]? buffer = null;

        Assert.Throws<InvalidOperationException>(() => {
            using var pooled = PooledAsnWriter.Get();
            if (isOpen) pooled.Writer.PushSequence();
            pooled.Writer.WriteOctetString(_secret);
            buffer = GetBuffer(pooled.Writer);
            throw new InvalidOperationException();
        });

        Assert.That(buffer, Is.All.Zero);
        using var next = PooledAsnWriter.Get();
        next.Writer.WriteNull();
        Assert.That(next.Writer.Encode(), Is.EqualTo(new byte[] { 5, 0 }));
    }

    [Test]
    public void LargeWriterIsErasedButNotKept()
    {
        AsnWriter large;
        byte[] buffer;
        using (var pooled = PooledAsnWriter.Get())
        {
            large = pooled.Writer;
            large.WriteOctetString([.. Enumerable.Repeat((byte)0xA5, PooledAsnWriter.MaxRetainedLength)]);
            buffer = GetBuffer(large);
        }

        Assert.That(buffer, Is.All.Zero);
        using var next = PooledAsnWriter.Get();
        Assert.That(next.Writer, Is.Not.SameAs(large));
    }

    [Test]
    public void PoolKeepsLimitedNumberOfWriters()
    {
        const int count = PooledAsnWriter.MaxRetainedItems + 10;
        var first = new List<AsnWriter>();
        var second = new List<AsnWriter>();

        HoldWriters(count, first);
        HoldWriters(count, second);

        Assert.That(first, Is.Unique);
        Assert.That(second, Is.Unique);
        Assert.That(second.Intersect(first).Count(), Is.EqualTo(PooledAsnWriter.MaxRetainedItems));
    }

    [Test]
    public void WriterIsReturnedOnce()
    {
        var pooled = PooledAsnWriter.Get();
        pooled.Dispose();
        pooled.Dispose();

        using var first = PooledAsnWriter.Get();
        using var second = PooledAsnWriter.Get();
        Assert.That(second.Writer, Is.Not.SameAs(first.Writer));

        bool isRejected = false;
        try
        {
            _ = pooled.Writer;
        }
        catch (ObjectDisposedException)
        {
            isRejected = true;
        }

        Assert.That(isRejected, Is.True);
    }

    [Test]
    public void NestedWritersAreIndependentInParallel()
    {
        var results = new byte[1000][];

        Parallel.For(0, results.Length, i => {
            using var outer = PooledAsnWriter.Get();
            using (outer.Writer.PushSequence())
            {
                using var inner = PooledAsnWriter.Get();
                inner.Writer.WriteInteger(i);
                outer.Writer.WriteEncodedValue(inner.Writer.Encode());
                outer.Writer.WriteInteger(-i);
            }

            results[i] = outer.Writer.Encode();
        });

        for (int i = 0; i < results.Length; i++)
        {
            AsnReader sequence = new AsnReader(results[i], AsnEncodingRules.DER).ReadSequence();
            Assert.That(sequence.ReadInteger(), Is.EqualTo(new System.Numerics.BigInteger(i)));
            Assert.That(sequence.ReadInteger(), Is.EqualTo(new System.Numerics.BigInteger(-i)));
            Assert.That(sequence.HasData, Is.False);
        }
    }

    // Recursive, as a ref struct cannot be stored in a collection.
    private static void HoldWriters(int count, List<AsnWriter> writers)
    {
        using var pooled = PooledAsnWriter.Get();
        writers.Add(pooled.Writer);
        if (count > 1) HoldWriters(count - 1, writers);
    }

    private static byte[] GetBuffer(AsnWriter writer) =>
        (byte[])typeof(AsnWriter).GetField("_buffer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(writer)!;
}

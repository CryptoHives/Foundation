// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.Arithmetic;

using CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;
using NUnit.Framework;
using System;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class SecretBufferTests
{
    [Test]
    public void DisposeErasesWholeBuffer()
    {
        ulong[] memory = [1, 2, 3, 4];
        using (var secrets = new SecretBuffer<ulong>(memory))
        {
            Span<ulong> first = secrets.Take(1);
            Span<ulong> second = secrets.Take(2);
            Assert.That(first.ToArray(), Is.EqualTo(new ulong[] { 1 }));
            Assert.That(second.ToArray(), Is.EqualTo(new ulong[] { 2, 3 }));
        }

        Assert.That(memory, Is.All.Zero);
    }

    [Test]
    public void ExceptionErasesBuffer()
    {
        byte[] memory = [1, 2, 3];

        Assert.Throws<ArgumentOutOfRangeException>(() => {
            using var secrets = new SecretBuffer<byte>(memory);
            secrets.Take(4);
        });
        Assert.That(memory, Is.All.Zero);
    }
}

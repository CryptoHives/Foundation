// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#pragma warning disable CA2012 // Use ValueTasks correctly

namespace Threading.Tests.Async.Pooled.AsyncCountdownEvent;

using CryptoHives.Foundation.Threading.Async.Pooled;
using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;
using Threading.Tests.Pools;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class AsyncCountdownEventTests
{
    [Test]
    public void ConstructorWithZeroCountThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AsyncCountdownEvent(0));
    }

    [Test]
    public void ConstructorWithNegativeCountThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AsyncCountdownEvent(-1));
    }

    [Test]
    public void InitialCountIsCorrect()
    {
        var countdown = new AsyncCountdownEvent(5);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(countdown.CurrentCount, Is.EqualTo(5));
            Assert.That(countdown.InitialCount, Is.EqualTo(5));
            Assert.That(countdown.IsSet, Is.False);
        }
    }

    [Test]
    public void TryWaitReflectsZeroCountWithoutConsuming()
    {
        var countdown = new AsyncCountdownEvent(2);
        Assert.That(countdown.TryWait(), Is.False);

        countdown.Signal();
        Assert.That(countdown.TryWait(), Is.False);

        countdown.Signal();
        Assert.That(countdown.TryWait(), Is.True);
        Assert.That(countdown.TryWait(), Is.True);
        Assert.That(countdown.IsSet, Is.True);
    }

    [Test]
    public void SignalDecrementsCount()
    {
        var countdown = new AsyncCountdownEvent(3);

        countdown.Signal();
        Assert.That(countdown.CurrentCount, Is.EqualTo(2));

        countdown.Signal();
        Assert.That(countdown.CurrentCount, Is.EqualTo(1));

        countdown.Signal();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(countdown.CurrentCount, Is.Zero);
            Assert.That(countdown.IsSet, Is.True);
        }
    }

    [Test]
    public void SignalWhenZeroThrows()
    {
        var countdown = new AsyncCountdownEvent(1);
        countdown.Signal();

        Assert.Throws<InvalidOperationException>(() => countdown.Signal());
    }

    [Test]
    public void SignalWithZeroCountThrows()
    {
        var countdown = new AsyncCountdownEvent(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => countdown.Signal(0));
    }

    [Test]
    public void SignalExceedingCountThrows()
    {
        var countdown = new AsyncCountdownEvent(2);
        Assert.Throws<InvalidOperationException>(() => countdown.Signal(3));
    }

    [Test]
    public async Task WaitAsyncCompletesWhenCountReachesZero()
    {
        using var pool = new TestObjectPool<bool>();
        var countdown = new AsyncCountdownEvent(2, pool: pool);

        var waiter = countdown.WaitAsync();
        Assert.That(waiter.IsCompleted, Is.False);

        countdown.Signal();
        Assert.That(waiter.IsCompleted, Is.False);

        countdown.Signal();
        await waiter.ConfigureAwait(false);

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test]
    public async Task WaitAsyncCompletesImmediatelyWhenAlreadySet()
    {
        var countdown = new AsyncCountdownEvent(1);
        countdown.Signal();

        var waiter = countdown.WaitAsync();
        Assert.That(waiter.IsCompleted, Is.True);
        await waiter.ConfigureAwait(false);
    }

    [Test]
    public async Task MultipleWaitersAreAllReleased()
    {
        using var pool = new TestObjectPool<bool>();
        var countdown = new AsyncCountdownEvent(1, pool: pool);

        var t1 = countdown.WaitAsync();
        var t2 = countdown.WaitAsync();
        var t3 = countdown.WaitAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(t1.IsCompleted, Is.False);
            Assert.That(t2.IsCompleted, Is.False);
            Assert.That(t3.IsCompleted, Is.False);
        }

        countdown.Signal();

        await t1.ConfigureAwait(false);
        await t2.ConfigureAwait(false);
        await t3.ConfigureAwait(false);

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test]
    public async Task SignalAndWaitAsyncSignalsAndWaits()
    {
        var countdown = new AsyncCountdownEvent(2);

        ValueTask waitTask = countdown.SignalAndWaitAsync();
        Assert.That(countdown.CurrentCount, Is.EqualTo(1));

        countdown.Signal();

        await waitTask.ConfigureAwait(false);
        Assert.That(countdown.IsSet, Is.True);
    }

    [Test]
    public void AddCountIncrementsCount()
    {
        var countdown = new AsyncCountdownEvent(2);

        countdown.AddCount();
        Assert.That(countdown.CurrentCount, Is.EqualTo(3));

        countdown.AddCount(2);
        Assert.That(countdown.CurrentCount, Is.EqualTo(5));
    }

    [Test]
    public void AddCountWhenSetThrows()
    {
        var countdown = new AsyncCountdownEvent(1);
        countdown.Signal();

        Assert.Throws<InvalidOperationException>(() => countdown.AddCount());
    }

    [Test]
    public void TryAddCountReturnsTrueWhenNotSet()
    {
        var countdown = new AsyncCountdownEvent(2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(countdown.TryAddCount(), Is.True);
            Assert.That(countdown.CurrentCount, Is.EqualTo(3));
        }
    }

    [Test]
    public void TryAddCountReturnsFalseWhenSet()
    {
        var countdown = new AsyncCountdownEvent(1);
        countdown.Signal();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(countdown.TryAddCount(), Is.False);
            Assert.That(countdown.CurrentCount, Is.Zero);
        }
    }

    [Test]
    public void TryAddCountReturnsFalseForInvalidCount()
    {
        var countdown = new AsyncCountdownEvent(2);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(countdown.TryAddCount(0), Is.False);
            Assert.That(countdown.TryAddCount(-1), Is.False);
        }
    }

    [Test]
    public void ResetResetsToInitialCount()
    {
        var countdown = new AsyncCountdownEvent(3);
        countdown.Signal();
        countdown.Signal();
        countdown.Signal();

        Assert.That(countdown.IsSet, Is.True);

        countdown.Reset();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(countdown.CurrentCount, Is.EqualTo(3));
            Assert.That(countdown.IsSet, Is.False);
        }
    }

    [Test]
    public void ResetWithNewCount()
    {
        var countdown = new AsyncCountdownEvent(3);
        countdown.Signal();
        countdown.Signal();
        countdown.Signal();

        countdown.Reset(5);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(countdown.CurrentCount, Is.EqualTo(5));
            Assert.That(countdown.InitialCount, Is.EqualTo(5));
        }
    }

    [Test]
    public async Task CancellationBeforeWaitThrows()
    {
        using var pool = new TestObjectPool<bool>();
        var countdown = new AsyncCountdownEvent(2, pool: pool);
        using var cts = new CancellationTokenSource();

        await AsyncAssert.CancelAsync(cts).ConfigureAwait(false);

        await Assert.ThrowsAsync<TaskCanceledException>(async () =>
            await countdown.WaitAsync(cts.Token).ConfigureAwait(false)).ConfigureAwait(false);

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test]
    public async Task CancellationWhileWaitingThrows()
    {
        using var pool = new TestObjectPool<bool>();
        var countdown = new AsyncCountdownEvent(2, pool: pool);
        using var cts = new CancellationTokenSource();

        var waiter = countdown.WaitAsync(cts.Token);
        Assert.That(waiter.IsCompleted, Is.False);

        await AsyncAssert.CancelAsync(cts).ConfigureAwait(false);

#pragma warning disable CHT010 // ValueTask captured in lambda or closure
        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await waiter.ConfigureAwait(false)).ConfigureAwait(false);
#pragma warning restore CHT010 // ValueTask captured in lambda or closure

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test]
    public void RunContinuationAsynchronouslyPropertyWorks()
    {
        var countdown = new AsyncCountdownEvent(1);
        Assert.That(countdown.RunContinuationAsynchronously, Is.True);

        countdown = new AsyncCountdownEvent(1, runContinuationAsynchronously: false);
        Assert.That(countdown.RunContinuationAsynchronously, Is.False);

        countdown.RunContinuationAsynchronously = true;
        Assert.That(countdown.RunContinuationAsynchronously, Is.True);
    }

    [Test]
    public async Task WaitAsyncWithTimeoutCompletesWhenCountReachesZeroBeforeTimeout()
    {
        var countdown = new AsyncCountdownEvent(1);

        _ = Task.Run(async () => { await Task.Delay(50).ConfigureAwait(false); countdown.Signal(); });

        await countdown.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        Assert.That(countdown.CurrentCount, Is.Zero);
    }

    [Test, CancelAfter(3000)]
    public async Task WaitAsyncWithTimeoutThrowsWhenTimeoutElapses(CancellationToken ct)
    {
        var countdown = new AsyncCountdownEvent(1);

        await Assert.ThrowsAsync<TimeoutException>(async () =>
            await countdown.WaitAsync(TimeSpan.FromMilliseconds(100)).ConfigureAwait(false)).WaitAsync(ct).ConfigureAwait(false);

        await Task.Delay(50, ct).ConfigureAwait(false);
    }

    [Test]
    public async Task WaitAsyncWithZeroTimeoutCompletesImmediatelyWhenAlreadyZero()
    {
        var countdown = new AsyncCountdownEvent(1);
        countdown.Signal();

        await countdown.WaitAsync(TimeSpan.Zero).ConfigureAwait(false);
    }

    [Test]
    public async Task WaitAsyncWithZeroTimeoutThrowsWhenCountIsNonZero()
    {
        var countdown = new AsyncCountdownEvent(1);

        await Assert.ThrowsAsync<TimeoutException>(async () =>
            await countdown.WaitAsync(TimeSpan.Zero).ConfigureAwait(false)).ConfigureAwait(false);
    }

    [Test]
    public void WaitAsyncWithNegativeTimeoutThrows()
    {
        var countdown = new AsyncCountdownEvent(1);

#pragma warning disable VSTHRD110, CHT008
        Assert.Throws<ArgumentOutOfRangeException>(() => countdown.WaitAsync(TimeSpan.FromMilliseconds(-2)));
#pragma warning restore VSTHRD110, CHT008
    }

    [Test]
    public async Task WaitAsyncWithInfiniteTimeoutBehavesLikeWaitAsync()
    {
        var countdown = new AsyncCountdownEvent(1);
        countdown.Signal();

        await countdown.WaitAsync(Timeout.InfiniteTimeSpan).ConfigureAwait(false);
    }

    [Test]
    public async Task PreCancelledTokenCompletesWhenCountReached()
    {
        var countdown = new AsyncCountdownEvent(1);
        countdown.Signal();
        var token = new CancellationToken(true);

        Task wait = countdown.WaitAsync(token).AsTask();
        Task zeroWait = countdown.WaitAsync(TimeSpan.Zero, token).AsTask();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(wait.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(zeroWait.Status, Is.EqualTo(TaskStatus.RanToCompletion));
        }

        await Task.WhenAll(wait, zeroWait).ConfigureAwait(false);
    }
}

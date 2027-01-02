// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Threading.Tests.Async.Pooled.AsyncConditionVariable;

using CryptoHives.Foundation.Threading.Async.Pooled;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Threading.Tests.Pools;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class AsyncConditionVariableTests
{
    // -------------------------------------------------------------------------
    // Construction
    // -------------------------------------------------------------------------

    [Test]
    public void DefaultPropertyValues()
    {
        var cv = new AsyncConditionVariable();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cv.RunContinuationAsynchronously, Is.True);
            Assert.That(cv.WaiterCount, Is.Zero);
        }
    }

    [Test]
    public void RunContinuationAsynchronouslyPropertyRoundTrips()
    {
        var cv = new AsyncConditionVariable(runContinuationAsynchronously: false);
        Assert.That(cv.RunContinuationAsynchronously, Is.False);

        cv.RunContinuationAsynchronously = true;
        Assert.That(cv.RunContinuationAsynchronously, Is.True);
    }

    // -------------------------------------------------------------------------
    // Signal / SignalAll with no waiters — signal is discarded
    // -------------------------------------------------------------------------

    [Test]
    public async Task SignalWithNoWaitersIsDiscarded()
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        // Signal when nobody is waiting — must not store state
        cv.Signal();

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5).ConfigureAwait(false); }

        // Waiter should still be blocked — the prior signal was lost
        Assert.That(waiter.IsCompleted, Is.False);

        // Now provide a real signal to let it finish
        cv.Signal();
        await waiter.ConfigureAwait(false);
    }

    [Test]
    public async Task SignalAllWithNoWaitersIsDiscarded()
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        cv.SignalAll();

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5).ConfigureAwait(false); }

        Assert.That(waiter.IsCompleted, Is.False);

        cv.Signal();
        await waiter.ConfigureAwait(false);
    }

    // -------------------------------------------------------------------------
    // Basic wait and signal
    // -------------------------------------------------------------------------

    [Test, CancelAfter(3000)]
    public async Task WaiterBlocksUntilSignaled(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);
        bool signaled = false;

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(signaled, Is.True);
                    Assert.That(mutex.IsTaken, Is.True);
                }
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }
        Assert.That(waiter.IsCompleted, Is.False);

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            signaled = true;
            cv.Signal();
        }

        await waiter.WaitAsync(ct).ConfigureAwait(false);
    }

    [Test, CancelAfter(3000)]
    public async Task LockIsHeldAfterWaitReturns(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);
        bool lockHeldAfterWait = false;

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
                // Verify we hold the lock by checking that a second LockAsync call blocks
                lockHeldAfterWait = mutex.IsTaken;
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }

        cv.Signal();
        await waiter.WaitAsync(ct).ConfigureAwait(false);

        Assert.That(lockHeldAfterWait, Is.True);
    }

    // -------------------------------------------------------------------------
    // Signal wakes exactly one waiter
    // -------------------------------------------------------------------------

    [Test, CancelAfter(3000)]
    public async Task SignalWakesExactlyOneWaiter(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);
        int wokenCount = 0;

        async Task MakeWaiter()
        {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
                Interlocked.Increment(ref wokenCount);
            }
        }

        var w1 = Task.Run(MakeWaiter);
        var w2 = Task.Run(MakeWaiter);
        var w3 = Task.Run(MakeWaiter);

        // Wait for all three to be blocked
        while (cv.WaiterCount < 3)
        {
            await Task.Delay(10, ct).ConfigureAwait(false);
        }

        cv.Signal();
        while (Volatile.Read(ref wokenCount) < 1)
        {
            await Task.Delay(5, ct).ConfigureAwait(false);
        }

        Assert.That(Volatile.Read(ref wokenCount), Is.EqualTo(1));

        // Release remaining two
        cv.Signal();
        cv.Signal();

        await Task.WhenAll(w1, w2, w3).WaitAsync(ct).ConfigureAwait(false);
        Assert.That(Volatile.Read(ref wokenCount), Is.EqualTo(3));
    }

    // -------------------------------------------------------------------------
    // SignalAll wakes all waiters
    // -------------------------------------------------------------------------

    [Test, CancelAfter(3000)]
    public async Task SignalAllWakesAllWaiters(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);
        int wokenCount = 0;

        async Task MakeWaiter()
        {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
                Interlocked.Increment(ref wokenCount);
            }
        }

        var tasks = Enumerable.Range(0, 5).Select(_ => Task.Run(MakeWaiter)).ToArray();

        while (cv.WaiterCount < 5)
        {
            await Task.Delay(5, ct).ConfigureAwait(false);
        }

        cv.SignalAll();

        await Task.WhenAll(tasks).WaitAsync(ct).ConfigureAwait(false);
        Assert.That(Volatile.Read(ref wokenCount), Is.EqualTo(5));
    }

    // -------------------------------------------------------------------------
    // Cancellation
    // -------------------------------------------------------------------------

    [Test]
    public async Task PreCancelledTokenThrowsWithoutReleasingLock()
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            var cancelled = new CancellationToken(canceled: true);

            await Assert.ThrowsAsync<OperationCanceledException>(
                async () => await cv.WaitAsync(mutex, cancelled).ConfigureAwait(false)).ConfigureAwait(false);

            using (Assert.EnterMultipleScope())
            {
                // Lock must still be held — we never released it
                Assert.That(mutex.IsTaken, Is.True);
                Assert.That(cv.WaiterCount, Is.Zero);
            }
        }

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test, CancelAfter(3000)]
    public async Task CancellationWhileWaitingReAcquiresLock(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);
        bool lockHeldAfterCancel = false;

        using var cts = new CancellationTokenSource();

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                try
                {
                    await cv.WaitAsync(mutex, cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    lockHeldAfterCancel = mutex.IsTaken;
                    throw;
                }
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }

        await AsyncAssert.CancelAsync(cts).ConfigureAwait(false);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await waiter.ConfigureAwait(false)).WaitAsync(ct).ConfigureAwait(false);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(lockHeldAfterCancel, Is.True);
            Assert.That(pool.ActiveCount, Is.Zero);
        }
    }

    [Test, CancelAfter(3000)]
    public async Task CancellationRemovesWaiterFromQueue(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        using var cts = new CancellationTokenSource();

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex, cts.Token).ConfigureAwait(false);
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }
        Assert.That(cv.WaiterCount, Is.EqualTo(1));

        await AsyncAssert.CancelAsync(cts).ConfigureAwait(false);
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await waiter.ConfigureAwait(false)).WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cv.WaiterCount, Is.Zero);
            Assert.That(pool.ActiveCount, Is.Zero);
        }
    }

    [Test, CancelAfter(3000)]
    public async Task SignalAndCancellationRaceLeavesMutexConsistent(CancellationToken ct)
    {
        // If Signal() and cancellation race, the lock must still be in a consistent state.
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        for (int i = 0; i < 50; i++)
        {
            using var cts = new CancellationTokenSource();

            var waiter = Task.Run(async () => {
                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    try
                    {
                        await cv.WaitAsync(mutex, cts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { }
                }
            });

            while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }

            // Race: cancel and signal simultaneously
            await AsyncAssert.CancelAsync(cts).ConfigureAwait(false);
            cv.Signal();

            await waiter.WaitAsync(ct).ConfigureAwait(false);

            // Lock must be free after each iteration
            Assert.That(mutex.IsTaken, Is.False, $"Iteration {i}: lock should be free");
        }

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    // -------------------------------------------------------------------------
    // Classic producer-consumer pattern
    // -------------------------------------------------------------------------

    [Test, CancelAfter(5000)]
    public async Task ClassicProducerConsumerPattern(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        var queue = new Queue<int>();
        const int itemCount = 20;
        var produced = new List<int>();
        var consumed = new List<int>();

        var producer = Task.Run(async () => {
            for (int i = 0; i < itemCount; i++)
            {
                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    queue.Enqueue(i);
                    produced.Add(i);
                    cv.Signal();
                }
                await Task.Delay(1, ct).ConfigureAwait(false);
            }
        });

        var consumer = Task.Run(async () => {
            while (consumed.Count < itemCount)
            {
                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    while (queue.Count == 0)
                        await cv.WaitAsync(mutex).ConfigureAwait(false);

                    consumed.Add(queue.Dequeue());
                }
            }
        });

        await Task.WhenAll(producer, consumer).WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(consumed, Is.EqualTo(produced));
            Assert.That(pool.ActiveCount, Is.Zero);
        }
    }

    // -------------------------------------------------------------------------
    // WaiterCount
    // -------------------------------------------------------------------------

    [Test, CancelAfter(3000)]
    public async Task WaiterCountTracksActiveWaiters(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        Assert.That(cv.WaiterCount, Is.Zero);

        async Task MakeWaiter()
        {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
            }
        }

        var tasks = new[]
        {
            Task.Run(MakeWaiter),
            Task.Run(MakeWaiter),
            Task.Run(MakeWaiter),
        };

        while (cv.WaiterCount < 3)
        {
            await Task.Delay(10, ct).ConfigureAwait(false);
        }

        Assert.That(cv.WaiterCount, Is.EqualTo(3));

        cv.SignalAll();
        await Task.WhenAll(tasks).WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cv.WaiterCount, Is.Zero);
            Assert.That(pool.ActiveCount, Is.Zero);
        }
    }

    // -------------------------------------------------------------------------
    // Stress test
    // -------------------------------------------------------------------------

    [Test, CancelAfter(10000)]
    public async Task StressMultipleProducersAndConsumers(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        var queue = new Queue<int>();
        const int totalItems = 500;
        int producedCount = 0;
        int consumedCount = 0;

        async Task Producer()
        {
            while (true)
            {
                int item;
                lock (queue)
                {
                    item = producedCount++;
                    if (item >= totalItems) { producedCount--; return; }
                }

                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    queue.Enqueue(item);
                    cv.Signal();
                }
            }
        }

        async Task Consumer()
        {
            while (true)
            {
                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    while (queue.Count == 0)
                    {
                        if (Volatile.Read(ref consumedCount) >= totalItems) return;
                        await cv.WaitAsync(mutex).ConfigureAwait(false);
                    }

                    queue.Dequeue();
                    int done = Interlocked.Increment(ref consumedCount);
                    if (done >= totalItems)
                    {
                        cv.SignalAll(); // wake stuck consumers
                        return;
                    }
                }
            }
        }

        var producers = Enumerable.Range(0, 4).Select(_ => Task.Run(Producer)).ToArray();
        var consumers = Enumerable.Range(0, 4).Select(_ => Task.Run(Consumer)).ToArray();

        await Task.WhenAll(producers).WaitAsync(ct).ConfigureAwait(false);

        // Once all items are produced, wake any consumers stuck in WaitAsync
        cv.SignalAll();

        await Task.WhenAll(consumers).WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Volatile.Read(ref consumedCount), Is.EqualTo(totalItems));
            Assert.That(mutex.IsTaken, Is.False);
            Assert.That(pool.ActiveCount, Is.Zero);
        }
    }

    // -------------------------------------------------------------------------
    // RunContinuationAsynchronously
    // -------------------------------------------------------------------------

    [Test, CancelAfter(3000)]
    [TestCase(true)]
    [TestCase(false)]
    public async Task RunContinuationAsynchronouslyExecutesCorrectly(bool runAsync, CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(runContinuationAsynchronously: runAsync, pool: pool);

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }

        cv.Signal();
        await waiter.WaitAsync(ct).ConfigureAwait(false);

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    // -------------------------------------------------------------------------
    // A consumed signal is never swallowed by a late cancellation
    // -------------------------------------------------------------------------

    [Test, CancelAfter(10000)]
    public async Task SignalIsNotSwallowedWhenCancellationFiresAfterTheSignal(CancellationToken ct)
    {
        // Consumer 1 takes the signal and is then cancelled while it is queued behind the
        // lock. If that cancellation were reported, the signal it consumed would be lost
        // and consumer 2 would never wake up.
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        using var cts1 = new CancellationTokenSource();

        var c1Ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var c2Ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var consumer1 = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                c1Ready.SetResult(true);
                try
                {
                    await cv.WaitAsync(mutex, cts1.Token).ConfigureAwait(false);
                    return "signaled";
                }
                catch (OperationCanceledException)
                {
                    return "cancelled";
                }
            }
        });

        await c1Ready.Task.WaitAsync(ct).ConfigureAwait(false);
        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }

        var consumer2 = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                c2Ready.SetResult(true);
                await cv.WaitAsync(mutex).ConfigureAwait(false);
            }
        });

        await c2Ready.Task.WaitAsync(ct).ConfigureAwait(false);
        while (cv.WaiterCount < 2) { await Task.Delay(5, ct).ConfigureAwait(false); }

        // Hold the lock so the signalled waiter cannot finish re-acquiring it, then cancel it.
        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            cv.Signal();
            await Task.Delay(100, ct).ConfigureAwait(false);
            await AsyncAssert.CancelAsync(cts1).ConfigureAwait(false);
            await Task.Delay(100, ct).ConfigureAwait(false);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(await consumer1.WaitAsync(ct).ConfigureAwait(false), Is.EqualTo("signaled"));

            // Consumer 2 is still waiting for its own signal, and gets it.
            Assert.That(consumer2.IsCompleted, Is.False);
        }
        cv.Signal();
        await consumer2.WaitAsync(ct).ConfigureAwait(false);

        Assert.That(cv.WaiterCount, Is.Zero);
    }

    // -------------------------------------------------------------------------
    // Misuse guards
    // -------------------------------------------------------------------------

    [Test]
    public async Task WaitAsyncThrowsForNullLock()
    {
        var cv = new AsyncConditionVariable();
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await cv.WaitAsync(null!).ConfigureAwait(false)).ConfigureAwait(false);
    }

    [Test]
    public async Task WaitAsyncThrowsWhenTheLockIsNotHeld()
    {
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable();

        await Assert.ThrowsAsync<SynchronizationLockException>(async () =>
            await cv.WaitAsync(mutex).ConfigureAwait(false)).ConfigureAwait(false);

        // The unheld lock is untouched and still usable.
        Assert.That(mutex.IsTaken, Is.False);
        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            Assert.That(mutex.IsTaken, Is.True);
        }

        Assert.That(cv.WaiterCount, Is.Zero);
    }

    [Test, CancelAfter(3000)]
    public async Task WaitAsyncThrowsWhenUsedWithASecondLock(CancellationToken ct)
    {
        var mutex = new AsyncLock();
        var other = new AsyncLock();
        var cv = new AsyncConditionVariable();

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }

        using (await other.LockAsync().ConfigureAwait(false))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await cv.WaitAsync(other).ConfigureAwait(false)).WaitAsync(ct).ConfigureAwait(false);
            // The rejected wait left the second lock held by this caller.
            Assert.That(other.IsTaken, Is.True);
        }

        cv.Signal();
        await waiter.WaitAsync(ct).ConfigureAwait(false);
    }

    // -------------------------------------------------------------------------
    // Timeout
    // -------------------------------------------------------------------------

    [Test]
    public async Task NegativeTimeoutThrows()
    {
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await cv.WaitAsync(mutex, TimeSpan.FromMilliseconds(-2)).ConfigureAwait(false)).ConfigureAwait(false);
    }

    [Test]
    public async Task ZeroTimeoutTimesOutWithoutReleasingTheLock()
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            await Assert.ThrowsAsync<TimeoutException>(
                async () => await cv.WaitAsync(mutex, TimeSpan.Zero).ConfigureAwait(false)).ConfigureAwait(false);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(mutex.IsTaken, Is.True);
                Assert.That(cv.WaiterCount, Is.Zero);
            }
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mutex.IsTaken, Is.False);
            Assert.That(pool.ActiveCount, Is.Zero);
        }
    }

    [Test, CancelAfter(10000)]
    public async Task TimeoutThrowsAndReAcquiresTheLock(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        bool heldOnThrow = false;

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                try
                {
                    await cv.WaitAsync(mutex, TimeSpan.FromMilliseconds(50)).ConfigureAwait(false);
                    return false;
                }
                catch (TimeoutException)
                {
                    heldOnThrow = mutex.IsTaken;
                    return true;
                }
            }
        });

        Assert.That(await waiter.WaitAsync(ct).ConfigureAwait(false), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(heldOnThrow, Is.True, "the lock must be re-acquired before the timeout is reported");
            Assert.That(mutex.IsTaken, Is.False);
            Assert.That(cv.WaiterCount, Is.Zero);
        }

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test, CancelAfter(10000)]
    public async Task TimeoutDoesNotFireWhenSignalledInTime(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex, TimeSpan.FromSeconds(30)).ConfigureAwait(false);
                return mutex.IsTaken;
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }

        cv.Signal();

        Assert.That(await waiter.WaitAsync(ct).ConfigureAwait(false), Is.True);

        // The timer must have been disposed with the waiter; nothing fires afterwards.
        await Task.Delay(100, ct).ConfigureAwait(false);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(mutex.IsTaken, Is.False);
            Assert.That(pool.ActiveCount, Is.Zero);
        }
    }

    // -------------------------------------------------------------------------
    // IResettable
    // -------------------------------------------------------------------------

    [Test]
    public void TryResetSucceedsWhenIdle()
    {
        var cv = new AsyncConditionVariable(runContinuationAsynchronously: false);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cv.TryReset(), Is.True);
            Assert.That(cv.RunContinuationAsynchronously, Is.True, "a recycled instance starts from the default");
        }
    }

    [Test, CancelAfter(3000)]
    public async Task TryResetDeclinesWhileAWaiterIsQueued(CancellationToken ct)
    {
        using var pool = new TestObjectPool<bool>();
        var mutex = new AsyncLock();
        var cv = new AsyncConditionVariable(pool: pool);

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }

        Assert.That(cv.TryReset(), Is.False);

        cv.Signal();
        await waiter.WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cv.TryReset(), Is.True);
            Assert.That(pool.ActiveCount, Is.Zero);
        }
    }

    [Test, CancelAfter(3000)]
    public async Task TryResetClearsTheLockBinding(CancellationToken ct)
    {
        var mutex = new AsyncLock();
        var other = new AsyncLock();
        var cv = new AsyncConditionVariable();

        var waiter = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(mutex).ConfigureAwait(false);
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }
        cv.Signal();
        await waiter.WaitAsync(ct).ConfigureAwait(false);

        Assert.That(cv.TryReset(), Is.True);

        // After the reset the instance may be paired with a different lock.
        var second = Task.Run(async () => {
            using (await other.LockAsync().ConfigureAwait(false))
            {
                await cv.WaitAsync(other).ConfigureAwait(false);
            }
        });

        while (cv.WaiterCount < 1) { await Task.Delay(5, ct).ConfigureAwait(false); }
        cv.Signal();
        await second.WaitAsync(ct).ConfigureAwait(false);
    }
}

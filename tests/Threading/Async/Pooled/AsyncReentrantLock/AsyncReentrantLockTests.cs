// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#pragma warning disable CHTEXP001 // AsyncReentrantLock is experimental
#pragma warning disable CA1849 // Call async methods when in an async method

namespace Threading.Tests.Async.Pooled.AsyncReentrantLock;

using CryptoHives.Foundation.Threading.Async.Pooled;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

[TestFixture]
[Parallelizable(ParallelScope.All)]
public class AsyncReentrantLockTests
{
    [Test, CancelAfter(5000)]
    public async Task DepthBumpIsVisibleToCallerAfterUncontendedAcquisition(CancellationToken ct)
    {
        // Fails if LockAsync becomes an async method: its slot write would no longer reach the caller.
        var mutex = new AsyncReentrantLock();

        Assert.That(mutex.CurrentDepth, Is.Zero);

        AsyncReentrantLock.Releaser outer = await mutex.LockAsync(ct).ConfigureAwait(false);
        Assert.That(mutex.CurrentDepth, Is.EqualTo(1));

        outer.Dispose();
        Assert.That(mutex.CurrentDepth, Is.Zero);
    }

    [Test]
    public async Task LockAsyncPermitsSingleAcquisition()
    {
        var mutex = new AsyncReentrantLock();

        using (await mutex.LockAsync().ConfigureAwait(false)) { }

        Assert.That(mutex.DepthsCreated, Is.EqualTo(1));
    }

    [Test, CancelAfter(5000)]
    public async Task NestedReentrantAcquisitionSucceedsWithoutDeadlock(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();

        using (await mutex.LockAsync(ct).ConfigureAwait(false))
        {
            using (await mutex.LockAsync(ct).ConfigureAwait(false))
            {
                using (await mutex.LockAsync(ct).ConfigureAwait(false))
                {
                    Assert.That(mutex.CurrentDepth, Is.EqualTo(3));
                }
            }
        }

        Assert.That(mutex.DepthsCreated, Is.EqualTo(3));
    }

    [Test, CancelAfter(5000)]
    public async Task DepthIsRestoredAfterOuterAcquisitionCompletes(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();

        using (await mutex.LockAsync(ct).ConfigureAwait(false))
        {
            using (await mutex.LockAsync(ct).ConfigureAwait(false)) { }
        }

        using (await mutex.LockAsync(ct).ConfigureAwait(false)) { }

        Assert.That(mutex.DepthsCreated, Is.EqualTo(2));
    }

    [Test, CancelAfter(5000)]
    public async Task NestingBeyondInitialCapacityGrowsDepthTable(CancellationToken ct)
    {
        const int Depth = 10;
        var mutex = new AsyncReentrantLock();
        int deepest = 0;

        async Task RecurseAsync(int remaining)
        {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                if (remaining > 1)
                {
                    await RecurseAsync(remaining - 1).ConfigureAwait(false);
                }
                else
                {
                    deepest = mutex.CurrentDepth;
                }
            }
        }

        await RecurseAsync(Depth).WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(deepest, Is.EqualTo(Depth));
            Assert.That(mutex.DepthsCreated, Is.EqualTo(Depth));
            Assert.That(mutex.CurrentDepth, Is.Zero);
        }
    }

    [TestCase(6)]
    [TestCase(AsyncReentrantLock.MaxDepthLocksCapacity)]
    [CancelAfter(5000)]
    public async Task NestingBeyondMaxDepthThrowsAndLeavesDepthUnchanged(int maxDepth, CancellationToken ct)
    {
        var mutex = maxDepth == AsyncReentrantLock.MaxDepthLocksCapacity
            ? new AsyncReentrantLock()
            : new AsyncReentrantLock(AsyncReentrantLock.DefaultDepthLocksCapacity, maxDepth);
        var releasers = new List<AsyncReentrantLock.Releaser>();

        for (int i = 0; i < maxDepth; i++)
        {
            releasers.Add(await mutex.LockAsync(ct).ConfigureAwait(false));
        }

#pragma warning disable VSTHRD110, CA2012, CHT008 // the call throws before returning a ValueTask
        Assert.Throws<InvalidOperationException>(() => mutex.LockAsync());
#pragma warning restore VSTHRD110, CA2012, CHT008

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mutex.CurrentDepth, Is.EqualTo(maxDepth));
            Assert.That(mutex.DepthsCreated, Is.EqualTo(maxDepth));
        }

        for (int i = releasers.Count - 1; i >= 0; i--)
        {
            releasers[i].Dispose();
        }

        Assert.That(mutex.CurrentDepth, Is.Zero);

        using (await mutex.LockAsync(TimeSpan.Zero, ct).ConfigureAwait(false))
        {
            Assert.That(mutex.CurrentDepth, Is.EqualTo(1));
        }
    }

    [TestCase(AsyncReentrantLock.DefaultDepthLocksCapacity - 1, AsyncReentrantLock.MaxDepthLocksCapacity)]
    [TestCase(AsyncReentrantLock.DefaultDepthLocksCapacity, AsyncReentrantLock.DefaultDepthLocksCapacity - 1)]
    [TestCase(8, 6)]
    public void ConstructorRejectsInvalidCapacities(int defaultCapacity, int maxCapacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new AsyncReentrantLock(defaultCapacity, maxCapacity));
    }

    [Test, CancelAfter(5000)]
    public async Task UnrelatedConcurrentTopLevelCallersSerialize(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        int insideCount = 0;
        int violations = 0;

        async Task WorkAsync()
        {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                if (Interlocked.Increment(ref insideCount) > 1)
                {
                    Interlocked.Increment(ref violations);
                }

                await Task.Delay(20, ct).ConfigureAwait(false);
                Interlocked.Decrement(ref insideCount);
            }
        }

        await Task.WhenAll(WorkAsync(), WorkAsync(), WorkAsync(), WorkAsync()).WaitAsync(ct).ConfigureAwait(false);

        Assert.That(violations, Is.Zero);
    }

    [Test, CancelAfter(5000)]
    public async Task ConcurrentSiblingsSpawnedUnderAHeldLockSerializeAgainstEachOther(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        int insideDepth1 = 0;
        int violations = 0;

        async Task NestedAsync()
        {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                if (Interlocked.Increment(ref insideDepth1) > 1)
                {
                    Interlocked.Increment(ref violations);
                }

                await Task.Delay(20, ct).ConfigureAwait(false);
                Interlocked.Decrement(ref insideDepth1);
            }
        }

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            await Task.WhenAll(NestedAsync(), NestedAsync(), NestedAsync()).WaitAsync(ct).ConfigureAwait(false);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(violations, Is.Zero);
            Assert.That(mutex.DepthsCreated, Is.EqualTo(2));
        }
    }

    [Test, CancelAfter(5000)]
    public async Task NestedTaskRunSiblingsReenterWithMutualExclusion(CancellationToken ct)
    {
        // Adapted from the README sample
        // of https://github.com/matthew-a-thomas/cs-reentrant-async-lock (MIT license, see THIRD-PARTY-NOTICES.txt)
        var mutex = new AsyncReentrantLock();
        int raceCondition = 0;

        await using (await mutex.LockAsync().ConfigureAwait(false))
        {
            await Task.WhenAll(
                Task.Run(async () => {
                    await using (await mutex.LockAsync().ConfigureAwait(false))
                    {
                        raceCondition++;
                    }
                }),
                Task.Run(async () => {
                    await using (await mutex.LockAsync().ConfigureAwait(false))
                    {
                        raceCondition++;
                    }
                })).WaitAsync(ct).ConfigureAwait(false);
        }

        Assert.That(raceCondition, Is.EqualTo(2));
    }

    [Test, CancelAfter(5000)]
    public async Task ParentCodeRunsAlongsideANestedChild(CancellationToken ct)
    {
        // The scenario of https://itnext.io/reentrant-recursive-async-lock-is-impossible-in-c-e9593f4aa38a:
        // a nested child is reentrant, so it does not exclude the code of the parent that started it.
        var mutex = new AsyncReentrantLock();
        var childHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var childRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int childInside = 0;
        int overlap = -1;

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            Task child = Task.Run(async () => {
                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    Volatile.Write(ref childInside, 1);
                    childHolds.SetResult(true);
                    await childRelease.Task.ConfigureAwait(false);
                    Volatile.Write(ref childInside, 0);
                }
            });

            await childHolds.Task.WaitAsync(ct).ConfigureAwait(false);
            overlap = Volatile.Read(ref childInside);

            childRelease.SetResult(true);
            await child.WaitAsync(ct).ConfigureAwait(false);
        }

        Assert.That(overlap, Is.EqualTo(1));
    }

    [Test, CancelAfter(5000)]
    public async Task ParentThatReacquiresSerializesWithANestedChild(CancellationToken ct)
    {
        // The resolution of https://blog.adamfurmanek.pl/2022/06/25/async-wandering-part-13/: the parent
        // re-acquires around its own code, which then serializes with the child as a sibling.
        var mutex = new AsyncReentrantLock();
        var childHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var childRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int childInside = 0;
        int overlap = -1;
        int parentDepth = -1;

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            Task child = Task.Run(async () => {
                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    Volatile.Write(ref childInside, 1);
                    childHolds.SetResult(true);
                    await childRelease.Task.ConfigureAwait(false);
                    Volatile.Write(ref childInside, 0);
                }
            });

            await childHolds.Task.WaitAsync(ct).ConfigureAwait(false);

            Task<AsyncReentrantLock.Releaser> parentSection = mutex.LockAsync().AsTask();
            await AsyncAssert.NeverCompletesAsync(parentSection, 100).ConfigureAwait(false);

            childRelease.SetResult(true);
            using (await parentSection.WaitAsync(ct).ConfigureAwait(false))
            {
                overlap = Volatile.Read(ref childInside);
                parentDepth = mutex.CurrentDepth;
            }

            await child.WaitAsync(ct).ConfigureAwait(false);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(overlap, Is.Zero);
            Assert.That(parentDepth, Is.EqualTo(2));
        }
    }

    [Test, CancelAfter(5000)]
    public async Task OperationAwaitingItsChildStaysAtomicWhileTheChildRunsConcurrently(CancellationToken ct)
    {
        // The challenge in the discussion of https://itnext.io/reentrant-recursive-async-lock-is-impossible-in-c-e9593f4aa38a:
        // keep the operation atomic and its child concurrent, by awaiting the child inside the hold and
        // re-acquiring around the parent's own resource access.
        var mutex = new AsyncReentrantLock();
        var operationStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var childHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var childRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int resourceInside = 0;
        int overlaps = 0;
        int operationFinished = 0;
        int outsiderSawFinished = -1;

        void EnterResource()
        {
            if (Interlocked.Increment(ref resourceInside) > 1) Interlocked.Increment(ref overlaps);
        }

        Task operation = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                Task child = Task.Run(async () => {
                    using (await mutex.LockAsync().ConfigureAwait(false))
                    {
                        EnterResource();
                        childHolds.SetResult(true);
                        await childRelease.Task.ConfigureAwait(false);
                        Interlocked.Decrement(ref resourceInside);
                    }
                });

                await childHolds.Task.ConfigureAwait(false);
                operationStarted.SetResult(true);

                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    EnterResource();
                    Interlocked.Decrement(ref resourceInside);
                }

                await child.ConfigureAwait(false);
                Volatile.Write(ref operationFinished, 1);
            }
        });

        await operationStarted.Task.WaitAsync(ct).ConfigureAwait(false);

        Task<AsyncReentrantLock.Releaser> outsider = Task.Run(() => mutex.LockAsync().AsTask());
        await AsyncAssert.NeverCompletesAsync(outsider, 100).ConfigureAwait(false);

        childRelease.SetResult(true);
        using (await outsider.WaitAsync(ct).ConfigureAwait(false))
        {
            outsiderSawFinished = Volatile.Read(ref operationFinished);
        }

        await operation.WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(overlaps, Is.Zero, "the parent's resource access overlapped its child");
            Assert.That(outsiderSawFinished, Is.EqualTo(1), "an outside caller got in before the operation finished");
        }
    }

    [Test, CancelAfter(5000)]
    public async Task SiblingsReadModifyWriteAcrossAnAwaitLosesNoUpdate(CancellationToken ct)
    {
        // Exclusion must span the whole hold, not just the code between awaits.
        const int Siblings = 8;
        var mutex = new AsyncReentrantLock();
        int counter = 0;

        async Task IncrementAsync()
        {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                int read = counter;
                await Task.Yield();
                counter = read + 1;
            }
        }

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            var siblings = new Task[Siblings];
            for (int i = 0; i < Siblings; i++)
            {
                siblings[i] = Task.Run(IncrementAsync);
            }

            await Task.WhenAll(siblings).WaitAsync(ct).ConfigureAwait(false);
        }

        Assert.That(counter, Is.EqualTo(Siblings));
    }

    [Test, CancelAfter(5000)]
    public async Task SiblingWaitingOnAnotherSiblingInsideTheLockDeadlocks(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var firstHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool firstSawSecond = false;

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            Task first = Task.Run(async () => {
                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    firstHolds.SetResult(true);
                    firstSawSecond = await Task.WhenAny(secondEntered.Task, Task.Delay(200)).ConfigureAwait(false) == secondEntered.Task;
                }
            });

            await firstHolds.Task.WaitAsync(ct).ConfigureAwait(false);

            Task second = Task.Run(async () => {
                using (await mutex.LockAsync(TimeSpan.FromMilliseconds(100)).ConfigureAwait(false))
                {
                    secondEntered.SetResult(true);
                }
            });

            await Assert.ThrowsAsync<TimeoutException>(async () => await second.ConfigureAwait(false)).WaitAsync(ct).ConfigureAwait(false);
            await first.WaitAsync(ct).ConfigureAwait(false);
        }

        Assert.That(firstSawSecond, Is.False);
    }

    [Test, CancelAfter(5000)]
    public async Task ConcurrentSiblingsSeeOnlyTheirOwnDepth(CancellationToken ct)
    {
        const int Siblings = 4;
        var mutex = new AsyncReentrantLock();
        var allQueued = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int queued = 0;
        int wrongDepths = 0;

        async Task SiblingAsync()
        {
            if (mutex.CurrentDepth != 1) Interlocked.Increment(ref wrongDepths);

            ValueTask<AsyncReentrantLock.Releaser> pending = mutex.LockAsync();
            if (Interlocked.Increment(ref queued) == Siblings) allQueued.SetResult(true);

            using (await pending.ConfigureAwait(false))
            {
                await allQueued.Task.ConfigureAwait(false);
                if (mutex.CurrentDepth != 2) Interlocked.Increment(ref wrongDepths);
            }

            if (mutex.CurrentDepth != 1) Interlocked.Increment(ref wrongDepths);
        }

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            var siblings = new Task[Siblings];
            for (int i = 0; i < Siblings; i++)
            {
                siblings[i] = Task.Run(SiblingAsync);
            }

            await Task.WhenAll(siblings).WaitAsync(ct).ConfigureAwait(false);
            Assert.That(mutex.CurrentDepth, Is.EqualTo(1));
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(wrongDepths, Is.Zero);
            Assert.That(mutex.CurrentDepth, Is.Zero);
        }
    }

    [Test, CancelAfter(10000)]
    public async Task ConcurrentTreesOfSiblingsSerializeAtEveryDepth(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var inside = new int[3];
        int violations = 0;

        async Task EnterAsync(int depth, int fanOut)
        {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                if (mutex.CurrentDepth != depth + 1 || Interlocked.Increment(ref inside[depth]) > 1)
                {
                    Interlocked.Increment(ref violations);
                }

                await Task.Yield();
                Interlocked.Decrement(ref inside[depth]);

                if (depth + 1 < inside.Length)
                {
                    var children = new Task[fanOut];
                    for (int i = 0; i < fanOut; i++)
                    {
                        children[i] = Task.Run(() => EnterAsync(depth + 1, fanOut));
                    }

                    await Task.WhenAll(children).ConfigureAwait(false);
                }
            }
        }

        var trees = new Task[4];
        for (int i = 0; i < trees.Length; i++)
        {
            trees[i] = Task.Run(() => EnterAsync(0, 3));
        }

        await Task.WhenAll(trees).WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(violations, Is.Zero);
            Assert.That(mutex.DepthsCreated, Is.EqualTo(inside.Length));
        }
    }

    [Test, CancelAfter(5000)]
    public async Task TwoInstancesTrackDepthIndependently(CancellationToken ct)
    {
        var first = new AsyncReentrantLock();
        var second = new AsyncReentrantLock();

        using (await first.LockAsync(ct).ConfigureAwait(false))
        using (await second.LockAsync(ct).ConfigureAwait(false))
        using (await first.LockAsync(ct).ConfigureAwait(false))
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.CurrentDepth, Is.EqualTo(2));
                Assert.That(second.CurrentDepth, Is.EqualTo(1));
            }
        }
    }

    [Test, CancelAfter(5000)]
    public async Task LockAsyncWithTimeoutSupportsReentrancyToo(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();

        using (await mutex.LockAsync(TimeSpan.FromSeconds(5), ct).ConfigureAwait(false))
        {
            using (await mutex.LockAsync(TimeSpan.FromSeconds(5), ct).ConfigureAwait(false))
            {
                Assert.That(mutex.CurrentDepth, Is.EqualTo(2));
            }
        }
    }

    [Test]
    public void LockAsyncRejectsNegativeTimeout()
    {
        var mutex = new AsyncReentrantLock();

#pragma warning disable VSTHRD110, CA2012, CHT008 // the call throws before returning a ValueTask
        Assert.Throws<ArgumentOutOfRangeException>(() => mutex.LockAsync(TimeSpan.FromMilliseconds(-2)));
#pragma warning restore VSTHRD110, CA2012, CHT008
    }

    [Test, CancelAfter(5000)]
    public async Task AwaitUsingReleasesAndRestoresDepth(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();

        await using (await mutex.LockAsync(ct).ConfigureAwait(false))
        {
            Assert.That(mutex.CurrentDepth, Is.EqualTo(1));
        }

        Assert.That(mutex.CurrentDepth, Is.Zero);
        using (await mutex.LockAsync(TimeSpan.Zero, ct).ConfigureAwait(false)) { }
    }

    [Test, CancelAfter(5000)]
    public async Task TimeoutThrowsAndLeavesDepthUnchanged(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var holderReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var holderRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        Task holder = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                holderReady.SetResult(true);
                await holderRelease.Task.ConfigureAwait(false);
            }
        });

        await holderReady.Task.WaitAsync(ct).ConfigureAwait(false);

        await Assert.ThrowsAsync<TimeoutException>(async () => await mutex.LockAsync(TimeSpan.FromMilliseconds(50)).ConfigureAwait(false)).WaitAsync(ct).ConfigureAwait(false);
        Assert.That(mutex.CurrentDepth, Is.Zero);

        holderRelease.SetResult(true);
        await holder.WaitAsync(ct).ConfigureAwait(false);

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            Assert.That(mutex.CurrentDepth, Is.EqualTo(1));
        }
    }

    [Test, CancelAfter(5000)]
    public async Task CancelledTopLevelAcquisitionLeavesDepthUnchanged(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var holderReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var holderRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        Task holder = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                holderReady.SetResult(true);
                await holderRelease.Task.ConfigureAwait(false);
            }
        });

        await holderReady.Task.WaitAsync(ct).ConfigureAwait(false);

        using (var cts = new CancellationTokenSource())
        {
            Task<AsyncReentrantLock.Releaser> pending = mutex.LockAsync(cts.Token).AsTask();
            cts.Cancel();
            await Assert.CatchAsync<OperationCanceledException>(async () => await pending.ConfigureAwait(false)).WaitAsync(ct).ConfigureAwait(false);
        }

        Assert.That(mutex.CurrentDepth, Is.Zero);

        holderRelease.SetResult(true);
        await holder.WaitAsync(ct).ConfigureAwait(false);

        using (await mutex.LockAsync().ConfigureAwait(false)) { }
    }

    [Test, CancelAfter(5000)]
    public async Task CancelledNestedAcquisitionLeavesDepthUnchanged(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var siblingReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var siblingRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            Task sibling = Task.Run(async () => {
                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    siblingReady.SetResult(true);
                    await siblingRelease.Task.ConfigureAwait(false);
                }
            });

            await siblingReady.Task.WaitAsync(ct).ConfigureAwait(false);

            using (var cts = new CancellationTokenSource())
            {
                Task<AsyncReentrantLock.Releaser> pending = mutex.LockAsync(cts.Token).AsTask();
                cts.Cancel();
                await Assert.CatchAsync<OperationCanceledException>(async () => await pending.ConfigureAwait(false)).WaitAsync(ct).ConfigureAwait(false);
            }

            Assert.That(mutex.CurrentDepth, Is.EqualTo(1));

            siblingRelease.SetResult(true);
            await sibling.WaitAsync(ct).ConfigureAwait(false);

            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                Assert.That(mutex.CurrentDepth, Is.EqualTo(2));
            }
        }
    }

    [Test, CancelAfter(10000)]
    public async Task NestingAfterAContendedAcquisitionSucceeds(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var winnerHasDepth1 = new TaskCompletionSource<bool>();
        var loserIsWaiting = new TaskCompletionSource<bool>();
        Exception? loserNestedResult = null;
        int loserDepthWhileHolding = -1;
        int loserDepthWhileNested = -1;

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            async Task WinnerAsync()
            {
                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    winnerHasDepth1.SetResult(true);
                    await loserIsWaiting.Task.ConfigureAwait(false);
                }
            }

            // Has to wait for depth 1, so it resumes through the contended path before nesting again.
            async Task LoserAsync()
            {
                await winnerHasDepth1.Task.ConfigureAwait(false);

                ValueTask<AsyncReentrantLock.Releaser> contended = mutex.LockAsync();
                loserIsWaiting.SetResult(true);

                using (await contended.ConfigureAwait(false))
                {
                    loserDepthWhileHolding = mutex.CurrentDepth;

                    try
                    {
                        using (await mutex.LockAsync(TimeSpan.FromMilliseconds(500)).ConfigureAwait(false))
                        {
                            loserDepthWhileNested = mutex.CurrentDepth;
                        }
                    }
                    catch (TimeoutException ex)
                    {
                        loserNestedResult = ex;
                    }
                }
            }

            await Task.WhenAll(WinnerAsync(), LoserAsync()).WaitAsync(ct).ConfigureAwait(false);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(loserNestedResult, Is.Null, "nesting after a contended acquisition must not self-deadlock");
            Assert.That(loserDepthWhileHolding, Is.EqualTo(2));
            Assert.That(loserDepthWhileNested, Is.EqualTo(3));
        }
    }

    [Test, CancelAfter(5000)]
    public async Task AsyncWrapperAroundLockAsyncHidesTheHoldFromItsCaller(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();

#pragma warning disable CHT011, CHT013 // the wrapper is the point of the test
        async ValueTask<AsyncReentrantLock.Releaser> EnterAsync() => await mutex.LockAsync().ConfigureAwait(false);
#pragma warning restore CHT011, CHT013

        using (await EnterAsync().ConfigureAwait(false))
        {
            Assert.That(mutex.CurrentDepth, Is.Zero);
            await Assert.ThrowsAsync<TimeoutException>(async () => await mutex.LockAsync(TimeSpan.FromMilliseconds(50)).ConfigureAwait(false)).WaitAsync(ct).ConfigureAwait(false);
        }
    }

    [Test, CancelAfter(5000)]
    public async Task OrphanedFireAndForgetChildFallsBackToParentDepth(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var parentReleased = new TaskCompletionSource<bool>();
        int observedDepthAfterChildAcquire = -1;

        Task childTask;
        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            childTask = Task.Run(async () => {
                await parentReleased.Task.ConfigureAwait(false);

                using (await mutex.LockAsync().ConfigureAwait(false))
                {
                    observedDepthAfterChildAcquire = mutex.CurrentDepth;
                }
            });
        }

        parentReleased.SetResult(true);
        await childTask.WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(observedDepthAfterChildAcquire, Is.EqualTo(1));
            Assert.That(mutex.DepthsCreated, Is.EqualTo(1), "depth 1 should never be touched");
        }
    }

    [Test, CancelAfter(5000)]
    public async Task OrphanedGrandchildDoesNotRunConcurrentlyWithUnrelatedHolder(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var unrelatedHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var orphanDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int unrelatedInside = 0;
        int overlap = -1;
        Task orphan = Task.CompletedTask;

        async Task ParentAsync()
        {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                orphan = Task.Run(async () => {
                    await unrelatedHolds.Task.ConfigureAwait(false);
                    using (await mutex.LockAsync().ConfigureAwait(false))
                    {
                        overlap = Volatile.Read(ref unrelatedInside);
                    }

                    orphanDone.SetResult(true);
                });
            }
        }

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            await ParentAsync().ConfigureAwait(false);
        }

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            Volatile.Write(ref unrelatedInside, 1);
            unrelatedHolds.SetResult(true);
            await Task.WhenAny(orphanDone.Task, Task.Delay(500)).ConfigureAwait(false);
            Volatile.Write(ref unrelatedInside, 0);
        }

        await orphan.WaitAsync(ct).ConfigureAwait(false);

        Assert.That(overlap, Is.Zero, "an orphan two levels deep acquired while an unrelated flow held the lock");
    }

    [Test, CancelAfter(5000)]
    public async Task LockStaysHeldWhileANestedFireAndForgetHolderRuns(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var childHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var childRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        AsyncReentrantLock.Releaser outer = await mutex.LockAsync().ConfigureAwait(false);

        Task child = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                childHolds.SetResult(true);
                await childRelease.Task.ConfigureAwait(false);
            }
        });

        await childHolds.Task.WaitAsync(ct).ConfigureAwait(false);
        outer.Dispose();

        Task<AsyncReentrantLock.Releaser> next = mutex.LockAsync(TimeSpan.FromSeconds(2)).AsTask();
        await AsyncAssert.NeverCompletesAsync(next, 100).ConfigureAwait(false);

        childRelease.SetResult(true);
        await child.WaitAsync(ct).ConfigureAwait(false);

        using (await next.WaitAsync(ct).ConfigureAwait(false))
        {
            Assert.That(mutex.CurrentDepth, Is.EqualTo(1));
        }
    }

    [Test, CancelAfter(5000)]
    public async Task NestedFireAndForgetHolderCanNestAgainAfterItsParentReleases(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var childHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var parentReleased = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int innerDepth = -1;

        AsyncReentrantLock.Releaser outer = await mutex.LockAsync().ConfigureAwait(false);

        Task child = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                childHolds.SetResult(true);
                await parentReleased.Task.ConfigureAwait(false);
                using (await mutex.LockAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false))
                {
                    innerDepth = mutex.CurrentDepth;
                }
            }
        });

        await childHolds.Task.WaitAsync(ct).ConfigureAwait(false);
        outer.Dispose();
        Task<AsyncReentrantLock.Releaser> next = mutex.LockAsync().AsTask();
        parentReleased.SetResult(true);
        await child.WaitAsync(ct).ConfigureAwait(false);

        using (await next.WaitAsync(ct).ConfigureAwait(false))
        {
            Assert.That(innerDepth, Is.EqualTo(3));
        }
    }

    [Test, CancelAfter(5000)]
    public async Task DeferredReleasesCascadeThroughEveryReleasedLevel(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var childHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var childRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        AsyncReentrantLock.Releaser outer = await mutex.LockAsync().ConfigureAwait(false);
        AsyncReentrantLock.Releaser nested = await mutex.LockAsync().ConfigureAwait(false);

        Task child = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                childHolds.SetResult(true);
                await childRelease.Task.ConfigureAwait(false);
            }
        });

        await childHolds.Task.WaitAsync(ct).ConfigureAwait(false);
        nested.Dispose();
        outer.Dispose();

        Task<AsyncReentrantLock.Releaser> next = mutex.LockAsync().AsTask();
        await AsyncAssert.NeverCompletesAsync(next, 100).ConfigureAwait(false);

        childRelease.SetResult(true);
        await child.WaitAsync(ct).ConfigureAwait(false);

        using (await next.WaitAsync(ct).ConfigureAwait(false))
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(mutex.CurrentDepth, Is.EqualTo(1));
                Assert.That(mutex.DepthsCreated, Is.EqualTo(3));
            }
        }
    }

    [Test, CancelAfter(5000)]
    public async Task OrphanQueuedBehindASiblingWaitsAtTopLevelOnceItsParentReleases(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var siblingHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var siblingRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var orphanQueued = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var orphanDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int unrelatedInside = 0;
        int overlap = -1;
        int orphanDepth = -1;

        AsyncReentrantLock.Releaser parent = await mutex.LockAsync().ConfigureAwait(false);

        Task sibling = Task.Run(async () => {
            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                siblingHolds.SetResult(true);
                await siblingRelease.Task.ConfigureAwait(false);
            }
        });

        await siblingHolds.Task.WaitAsync(ct).ConfigureAwait(false);

        // Validates its claim on the parent now, then waits for depth 1 behind the sibling.
        Task orphan = Task.Run(async () => {
            ValueTask<AsyncReentrantLock.Releaser> pending = mutex.LockAsync();
            orphanQueued.SetResult(true);
            using (await pending.ConfigureAwait(false))
            {
                overlap = Volatile.Read(ref unrelatedInside);
                orphanDepth = mutex.CurrentDepth;
            }

            orphanDone.SetResult(true);
        });

        await orphanQueued.Task.WaitAsync(ct).ConfigureAwait(false);
        parent.Dispose();

        Task<AsyncReentrantLock.Releaser> unrelated = mutex.LockAsync().AsTask();
        siblingRelease.SetResult(true);

        using (await unrelated.WaitAsync(ct).ConfigureAwait(false))
        {
            Volatile.Write(ref unrelatedInside, 1);
            await Task.WhenAny(orphanDone.Task, Task.Delay(300)).ConfigureAwait(false);
            Volatile.Write(ref unrelatedInside, 0);
        }

        await Task.WhenAll(sibling, orphan).WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(overlap, Is.Zero, "the orphan ran while an unrelated flow held the lock");
            Assert.That(orphanDepth, Is.EqualTo(1), "the orphan should have acquired at top level");
        }
    }

    [Test, CancelAfter(5000)]
    public async Task LeafAtTopLevelExcludesOtherCallers(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();

        AsyncReentrantLock.Releaser leaf = await mutex.LockLeafAsync().ConfigureAwait(false);
        Task<AsyncReentrantLock.Releaser> other = Task.Run(() => mutex.LockAsync().AsTask());
        await AsyncAssert.NeverCompletesAsync(other, 100).ConfigureAwait(false);

        leaf.Dispose();

        using (await other.WaitAsync(ct).ConfigureAwait(false))
        {
            Assert.That(mutex.DepthsCreated, Is.EqualTo(1));
        }
    }

    [Test, CancelAfter(5000)]
    public async Task NestedLeafSerializesWithSiblingsAtItsDepth(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            AsyncReentrantLock.Releaser leaf = await mutex.LockLeafAsync().ConfigureAwait(false);
            Task<AsyncReentrantLock.Releaser> sibling = Task.Run(() => mutex.LockAsync().AsTask());
            await AsyncAssert.NeverCompletesAsync(sibling, 100).ConfigureAwait(false);

            leaf.Dispose();

            using (await sibling.WaitAsync(ct).ConfigureAwait(false))
            {
                Assert.That(mutex.DepthsCreated, Is.EqualTo(2));
            }
        }
    }

    [Test, CancelAfter(5000)]
    public async Task LeafLeavesCurrentDepthUnchanged(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();

        using (await mutex.LockLeafAsync(ct).ConfigureAwait(false))
        {
            Assert.That(mutex.CurrentDepth, Is.Zero);
        }

        using (await mutex.LockAsync(ct).ConfigureAwait(false))
        {
            using (await mutex.LockLeafAsync(ct).ConfigureAwait(false))
            {
                Assert.That(mutex.CurrentDepth, Is.EqualTo(1));
            }

            Assert.That(mutex.CurrentDepth, Is.EqualTo(1));
        }

        Assert.That(mutex.CurrentDepth, Is.Zero);
    }

    [Test, CancelAfter(5000)]
    public async Task LockStaysHeldWhileANestedLeafRuns(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var childHolds = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var childRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        AsyncReentrantLock.Releaser outer = await mutex.LockAsync().ConfigureAwait(false);

        Task child = Task.Run(async () => {
            using (await mutex.LockLeafAsync().ConfigureAwait(false))
            {
                childHolds.SetResult(true);
                await childRelease.Task.ConfigureAwait(false);
            }
        });

        await childHolds.Task.WaitAsync(ct).ConfigureAwait(false);
        outer.Dispose();

        Task<AsyncReentrantLock.Releaser> next = mutex.LockAsync(TimeSpan.FromSeconds(2)).AsTask();
        await AsyncAssert.NeverCompletesAsync(next, 100).ConfigureAwait(false);

        childRelease.SetResult(true);
        await child.WaitAsync(ct).ConfigureAwait(false);

        using (await next.WaitAsync(ct).ConfigureAwait(false))
        {
            Assert.That(mutex.CurrentDepth, Is.EqualTo(1));
        }
    }

    [Test, CancelAfter(5000)]
    public async Task OrphanedLeafFallsBackToTopLevel(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        var parentReleased = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task child;

        using (await mutex.LockAsync().ConfigureAwait(false))
        {
            child = Task.Run(async () => {
                await parentReleased.Task.ConfigureAwait(false);
                using (await mutex.LockLeafAsync().ConfigureAwait(false))
                {
                }
            });
        }

        AsyncReentrantLock.Releaser holder = await mutex.LockAsync().ConfigureAwait(false);
        parentReleased.SetResult(true);
        await AsyncAssert.NeverCompletesAsync(child, 100).ConfigureAwait(false);

        holder.Dispose();
        await child.WaitAsync(ct).ConfigureAwait(false);

        Assert.That(mutex.DepthsCreated, Is.EqualTo(1));
    }

    [Test, CancelAfter(5000)]
    public async Task LeafRespectsMaxDepth(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock(AsyncReentrantLock.DefaultDepthLocksCapacity, AsyncReentrantLock.DefaultDepthLocksCapacity);
        var releasers = new List<AsyncReentrantLock.Releaser>();

        for (int i = 0; i < AsyncReentrantLock.DefaultDepthLocksCapacity; i++)
        {
            releasers.Add(await mutex.LockAsync(ct).ConfigureAwait(false));
        }

#pragma warning disable VSTHRD110, CA2012, CHT008 // the call throws before returning a ValueTask
        Assert.Throws<InvalidOperationException>(() => mutex.LockLeafAsync());
#pragma warning restore VSTHRD110, CA2012, CHT008

        for (int i = releasers.Count - 1; i >= 0; i--)
        {
            releasers[i].Dispose();
        }

        Assert.That(mutex.CurrentDepth, Is.Zero);
    }

    [Test, CancelAfter(10000)]
    public async Task ConcurrentMixedLeafAndNestedCallersNeverOverlap(CancellationToken ct)
    {
        var mutex = new AsyncReentrantLock();
        int insideTop = 0;
        int insideNested = 0;
        int violations = 0;

        void Enter(ref int inside)
        {
            if (Interlocked.Increment(ref inside) > 1)
            {
                Interlocked.Increment(ref violations);
            }
        }

        async Task NestedAsync(bool leaf)
        {
            using (leaf ? await mutex.LockLeafAsync().ConfigureAwait(false) : await mutex.LockAsync().ConfigureAwait(false))
            {
                Enter(ref insideNested);
                await Task.Delay(2, ct).ConfigureAwait(false);
                Interlocked.Decrement(ref insideNested);
            }
        }

        async Task TreeAsync(int i)
        {
            if (i % 3 == 0)
            {
                using (await mutex.LockLeafAsync().ConfigureAwait(false))
                {
                    Enter(ref insideTop);
                    await Task.Delay(2, ct).ConfigureAwait(false);
                    Interlocked.Decrement(ref insideTop);
                }

                return;
            }

            using (await mutex.LockAsync().ConfigureAwait(false))
            {
                Enter(ref insideTop);
                await Task.WhenAll(NestedAsync(true), NestedAsync(false), NestedAsync(true)).ConfigureAwait(false);
                Interlocked.Decrement(ref insideTop);
            }
        }

        var trees = new Task[12];
        for (int i = 0; i < trees.Length; i++)
        {
            int index = i;
            trees[i] = Task.Run(() => TreeAsync(index));
        }

        await Task.WhenAll(trees).WaitAsync(ct).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(violations, Is.Zero);
            Assert.That(mutex.CurrentDepth, Is.Zero);
        }
    }

    [Test]
    public void DisposingADefaultReleaser()
    {
        AsyncReentrantLock.Releaser releaser = default;

#if DEBUG
        Assert.Throws<InvalidOperationException>(releaser.Dispose);
#else
        Assert.DoesNotThrow(releaser.Dispose);
#endif
    }

    [Test]
    public void DefaultReleasersAreEqual()
    {
        var first = default(AsyncReentrantLock.Releaser);
        var second = default(AsyncReentrantLock.Releaser);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Is.EqualTo(second));
            Assert.That(first == second, Is.True);
            Assert.That(first.GetHashCode(), Is.Zero);
        }
    }

    [Test]
    public async Task PreCancelledTokenTakesFreeLock()
    {
        var mutex = new AsyncReentrantLock();
        var token = new CancellationToken(true);

        Task<AsyncReentrantLock.Releaser> outer = mutex.LockAsync(TimeSpan.Zero, token).AsTask();
        Assert.That(outer.Status, Is.EqualTo(TaskStatus.RanToCompletion));
        (await outer.ConfigureAwait(false)).Dispose();

        Task<AsyncReentrantLock.Releaser> leaf = mutex.LockLeafAsync(TimeSpan.Zero, token).AsTask();
        Assert.That(leaf.Status, Is.EqualTo(TaskStatus.RanToCompletion));
        (await leaf.ConfigureAwait(false)).Dispose();
    }
}

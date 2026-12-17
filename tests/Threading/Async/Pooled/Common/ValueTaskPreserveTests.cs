// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

using Threading.Tests.Pools;

namespace Threading.Tests.Async.Pooled.Common;

#pragma warning disable CHT001 // ValueTask awaited multiple times - intentionally testing misuse behavior

using CryptoHives.Foundation.Threading.Pools;
using NUnit.Framework;
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

/// <summary>
/// Tests for <see cref="ValueTask.Preserve"/>.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class ValueTaskPreserveTests
{
#if RUNTIME_ASYNC
    private const string RuntimeAsyncDropsPreservedStore =
        "Known runtime-async failure: a ValueTask local assigned from a call and then awaited with ConfigureAwait reads default afterwards, see https://github.com/dotnet/runtime/issues/139321";
#endif

    public enum Backing
    {
        Value,
        CompletedTask,
        CompletedPooledSource,
        PendingTask,
    }

    private const int ConcurrentAwaiters = 8;

    private static readonly Backing[] s_backings = [Backing.Value, Backing.CompletedTask, Backing.CompletedPooledSource, Backing.PendingTask];

    [Test]
    public async Task PreserveCompletedValueTaskReturnsCompletedTask()
    {
        ValueTask vt = default;
        ValueTask preserved = vt.Preserve();

        Assert.That(preserved.IsCompleted, Is.True);
        await preserved.ConfigureAwait(false);
    }

    [Test]
    public async Task PreservePendingGetAwaiterReturnsResult()
    {
        var tcs = new TaskCompletionSource<bool>();
        ValueTask vt = new(tcs.Task);
        ValueTask preserved = vt.Preserve();

        Assert.That(preserved.IsCompleted, Is.False);

        tcs.SetResult(true);
        await preserved.ConfigureAwait(false);

        Assert.That(preserved.IsCompleted, Is.True);
    }

    [Test]
    public async Task PreservePendingValueTaskReturnsTask()
    {
        var tcs = new TaskCompletionSource<bool>();
        ValueTask vt = new(tcs.Task);
        ValueTask preserved = vt.Preserve();

        Assert.That(preserved.IsCompleted, Is.False);

        tcs.SetResult(true);
        await preserved.ConfigureAwait(false);
        Assert.That(preserved.IsCompleted, Is.True);
    }

    [Test]
    public async Task PreserveCanBeAwaitedMultipleTimes()
    {
        ValueTask vt = default;
        ValueTask preserved = vt.Preserve();

        await preserved.ConfigureAwait(false);
        await preserved.ConfigureAwait(false);
        await preserved.ConfigureAwait(false);
    }

    [Test]
    public async Task PreserveGenericCompletedValueTaskReturnsCompletedTask()
    {
        ValueTask<int> vt = new(42);
        ValueTask<int> preserved = vt.Preserve();

        Assert.That(preserved.IsCompleted, Is.True);
        int result = await preserved.ConfigureAwait(false);
        Assert.That(result, Is.EqualTo(42));
    }

    [Test]
    public async Task PreserveGenericPendingValueTaskReturnsTask()
    {
        var tcs = new TaskCompletionSource<int>();
        ValueTask<int> vt = new(tcs.Task);
        ValueTask<int> preserved = vt.Preserve();

        Assert.That(preserved.IsCompleted, Is.False);

        tcs.SetResult(123);
        int result = await preserved.ConfigureAwait(false);
        Assert.That(result, Is.EqualTo(123));
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test]
    public async Task PreserveGenericCanBeAwaitedMultipleTimes()
    {
        ValueTask<int> vt = new(99);
        ValueTask<int> preserved = vt.Preserve();

        int r1 = await preserved.ConfigureAwait(false);
        int r2 = await preserved.ConfigureAwait(false);
        int r3 = await preserved.ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r1, Is.EqualTo(99));
            Assert.That(r2, Is.EqualTo(99));
            Assert.That(r3, Is.EqualTo(99));
        }
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test, CancelAfter(1000)]
    public async Task PreservePooledSourceCompletedCanBeAwaitedMultipleTimes()
    {
        using var pool = new TestObjectPool<int>();
        PooledManualResetValueTaskSource<int> source = pool.GetPooledWaiter(null);
        source.SetResult(42);

        var vt = new ValueTask<int>(source, source.Version);
        ValueTask<int> preserved = vt.Preserve();

        // should not throw when awaited multiple times
        int r1 = await preserved.ConfigureAwait(false);
        int r2 = await preserved.ConfigureAwait(false);
        int r3 = await preserved.ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r1, Is.EqualTo(42));
            Assert.That(r2, Is.EqualTo(42));
            Assert.That(r3, Is.EqualTo(42));
        }

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test, CancelAfter(1000)]
    public async Task PreservePooledSourcePendingCanBeAwaitedMultipleTimes()
    {
        using var pool = new TestObjectPool<int>();
        PooledManualResetValueTaskSource<int> source = pool.GetPooledWaiter(null);

        var vt = new ValueTask<int>(source, source.Version);
        ValueTask<int> preserved = vt.Preserve();

        Assert.That(preserved.IsCompleted, Is.False);

        // Complete the source
        source.SetResult(99);

        // should not throw when awaited multiple times
        int r1 = await preserved.ConfigureAwait(false);
        int r2 = await preserved.ConfigureAwait(false);
        int r3 = await preserved.ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r1, Is.EqualTo(99));
            Assert.That(r2, Is.EqualTo(99));
            Assert.That(r3, Is.EqualTo(99));
        }

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test, CancelAfter(1000)]
    public async Task PreservePooledSourceDoesNotThrowAfterPoolReturn([Values] bool continueOnCapturedContext)
    {
        using var pool = new TestObjectPool<string>();
        PooledManualResetValueTaskSource<string> source = pool.GetPooledWaiter(null);

        var vt = new ValueTask<string>(source, source.Version);
        ValueTask<string> preserved = vt.Preserve();

        // Complete the source - this will return it to the pool after GetResult
        source.SetResult("hello");

        // first await consumes the original and returns to pool
        string r1 = await preserved.ConfigureAwait(continueOnCapturedContext);

        // subsequent awaits should still work because Preserve() captured the result
        string r2 = await preserved.ConfigureAwait(continueOnCapturedContext);
        string r3 = await preserved.ConfigureAwait(continueOnCapturedContext);

#pragma warning disable CHT010 // ValueTask captured in lambda or closure
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await vt.ConfigureAwait(continueOnCapturedContext)).ConfigureAwait(false);
#pragma warning restore CHT010 // ValueTask captured in lambda or closure
        await Assert.ThrowsAsync<InvalidOperationException>(vt.AsTask).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r1, Is.EqualTo("hello"));
            Assert.That(r2, Is.EqualTo("hello"));
            Assert.That(r3, Is.EqualTo("hello"));
        }

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test, CancelAfter(1000)]
    public async Task PreservePooledSourceWithExceptionCanBeAwaitedMultipleTimes()
    {
        using var pool = new TestObjectPool<int>();
        PooledManualResetValueTaskSource<int> source = pool.GetPooledWaiter(null);

        var vt = new ValueTask<int>(source, source.Version);
        ValueTask<int> preserved = vt.Preserve();

        // Set exception
        source.SetException(new InvalidOperationException("Test exception"));

#pragma warning disable CHT010 // ValueTask captured in lambda or closure
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await vt.ConfigureAwait(false)).ConfigureAwait(false);
#pragma warning restore CHT010 // ValueTask captured in lambda or closure
        await Assert.ThrowsAsync<InvalidOperationException>(vt.AsTask).ConfigureAwait(false);

        // should throw the same exception each time
        var ex1 = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await preserved.ConfigureAwait(false)).ConfigureAwait(false);
        var ex2 = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await preserved.ConfigureAwait(false)).ConfigureAwait(false);
        var ex3 = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await preserved.ConfigureAwait(false)).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ex1!.Message, Is.EqualTo("Test exception"));
            Assert.That(ex2!.Message, Is.EqualTo("Test exception"));
            Assert.That(ex3!.Message, Is.EqualTo("Test exception"));
        }

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test, CancelAfter(1000)]
    public async Task OriginalPooledSourceThrowsOnMultipleAwaitWithoutPreserve()
    {
        using var pool = new TestObjectPool<int>();
        PooledManualResetValueTaskSource<int> source = pool.GetPooledWaiter(null);
        source.SetResult(42);

        var vt = new ValueTask<int>(source, source.Version);

        // first await works
        int result = await vt.ConfigureAwait(false);
        Assert.That(result, Is.EqualTo(42));

        // second await throws because the source was consumed and returned to pool
#pragma warning disable CHT010 // ValueTask captured in lambda or closure
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await vt.ConfigureAwait(false)).ConfigureAwait(false);
#pragma warning restore CHT010 // ValueTask captured in lambda or closure

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    [Test, CancelAfter(1000)]
    public async Task PreservePooledNonGenericSourceCanBeAwaitedMultipleTimes()
    {
        using var pool = new TestObjectPool<bool>();
        PooledManualResetValueTaskSource<bool> source = pool.GetPooledWaiter(null);

        // Create non-generic ValueTask from generic source
        var vtGeneric = new ValueTask<bool>(source, source.Version);
        var vt = new ValueTask(vtGeneric.AsTask());
        ValueTask preserved = vt.Preserve();

        Assert.That(preserved.IsCompleted, Is.False);

        // Complete the source
        source.SetResult(true);

        // should not throw when awaited multiple times
        await preserved.ConfigureAwait(false);
        await preserved.ConfigureAwait(false);
        await preserved.ConfigureAwait(false);

        Assert.That(pool.ActiveCount, Is.Zero);
    }

    // The consumption patterns below stay literal in each test body: handing the local to a helper
    // copies it, and the runtime-async failure only shows on the local itself.

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedAwaitedThenAwaitedAgainReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        int r1 = await preserved.ConfigureAwait(false);
        int r2 = await preserved.ConfigureAwait(false);

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedAwaitedWithContextThenAwaitedAgainReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        int r1 = await preserved.ConfigureAwait(true);
        int r2 = await preserved.ConfigureAwait(true);

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedAwaitedThenPlainAwaitReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        int r1 = await preserved.ConfigureAwait(false);
#pragma warning disable CA2007 // the plain await is the case under test
        int r2 = await preserved;
#pragma warning restore CA2007

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedAwaitedThenResultReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        int r1 = await preserved.ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r1, Is.EqualTo(42));
            Assert.That(preserved.IsCompletedSuccessfully, Is.True);
#pragma warning disable CHT005 // a completed, preserved ValueTask may be read; CHT005 does not exempt preserved locals
            Assert.That(preserved.Result, Is.EqualTo(42));
#pragma warning restore CHT005
        }
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedAwaitedThenGetResultReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        int r1 = await preserved.ConfigureAwait(false);
        int r2 = preserved.GetAwaiter().GetResult();

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedAwaitedThenAsTaskReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        int r1 = await preserved.ConfigureAwait(false);
        int r2 = await preserved.AsTask().ConfigureAwait(false);

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedOfEarlierLocalAwaitedTwiceReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> original = Create(backing, pool);
        ValueTask<int> preserved = original.Preserve();
        int r1 = await preserved.ConfigureAwait(false);
        int r2 = await preserved.ConfigureAwait(false);

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedPlainAwaitedThenConfiguredAwaitReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
#pragma warning disable CA2007 // the plain await is the case under test
        int r1 = await preserved;
#pragma warning restore CA2007
        int r2 = await preserved.ConfigureAwait(false);

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test]
    public async Task PreservedNonGenericKeepsItsTaskAfterConfiguredAwait()
    {
        Task task = Task.Run(async () => await Task.Yield());
        ValueTask preserved = CreateNonGeneric(task).Preserve();
        await preserved.ConfigureAwait(false);

        Assert.That(preserved.AsTask(), Is.SameAs(task));
    }

    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedWithKeepAliveBeforeConfiguredAwaitReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        // A call the compiler cannot remove; an unused assignment or an empty statement is dropped in Release.
        GC.KeepAlive(pool);
        int r1 = await preserved.ConfigureAwait(false);
        int r2 = await preserved.ConfigureAwait(false);

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedAwaitedTwiceWithoutConfigureAwaitReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
#pragma warning disable CA2007 // the plain awaits are the case under test
        int r1 = await preserved;
        int r2 = await preserved;
#pragma warning restore CA2007

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

    [Test, TestCaseSource(nameof(s_backings))]
    public async Task AsTaskLocalCanBeAwaitedMultipleTimes(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        Task<int> task = Create(backing, pool).AsTask();
        int r1 = await task.ConfigureAwait(false);
        int r2 = await task.ConfigureAwait(false);

        Assert.That((r1, r2), Is.EqualTo((42, 42)));
    }

    [Test, TestCaseSource(nameof(s_backings)), CancelAfter(5000)]
    public async Task PreservedCopiesCanBeAwaitedConcurrently(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        var awaiters = new Task<int>[ConcurrentAwaiters];
        for (int i = 0; i < awaiters.Length; i++)
        {
            awaiters[i] = AwaitTwiceOnThreadPool(preserved);
        }

        int[] results = await Task.WhenAll(awaiters).ConfigureAwait(false);

        Assert.That(results, Is.All.EqualTo(84));
    }

    [Test, CancelAfter(5000)]
    public async Task PreservedPendingCopiesCanBeAwaitedConcurrentlyBeforeCompletion()
    {
        var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        ValueTask<int> preserved = new ValueTask<int>(tcs.Task).Preserve();
        var awaiters = new Task<int>[ConcurrentAwaiters];
        for (int i = 0; i < awaiters.Length; i++)
        {
            awaiters[i] = AwaitTwiceOnThreadPool(preserved);
        }

        Assert.That(Array.TrueForAll(awaiters, t => !t.IsCompleted), Is.True);
        tcs.SetResult(42);
        int[] results = await Task.WhenAll(awaiters).ConfigureAwait(false);

        Assert.That(results, Is.All.EqualTo(84));
    }

    [Test, TestCaseSource(nameof(s_backings)), CancelAfter(5000)]
    public async Task PreservedCapturedByLambdasCanBeAwaitedConcurrently(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        var awaiters = new Task<int>[ConcurrentAwaiters];
        for (int i = 0; i < awaiters.Length; i++)
        {
            awaiters[i] = Task.Run(async () => {
                int r1 = await preserved.ConfigureAwait(false);
                int r2 = await preserved.ConfigureAwait(false);
                return r1 + r2;
            });
        }

        int[] results = await Task.WhenAll(awaiters).ConfigureAwait(false);

        Assert.That(results, Is.All.EqualTo(84));
    }

    [Test, TestCaseSource(nameof(s_backings))]
    public async Task PreservedCapturedLocalAwaitedTwiceReturnsResult(Backing backing)
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> preserved = Create(backing, pool).Preserve();
        Func<ValueTask<int>> capture = () => preserved;
        int r1 = await preserved.ConfigureAwait(false);
        int r2 = await preserved.ConfigureAwait(false);
        int r3 = await capture().ConfigureAwait(false);

        Assert.That((r1, r2, r3), Is.EqualTo((42, 42, 42)));
    }

#if RUNTIME_ASYNC
    [Ignore(RuntimeAsyncDropsPreservedStore)]
#endif
    [Test, CancelAfter(1000)]
    public async Task OriginalPooledSourceThrowsOnSecondDirectAwait()
    {
        using var pool = new TestObjectPool<int>();
        ValueTask<int> vt = Create(Backing.CompletedPooledSource, pool);
        int r1 = await vt.ConfigureAwait(false);

        Exception? thrown = null;
        try
        {
            _ = await vt.ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            thrown = ex;
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r1, Is.EqualTo(42));
            Assert.That(thrown, Is.Not.Null);
        }
    }

    private static async Task<int> AwaitTwiceOnThreadPool(ValueTask<int> preserved)
    {
        await Task.Yield();
        int r1 = await preserved.ConfigureAwait(false);
        int r2 = await preserved.ConfigureAwait(false);
        return r1 + r2;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ValueTask CreateNonGeneric(Task task) => new(task);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ValueTask<int> Create(Backing backing, TestObjectPool<int> pool)
    {
        switch (backing)
        {
            case Backing.Value:
                return new ValueTask<int>(42);
            case Backing.CompletedTask:
                return new ValueTask<int>(Task.FromResult(42));
            case Backing.CompletedPooledSource:
                PooledManualResetValueTaskSource<int> source = pool.GetPooledWaiter(null);
                source.SetResult(42);
                return new ValueTask<int>(source, source.Version);
            case Backing.PendingTask:
                return new ValueTask<int>(Task.Run(async () => {
                    await Task.Yield();
                    return 42;
                }));
            default:
                throw new ArgumentOutOfRangeException(nameof(backing));
        }
    }
}

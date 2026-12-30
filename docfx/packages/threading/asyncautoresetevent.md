# AsyncAutoResetEvent

**Namespace:** `CryptoHives.Foundation.Threading.Async.Pooled` · [API reference](xref:CryptoHives.Foundation.Threading.Async.Pooled.AsyncAutoResetEvent)

## Overview

`AsyncAutoResetEvent` is a pooled async version of `AutoResetEvent` that uses `ValueTask` to minimize memory allocations in high-throughput scenarios. It provides allocation-free async signaling by reusing pooled `IValueTaskSource` instances.

## Key Features

- **Zero-allocation waits**: Uses pooled `IValueTaskSource<bool>` instances
- **Local waiter optimization**: First queued waiter uses a pre-allocated local waiter to avoid allocations under low contention
- **ValueTask-based API**: Low-allocation async operations
- **Cancellation support**: Full `CancellationToken` support for queued waiters. Allocation free registration for .NET versions >= 6.0.
- **Timeout support**: Direct `WaitAsync(TimeSpan)` overload — no `Task` conversion required. Allocates only one `TimeProvider` per contended timed wait; disposed automatically.
- **Thread-safe**: All operations are thread-safe
- **FIFO queue**: Waiters are released in first-in-first-out order

## Known Issues

- When `RunContinuationAsynchronously` is `true`, storing the `Task` from `AsTask()` before signaling causes significant performance degradation due to forced asynchronous completion. Always await the `ValueTask` directly when possible.

## Constructor

```csharp
public AsyncAutoResetEvent(
    bool initialState = false,
    bool runContinuationAsynchronously = true,
    IGetPooledManualResetValueTaskSource<bool>? pool = null)
```

### Parameters

- `initialState`: The initial state of the event (default: `false`)
- `runContinuationAsynchronously`: Controls whether continuations are forced to run asynchronously (default: `true`)
- `pool`: Optional custom source provider implementing `IGetPooledManualResetValueTaskSource<bool>` which supplies pooled `PooledManualResetValueTaskSource<bool>` instances (helps avoid allocations under contention). You may pass a `ValueTaskSourceObjectPool<bool>` or a custom provider that implements the interface.

## Properties

### IsSet

```csharp
public bool IsSet { get; }
```

Gets whether this event is currently in the signaled state. A successful `WaitAsync()` consumes the signal (auto-reset semantics) and returns `false` after a wait consumes the signal.

`IsSet` only **peeks** — two callers reading it can both proceed on a single signal. When the answer decides *who* does the work, use [`TryWait()`](#trywait) instead, which consumes the signal exactly as a completed `WaitAsync()` would.

### RunContinuationAsynchronously

```csharp
public bool RunContinuationAsynchronously { get; set; }
```

Controls how continuations are executed when the event is signaled:
- `true` (default): Continuations queue to the thread pool, preventing the signaling thread from being blocked
- `false`: Continuations may execute synchronously on the signaling thread

**Performance Warning**: When `true`, storing `AsTask()` results before signaling causes severe performance degradation (10x-100x slower) because the underlying value task source must create a `Task` wrapper that forces asynchronous completion.

> Note: The implementation exposes an internal property `InternalWaiterInUse` used by tests to detect whether the fast-path local waiter is currently held. This is not part of the public API surface for consumers.

## Methods

### WaitAsync

```csharp
public ValueTask WaitAsync(CancellationToken cancellationToken = default)
```

Asynchronously waits for the event to be signaled.

**Behavior**:
- If the event is currently signaled the call returns a completed `ValueTask` (synchronous, zero-allocation) and the event is immediately reset.
- Otherwise the call enqueues a pooled waiter and returns a `ValueTask` that completes when signaled.

**Parameters**:
- `cancellationToken` - Optional cancellation token. If the token is already cancelled and the event is not signaled, the method returns a canceled `ValueTask`; a signaled event completes without observing the token (see [Already-Cancelled Tokens](index.md#already-cancelled-tokens)). When a waiter is queued, the token is registered and a later cancellation will complete that waiter with an `OperationCanceledException`.

**Returns**: A `ValueTask` that completes when the event is signaled.

**Throws**:
- `OperationCanceledException` - If the operation is canceled via the cancellation token while queued

**Important**: The returned `ValueTask` can only be awaited or converted to `Task` **once**. Additional attempts throw `InvalidOperationException`.

**Examples**:

```csharp
// Direct await (recommended)
await _event.WaitAsync(ct);

// Single AsTask() with multiple awaits (allowed for Task)
Task t = _event.WaitAsync().AsTask();
await t;
await t;  // OK - Task may be awaited multiple times

// BAD: Multiple ValueTask awaits
ValueTask vt = _event.WaitAsync();
await vt;
await vt;  // Throws InvalidOperationException!
```

### WaitAsync (timeout)

```csharp
public ValueTask WaitAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
```

Asynchronously waits for the event to be signaled, or throws `TimeoutException` if the timeout elapses first.

**Parameters**:
- `timeout` — The maximum time to wait. Pass `Timeout.InfiniteTimeSpan` to wait indefinitely (delegates to `WaitAsync()` without allocation).

**Returns**: A `ValueTask` that completes when the event is signaled.

**Throws**:
- `TimeoutException` — If the timeout elapses before the event is signaled.
- `OperationCanceledException` — If the operation is canceled via the cancellation token.
- `ArgumentOutOfRangeException` — If `timeout` is negative and not equal to `Timeout.InfiniteTimeSpan`.

**Allocation notes**:

| Scenario | TimeProvider allocated? |
|---|---|
| Event already signaled | No |
| `Timeout.InfiniteTimeSpan` | No |
| `TimeSpan.Zero` and not signaled | No (immediate exception) |
| Finite positive timeout | Yes — one instance, disposed on await |

**Examples**:

```csharp
// Preferred: direct timeout await — no Task conversion
await _event.WaitAsync(TimeSpan.FromSeconds(5));

// Previously required — now unnecessary:
// await _event.WaitAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

// Infinite timeout delegates to WaitAsync() — no timer allocation
await _event.WaitAsync(Timeout.InfiniteTimeSpan);
```

### Allocation Behavior

Immediate waits are completely allocation-free using atomic operations. When the event is contended, waiting without a timeout is allocation-free on .NET 6.0+ (using `UnsafeRegister` for cancellation), while older frameworks may allocate for cancellation registration. Specifying a finite timeout allocates a timer that is automatically disposed when the operation completes. Exception and task allocations occur only if a timeout actually elapses or cancellation is triggered; successful acquisitions are otherwise allocation-free. Pooled `IValueTaskSource<bool>` instances are reused to minimize allocation pressure across repeated operations.

### TryWait

```csharp
public bool TryWait()
```

Attempts to consume a pending signal without waiting.

**Returns**: `true` if a signal was pending and has now been consumed by this caller; `false` if the event was not set.

Synchronous and non-throwing by design: unlike `WaitAsync(TimeSpan.Zero)`, a failed attempt never allocates an exception or a faulted `ValueTask` — there is nothing to await in the first place.

This **consumes** the signal exactly as a completed `WaitAsync()` would, which is what separates it from `IsSet`: that property only peeks, and two callers reading it can both proceed on one signal. Prefer `TryWait()` whenever the answer decides who does the work.

**Example**:

```csharp
// Drain any already-signaled work without suspending
while (_event.TryWait())
{
    ProcessOnePendingItem();
}
```

### Set

```csharp
public void Set()
```

Signals the event, releasing **one** waiting waiter if any are queued. If no waiters are queued the event is set to a signaled state so that the next `WaitAsync()` completes synchronously.

### PulseAll

```csharp
public void PulseAll()
```

Signals all currently queued waiters. If no waiters are queued the event becomes signaled so that the next `WaitAsync()` completes synchronously. This method is useful when broadcasting a single notification to all waiters.

### (Internal) Reset

The implementation provides an internal `Reset()` helper used in tests/benchmarks to clear the signaled flag. Consumers typically do not call a reset on an auto-reset event since each `Set()` releases a single waiter.

### TryReset

```csharp
public bool TryReset()
```

Implements `IResettable` to allow returning this instance to a `DefaultObjectPool<AsyncAutoResetEvent>`.

**Behavior**:
- Attempts to acquire the internal spin lock. If the lock is already held (a concurrent `Set()` or `WaitAsync()` is in progress), the method returns `false` immediately and the pool discards the instance.
- If the lock is acquired and waiters are currently queued, the method returns `false` — the instance is still in active use and must not be recycled.
- If the lock is acquired and no waiters are queued, the signaled flag is cleared and the local waiter is reset; the method returns `true`.

**Thread Safety**: `TryReset()` is safe to call concurrently with other operations. It will simply return `false` if the instance is in use.

**Example**:

```csharp
// Using AsyncAutoResetEvent with an object pool; PoolFactory is in the CryptoHives.Foundation.Memory package
ObjectPool<AsyncAutoResetEvent> pool = PoolFactory.CreatePool(
    create: () => new AsyncAutoResetEvent(),
    reset: x => x.TryReset());

var ev = pool.Get();
try
{
    await ev.WaitAsync(ct);
}
finally
{
    pool.Return(ev); // calls TryReset() internally
}
```

## Cancellation Notes

- Cancellation is supported for queued waiters. The token is only registered when the waiter is enqueued (fast-path avoids registration). When cancelled, the waiter completes with an `OperationCanceledException` and is removed from the internal queue.
- Passing cancellation tokens for hot-path contended waits does not add allocation overhead for .NET versions >= 6.0. If a token is already canceled before calling `WaitAsync` and the event is not signaled, the method returns a canceled `ValueTask` (which may allocate a `Task` wrapper on some frameworks).

## Thread Safety

**Thread-safe**. All public methods are thread-safe and can be called concurrently.

## Performance Characteristics

- **Set()**: O(1) operation
- **PulseAll()**: O(n) for n waiters
- **WaitAsync()**: O(1) when signaled, otherwise enqueues waiter
- **Memory**: Zero allocations when waiters can be satisfied from the local waiter or the configured pool; allocations happen only when the pool is exhausted or when cancellation registrations/Task wrappers are required.

## Benchmark Results

The benchmarks compare various `AsyncAutoResetEvent` implementations:

- PooledAsyncAutoResetEvent: The pooled implementation from this library
- ProtoPromiseAsyncAutoResetEvent: The implementation from the Proto.Promises.Threading library which uses custom awaiter and cancelation tokens
- RefImplAsyncAutoResetEvent: The reference `TaskCompletionSource`-based implementation from Stephen Toub's blog, which does not support cancellation tokens
- NitoAsyncAutoResetEvent: The implementation from Nito.AsyncEx library
- DotNextAsyncAutoResetEvent (net10.0 and later): The implementation from the DotNext.Threading library
- AutoResetEvent: The .NET built-in `AutoResetEvent` which lacks the async API

### Set Operation Benchmark

Measures the performance of signaling the event when no waiters are queued. There is no contention and no allocation cost in all implementations.

[View live Set benchmark results and trend history →](benchmark-trends/index.html#platform=windows-x64-amd-ryzen-5-7600x&family=AsyncAutoReset&method=Set&mode=trend)

### Set Then Wait Benchmark

Measures the pattern where the event is set before a waiter arrives (synchronous completion path).
For the pooled implementation this is the fast path and an immediate return from WaitAsync is possible. There is no contention and no allocation cost in all implementations.

[View live Set Then Wait benchmark results and trend history →](benchmark-trends/index.html#platform=windows-x64-amd-ryzen-5-7600x&family=AsyncAutoReset&method=SetThenWait&mode=trend)

### Wait Then Set Benchmark

Measures the pattern where a waiter is queued before the event is signaled (asynchronous completion path) with varying contention levels (Iterations).
Each iteration level is also measured with a default and a cancellable token to show the overhead of cancellation support.
Due to the different behavior of the pooled implementations with AsTask(), ValueTask and the RunContinuationAsynchronously flag, these variations are measured separately.
The RefImpl and Nito implementations do not have the RunContinuationAsynchronously option and always complete asynchronously.
ProtoPromise is now included as an additional low-allocation competitor and is often the fastest published implementation for the wait-then-set pattern. The caveat of the ProtoPromise library is the custom implementation of Promises as replacement for ValueTask and the custom cancellation tokens. The RefImpl implementation is also sometimes the fastest despite a memory allocation per waiter for a TaskCompletionSource. Also it does not support cancellation tokens and is out of contest for cancellable waits.
The Nito.AsyncEx implementation uses a custom waiter type and allocates memory per waiter in any contested wait, beside being a lot slower than the pooled implementation.
The pooled implementation starts to allocate memory only when the pool is exhausted (high contention), when the ValueTask is converted to Task by AsTask() or when cancellable tokens are used in legacy .NET versions prior to .NET 6 (due to registration overhead).

[View live Wait Then Set benchmark results and trend history →](benchmark-trends/index.html#platform=windows-x64-amd-ryzen-5-7600x&family=AsyncAutoReset&method=WaitThenSet&mode=trend)

### Benchmark Analysis

**Key Findings:**

1. **Synchronous Completion**: When the event is already signaled, `WaitAsync()` completes synchronously with zero allocations, matching or exceeding `Nito.AsyncEx` performance.

2. **Pooled Waiter Advantage**: The local waiter optimization ensures the first queued waiter incurs no allocation. Under typical producer-consumer patterns, this covers the common case even though ProtoPromise can currently win some throughput-only comparisons.

3. **Memory Efficiency**: Compared to `TaskCompletionSource`-based implementations, the pooled approach significantly reduces GC pressure in high-frequency signaling scenarios. For fined tuned approaches, the memory allocations can be zeroed out entirely.

4. **AsTask() Overhead**: When `RunContinuationAsynchronously=true`, calling `AsTask()` before signaling introduces significant overhead. Always await `ValueTask` directly when possible.

**When to Choose AsyncAutoResetEvent:**

- Producer-consumer patterns with frequent signaling
- Scenarios where memory allocation is a concern
- High-throughput event-driven architectures

## Auto-Reset Behavior

After each `Set()` call:
1. If waiters exist: Release **one** waiter, event returns to non-signaled state
2. If no waiters: Event becomes signaled, next `WaitAsync()` completes immediately and resets

```csharp
var evt = new AsyncAutoResetEvent(false);

// No waiters
evt.Set(); // Event is now signaled

// Next wait completes immediately
await evt.WaitAsync(); // Completes synchronously, event resets

// Subsequent waits block
await evt.WaitAsync(); // Blocks until next Set()
```

## Best Practices

### Use for producer-consumer

```csharp
public class WorkQueue<T>
{
    private readonly ConcurrentQueue<T> _items = new();
    private readonly AsyncAutoResetEvent _itemReady = new(false);

    public void Enqueue(T item)
    {
        _items.Enqueue(item);
        _itemReady.Set();
    }

    // For a single consumer. Signals are not counted, so it empties the queue after each one.
    public async Task ConsumeAsync(Func<T, Task> process, CancellationToken ct = default)
    {
        while (true)
        {
            await _itemReady.WaitAsync(ct);
            while (_items.TryDequeue(out T? item))
            {
                await process(item);
            }
        }
    }
}
```

### Always await `ValueTask` directly when possible

```csharp
// Good: Direct await
await _event.WaitAsync();

// Good: Immediate AsTask()
await _event.WaitAsync().AsTask();
```

### Use a custom pool when high contention is expected

Provide a larger object pool to avoid temporary allocations when many waiters are queued simultaneously.

### Don't store `AsTask()` before signaling (when `RunContinuationAsynchronously == true`)

Storing the `Task` result of `AsTask()` before `Set()` forces an asynchronous completion path that can be much slower. Prefer awaiting the `ValueTask` directly.

### Don't await `ValueTask` multiple times

```csharp
ValueTask vt = _event.WaitAsync();
await vt;
await vt; // throws InvalidOperationException
```

### Use `WaitAsync(TimeSpan)` for timed waits

Avoid the `AsTask().WaitAsync(timeout)` pattern — it forces a `Task` allocation and may cause the 10x–100x slowdown described above. Use the direct timeout overload instead:

```csharp
// Good: direct timeout, ValueTask stays allocation-light
try
{
    await _event.WaitAsync(TimeSpan.FromSeconds(2));
    ProcessSignal();
}
catch (TimeoutException)
{
    HandleTimeout();
}

// Bad: allocates Task, may degrade performance under RunContinuationAsynchronously=true
await _event.WaitAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
```

## Common Patterns

(Examples omitted - see `asyncmanualresetevent.md` for manual-reset patterns and broadcasting examples.)

## See Also

- [Threading Package Overview](index.md)
- [AsyncManualResetEvent](asyncmanualresetevent.md) - Manual-reset event variant
- [AsyncReaderWriterLock](asyncreaderwriterlock.md) - Async reader-writer lock
- [AsyncLock](asynclock.md) - Async mutual exclusion lock
- [AsyncKeyedLock](asynckeyedlock.md) - Per-key async exclusion
- [AsyncCountdownEvent](asynccountdownevent.md) - Async countdown event
- [AsyncBarrier](asyncbarrier.md) - Async barrier synchronization primitive
- [AsyncSemaphore](asyncsemaphore.md) - Async semaphore primitive
- [AsyncConditionVariable](asyncconditionvariable.md) - Wait until a condition guarded by an AsyncLock holds
- [AsyncExchange](asyncexchange.md) - Two-party value rendezvous
- [Benchmarks](benchmarks.md) - Benchmark description

---

© 2026 The Keepers of the CryptoHives

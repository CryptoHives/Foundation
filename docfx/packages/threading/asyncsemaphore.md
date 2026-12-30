# AsyncSemaphore

A pooled, allocation-free async semaphore that limits concurrent access using ValueTask-based waiters.

## Overview

`AsyncSemaphore` is an async-compatible semaphore that allows a configurable number of concurrent operations. It uses pooled `IValueTaskSource` instances to minimize allocations in high-throughput scenarios.

## Usage

### Basic Usage

```csharp
using CryptoHives.Foundation.Threading.Async.Pooled;

private readonly AsyncSemaphore _semaphore = new AsyncSemaphore(3);

public async Task AccessLimitedResourceAsync(CancellationToken ct)
{
    await _semaphore.WaitAsync(ct);
    try
    {
        // Max 3 concurrent tasks can access this section
        await AccessResourceAsync();
    }
    finally
    {
        _semaphore.Release();
    }
}
```

### Rate Limiting

```csharp
private readonly AsyncSemaphore _rateLimiter = new AsyncSemaphore(5);

public async Task<T> RateLimitedOperationAsync<T>(Func<Task<T>> operation, CancellationToken ct)
{
    await _rateLimiter.WaitAsync(ct);
    try
    {
        return await operation();
    }
    finally
    {
        _rateLimiter.Release();
    }
}
```

## Constructor

```csharp
public AsyncSemaphore(
    int initialCount,
    bool runContinuationAsynchronously = true,
    IGetPooledManualResetValueTaskSource<bool>? pool = null)
```

| Parameter | Description |
|-----------|-------------|
| `initialCount` | The initial number of available permits. Must be non-negative. |
| `runContinuationAsynchronously` | If true (default), continuations run on the thread pool. |
| `pool` | Optional custom pool for ValueTaskSource instances. |

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `CurrentCount` | `int` | Gets the current number of available permits. |
| `RunContinuationAsynchronously` | `bool` | Gets or sets whether continuations run asynchronously. |

## Methods

### WaitAsync

```csharp
public ValueTask WaitAsync(CancellationToken cancellationToken = default)
```

Asynchronously waits to acquire a permit from the semaphore.

### WaitAsync (timeout)

```csharp
public ValueTask WaitAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
```

Asynchronously waits to acquire a permit, or throws `TimeoutException` if the timeout elapses first.

**Parameters**:
- `timeout` — The maximum time to wait. Pass `Timeout.InfiniteTimeSpan` to wait indefinitely.

**Returns**: A `ValueTask` that completes when a permit is acquired.

**Throws**:
- `TimeoutException` — If the timeout elapses before a permit becomes available.
- `OperationCanceledException` — If the operation is canceled via the cancellation token.
- `ArgumentOutOfRangeException` — If `timeout` is negative and not equal to `Timeout.InfiniteTimeSpan`.

**Allocation notes**:

| Scenario | TimeProvider allocated? |
|---|---|
| Permit immediately available | No |
| `Timeout.InfiniteTimeSpan` | No |
| `TimeSpan.Zero` and no permit | No (immediate exception) |
| Finite positive timeout | Yes — one instance, disposed on await |

**Example**:

```csharp
try
{
    await _semaphore.WaitAsync(TimeSpan.FromSeconds(5));
    try
    {
        await DoWorkAsync();
    }
    finally
    {
        _semaphore.Release();
    }
}
catch (TimeoutException)
{
    // Permit was not available within 5 seconds
    HandleTimeout();
}
```

### TryWait

```csharp
public bool TryWait()
```

Attempts to acquire a permit without waiting.

**Returns**: `true` if a permit was acquired — in which case the caller must `Release()` it exactly once; `false` if no permit was available.

Synchronous and non-throwing by design: unlike `WaitAsync(TimeSpan.Zero)`, a failed attempt never allocates an exception or a faulted `ValueTask` — there is nothing to await in the first place. Use it wherever exhaustion is an expected outcome rather than an exceptional one — a rate limiter, or a bounded queue that reports "busy" instead of throwing.

**Example**:

```csharp
public bool TryHandle(Request request)
{
    if (!_semaphore.TryWait())
    {
        return false; // at capacity — shed load
    }

    try
    {
        Process(request);
    }
    finally
    {
        _semaphore.Release();
    }

    return true;
}
```

### Allocation Behavior

Immediate acquisitions are completely allocation-free using atomic operations. When the semaphore is contended, waiting without a timeout is allocation-free on .NET 6.0+ (using `UnsafeRegister` for cancellation), while older frameworks may allocate for cancellation registration. Specifying a finite timeout allocates a timer that is automatically disposed when the operation completes. Exception and task allocations occur only if a timeout actually elapses or cancellation is triggered; successful acquisitions are otherwise allocation-free. Pooled `IValueTaskSource<bool>` instances are reused to minimize allocation pressure across repeated lock operations.

### Release

```csharp
public void Release()
public void Release(int releaseCount)
```

Releases one or more permits back to the semaphore.

## Performance

- **O(1)** acquisition when permits are available
- **FIFO** queue for waiters when no permits are available
- **Zero allocations** on the fast path (uncontended)
- Pooled ValueTaskSource instances for waiters

## Benchmark Results

The following benchmarks compare `AsyncSemaphore` against `SemaphoreSlim`, `Nito.AsyncEx.AsyncSemaphore`, `Proto.Promises.Threading.AsyncSemaphore` and a Task based reference implementation.
One benchmark measures an uncontended acquisition and release, the other one waiters that queue behind the permits.

### Single Wait/Release Benchmark

Measures the performance of acquiring and releasing a single permit. In the current published results, ProtoPromise is slightly faster than the pooled implementation on raw uncontended throughput, while the pooled implementation preserves the same `ValueTask`-first design and behavior used across this library.

[View live Single Wait/Release benchmark results and trend history →](benchmark-trends/index.html#platform=windows-x64-amd-ryzen-5-7600x&family=AsyncSemaphore&method=WaitRelease&mode=trend)

### Multiple Waiters Benchmark

Takes all permits, queues further waiters behind them, then releases the permits until every waiter has completed. It runs with one and with several permits, and with a varying number of queued waiters.

[View live Multiple Waiters benchmark results and trend history →](benchmark-trends/index.html#platform=windows-x64-amd-ryzen-5-7600x&family=AsyncSemaphore&method=Multiple&mode=trend)

### Benchmark Analysis

**Key Findings:**

1. **Fast Path Performance**: When permits are available, `AsyncSemaphore` completes synchronously with zero allocations, providing excellent performance for uncontended scenarios even though ProtoPromise currently posts the best published raw throughput.

2. **Contention Handling**: Under contention, the pooled `IValueTaskSource` approach reduces allocation pressure compared to `SemaphoreSlim.WaitAsync()`.

3. **Memory Efficiency**: The local waiter optimization ensures the first queued waiter incurs no allocation, with subsequent waiters benefiting from pool reuse.

4. **ValueTask Advantage**: Returning `ValueTask` instead of `Task` avoids allocations when permits are immediately available.

**When to Choose AsyncSemaphore:**

- Rate limiting scenarios with frequent permit acquisition
- Connection pooling where semaphore operations are hot paths
- High-throughput scenarios where allocation pressure matters

**Comparison with SemaphoreSlim:**

`SemaphoreSlim` is a mature, well-tested synchronization primitive in the .NET BCL. Choose `AsyncSemaphore` when:
- You need lower allocation overhead in high-frequency scenarios
- Your application is allocation-sensitive
- You want consistent `ValueTask`-based APIs across your codebase

## Comparison with SemaphoreSlim

| Feature | AsyncSemaphore | SemaphoreSlim |
|---------|----------------|---------------|
| Allocation overhead | Minimal (pooled) | Higher (per wait) |
| ValueTask support | Native | Via WaitAsync |
| Cancellation | Full support | Full support |
| Timeout support | Direct `WaitAsync(TimeSpan)` | Via `WaitAsync(int)` / CT |
| Non-blocking attempt | `TryWait()` — synchronous, never throws | `Wait(0)` — synchronous, or `WaitAsync(0)` |
| Performance | Optimized | Standard |

## Best Practices

### Use `WaitAsync(TimeSpan)` for timed acquisitions

```csharp
try
{
    await _semaphore.WaitAsync(TimeSpan.FromSeconds(2));
    await DoWorkAsync();
    _semaphore.Release();
}
catch (TimeoutException)
{
    // No permit available within the timeout
    HandleTimeout();
}
```

### Use `TryWait()` for opportunistic, load-shedding paths

```csharp
if (_semaphore.TryWait())
{
    try { DoWork(); }
    finally { _semaphore.Release(); }
}
else
{
    // No permit — report busy, drop, or fall back
}
```

`TryWait()` never waits and never allocates. Prefer it over `WaitAsync(TimeSpan.Zero)` unless the call site already needs a `ValueTask` to compose with — the zero-timeout overload signals a miss by throwing `TimeoutException`.

## See Also

- [Threading Package Overview](index.md)
- [AsyncAutoResetEvent](asyncautoresetevent.md) - Auto-reset event variant
- [AsyncManualResetEvent](asyncmanualresetevent.md) - Manual-reset event variant
- [AsyncReaderWriterLock](asyncreaderwriterlock.md) - Async reader-writer lock
- [AsyncLock](asynclock.md) - Async mutual exclusion lock
- [AsyncKeyedLock](asynckeyedlock.md) - Per-key async exclusion
- [AsyncCountdownEvent](asynccountdownevent.md) - Async countdown event
- [AsyncBarrier](asyncbarrier.md) - Async barrier synchronization primitive
- [AsyncConditionVariable](asyncconditionvariable.md) - Wait until a condition guarded by an AsyncLock holds
- [AsyncExchange](asyncexchange.md) - Two-party value rendezvous
- [Benchmarks](benchmarks.md) - Benchmark description

---

© 2026 The Keepers of the CryptoHives

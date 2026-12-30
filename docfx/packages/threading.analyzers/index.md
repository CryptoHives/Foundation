---
title: Threading.Analyzers Package
_description: CryptoHives.Foundation.Threading.Analyzers — Roslyn analyzers and code fixes (CHT001–CHT013) that catch ValueTask misuse at compile time. Ships separately from the Threading package.
---

# CryptoHives.Foundation.Threading.Analyzers

## Overview

Roslyn analyzers and code fixes that catch common `ValueTask` misuse at compile time. These analyzers help developers avoid subtle bugs and performance issues when working with `ValueTask` and the pooled async primitives in the CryptoHives Threading library.

## Installation

```bash
dotnet add package CryptoHives.Foundation.Threading.Analyzers
```

Or add to your project file:

```xml
<PackageReference Include="CryptoHives.Foundation.Threading.Analyzers" Version="*" PrivateAssets="all" />
```

## Diagnostic Rules

| ID | Severity | Description |
|----|----------|----------|
| [CHT001](CHT001.md) | Error | ValueTask consumed multiple times (await, AsTask, Preserve, GetResult) |
| [CHT002](CHT002.md) | Warning | ValueTask.GetAwaiter().GetResult() used (blocking) |
| [CHT003](CHT003.md) | Warning | ValueTask stored in field |
| [CHT005](CHT005.md) | Warning | ValueTask.Result accessed directly |
| [CHT007](CHT007.md) | Info | AsTask() stored before signaling (performance) |
| [CHT008](CHT008.md) | Warning | ValueTask not awaited or consumed |
| [CHT009](CHT009.md) | Info | `SemaphoreSlim(1, 1)` used as async lock; replace with `AsyncLock` |
| [CHT010](CHT010.md) | Warning | ValueTask captured in lambda/closure |
| [CHT011](CHT011.md) | Warning | `async` method only forwards an awaited ValueTask |
| [CHT012](CHT012.md) | Info | `async` ValueTask wrapper boxes a state machine when it suspends |
| [CHT013](CHT013.md) | Warning | `async` method returns an `AsyncReentrantLock` releaser, hiding the hold from its caller |

## Quick Reference

### Anti-Patterns Detected

```csharp
// CHT001: Multiple await (Error)
ValueTask vt = GetValueTask();
await vt;
await vt; // Error: already consumed

// CHT002: Blocking with GetAwaiter().GetResult() (Warning)
ValueTask vt = GetValueTask();
vt.GetAwaiter().GetResult(); // Warning: undefined behavior

// CHT003: Stored in field (Warning)
private ValueTask _task; // Warning: may be consumed multiple times

// CHT001 also covers repeated AsTask(): converting twice consumes twice (Error)
ValueTask vt = GetValueTask();
var t1 = vt.AsTask();
var t2 = vt.AsTask(); // Error: already consumed

// CHT005: Direct .Result access (Warning)
ValueTask<int> vt = GetValueTask();
int result = vt.Result; // Warning: undefined behavior

// CHT007: AsTask() stored before signaling (Info)
Task t = GetValueTask().AsTask(); // Info: may cause perf degradation
DoSomething();
await t;

// CHT008: Not consumed (Warning)
GetValueTask(); // Warning: result not awaited

// CHT009: SemaphoreSlim(1,1) as async lock (Info)
private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1); // Info: consider AsyncLock
```

### Correct Patterns

```csharp
// Single await - correct
await GetValueTask();

// Store, then single await - correct
ValueTask vt = GetValueTask();
await vt;

// Use Preserve() for safe multiple consumption (built-in on most platforms)
ValueTask vt = GetValueTask();
ValueTask preserved = vt.Preserve();
await preserved;
await preserved; // Safe!

// Use AsTask() once, store Task - correct (all platforms)
Task t = GetValueTask().AsTask();
await t;
await t; // Task can be awaited multiple times

// Pass Task to WhenAll - correct
await Task.WhenAll(
    GetValueTask().AsTask(),
    GetValueTask().AsTask()
);

// Explicit discard - correct
_ = GetValueTask();
```

## Code Fixes

The analyzer package includes automatic code fixes for most diagnostics:

| Diagnostic | Available Fixes |
|------------|-----------------|
| CHT001 | Convert to AsTask() at declaration, Use Preserve() |
| CHT002 | Convert to await, Use AsTask() before GetAwaiter().GetResult() |
| CHT003 | Change field type to Task |
| CHT005 | Convert to await, Use AsTask().Result |
| CHT007 | Await ValueTask directly |
| CHT008 | Add await, Explicitly discard with _ = |
| CHT009 | Replace with AsyncLock |
| CHT010 | Convert to AsTask() at declaration, Use Preserve() |
| CHT011 | Remove async and return the ValueTask directly |
| CHT012 | Pool the state machine box (offered only on .NET 6+; a partial mitigation) |
| CHT013 | None; return the ValueTask from LockAsync directly (the CHT011 fix does this when it applies) |

## The Preserve() Method

### Built-in Preserve()

The `ValueTask.Preserve()` is available on all platforms.

```csharp
ValueTask vt = GetValueTask();
ValueTask preserved = vt.Preserve(); // Returns ValueTask that can be awaited multiple times

await preserved;
await preserved; // Safe!
```

On .NET 11.0 with runtime-async, a local assigned from a call such as `Preserve()` and then awaited with `ConfigureAwait(…)` reads `default` after that first await ([dotnet/runtime#139321](https://github.com/dotnet/runtime/issues/139321)). Until a fixed runtime ships, make the first await a plain `await`, or use `AsTask()`.


## Configuration

### Suppressing Diagnostics

You can suppress specific diagnostics using standard methods:

```csharp
// Pragma directive
#pragma warning disable CHT002
valueTask.GetAwaiter().GetResult();
#pragma warning restore CHT002

// SuppressMessage attribute
[SuppressMessage("Usage", "CHT002")]
public void Method() { }
```

### .editorconfig

Configure rule severity in `.editorconfig`:

```ini
# Make CHT007 a warning instead of info
dotnet_diagnostic.CHT007.severity = warning

# Disable CHT003 entirely
dotnet_diagnostic.CHT003.severity = none
```

## Relation to CA2012

The .NET SDK's [CA2012](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca2012) covers part of the same ground as CHT001, CHT005 and CHT008: a `ValueTask` consumed twice, its result read before it is known to be complete, or one that is ignored. With both enabled, the same line can be reported by each, so keep whichever you prefer for those cases. The other rules have no CA2012 counterpart.

## See Also

- [CryptoHives.Foundation.Threading Package](../threading/index.md)
- [ValueTask Best Practices](https://devblogs.microsoft.com/dotnet/understanding-the-whys-whats-and-whens-of-valuetask/)
- [CA2012: Use ValueTasks correctly](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca2012)
- [ValueTask.Preserve() API Reference](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.valuetask.preserve)

---

© 2026 The Keepers of the CryptoHives

## Threading Benchmarks

This page documents how the benchmarks are executed which are included in the Threading library.

### Overview

BenchmarkDotNet is used for microbenchmarks. Benchmarks live under `tests/Threading/Benchmarks/Pooled/<Primitive>/`, one folder per primitive, and can be executed with the BenchmarkSwitcher entry point at `tests/Common/Main.cs`.

### Viewing Benchmark Results

Published results live in the interactive benchmark trends dashboard below rather than static per-platform pages. The dashboard loads a small SQLite database client-side (no server) and lets you pick platform, primitive family, and operation, plotting every matching implementation as its own line — including a scaling-by-contention view and trend-over-time comparisons. The single-run views — the table and the scaling chart — take any recorded run from the Run picker, not just the newest. Because `platform` is a free-form value in the database, results from any contributor's machine can appear side by side, not just a fixed set of CI hosts.

<iframe src="benchmark-trends/index.html" style="width:100%; height:900px; border:1px solid var(--border-color, #ddd); border-radius:6px;" loading="lazy" title="Threading benchmark trends dashboard"></iframe>

[Open the dashboard in its own page →](benchmark-trends/index.html)

### Library Matrix

Which library implements which primitive, and which one measured fastest in a given run — the
trends dashboard above answers "how does this one primitive compare over time"; this answers
"across everything we benchmark, who supports what, and who wins."

<iframe src="benchmark-trends/matrix.html" style="width:100%; height:700px; border:1px solid var(--border-color, #ddd); border-radius:6px;" loading="lazy" title="Threading library matrix"></iframe>

[Open the matrix in its own page →](benchmark-trends/matrix.html)

### Speed Differences

How far apart competing implementations of the same primitive typically land: a heatmap of each
library's ratio to the fastest ranked implementation per primitive.

<iframe src="benchmark-trends/speed-diff.html" style="width:100%; height:1100px; border:1px solid var(--border-color, #ddd); border-radius:6px;" loading="lazy" title="Threading speed differences"></iframe>

[Open the speed differences page in its own page →](benchmark-trends/speed-diff.html)

### Recording a benchmark run

Recorded runs live on the orphan **`benchmarks`** branch, one directory per run:

```
threading/<code-commit>/<platform>/<framework>[-<run-config>]/
    run.json          what the numbers measure, and against which library versions
    machine-spec.md   the machine and runtime they were measured on
    <scenario>.md     one report per benchmark class
```

A run is keyed by the commit its binaries were built from, not by the commit that records it. Two machines measuring the same build therefore land in one run directory as two platform directories, which is what makes a cross-platform comparison possible at all.

The framework level below that does the same job for target frameworks: the same commit on the same machine under net10.0 and net8.0 is two runs, so the Table view can put them side by side exactly as it does two platforms. Pass `-Framework` to `run-benchmarks.ps1` and the matching `-TargetFramework` to `update-benchmark-docs.ps1`. A single run covering several runtimes at once (`-Runtimes "net8.0, net10.0"`) works too and needs neither: BenchmarkDotNet emits a `Runtime` column when the runtime varies, and each row is recorded against its own framework.

A run that varies more than the framework is a run configuration of its own and gets its own directory, `<framework>-<run-config>`. `run-benchmarks.ps1` names it from its switches: `classic-async` for `-NoRuntimeAsync` on net11.0 and later, `isa-<tier>` for `-DisableIsa`, named after the tier the masked run actually measures (`isa-avx2` for `-DisableIsa AVX512`), and `inprocess` for an empty `-Runtimes`. Such a run writes to its own `BenchmarkDotNet.Artifacts/<run-config>/` directory, together with a `run-config.json` that records the settings, the commit built and when the run started. Record it with `-RunConfig <run-config>`, as the script prints at the end; the settings are copied into `run.json`, and the dashboards list it as a build of its own beside the default one.

Run the benchmarks locally first (see below), then write the reports into a worktree of that branch:

```powershell
git worktree add ../foundation-bench benchmarks
.\scripts\update-benchmark-docs.ps1 -Project Threading -DestDir ../foundation-bench/threading
```

`update-benchmark-docs.ps1` derives a platform id from the report's machine-spec preamble (override with `-PlatformId` for self-reported machines) and writes `run.json`, taking the code commit from `run-config.json`, or from `HEAD` for a run without one — pass `-CodeCommit` to override it. It never commits or pushes: review the result and commit in that worktree when the run is worth keeping.

It also records the version of every third-party library the run measured against, read from the benchmark project's resolved NuGet graph. The dashboard shows that version in each point's tooltip, and marks any compared row whose library differs between the two runs — a series can step because the library it measures shipped a release, independently of any change here. Pass `-TargetFramework` if the benchmarks did not run on the default `net11.0`.

Pushing the branch does not republish the site on its own. The dashboard database is generated at build time rather than committed, so a new run becomes visible only when the docs workflow runs again — and a push to `benchmarks` cannot start it, because GitHub only runs workflows that exist in the pushed branch and that orphan branch carries no `.github/`. Publish it deliberately with `gh workflow run docfx.yml`, or let the next push to `main` pick it up.

### Rebuilding the dashboard database

`benchmark-history.sqlite` is a derived artifact, not a tracked file: it can be reproduced from the archive at any time. The docs workflow builds it, and so can you:

```powershell
.\scripts\build-trends-database.ps1          # from the committed branch, via a throwaway worktree
.\scripts\build-trends-database.ps1 -Archive ../foundation-bench   # including runs you have not committed
```

`.\scripts\run-docfx.ps1` does this for you before building, so the local site always has data.

### Included benchmark suites

Benchmarking contention is tricky and not all possible scenarios can be covered.
The included benchmarks try uncontested and contested scenarios:

- Run with no contention (single waiter) to measure baseline overhead.
- Run with multiple concurrent waiters to measure contention behavior. The number of waiters is increased to measure memory allocations and execution time.
- All pooled implementations are tested with cancellable and default CancellationTokens.
- For the pooled implementations, variations with AsTask() and await are separately benchmarked to capture the overhead.
- Newer comparison sets include ProtoPromise, Microsoft.VisualStudio.Threading and DotNext.Threading where the corresponding primitive exists and can be exercised fairly on the target framework.
- Some implementations are benchmarked for scale but are **not fair contestants** for the "fastest" comparison, and the [library matrix](benchmark-trends/matrix.html) and [speed differences](benchmark-trends/speed-diff.html) views mark them **`n/c` (non-competing)** — shown, but excluded from the `★` / the `1.00x` baseline:
  - the vendored `RefImpl` reference implementations (`TaskCompletionSource`-based; no cancellation token, no timeout, no pooling — they allocate per call);
  - DotNext's `AsyncExclusiveLock` and reader-writer lock in the lock families — they have no disposable releaser, so the benchmark body does measurably less work per acquire/release than the `using`-scope competitors;
  - `System`'s blocking `AutoResetEvent` / `ManualResetEvent` / `Barrier` / `ReaderWriterLockSlim` — their benchmark measures a blocking wait, not an awaited one.
- Some .NET built-in primitives (e.g. SemaphoreSlim) do not have async wait APIs and hence may not qualify to be tested in a single benchmark function because they would require multiple threads to emulate the tested behavior.

### Run benchmarks locally

From repository root:

- Using the provided scripts:

  ```powershell
  # Run all benchmarks
  .\scripts\run-benchmarks.ps1 -Project Threading

  # Filter to specific benchmarks
  .\scripts\run-benchmarks.ps1 -Project Threading -Filter "*AsyncLock*"

  # Run on another framework and runtime (the default is net11.0)
  .\scripts\run-benchmarks.ps1 -Project Threading -Framework net10.0 -Runtimes net10.0

  # Build net11.0 with compiler-generated state machines instead of runtime async
  .\scripts\run-benchmarks.ps1 -Project Threading -NoRuntimeAsync

  # Run each case in three processes, to average out per-process effects
  .\scripts\run-benchmarks.ps1 -Project Threading -LaunchCount 3

  # List available benchmarks
  .\scripts\run-benchmarks.ps1 -Project Threading -List
  ```

  Or using the cmd wrapper:

  ```cmd
  scripts\run-benchmarks.cmd -Project Threading -Filter "*AsyncLock*"
  ```

- Or run BenchmarkSwitcher directly:

  ```cmd
  cd tests\Threading
  dotnet run -c Release --framework net11.0 -- --runtimes net11.0 --filter "*AsyncLock*"
  ```

Notes:
- Use `Release` builds for meaningful results.
- All benchmarks are also run as tests in NUnit to validate correctness.
- The test runner disables some BenchmarkDotNet validators because the test assembly references NUnit; keep the provided `ManualConfig` in `tests/Common/Main.cs`.
- BenchmarkDotNet switches to the High performance power plan for the run and restores the previous plan afterwards; `-PowerPlan` overrides it. Close other applications for more stable results.
- Benchmarks are non-parallelizable; run them on an otherwise idle machine for stable output.

### Where results appear

When run locally in `Release` mode, BenchmarkDotNet writes results and artifacts to:
- `tests/Threading/BenchmarkDotNet.Artifacts/results/`

After running benchmarks, see "Recording a benchmark run" above for how to record a run into the archive so it appears in the published dashboard.

### Adding a new benchmark

1. Add a new `Benchmark` class under `tests/Threading/Benchmarks/Pooled/<Primitive>/`, following existing patterns there.
2. Include `[Benchmark]` methods and `[GlobalSetup]` where needed.
3. Add a `[Params]` or `FixtureArgs` entry if parameterized runs are required.
4. Run locally and inspect generated artifacts in `tests/Threading/BenchmarkDotNet.Artifacts/results/`.
5. Once the results look right, record the run into the archive (see "Recording a benchmark run" above). A new benchmark class also needs an entry in `scripts/update-benchmark-docs.ps1`, which maps report file names onto the archive's scenario names.

## See Also

- [Threading Package Overview](index.md)
- [AsyncAutoResetEvent](asyncautoresetevent.md) - Auto-reset event variant
- [AsyncManualResetEvent](asyncmanualresetevent.md) - Manual-reset event variant
- [AsyncReaderWriterLock](asyncreaderwriterlock.md) - Async reader-writer lock
- [AsyncLock](asynclock.md) - Async mutual exclusion lock
- [AsyncKeyedLock](asynckeyedlock.md) - Async per-key exclusive lock
- [AsyncReentrantLock](asyncreentrantlock.md) - Async exclusive lock with reentrancy (experimental)
- [AsyncCountdownEvent](asynccountdownevent.md) - Async countdown event
- [AsyncBarrier](asyncbarrier.md) - Async barrier synchronization primitive
- [AsyncSemaphore](asyncsemaphore.md) - Async semaphore primitive
- [AsyncConditionVariable](asyncconditionvariable.md) - Wait-until-condition paired with a lock
- [AsyncExchange](asyncexchange.md) - Two-party value rendezvous

---

© 2026 The Keepers of the CryptoHives

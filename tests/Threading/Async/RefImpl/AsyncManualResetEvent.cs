// SPDX-FileCopyrightText: 2012 Microsoft Corporation
// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: NOASSERTION
//
// Based on code by Stephen Toub ("Building Async Coordination Primitives, Part 1:
// AsyncManualResetEvent", .NET Blog, Feb 11, 2012). The blog links to the Microsoft
// Terms of Use and grants no separate license for the code. Not covered by this project's license.
// Source: https://devblogs.microsoft.com/dotnet/building-async-coordination-primitives-part-1-asyncmanualresetevent/
// Terms: https://www.microsoft.com/en-us/legal/terms-of-use
// See THIRD-PARTY-NOTICES.txt in the repository root. Test-only.

namespace Threading.Tests.Async.RefImpl;

using System.Threading;
using System.Threading.Tasks;

#pragma warning disable CA1724 // Type name conflicts with the sibling Async/AsyncManualResetEvent/ test namespace

/// <summary>
/// An async version of <see cref="ManualResetEvent"/> based on
/// https://devblogs.microsoft.com/dotnet/building-async-coordination-primitives-part-1-asyncmanualresetevent/.
/// </summary>
/// <remarks>
/// A reference implementation that uses TaskCompletionSource and Task.
/// </remarks>
public class AsyncManualResetEvent
{
    private volatile TaskCompletionSource<bool> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task WaitAsync() => _tcs.Task;

    public void Set() => _tcs.TrySetResult(true);

    public void Reset()
    {
        while (true)
        {
            TaskCompletionSource<bool> tcs = _tcs;
            if (!tcs.Task.IsCompleted ||
                Interlocked.CompareExchange(ref _tcs, new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously), tcs) == tcs)
            {
                return;
            }
        }
    }
}


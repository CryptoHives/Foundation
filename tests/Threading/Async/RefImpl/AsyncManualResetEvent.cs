// SPDX-FileCopyrightText: 2012 Microsoft Corporation
// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: NOASSERTION
//
// Based on code by Stephen Toub, published without a stated license.
// See THIRD-PARTY-NOTICES.txt in the repository root. Test-only, never packaged.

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


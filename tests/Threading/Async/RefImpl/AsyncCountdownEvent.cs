// SPDX-FileCopyrightText: 2012 Microsoft Corporation
// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: NOASSERTION
//
// Based on code by Stephen Toub ("Building Async Coordination Primitives, Part 3:
// AsyncCountdownEvent", .NET Blog, Feb 11, 2012). The blog links to the Microsoft
// Terms of Use and grants no separate license for the code. Not covered by this project's license.
// Source: https://devblogs.microsoft.com/dotnet/building-async-coordination-primitives-part-3-asynccountdownevent/
// Terms: https://www.microsoft.com/en-us/legal/terms-of-use
// See THIRD-PARTY-NOTICES.txt in the repository root. Test-only.

namespace Threading.Tests.Async.RefImpl;

using System;
using System.Threading;
using System.Threading.Tasks;

#pragma warning disable CA1724 // Type name conflicts with the sibling Async/AsyncCountdownEvent/ test namespace

/// <summary>
/// An async count down reference implementation based on
/// https://devblogs.microsoft.com/dotnet/building-async-coordination-primitives-part-3-asynccountdownevent/.
/// </summary>
/// <remarks>
/// A reference implementation that uses <see cref="AsyncManualResetEvent"/> and Task.
/// </remarks>
public class AsyncCountdownEvent
{
    private readonly AsyncManualResetEvent _amre = new();
    private int _count;
    private readonly int _initialCount;

    public AsyncCountdownEvent(int initialCount)
    {
        if (initialCount <= 0) throw new ArgumentOutOfRangeException(nameof(initialCount));
        _initialCount = initialCount;
        _count = initialCount;
    }

    public Task WaitAsync() => _amre.WaitAsync();

    public void Signal()
    {
        if (_count <= 0) throw new InvalidOperationException();

        int newCount = Interlocked.Decrement(ref _count);
        if (newCount == 0)
        {
            _amre.Set();
        }
        else if (newCount < 0)
        {
            throw new InvalidOperationException();
        }
    }

    public void Reset()
    {
        int oldCount = Interlocked.Exchange(ref _count, _initialCount);
        if (oldCount == 0)
        {
            _amre.Reset();
        }
    }

    public Task SignalAndWait()
    {
        Signal();
        return WaitAsync();
    }
}

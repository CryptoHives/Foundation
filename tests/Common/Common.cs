// SPDX-FileCopyrightText: 2025 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#pragma warning disable CA1308 // Normalize strings to uppercase
#pragma warning disable VSTHRD003 // Avoid awaiting foreign Tasks

using NUnit.Framework;
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

static class AsyncAssert
{
    public static async Task NeverCompletesAsync(Task task, int timeoutMs = 500)
    {
        Task completed = await Task.WhenAny(task, Task.Delay(timeoutMs)).ConfigureAwait(false);
        if (completed == task)
        {
            Assert.Fail("Expected task to never complete.");
        }
    }

    public static async Task CancelAsync(CancellationTokenSource cts)
    {
#if NET8_0_OR_GREATER
        await cts.CancelAsync().ConfigureAwait(false);
#else
        await Task.Run(() => cts.Cancel()).ConfigureAwait(false);
#endif
    }

#if !NET6_0_OR_GREATER
    public static async Task WaitAsync(this Task task, CancellationToken ct)
    {
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (ct.Register(() => cancelled.TrySetCanceled(ct)))
        {
            await (await Task.WhenAny(task, cancelled.Task).ConfigureAwait(false)).ConfigureAwait(false);
        }
    }

    public static async Task<T> WaitAsync<T>(this Task<T> task, CancellationToken ct)
    {
        await WaitAsync((Task)task, ct).ConfigureAwait(false);
        return await task.ConfigureAwait(false);
    }
#endif
}

/// <summary>
/// Test helper methods for cross-platform compatibility.
/// </summary>
static class TestHelpers
{
    /// <summary>
    /// Gets whether the tests run on browser-wasm, whose in-box cryptography has no AES, TripleDES
    /// or MD5.
    /// </summary>
    public static bool IsBrowser =>
#if NET5_0_OR_GREATER
        OperatingSystem.IsBrowser();
#else
        false;
#endif

    /// <summary>
    /// Skips the current test on browser-wasm.
    /// </summary>
    /// <param name="reason">What the test needs that browser-wasm does not have.</param>
    public static void AssumeNotBrowser(string reason) => Assume.That(!IsBrowser, reason);

    /// <summary>
    /// Converts a hexadecimal string to a byte array.
    /// </summary>
    /// <param name="hex">The hexadecimal string to convert.</param>
    /// <returns>A byte array representing the hexadecimal string.</returns>
    /// <remarks>
    /// This method provides cross-platform compatibility for .NET Framework
    /// where <c>Convert.FromHexString</c> is not available.
    /// </remarks>
    public static byte[] FromHexString(string hex)
    {
        if (hex is null)
        {
            throw new ArgumentNullException(nameof(hex));
        }

        hex = hex.Replace(" ", "");

#if NET5_0_OR_GREATER
        return Convert.FromHexString(hex);
#else
        if (hex.Length % 2 != 0)
        {
            throw new FormatException("The hexadecimal string must have an even length.");
        }

        byte[] bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        }

        return bytes;
#endif
    }

    /// <summary>
    /// Converts a byte array to a hexadecimal string.
    /// </summary>
    /// <param name="bytes">The byte array to convert.</param>
    /// <returns>A lowercase hexadecimal string.</returns>
    public static string ToHexString(byte[] bytes)
    {
#if NET5_0_OR_GREATER
        return Convert.ToHexString(bytes).ToLowerInvariant();
#else
        if (bytes is null)
        {
            throw new ArgumentNullException(nameof(bytes));
        }

        var sb = new System.Text.StringBuilder(bytes.Length * 2);
        foreach (byte b in bytes)
        {
            sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        }

        return sb.ToString();
#endif
    }
}


// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462 && !NETSTANDARD2_0
namespace Cryptography.Tests.Asymmetric.EC;

using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;

/// <summary>
/// Finds out which named curves the platform supports, as .NET has no property for it.
/// </summary>
internal static class PlatformCurve
{
    private static readonly ConcurrentDictionary<string, bool> _isSupported = new();

    /// <summary>
    /// Gets whether the platform can create keys for a curve.
    /// </summary>
    /// <param name="oid">The dotted-decimal OID of the curve.</param>
    /// <returns><c>true</c> if the curve is supported.</returns>
    public static bool IsSupported(string oid) => _isSupported.GetOrAdd(oid, static oid => {
        try
        {
            using var key = ECDsa.Create(ECCurve.CreateFromValue(oid));
            key.ExportParameters(false);
            return true;
        }
        catch (PlatformNotSupportedException)
        {
            return false;
        }
    });

    /// <summary>
    /// Ignores the current test if the platform does not support a curve.
    /// </summary>
    /// <param name="oid">The dotted-decimal OID of the curve.</param>
    /// <param name="name">The name of the curve for the message.</param>
    public static void Require(string oid, string name)
    {
        if (!IsSupported(oid)) Assert.Ignore($"The platform does not support {name}.");
    }
}
#endif

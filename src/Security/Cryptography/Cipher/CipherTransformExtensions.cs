// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Cipher;

using System;

/// <summary>
/// Extensions for <see cref="ICipherTransform"/>.
/// </summary>
internal static class CipherTransformExtensions
{
    /// <summary>
    /// Transforms the final data into a new array of the exact length, and leaves no other copy of the output in memory.
    /// </summary>
    /// <param name="transform">The transform.</param>
    /// <param name="input">The final input.</param>
    /// <param name="maxOutputLength">The highest possible length of the output.</param>
    /// <returns>The output.</returns>
    public static byte[] TransformFinal(this ICipherTransform transform, ReadOnlySpan<byte> input, int maxOutputLength)
    {
        byte[] buffer = new byte[maxOutputLength];
        bool returnsBuffer = false;

        try
        {
            int written = transform.TransformFinalBlock(input, buffer);
            returnsBuffer = written == buffer.Length;
            return returnsBuffer ? buffer : buffer.AsSpan(0, written).ToArray();
        }
        finally
        {
            if (!returnsBuffer)
            {
                CryptographicOperations.ZeroMemory(buffer);
            }
        }
    }
}

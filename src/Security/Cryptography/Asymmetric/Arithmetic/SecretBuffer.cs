// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric.Arithmetic;

using System;
using System.Runtime.InteropServices;

/// <summary>
/// Hands out parts of a buffer for secret values and erases the whole buffer on dispose.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
internal ref struct SecretBuffer<T> where T : unmanaged
{
    private readonly Span<T> _buffer;
    private int _used;

    /// <summary>
    /// Initializes a new <see cref="SecretBuffer{T}"/> over the given memory.
    /// </summary>
    /// <param name="buffer">The memory to hand out and to erase, from the stack or an array.</param>
    public SecretBuffer(Span<T> buffer)
    {
        _buffer = buffer;
        _used = 0;
    }

    /// <summary>
    /// Returns the next unused part of the buffer.
    /// </summary>
    /// <param name="length">The number of elements.</param>
    /// <returns>A span of <paramref name="length"/> elements, valid until <see cref="Dispose"/>.</returns>
    public Span<T> Take(int length)
    {
        Span<T> result = _buffer.Slice(_used, length);
        _used += length;
        return result;
    }

    /// <summary>
    /// Erases the whole buffer.
    /// </summary>
    public void Dispose() => CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(_buffer));
}

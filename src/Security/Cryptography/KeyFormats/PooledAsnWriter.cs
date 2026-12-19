// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.KeyFormats;

using Microsoft.Extensions.ObjectPool;
using System;
using System.Formats.Asn1;

/// <summary>
/// A DER writer from a pool, to which <see cref="Dispose"/> returns it after erasing its content.
/// </summary>
/// <remarks>
/// Declare it with <c>using var</c> and do not copy it. The writer must not be used after it was returned.
/// </remarks>
internal ref struct PooledAsnWriter
{
    /// <summary>The content in bytes up to which a writer is kept, as its buffer never shrinks.</summary>
    internal const int MaxRetainedLength = 1 * 1024;

    /// <summary>The max number of pooled writers to keep.</summary>
    internal const int MaxRetainedItems = 128;

    private static readonly DefaultObjectPool<AsnWriter> _pool = new(new Policy(), MaxRetainedItems);

    private AsnWriter? _writer;

    private PooledAsnWriter(AsnWriter writer) => _writer = writer;

    /// <summary>
    /// Gets the writer, which is empty at first.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The writer was returned.</exception>
    public readonly AsnWriter Writer => _writer ?? throw new ObjectDisposedException(nameof(PooledAsnWriter));

    /// <summary>
    /// Gets a writer from the pool.
    /// </summary>
    public static PooledAsnWriter Get() => new(_pool.Get());

    /// <summary>
    /// Erases the writer and returns it to the pool.
    /// </summary>
    public void Dispose()
    {
        if (_writer is not { } writer) return;

        _writer = null;
        _pool.Return(writer);
    }

    private sealed class Policy : PooledObjectPolicy<AsnWriter>
    {
        public override AsnWriter Create() => new(AsnEncodingRules.DER);

        public override bool Return(AsnWriter obj)
        {
            bool isRetained = IsSmall(obj);

            // Reset also erases the buffer, which can hold a private key.
            obj.Reset();
            return isRetained;
        }

        private static bool IsSmall(AsnWriter writer)
        {
            try
            {
                return writer.GetEncodedLength() <= MaxRetainedLength;
            }
            catch (InvalidOperationException)
            {
                // A structure is still open, so the length is not known.
                return false;
            }
        }
    }
}

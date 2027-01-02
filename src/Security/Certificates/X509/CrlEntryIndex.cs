// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;

/// <summary>
/// Finds the entries of a CRL by their serial number.
/// </summary>
internal sealed class CrlEntryIndex
{
    private readonly IReadOnlyList<X509CrlEntry> _entries;
    private readonly Dictionary<ReadOnlyMemory<byte>, int> _last;
    private readonly int[] _previous;

    public CrlEntryIndex(IReadOnlyList<X509CrlEntry> entries)
    {
        _entries = entries;
        _last = new Dictionary<ReadOnlyMemory<byte>, int>(entries.Count, new SerialNumberComparer());
        _previous = new int[entries.Count];
        for (int i = 0; i < entries.Count; i++)
        {
            _previous[i] = _last.TryGetValue(entries[i].SerialNumber, out int previous) ? previous : -1;
            _last[entries[i].SerialNumber] = i;
        }
    }

    /// <summary>
    /// Finds the entries with a serial number, which can belong to different issuers.
    /// </summary>
    /// <param name="serialNumber">The serial number as it is encoded.</param>
    public IEnumerable<X509CrlEntry> Find(ReadOnlyMemory<byte> serialNumber)
    {
        for (int i = _last.TryGetValue(serialNumber, out int last) ? last : -1; i >= 0; i = _previous[i]) yield return _entries[i];
    }

    /// <summary>
    /// Returns whether an earlier entry is for the same certificate.
    /// </summary>
    /// <param name="index">The index of the entry.</param>
    /// <param name="isSameIssuer">Compares the issuers of the certificates of two entries.</param>
    public bool IsRepeated(int index, Func<X509CrlEntry, X509CrlEntry, bool> isSameIssuer)
    {
        for (int i = _previous[index]; i >= 0; i = _previous[i])
        {
            if (isSameIssuer(_entries[i], _entries[index])) return true;
        }

        return false;
    }

    private sealed class SerialNumberComparer : IEqualityComparer<ReadOnlyMemory<byte>>
    {
        public bool Equals(ReadOnlyMemory<byte> x, ReadOnlyMemory<byte> y) => x.Span.SequenceEqual(y.Span);

        public int GetHashCode(ReadOnlyMemory<byte> value)
        {
            var hash = new HashCode();
            foreach (byte b in value.Span) hash.Add(b);
            return hash.ToHashCode();
        }
    }
}

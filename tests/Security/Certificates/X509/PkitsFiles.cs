// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The NIST Public Key Interoperability Test Suite. It is downloaded when a test first needs it, and kept for the current user.
/// </summary>
internal sealed class PkitsFiles
{
    private const string MirrorUrl = "https://github.com/CryptoHives/Foundation/releases/download/pkits-archive-1/PKITS_data.zip";
    private const string NistUrl = "https://csrc.nist.gov/CSRC/media/Projects/PKI-Testing/documents/PKITS_data.zip";
    private const string ArchiveHash = "592F66030D2EFF80FCED7AD022E197D96B7EE4CCCE7DA9DF9C9B2007B1665665";

    private static readonly TestDownload _download = new((MirrorUrl, ArchiveHash), (NistUrl, ArchiveHash));
    private static PkitsFiles? _files;

    private PkitsFiles(byte[] archive)
    {
        using var zip = new ZipArchive(new MemoryStream(archive, writable: false), ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            Dictionary<string, byte[]>? files = (Path.GetDirectoryName(entry.FullName), Path.GetExtension(entry.Name)) switch {
                ("certs", ".crt") => Certificates,
                ("crls", ".crl") => Crls,
                _ => null
            };
            if (files is null) continue;

            using var content = new MemoryStream();
            using (Stream stream = entry.Open()) stream.CopyTo(content);
            files.Add(Path.GetFileNameWithoutExtension(entry.Name), content.ToArray());
        }
    }

    /// <summary>Gets the encoded certificates by their file name without extension.</summary>
    public Dictionary<string, byte[]> Certificates { get; } = [];

    /// <summary>Gets the encoded CRLs by their file name without extension.</summary>
    public Dictionary<string, byte[]> Crls { get; } = [];

    /// <summary>
    /// Gets the files. Without a network the test is skipped, but fails on a build server.
    /// </summary>
    public static async Task<PkitsFiles> Get()
    {
        byte[] archive = await _download.Get().ConfigureAwait(false);
        return LazyInitializer.EnsureInitialized(ref _files, () => new PkitsFiles(archive))!;
    }
}

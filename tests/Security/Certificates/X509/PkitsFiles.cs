// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The NIST Public Key Interoperability Test Suite. It is downloaded when a test first needs it, and kept for the current user.
/// </summary>
internal sealed class PkitsFiles
{
    private const string Url = "https://csrc.nist.gov/CSRC/media/Projects/PKI-Testing/documents/PKITS_data.zip";
    private const string ArchiveHash = "592F66030D2EFF80FCED7AD022E197D96B7EE4CCCE7DA9DF9C9B2007B1665665";

    private static readonly Lazy<Task<PkitsFiles>> _instance = new(() => Task.Run(LoadAsync));

    private PkitsFiles(byte[] archive)
    {
        using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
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
        try
        {
            return await _instance.Value.ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            bool isBuildServer = Array.Exists(["CI", "TF_BUILD", "GITHUB_ACTIONS"], name => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)));
            if (isBuildServer) throw;

            Assert.Ignore($"The PKITS files could not be downloaded from {Url}. {e.Message}");
            throw;
        }
    }

    private static async Task<PkitsFiles> LoadAsync()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string folder = Path.Combine(root.Length > 0 ? root : Path.GetTempPath(), "CryptoHives", "TestData");
        string path = Path.Combine(folder, "PKITS_data-1.0.1.zip");
        if (File.Exists(path))
        {
            byte[] cached = File.ReadAllBytes(path);
            if (HasExpectedHash(cached)) return new PkitsFiles(cached);
        }

        byte[] archive = await DownloadAsync().ConfigureAwait(false);
        if (!HasExpectedHash(archive)) throw new InvalidDataException($"The archive from {Url} has another hash.");

        // The tests for several frameworks can run at the same time.
        Directory.CreateDirectory(folder);
        string temporary = Path.Combine(folder, Path.GetRandomFileName());
        File.WriteAllBytes(temporary, archive);
        try
        {
            File.Copy(temporary, path, overwrite: true);
        }
        catch (IOException)
        {
            // Another process writes the same file.
        }
        finally
        {
            File.Delete(temporary);
        }

        return new PkitsFiles(archive);
    }

    private static async Task<byte[]> DownloadAsync()
    {
        using var client = new HttpClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        using HttpResponseMessage response = await client.GetAsync(new Uri(Url), timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
    }

    private static bool HasExpectedHash(byte[] archive)
    {
        using var sha256 = SHA256.Create();
        return BitConverter.ToString(sha256.ComputeHash(archive)).Replace("-", "") == ArchiveHash;
    }
}

// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#pragma warning disable CA1050 // Declare types in namespaces

using NUnit.Framework;
using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// A public test data file. It is downloaded when a test first needs it, and kept for the current user.
/// </summary>
/// <param name="fileName">The name of the local file, or <see langword="null"/> to derive it from the first source.</param>
/// <param name="sources">The addresses in the order to try them, each with the SHA-256 hash in hexadecimal digits.</param>
internal sealed class TestDownload(string? fileName, params (string Url, string Sha256)[] sources)
{
    // Servers refuse connections when the tests of many jobs start their downloads together.
    private static readonly SemaphoreSlim _connections = new(4);

    private readonly Lazy<Task<byte[]>> _content = new(() => Task.Run(() => LoadAsync(GetLocalPath(fileName, sources), sources)));

    /// <summary>
    /// Initializes a new instance of the <see cref="TestDownload"/> class.
    /// </summary>
    /// <param name="sources">The addresses in the order to try them, each with the SHA-256 hash in hexadecimal digits.</param>
    public TestDownload(params (string Url, string Sha256)[] sources) : this(null, sources)
    {
    }

    /// <summary>
    /// Gets the path of the local file. A file that was saved there by hand is used if it has the right hash.
    /// </summary>
    public string LocalPath => GetLocalPath(fileName, sources);

    /// <summary>
    /// Gets whether the tests run on a build server.
    /// </summary>
    public static bool IsBuildServer { get; } = Array.Exists(
        ["CI", "TF_BUILD", "GITHUB_ACTIONS"], name => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)));

    /// <summary>
    /// Gets the content. Without a network the test is skipped, but fails on a build server.
    /// </summary>
    /// <returns>The content, which is shared by all tests and must not be changed.</returns>
    /// <exception cref="InvalidDataException">The file has another hash.</exception>
    public async Task<byte[]> Get()
    {
        TestHelpers.AssumeNotBrowser("the file system and a download without CORS");
        try
        {
            return await _content.Value.ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            if (IsBuildServer) throw;

            Assert.Ignore($"{sources[0].Url} could not be downloaded. {e.Message}");
            throw;
        }
    }

    /// <summary>
    /// Gets one file of a zip archive, under the same conditions as <see cref="Get"/>.
    /// </summary>
    /// <param name="name">The full name of the file in the archive.</param>
    /// <returns>The content of the file.</returns>
    /// <exception cref="InvalidDataException">The archive has another hash or no such file.</exception>
    public async Task<byte[]> GetZipEntry(string name)
    {
        byte[] archive = await Get().ConfigureAwait(false);
        using var zip = new ZipArchive(new MemoryStream(archive, writable: false), ZipArchiveMode.Read);
        ZipArchiveEntry entry = zip.GetEntry(name) ?? throw new InvalidDataException($"The archive has no file {name}.");
        using Stream source = entry.Open();
        using var content = new MemoryStream();
        source.CopyTo(content);
        return content.ToArray();
    }

    private static string GetLocalPath(string? fileName, (string Url, string Sha256)[] sources)
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(
            root.Length > 0 ? root : Path.GetTempPath(),
            "CryptoHives",
            "TestData",
            fileName ?? $"{sources[0].Sha256.Substring(0, 8)}-{Path.GetFileName(sources[0].Url)}");
    }

    private static async Task<byte[]> LoadAsync(string path, (string Url, string Sha256)[] sources)
    {
        if (File.Exists(path))
        {
            byte[] cached = File.ReadAllBytes(path);
            if (Array.Exists(sources, source => HasHash(cached, source.Sha256))) return cached;
        }

        byte[] content = await DownloadAsync(sources).ConfigureAwait(false);

        // The tests for several frameworks can run at the same time.
        string folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);
        string temporary = Path.Combine(folder, Path.GetRandomFileName());
        File.WriteAllBytes(temporary, content);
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

        return content;
    }

    private static async Task<byte[]> DownloadAsync((string Url, string Sha256)[] sources)
    {
        int attempts = sources.Length * (IsBuildServer ? 6 : 1);
        var random = new Random(Guid.NewGuid().GetHashCode());
        using var client = new HttpClient();

        // The server of KISA fails without a client name.
        client.DefaultRequestHeaders.UserAgent.ParseAdd("dotnet-test/1.0");
        for (int attempt = 1; ; attempt++)
        {
            (string url, string sha256) = sources[(attempt - 1) % sources.Length];
            await _connections.WaitAsync().ConfigureAwait(false);
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
                using HttpResponseMessage response = await client.GetAsync(new Uri(url), timeout.Token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                byte[] content = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                return HasHash(content, sha256) ? content : throw new InvalidDataException($"The file from {url} has another hash.");
            }
            catch (Exception e) when (attempt < attempts && (e is HttpRequestException or OperationCanceledException))
            {
            }
            finally
            {
                _connections.Release();
            }

            // The random part keeps jobs that started together from retrying together.
            if (attempt % sources.Length == 0)
            {
                double seconds = (1 << (attempt / sources.Length)) * (0.5 + random.NextDouble());
                await Task.Delay(TimeSpan.FromSeconds(seconds)).ConfigureAwait(false);
            }
        }
    }

    private static bool HasHash(byte[] content, string expected)
    {
        using var algorithm = SHA256.Create();
        return string.Equals(TestHelpers.ToHexString(algorithm.ComputeHash(content)), expected, StringComparison.OrdinalIgnoreCase);
    }
}

using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace LocalWhisperLauncher;

/// <summary>Downloads, checks, and unpacks a server package into its own folder, once.</summary>
/// <param name="root">The folder that holds one subfolder per installed server, named VERSION-RID.</param>
/// <param name="log">Where progress goes. The launcher passes stderr, because stdout belongs to MCP.</param>
internal sealed class ServerInstaller(string root, TextWriter log)
{
    /// <summary>The server executable inside a package folder.</summary>
    public static string ExecutableName(string rid) =>
        rid.StartsWith("win-", StringComparison.Ordinal) ? "local-whisper-mcp.exe" : "local-whisper-mcp";

    /// <summary>The folder of one installed server.</summary>
    public string FolderOf(ServerRelease release, string rid) => Path.Combine(root, $"{release.Version}-{rid}");

    /// <summary>
    /// Returns the path of the server executable, downloading the package first if this version
    /// isn't installed. A download that stops partway is resumed by the next start, so a slow
    /// connection that outlasts the MCP client's startup timeout still finishes over a few tries.
    /// </summary>
    public async Task<string> EnsureInstalledAsync(ServerRelease release, string rid, HttpClient http, string? baseUrl, CancellationToken cancellationToken)
    {
        var folder = FolderOf(release, rid);
        var executable = Path.Combine(folder, ExecutableName(rid));
        if (File.Exists(executable))
        {
            return executable;
        }

        var package = release.PackageName(rid);
        if (!release.Hashes.TryGetValue(package, out var expected))
        {
            throw new InvalidOperationException($"{ServerRelease.FileName} lists no SHA-256 for {package}.");
        }

        Directory.CreateDirectory(root);
        var partial = Path.Combine(root, package + ".part");
        await DownloadAsync(release.PackageUrl(package, baseUrl), partial, http, cancellationToken);

        var actual = await HashAsync(partial, cancellationToken);
        if (actual != expected)
        {
            File.Delete(partial);
            throw new InvalidDataException($"{package} has SHA-256 {actual}, but the plugin expects {expected}. The download was deleted; the next start tries again.");
        }

        // Unpack next to the final folder and rename it in one step, so a folder that exists is complete.
        var staging = $"{folder}.tmp-{Environment.ProcessId}";
        Directory.CreateDirectory(staging);
        try
        {
            await ExtractAsync(partial, staging, cancellationToken);
            var staged = Path.Combine(staging, ExecutableName(rid));
            if (!File.Exists(staged))
            {
                throw new InvalidDataException($"{package} has no {ExecutableName(rid)}.");
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(staged, File.GetUnixFileMode(staged) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
            }

            try
            {
                Directory.Move(staging, folder);
            }
            catch (IOException) when (File.Exists(executable))
            {
                // Another start installed the same version first; keep that one.
            }
        }
        finally
        {
            TryDelete(staging);
        }

        File.Delete(partial);
        log.WriteLine($"Local Whisper: installed server {release.Version} for {rid} in {folder}");
        RemoveOtherVersions(folder);
        return executable;
    }

    private async Task DownloadAsync(Uri url, string partial, HttpClient http, CancellationToken cancellationToken)
    {
        var offset = File.Exists(partial) ? new FileInfo(partial).Length : 0;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (offset > 0)
        {
            request.Headers.Range = new RangeHeaderValue(offset, null);
        }

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            // The partial file is already whole, or longer than the package; the hash decides.
            return;
        }

        response.EnsureSuccessStatusCode();
        var resumed = offset > 0 && response.StatusCode == System.Net.HttpStatusCode.PartialContent;
        var total = response.Content.Headers.ContentLength + (resumed ? offset : 0);
        log.WriteLine(resumed
            ? $"Local Whisper: resuming the server download at {offset / 1048576} of {total / 1048576} MB from {url}"
            : $"Local Whisper: downloading the server ({total / 1048576} MB) from {url}");

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var target = new FileStream(partial, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
        await source.CopyToAsync(target, 1 << 16, cancellationToken);
    }

    private static async Task<string> HashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken));
    }

    private static async Task ExtractAsync(string package, string destination, CancellationToken cancellationToken)
    {
        if (package.EndsWith(".zip.part", StringComparison.Ordinal))
        {
            ZipFile.ExtractToDirectory(package, destination, overwriteFiles: true);
            return;
        }

        await using var file = File.OpenRead(package);
        await using var gzip = new GZipStream(file, CompressionMode.Decompress);
        await TarFile.ExtractToDirectoryAsync(gzip, destination, overwriteFiles: true, cancellationToken);
    }

    private void RemoveOtherVersions(string keep)
    {
        foreach (var other in Directory.EnumerateDirectories(root))
        {
            if (!string.Equals(other, keep, StringComparison.Ordinal))
            {
                // A server of another version can still be running in another session; skip what's locked.
                TryDelete(other);
            }
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}

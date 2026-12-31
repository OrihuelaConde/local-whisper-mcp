using System.Runtime.InteropServices;

namespace LocalWhisperLauncher;

/// <summary>The server release that the plugin pins: its version and the SHA-256 of each package.</summary>
/// <param name="Version">The server version, such as 1.2.0.</param>
/// <param name="Hashes">The SHA-256 of each release file, by file name, as SHA256SUMS.txt lists them.</param>
internal sealed record ServerRelease(string Version, IReadOnlyDictionary<string, string> Hashes)
{
    /// <summary>The name of the file, next to the launcher or one folder up, that pins the release.</summary>
    public const string FileName = "release.txt";

    /// <summary>Where the release files are downloaded from, unless LOCAL_WHISPER_RELEASE_URL says otherwise.</summary>
    public const string DefaultBaseUrl = "https://github.com/OrihuelaConde/local-whisper-mcp/releases/download";

    /// <summary>
    /// Reads a release file: a "version X" line, then lines in the SHA256SUMS.txt format
    /// ("hash  file name"). Blank lines and lines that start with # are skipped.
    /// </summary>
    public static ServerRelease Parse(string text)
    {
        string? version = null;
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("version ", StringComparison.Ordinal))
            {
                version = line["version ".Length..].Trim();
                continue;
            }

            var space = line.IndexOf(' ');
            if (space != 64 || !line[..64].All(Uri.IsHexDigit))
            {
                throw new FormatException($"{FileName} has a line that is neither a version nor a SHA-256 and a file name: {line}");
            }

            // sha256sum writes "hash  name" for text mode and "hash *name" for binary mode.
            hashes[line[(space + 1)..].TrimStart(' ', '*')] = line[..64].ToLowerInvariant();
        }

        if (string.IsNullOrEmpty(version))
        {
            throw new FormatException($"{FileName} has no version line.");
        }

        return new ServerRelease(version, hashes);
    }

    /// <summary>The release package for a runtime identifier, such as local-whisper-mcp-1.2.0-win-x64.zip.</summary>
    public string PackageName(string rid) =>
        $"local-whisper-mcp-{Version}-{rid}{(rid.StartsWith("win-", StringComparison.Ordinal) ? ".zip" : ".tar.gz")}";

    /// <summary>The download address of a release file.</summary>
    public Uri PackageUrl(string fileName, string? baseUrl = null) =>
        new($"{(baseUrl ?? DefaultBaseUrl).TrimEnd('/')}/v{Version}/{fileName}");

    /// <summary>
    /// The runtime identifier of the server package for this computer. Windows on arm64 gets the
    /// x64 package, which it runs through emulation; the release has no win-arm64 package.
    /// </summary>
    public static string CurrentRuntimeIdentifier()
    {
        var arch = RuntimeInformation.OSArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            var other => throw new PlatformNotSupportedException($"Local Whisper has no server for {other} processors."),
        };

        if (OperatingSystem.IsWindows())
        {
            return "win-x64";
        }

        if (OperatingSystem.IsMacOS())
        {
            return $"osx-{arch}";
        }

        if (OperatingSystem.IsLinux())
        {
            return $"linux-{arch}";
        }

        throw new PlatformNotSupportedException($"Local Whisper has no server for {RuntimeInformation.OSDescription}.");
    }
}

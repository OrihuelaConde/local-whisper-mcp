using System.Diagnostics;
using System.Runtime.InteropServices;
using LocalWhisperLauncher;

// Everything the launcher prints goes to stderr: the MCP client reads stdout as protocol messages.
var log = Console.Error;
try
{
    var releaseFile = FindReleaseFile();
    var release = ServerRelease.Parse(await File.ReadAllTextAsync(releaseFile));
    var rid = ServerRelease.CurrentRuntimeIdentifier();

    // Claude Code gives each plugin a data folder that survives updates and goes away on uninstall.
    var data = Environment.GetEnvironmentVariable("CLAUDE_PLUGIN_DATA");
    var root = string.IsNullOrEmpty(data)
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local-whisper-mcp", "server")
        : Path.Combine(data, "server");

    using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
    http.DefaultRequestHeaders.UserAgent.ParseAdd($"local-whisper-launcher/{release.Version}");
    var installer = new ServerInstaller(root, log);
    var server = await installer.EnsureInstalledAsync(release, rid, http, Environment.GetEnvironmentVariable("LOCAL_WHISPER_RELEASE_URL"), CancellationToken.None);

    if (args is ["--prepare"])
    {
        log.WriteLine($"Local Whisper: server {release.Version} is ready at {server}");
        return 0;
    }

    return Run(server, args);
}
catch (Exception exception) when (exception is not OutOfMemoryException)
{
    log.WriteLine($"Local Whisper: couldn't start the server. {exception.Message}");
    return 1;
}

static string FindReleaseFile()
{
    // On Windows the launcher sits in server/ next to release.txt; on macOS and Linux it sits in
    // server/<rid>/, one folder below.
    var folder = AppContext.BaseDirectory;
    foreach (var candidate in new[] { folder, Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(folder)) })
    {
        if (candidate is not null && File.Exists(Path.Combine(candidate, ServerRelease.FileName)))
        {
            return Path.Combine(candidate, ServerRelease.FileName);
        }
    }

    throw new FileNotFoundException($"The plugin has no {ServerRelease.FileName} next to the launcher in {folder}.");
}

static int Run(string server, string[] args)
{
    if (!OperatingSystem.IsWindows())
    {
        // Replace this process with the server, so the MCP client's stdio and signals reach it directly.
        var argv = new string?[args.Length + 2];
        argv[0] = server;
        args.CopyTo(argv, 1);
        Exec.execv(server, argv);
        throw new InvalidOperationException($"Couldn't run {server}: error {Marshal.GetLastPInvokeError()}.");
    }

    // Windows can't replace a process: start the server with this process's stdio and wait for it.
    var start = new ProcessStartInfo(server) { UseShellExecute = false };
    foreach (var arg in args)
    {
        start.ArgumentList.Add(arg);
    }

    using var process = Process.Start(start) ?? throw new InvalidOperationException($"Couldn't run {server}.");
    process.WaitForExit();
    return process.ExitCode;
}

internal static partial class Exec
{
    [DllImport("libc", SetLastError = true)]
    internal static extern int execv(string path, string?[] argv);
}

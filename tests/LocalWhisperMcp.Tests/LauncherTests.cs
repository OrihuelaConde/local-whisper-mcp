using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using LocalWhisperLauncher;

namespace LocalWhisperMcp.Tests;

public sealed class LauncherTests : IDisposable
{
    private const string Hash = "4f1e0b2bd7c8d1b5e3f0a9c6b8d7e6f5a4b3c2d1e0f9a8b7c6d5e4f3a2b1c0d9";

    private readonly string root = Path.Combine(Path.GetTempPath(), "launcher-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Parse_reads_the_version_and_the_hashes_in_sha256sum_format()
    {
        var release = ServerRelease.Parse($"""
            # Pinned by the release workflow.
            version 1.2.0

            {Hash}  local-whisper-mcp-1.2.0-win-x64.zip
            {Hash.ToUpperInvariant()} *local-whisper-mcp-1.2.0-linux-x64.tar.gz
            """);

        Assert.Equal("1.2.0", release.Version);
        Assert.Equal(Hash, release.Hashes["local-whisper-mcp-1.2.0-win-x64.zip"]);
        Assert.Equal(Hash, release.Hashes["local-whisper-mcp-1.2.0-linux-x64.tar.gz"]);
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("1234  short-hash.zip")]
    public void Parse_rejects_a_line_that_is_not_a_hash(string line)
    {
        Assert.Throws<FormatException>(() => ServerRelease.Parse($"version 1.2.0\n{line}"));
    }

    [Fact]
    public void Parse_requires_a_version()
    {
        Assert.Throws<FormatException>(() => ServerRelease.Parse($"{Hash}  a.zip"));
    }

    [Theory]
    [InlineData("win-x64", "local-whisper-mcp-1.2.0-win-x64.zip")]
    [InlineData("osx-arm64", "local-whisper-mcp-1.2.0-osx-arm64.tar.gz")]
    [InlineData("linux-x64", "local-whisper-mcp-1.2.0-linux-x64.tar.gz")]
    public void Package_names_follow_the_release_files(string rid, string expected)
    {
        var release = new ServerRelease("1.2.0", new Dictionary<string, string>());

        Assert.Equal(expected, release.PackageName(rid));
        Assert.Equal(
            $"https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/{expected}",
            release.PackageUrl(expected).ToString());
    }

    [Fact]
    public void The_current_system_has_a_package()
    {
        Assert.Matches("^(win-x64|osx-(x64|arm64)|linux-(x64|arm64))$", ServerRelease.CurrentRuntimeIdentifier());
    }

    [Theory]
    [InlineData("linux-x64")]
    [InlineData("win-x64")]
    public async Task Installs_the_package_once_and_reuses_it(string rid)
    {
        var package = rid.StartsWith("win-") ? MakeZip(ServerInstaller.ExecutableName(rid)) : MakeTarGz(ServerInstaller.ExecutableName(rid));
        var (release, server) = Serve(rid, package);
        var installer = new ServerInstaller(root, TextWriter.Null);

        var first = await installer.EnsureInstalledAsync(release, rid, server.Client, null, TestContext.Current.CancellationToken);
        var second = await installer.EnsureInstalledAsync(release, rid, server.Client, null, TestContext.Current.CancellationToken);

        Assert.Equal(first, second);
        Assert.Equal("server", await File.ReadAllTextAsync(first, TestContext.Current.CancellationToken));
        Assert.Equal(1, server.Requests);
        Assert.Empty(Directory.GetFiles(root, "*.part"));
    }

    [Fact]
    public async Task Resumes_a_download_that_stopped_partway()
    {
        const string rid = "linux-x64";
        var package = MakeTarGz(ServerInstaller.ExecutableName(rid));
        var (release, server) = Serve(rid, package);
        Directory.CreateDirectory(root);
        await File.WriteAllBytesAsync(Path.Combine(root, release.PackageName(rid) + ".part"), package[..10], TestContext.Current.CancellationToken);

        var executable = await new ServerInstaller(root, TextWriter.Null).EnsureInstalledAsync(release, rid, server.Client, null, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(executable));
        Assert.Equal(10, server.LastRangeStart);
    }

    [Fact]
    public async Task Rejects_a_package_with_another_hash_and_deletes_it()
    {
        const string rid = "linux-x64";
        var (release, server) = Serve(rid, MakeTarGz(ServerInstaller.ExecutableName(rid)));
        release = release with { Hashes = new Dictionary<string, string> { [release.PackageName(rid)] = Hash } };

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new ServerInstaller(root, TextWriter.Null).EnsureInstalledAsync(release, rid, server.Client, null, TestContext.Current.CancellationToken));

        Assert.Empty(Directory.GetFiles(root, "*.part"));
        Assert.Empty(Directory.GetDirectories(root));
    }

    [Fact]
    public async Task Removes_other_versions_after_installing()
    {
        const string rid = "linux-x64";
        var old = Path.Combine(root, "1.1.0-linux-x64");
        Directory.CreateDirectory(old);
        var (release, server) = Serve(rid, MakeTarGz(ServerInstaller.ExecutableName(rid)));

        await new ServerInstaller(root, TextWriter.Null).EnsureInstalledAsync(release, rid, server.Client, null, TestContext.Current.CancellationToken);

        Assert.False(Directory.Exists(old));
    }

    private static (ServerRelease Release, FakeServer Server) Serve(string rid, byte[] package)
    {
        var release = new ServerRelease("1.2.0", new Dictionary<string, string>());
        release = release with
        {
            Hashes = new Dictionary<string, string> { [release.PackageName(rid)] = Convert.ToHexStringLower(SHA256.HashData(package)) },
        };
        return (release, new FakeServer(release.PackageUrl(release.PackageName(rid)), package));
    }

    private static byte[] MakeTarGz(string executable)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
        using (var tar = new TarWriter(gzip))
        {
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "./" + executable) { DataStream = new MemoryStream("server"u8.ToArray()) });
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "./runtimes/lib.so") { DataStream = new MemoryStream([1, 2, 3]) });
        }

        return output.ToArray();
    }

    private static byte[] MakeZip(string executable)
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(zip.CreateEntry(executable).Open()))
            {
                writer.Write("server");
            }

            zip.CreateEntry("runtimes/lib.dll").Open().Dispose();
        }

        return output.ToArray();
    }

    private sealed class FakeServer : HttpMessageHandler
    {
        private readonly Uri url;
        private readonly byte[] content;

        public FakeServer(Uri url, byte[] content)
        {
            this.url = url;
            this.content = content;
            Client = new HttpClient(this);
        }

        public HttpClient Client { get; }

        public int Requests { get; private set; }

        public long? LastRangeStart { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            if (request.RequestUri != url)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            var start = request.Headers.Range?.Ranges.First().From ?? 0;
            LastRangeStart = request.Headers.Range is null ? null : start;
            var response = new HttpResponseMessage(start > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(content[(int)start..]),
            };
            return Task.FromResult(response);
        }
    }
}

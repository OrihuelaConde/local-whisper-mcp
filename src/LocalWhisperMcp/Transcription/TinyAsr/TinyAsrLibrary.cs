using System.Runtime.InteropServices;
using System.Text;

namespace LocalWhisperMcp.TinyAsr;

/// <summary>Loads the bundled tinyasr library once per process and holds its C functions.</summary>
/// <remarks>
/// The library is one file without dependencies, in <c>runtimes/tinyasr/&lt;rid&gt;/</c> next to the
/// executable. Its functions are looked up by name instead of imported, because an assembly has only
/// one import resolver, and the transcribe.cpp engine uses it. The signatures follow
/// <c>include/tinyasr.h</c> and <c>include/tinylid.h</c>.
/// </remarks>
internal sealed unsafe class TinyAsrLibrary
{
    /// <summary>The version of the library's API, which <c>tinyasr_version</c> returns.</summary>
    public const uint SupportedVersion = 10;

    /// <summary>The size of the buffers that receive the library's error messages.</summary>
    public const int ErrorBufferSize = 512;

    private static readonly Lazy<TinyAsrLibrary> Loaded = new(() => new TinyAsrLibrary(NativeLibrary.Load(LibraryPath)));

    private TinyAsrLibrary(nint handle)
    {
        var version = ((delegate* unmanaged[Cdecl]<uint>)NativeLibrary.GetExport(handle, "tinyasr_version"))();
        if (version != SupportedVersion)
        {
            throw new TinyAsrException($"The tinyasr library in {Directory} is version {version}, but this server needs {SupportedVersion}. Reinstall Local Whisper from its release.");
        }

        Load = (delegate* unmanaged[Cdecl]<byte*, nuint, byte*, nuint, byte*, nuint, nint>)NativeLibrary.GetExport(handle, "tinyasr_load");
        Free = (delegate* unmanaged[Cdecl]<nint, void>)NativeLibrary.GetExport(handle, "tinyasr_free");
        SetThreads = (delegate* unmanaged[Cdecl]<nint, uint, void>)NativeLibrary.GetExport(handle, "tinyasr_set_threads");
        FileNew = (delegate* unmanaged[Cdecl]<nint, byte*, uint, byte*, nuint, nint>)NativeLibrary.GetExport(handle, "tinyasr_file_new");
        FilePush = (delegate* unmanaged[Cdecl]<nint, float*, nuint, void>)NativeLibrary.GetExport(handle, "tinyasr_file_push");
        FileFinish = (delegate* unmanaged[Cdecl]<nint, void>)NativeLibrary.GetExport(handle, "tinyasr_file_finish");
        FileNext = (delegate* unmanaged[Cdecl]<nint, byte*>)NativeLibrary.GetExport(handle, "tinyasr_file_next");
        FileFree = (delegate* unmanaged[Cdecl]<nint, void>)NativeLibrary.GetExport(handle, "tinyasr_file_free");
        LidLoad = (delegate* unmanaged[Cdecl]<byte*, nuint, nint>)NativeLibrary.GetExport(handle, "tinylid_load");
        LidFree = (delegate* unmanaged[Cdecl]<nint, void>)NativeLibrary.GetExport(handle, "tinylid_free");
        LidSetVad = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>)NativeLibrary.GetExport(handle, "tinylid_set_vad");
        LidDetect = (delegate* unmanaged[Cdecl]<nint, float*, nuint, byte*, byte*, nuint, float*, int>)NativeLibrary.GetExport(handle, "tinylid_detect");
    }

    /// <summary>Gets the folder that holds the bundled library for this platform.</summary>
    public static string Directory { get; } = Path.Combine(AppContext.BaseDirectory, "runtimes", "tinyasr", TranscribeCpp.TranscribeCppLibrary.RuntimeIdentifier);

    /// <summary>Gets a value indicating whether this build includes the library for this platform.</summary>
    public static bool IsInstalled => File.Exists(LibraryPath);

    /// <summary>Gets the library, loading it the first time.</summary>
    /// <exception cref="TinyAsrException">The library is missing, is another version, or couldn't load.</exception>
    public static TinyAsrLibrary Instance
    {
        get
        {
            if (!IsInstalled)
            {
                throw new TinyAsrException($"The tinyasr library for {TranscribeCpp.TranscribeCppLibrary.RuntimeIdentifier} isn't in {Directory}.");
            }

            try
            {
                return Loaded.Value;
            }
            catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
            {
                throw new TinyAsrException($"The tinyasr library in {Directory} couldn't load: {exception.Message}", exception);
            }
        }
    }

    /// <summary>Gets <c>tinyasr_load</c>.</summary>
    public delegate* unmanaged[Cdecl]<byte*, nuint, byte*, nuint, byte*, nuint, nint> Load { get; }

    /// <summary>Gets <c>tinyasr_free</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, void> Free { get; }

    /// <summary>Gets <c>tinyasr_set_threads</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, uint, void> SetThreads { get; }

    /// <summary>Gets <c>tinyasr_file_new</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, byte*, uint, byte*, nuint, nint> FileNew { get; }

    /// <summary>Gets <c>tinyasr_file_push</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, float*, nuint, void> FilePush { get; }

    /// <summary>Gets <c>tinyasr_file_finish</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, void> FileFinish { get; }

    /// <summary>Gets <c>tinyasr_file_next</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, byte*> FileNext { get; }

    /// <summary>Gets <c>tinyasr_file_free</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, void> FileFree { get; }

    /// <summary>Gets <c>tinylid_load</c>.</summary>
    public delegate* unmanaged[Cdecl]<byte*, nuint, nint> LidLoad { get; }

    /// <summary>Gets <c>tinylid_free</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, void> LidFree { get; }

    /// <summary>Gets <c>tinylid_set_vad</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, byte*, nuint, int> LidSetVad { get; }

    /// <summary>Gets <c>tinylid_detect</c>.</summary>
    public delegate* unmanaged[Cdecl]<nint, float*, nuint, byte*, byte*, nuint, float*, int> LidDetect { get; }

    private static string LibraryPath => Path.Combine(Directory, OperatingSystem.IsWindows() ? "tinyasr.dll" : OperatingSystem.IsMacOS() ? "libtinyasr.dylib" : "libtinyasr.so");

    /// <summary>Reads a null-terminated UTF-8 string from a buffer.</summary>
    /// <param name="buffer">The buffer.</param>
    /// <returns>The string.</returns>
    public static string ReadString(ReadOnlySpan<byte> buffer) =>
        Encoding.UTF8.GetString(buffer.IndexOf((byte)0) is var end and >= 0 ? buffer[..end] : buffer);

    /// <summary>Reads a gzip-compressed model file, as Telegram publishes them.</summary>
    /// <param name="path">The path to the file.</param>
    /// <returns>The decompressed bytes.</returns>
    /// <exception cref="TinyAsrException">The file isn't a valid gzip file or can't be read.</exception>
    public static byte[] ReadModelFile(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            using var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Decompress);
            using var bytes = new MemoryStream((int)Math.Min(file.Length * 5 / 4, int.MaxValue / 2));
            gzip.CopyTo(bytes);
            return bytes.ToArray();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            throw new TinyAsrException($"Couldn't read {path}: {exception.Message} Delete the file to download it again.", exception);
        }
    }
}

/// <summary>Reports that the tinyasr library couldn't load or failed a call.</summary>
internal sealed class TinyAsrException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="TinyAsrException"/> class.</summary>
    public TinyAsrException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TinyAsrException"/> class with a message.</summary>
    /// <param name="message">The message.</param>
    public TinyAsrException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TinyAsrException"/> class with a message and its cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public TinyAsrException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

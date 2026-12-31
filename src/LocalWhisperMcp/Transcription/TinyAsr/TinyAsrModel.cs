using System.Runtime.InteropServices;
using System.Text.Json;
using LocalWhisperMcp.TinyAsr;
using LocalWhisperMcp.TranscribeCpp;
using Microsoft.Extensions.Logging;

namespace LocalWhisperMcp;

/// <summary>Holds one TinyASR language pack and transcribes 16 kHz mono samples with it, on the CPU.</summary>
/// <remarks>
/// The library finds the speech itself with Silero VAD, whose file must be next to the pack. It
/// recognizes one language per call, so the caller resolves <c>auto</c> first with
/// <see cref="TinyAsrLanguageDetector"/>.
/// </remarks>
internal sealed class TinyAsrModel : ISpeechModel
{
    // Each step waits for its slowest thread, so threads on slow cores or on two halves of one core can
    // cost more than they add. Four is the best count when the system places the threads as it likes.
    private const int DefaultMaxThreads = 4;

    // With power throttling off, Windows keeps the threads on the fast cores, and up to this many help.
    private const int FullSpeedMaxThreads = 8;

    // The library decodes pieces of up to 20 s, so chunks of this length keep its buffer short and
    // let a cancellation or a progress report through between pieces.
    private const int ChunkSamples = AudioDecoder.SampleRate * 10;

    // 0 asks for the library's default beam width, 4.
    private const uint DefaultBeam = 0;

    private readonly TinyAsrLibrary library;
    private readonly string name;
    private nint models;

    /// <summary>Initializes a new instance of the <see cref="TinyAsrModel"/> class and loads the pack.</summary>
    /// <param name="modelPath">The path to the pack, a <c>.tzf.gz</c> file.</param>
    /// <param name="threads">The number of CPU threads to use, up to what <see cref="GetMaxThreads"/> returns.</param>
    /// <param name="logger">The logger for load events.</param>
    /// <exception cref="TinyAsrException">The library, the pack, or the VAD model couldn't load.</exception>
    public unsafe TinyAsrModel(string modelPath, int threads, ILogger logger)
    {
        ModelPath = modelPath;
        name = ModelCatalog.GetModelName(Path.GetFileName(modelPath)) ?? Path.GetFileName(modelPath);
        library = TinyAsrLibrary.Instance;
        var pack = TinyAsrLibrary.ReadModelFile(modelPath);
        var vad = TinyAsrLibrary.ReadModelFile(Path.Combine(Path.GetDirectoryName(modelPath)!, TinyAsrPacks.VadFileName));
        var error = new byte[TinyAsrLibrary.ErrorBufferSize];
        fixed (byte* packBytes = pack, vadBytes = vad, errorBytes = error)
        {
            models = library.Load(packBytes, (nuint)pack.Length, vadBytes, (nuint)vad.Length, errorBytes, (nuint)error.Length);
        }

        if (models == 0)
        {
            throw new TinyAsrException($"tinyasr couldn't load {Path.GetFileName(modelPath)}: {TinyAsrLibrary.ReadString(error)}.");
        }

        var used = Math.Clamp(threads, 1, GetMaxThreads(PowerThrottling.IsDisabled, Environment.ProcessorCount));
        library.SetThreads(models, (uint)used);
        logger.LogDebug("tinyasr loaded {Model} with {Threads} threads.", name, used);
    }

    /// <inheritdoc/>
    public string ModelPath { get; }

    /// <inheritdoc/>
    public SpeechEngine Engine => SpeechEngine.TinyAsr;

    /// <inheritdoc/>
    public string? Device => "CPU";

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">The pack doesn't have the language (parameter <c>language</c>), or the samples aren't all finite numbers (parameter <c>samples</c>).</exception>
    /// <exception cref="TinyAsrException">The library rejected the call.</exception>
    public async Task<TranscriptionResult> TranscribeAsync(float[] samples, SpeechRequest request, IProgress<int>? progress, CancellationToken cancellationToken)
    {
        var code = TinyAsrPacks.GetLanguageCode(name, request.Language)
            ?? throw new ArgumentException($"{name} doesn't support the language '{request.Language}'. Pass {TinyAsrPacks.ModelName} as the model to use the pack that has it.", "language");

        // The library is built to stop the process on an internal error, so nothing questionable reaches it.
        if (Array.Exists(samples, sample => !float.IsFinite(sample)))
        {
            throw new ArgumentException("The audio has samples that aren't finite numbers, so it can't be transcribed. Convert the file again, for example with ffmpeg, and try again.", nameof(samples));
        }

        var words = await Task.Run(() => Run(samples, code, progress, cancellationToken), CancellationToken.None);
        cancellationToken.ThrowIfCancellationRequested();
        var duration = TimeSpan.FromSeconds(samples.Length / (double)AudioDecoder.SampleRate);
        return new TranscriptionResult(
            SegmentBuilder.Build(words),
            words.Count == 0 ? [] : [new SpeechSpan(TimeSpan.Zero, duration)],
            duration,
            words.Count == 0 ? null : TinyAsrPacks.GetBaseCode(code));
    }

    /// <inheritdoc/>
    public unsafe void Dispose()
    {
        if (models != 0)
        {
            library.Free(models);
            models = 0;
        }
    }

    /// <summary>Gets the most threads that make the library faster.</summary>
    /// <param name="fullSpeed">Whether Windows runs the process at full speed.</param>
    /// <param name="processors">The number of logical processors.</param>
    /// <returns>Four, or up to eight at full speed on processors with more than eight logical processors.</returns>
    internal static int GetMaxThreads(bool fullSpeed, int processors) =>
        fullSpeed ? Math.Clamp(processors / 2, DefaultMaxThreads, FullSpeedMaxThreads) : DefaultMaxThreads;

    /// <summary>Reads the words of one piece from the library's JSON.</summary>
    /// <param name="json">An array of <c>{"text","start","end","join"}</c>, with times in seconds.</param>
    /// <param name="piece">The index of the piece, which becomes the group of its words.</param>
    /// <param name="words">Receives the words.</param>
    internal static void ReadWords(ReadOnlySpan<byte> json, int piece, List<TimedWord> words)
    {
        var reader = new Utf8JsonReader(json);
        string? text = null;
        double start = 0;
        double end = 0;
        var joined = false;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.StartObject)
            {
                (text, start, end, joined) = (null, 0, 0, false);
            }
            else if (reader.TokenType == JsonTokenType.EndObject && !string.IsNullOrWhiteSpace(text))
            {
                words.Add(new TimedWord(text, (long)Math.Round(start * 1000), (long)Math.Round(end * 1000), piece, joined));
            }
            else if (reader.TokenType == JsonTokenType.PropertyName)
            {
                if (reader.ValueTextEquals("text"u8))
                {
                    reader.Read();
                    text = reader.GetString();
                }
                else if (reader.ValueTextEquals("start"u8))
                {
                    reader.Read();
                    start = reader.GetDouble();
                }
                else if (reader.ValueTextEquals("end"u8))
                {
                    reader.Read();
                    end = reader.GetDouble();
                }
                else if (reader.ValueTextEquals("join"u8))
                {
                    reader.Read();
                    joined = reader.GetBoolean();
                }
                else
                {
                    reader.Read();
                    reader.Skip();
                }
            }
        }
    }

    private unsafe List<TimedWord> Run(float[] samples, string code, IProgress<int>? progress, CancellationToken cancellationToken)
    {
        var words = new List<TimedWord>();
        var error = new byte[TinyAsrLibrary.ErrorBufferSize];
        nint file;
        fixed (byte* language = TranscribeCppLibrary.Utf8(code), errorBytes = error)
        {
            file = library.FileNew(models, language, DefaultBeam, errorBytes, (nuint)error.Length);
        }

        if (file == 0)
        {
            throw new TinyAsrException($"tinyasr couldn't start a transcription with {name}: {TinyAsrLibrary.ReadString(error)}.");
        }

        try
        {
            var piece = 0;
            for (var offset = 0; offset < samples.Length && !cancellationToken.IsCancellationRequested; offset += ChunkSamples)
            {
                var length = Math.Min(ChunkSamples, samples.Length - offset);
                fixed (float* chunk = &samples[offset])
                {
                    library.FilePush(file, chunk, (nuint)length);
                }

                Drain();
                progress?.Report((int)(100L * (offset + length) / samples.Length));
            }

            library.FileFinish(file);
            Drain();

            void Drain()
            {
                byte* json;
                while (!cancellationToken.IsCancellationRequested && (json = library.FileNext(file)) != null)
                {
                    ReadWords(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(json), piece++, words);
                }
            }
        }
        finally
        {
            library.FileFree(file);
        }

        return words;
    }
}

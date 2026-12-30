using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using LocalWhisperMcp.TranscribeCpp;
using Microsoft.Extensions.Logging;

namespace LocalWhisperMcp;

/// <summary>Holds one model loaded in transcribe.cpp, Parakeet or Cohere Transcribe, and transcribes 16 kHz mono samples with it.</summary>
/// <remarks>
/// These models cut long audio into segments at pauses by themselves, so they need no VAD, and
/// they take no prompt. Every run goes through <see cref="LoopGuard"/>.
/// </remarks>
internal sealed class TranscribeCppModel : ISpeechModel
{
    private const int SamplesPerMs = AudioDecoder.SampleRate / 1000;

    // Shorter audio has no word in it, and the library rejects it as an invalid argument.
    private const int MinSamples = AudioDecoder.SampleRate / 10;

    // The library decodes audio up to this long in one window.
    private const int LongFormSamples = AudioDecoder.SampleRate * 30;

    // The library cuts a decode at 512 tokens, which take more characters than this in most
    // languages. Speech stays under it: a segment lasts up to 35 s, about 700 characters.
    private const int TruncatedLength = 1000;

    private readonly ILogger logger;
    private readonly int threads;
    private readonly string name;
    private HashSet<string> languages = [];
    private bool onCpu;
    private int timestamps = Native.TimestampsToken;

    // One byte that the abort callback reads; the cancellation token sets it.
    private nint abortFlag;
    private nint model;
    private nint session;

    /// <summary>Initializes a new instance of the <see cref="TranscribeCppModel"/> class and loads the model.</summary>
    /// <param name="modelPath">The path to the GGUF model file.</param>
    /// <param name="runtime">The preferred runtime: <c>auto</c>, <c>cpu</c>, <c>vulkan</c>, or <c>cuda</c>.</param>
    /// <param name="threads">The number of CPU threads to use.</param>
    /// <param name="logger">The logger for load events, loop repairs, and the library's messages.</param>
    /// <exception cref="TranscribeCppException">The library or the model couldn't load.</exception>
    public TranscribeCppModel(string modelPath, string runtime, int threads, ILogger logger)
    {
        ModelPath = modelPath;
        name = ModelCatalog.GetModelName(Path.GetFileName(modelPath)) ?? Path.GetFileName(modelPath);
        this.logger = logger;
        this.threads = threads;
        TranscribeCppLibrary.EnsureInitialized(cpuOnly: runtime == "cpu", logger);
        if (runtime == "cuda")
        {
            logger.LogWarning("{Model} doesn't run on CUDA in this version; using {Backend}, or the CPU if it isn't available.", name, OperatingSystem.IsMacOS() ? "Metal" : "Vulkan");
        }

        // Every preference ends with the CPU, as Whisper's runtimes do. AUTO picks the best GPU the
        // library registered: Vulkan on Windows and Linux, Metal on an Apple silicon Mac. A Mac has
        // no Vulkan, so a request for it, or for CUDA, gets the Mac's own GPU instead.
        Open(runtime switch
        {
            "cpu" => [Native.BackendCpu],
            "vulkan" or "cuda" when !OperatingSystem.IsMacOS() => [Native.BackendVulkan, Native.BackendCpu],
            _ => [Native.BackendAuto, Native.BackendCpu],
        });
    }

    /// <inheritdoc/>
    public string ModelPath { get; }

    /// <inheritdoc/>
    public SpeechEngine Engine => SpeechEngine.TranscribeCpp;

    /// <inheritdoc/>
    public string? Device { get; private set; }

    /// <summary>Gets the language codes the model supports.</summary>
    public IReadOnlyCollection<string> Languages => languages;

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">The model doesn't support the language (parameter <c>language</c>), or the samples aren't all finite numbers (parameter <c>samples</c>).</exception>
    public async Task<TranscriptionResult> TranscribeAsync(float[] samples, SpeechRequest request, IProgress<int>? progress, CancellationToken cancellationToken)
    {
        var duration = TimeSpan.FromSeconds(samples.Length / (double)AudioDecoder.SampleRate);
        CheckLanguage(languages, request.Language, name);
        if (samples.Length < MinSamples)
        {
            return new TranscriptionResult([], [], duration, null);
        }

        if (Array.Exists(samples, sample => !float.IsFinite(sample)))
        {
            throw new ArgumentException("The audio has samples that aren't finite numbers, so it can't be transcribed. Convert the file again, for example with ffmpeg, and try again.", nameof(samples));
        }

        // The library reports no progress, so the client gets one message when the work starts.
        progress?.Report(0);
        var language = request.Language == "auto" ? null : TranscribeCppLibrary.Utf8(request.Language);
        IReadOnlyList<TimedWord> words;
        try
        {
            words = await RunAsync(samples, duration, language, cancellationToken);
        }
        catch (TranscribeCppException exception) when (exception.Status is Native.ErrorBackend or Native.ErrorOutOfMemory && !onCpu)
        {
            // A GPU that fails while it runs, such as a driver reset or a lack of memory, leaves the CPU to finish the job.
            logger.LogWarning(exception, "{Model} failed on {Device}; loading it on the CPU and transcribing again.", name, Device);
            Close();
            Open([Native.BackendCpu]);
            words = await RunAsync(samples, duration, language, cancellationToken);
        }

        // The library doesn't report the language these models hear, so the json format reports null.
        return new TranscriptionResult(SegmentBuilder.Build(words), [new SpeechSpan(TimeSpan.Zero, duration)], duration, null);
    }

    /// <summary>Checks that a model supports a language.</summary>
    /// <param name="languages">The language codes the model supports.</param>
    /// <param name="language">A language code, or <c>auto</c>, which every model accepts.</param>
    /// <param name="modelName">The model name, for the message.</param>
    /// <exception cref="ArgumentException">The model doesn't support the language; the parameter name is <c>language</c>.</exception>
    internal static void CheckLanguage(IReadOnlyCollection<string> languages, string language, string modelName)
    {
        if (language != "auto" && !languages.Contains(language))
        {
            throw new ArgumentException(
                $"{modelName} doesn't support the language '{language}'. It supports {string.Join(", ", languages.Order(StringComparer.Ordinal))}. " +
                $"Use a Whisper model, such as {ServerSettings.DefaultModelName}, for other languages.",
                "language");
        }
    }

    /// <summary>Picks the timestamps to ask a model for.</summary>
    /// <param name="finest">The finest kind the model has.</param>
    /// <returns>Token timestamps if the model has them, for the loop guard, and word timestamps otherwise.</returns>
    /// <exception cref="TranscribeCppException">The model doesn't time words.</exception>
    internal static int ChooseTimestamps(int finest) => finest switch
    {
        >= Native.TimestampsToken => Native.TimestampsToken,
        Native.TimestampsWord => Native.TimestampsWord,
        _ => throw new TranscribeCppException("The model doesn't give the times of its words, which the server needs."),
    };

    /// <summary>Finds the segments whose decode ran out of output budget, which the library reports only for the whole run.</summary>
    /// <param name="texts">The text of each segment.</param>
    /// <returns>The indexes of the segment with the longest text, and of any other with more text than speech fills.</returns>
    internal static IReadOnlyCollection<int> FindTruncated(IReadOnlyList<string> texts)
    {
        var longest = texts.Count == 0 ? 0 : texts.Max(text => text.Length);
        return [.. Enumerable.Range(0, texts.Count).Where(i => texts[i].Length == longest || texts[i].Length >= TruncatedLength)];
    }

    /// <inheritdoc/>
    public unsafe void Dispose()
    {
        Close();
        if (abortFlag != 0)
        {
            NativeMemory.Free((void*)abortFlag);
            abortFlag = 0;
        }
    }

    private static unsafe string DescribeDevice(nint device)
    {
        if (device == 0)
        {
            return "CPU";
        }

        Native.DeviceInfo info;
        Native.transcribe_device_info_init(&info);
        if (Native.transcribe_device_get_info(device, &info) != Native.Ok || info.DeviceType == 0)
        {
            return "CPU";
        }

        var api = Native.ReadString(info.Kind) switch
        {
            "vulkan" => "Vulkan",
            "metal" => "Metal",
            "cuda" => "CUDA",
            "rocm" => "ROCm",
            var other => other,
        };
        var name = Native.ReadString(info.Description) is { Length: > 0 } description ? description : Native.ReadString(info.Name);
        return $"{name} ({api})";
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe byte OnAbort(void* userData) => Volatile.Read(ref *(byte*)userData);

    private static unsafe void SetFlag(nint flag, byte value) => Volatile.Write(ref *(byte*)flag, value);

    private async Task<IReadOnlyList<TimedWord>> RunAsync(float[] samples, TimeSpan duration, byte[]? language, CancellationToken cancellationToken)
    {
        SetFlag(abortFlag, 0);
        using var registration = cancellationToken.Register(static state => SetFlag((nint)state!, 1), abortFlag);
        var words = await Task.Run(
            () => LoopGuard.Transcribe(
                (startMs, endMs) => Decode(samples, startMs, endMs, language, cancellationToken),
                (long)duration.TotalMilliseconds,
                OnLoop),
            CancellationToken.None);
        cancellationToken.ThrowIfCancellationRequested();
        return words;
    }

    private void OnLoop(LoopSignal signal, bool repaired)
    {
        if (repaired)
        {
            logger.LogWarning("{Model} got stuck at {Seconds:F1} s ({Reason}); transcribing that stretch again in two parts.", name, signal.AtMs / 1000.0, signal.Reason);
        }
        else
        {
            logger.LogWarning("{Model} got stuck at {Seconds:F1} s ({Reason}) and the stretch can't be split further; {Outcome}.", name, signal.AtMs / 1000.0, signal.Reason, signal.TokensPiledUp ? "keeping the words before it and dropping the rest of that segment" : "keeping its words as they are");
        }
    }

    // Opens the model on the first backend that has room for both the weights and a session.
    private void Open(int[] requests)
    {
        for (var i = 0; ; i++)
        {
            try
            {
                OpenOn(requests[i..]);
                return;
            }
            catch (TranscribeCppException exception) when (exception.Status is Native.ErrorBackend or Native.ErrorOutOfMemory && i + 1 < requests.Length)
            {
                logger.LogWarning("{Message} Trying the next backend.", exception.Message);
            }
        }
    }

    private unsafe void OpenOn(int[] requests)
    {
        model = Load(requests);
        try
        {
            Native.Capabilities capabilities;
            Native.transcribe_capabilities_init(&capabilities);
            TranscribeCppLibrary.Check(Native.transcribe_model_get_capabilities(model, &capabilities), "to read the model's capabilities");
            var codes = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < capabilities.LanguageCount; i++)
            {
                codes.Add(Native.ReadString(capabilities.Languages[i]));
            }

            languages = codes;
            timestamps = ChooseTimestamps(capabilities.MaxTimestampKind);

            Native.SessionParams parameters;
            Native.transcribe_session_params_init(&parameters);
            parameters.Threads = threads;
            nint created;
            TranscribeCppLibrary.Check(Native.transcribe_session_init(model, &parameters, &created), "to open a session");
            session = created;

            if (abortFlag == 0)
            {
                abortFlag = (nint)NativeMemory.AllocZeroed(1);
            }

            Native.transcribe_set_abort_callback(session, &OnAbort, (void*)abortFlag);
            Device = DescribeDevice(Native.transcribe_model_device(model));
            onCpu = Device == "CPU";
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Close()
    {
        if (session != 0)
        {
            Native.transcribe_session_free(session);
            session = 0;
        }

        if (model != 0)
        {
            Native.transcribe_model_free(model);
            model = 0;
        }
    }

    private unsafe nint Load(int[] requests)
    {
        var path = TranscribeCppLibrary.Utf8(ModelPath);
        TranscribeCppException? last = null;
        foreach (var request in requests)
        {
            if (!Native.transcribe_backend_available(request))
            {
                if (request != Native.BackendCpu)
                {
                    logger.LogWarning("transcribe.cpp has no {Backend} device on this computer; trying the next backend.", request == Native.BackendVulkan ? "Vulkan" : "GPU");
                }

                continue;
            }

            Native.ModelLoadParams parameters;
            Native.transcribe_model_load_params_init(&parameters);
            parameters.Backend = request;
            nint loaded;
            int status;
            fixed (byte* file = path)
            {
                status = Native.transcribe_model_load_file(file, &parameters, &loaded);
            }

            if (status == Native.Ok && loaded != 0)
            {
                return loaded;
            }

            last = new TranscribeCppException($"transcribe.cpp couldn't load {Path.GetFileName(ModelPath)}: {Native.Describe(status)}.", status);
            logger.LogWarning("{Message} Trying the next backend.", last.Message);
        }

        throw last ?? new TranscribeCppException("transcribe.cpp has no backend that can run the model.");
    }

    private unsafe DecodeRun Decode(float[] samples, long startMs, long endMs, byte[]? language, CancellationToken cancellationToken)
    {
        // The library checks the abort flag only after its encoder, so a run that was cancelled
        // before it starts doesn't start.
        cancellationToken.ThrowIfCancellationRequested();
        var first = (int)Math.Clamp(startMs * SamplesPerMs, 0, samples.Length);
        var last = (int)Math.Clamp(endMs * SamplesPerMs, first, samples.Length);
        if (last - first < MinSamples)
        {
            // The library rejects a stretch this short; it holds no word.
            return new DecodeRun([], [], [], false);
        }

        int status;
        fixed (float* pcm = samples)
        fixed (byte* code = language)
        {
            Native.RunParams parameters;
            Native.transcribe_run_params_init(&parameters);
            parameters.Timestamps = timestamps;
            parameters.Language = code;
            status = Native.transcribe_run(session, pcm + first, last - first, &parameters);
        }

        if (status == Native.ErrorAborted)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        var stoppedEarly = status is Native.ErrorOutputRepetition or Native.ErrorOutputTruncated;
        if (status != Native.Ok && !stoppedEarly)
        {
            TranscribeCppLibrary.Check(status, "to transcribe");
        }

        var words = new List<TimedWord>();
        Native.Word word;
        Native.transcribe_word_init(&word);
        for (var i = 0; i < Native.transcribe_n_words(session); i++)
        {
            if (Native.transcribe_get_word(session, i, &word) == Native.Ok && word.Text != null)
            {
                words.Add(new TimedWord(Native.ReadString(word.Text), word.StartMs, word.EndMs, word.SegmentIndex));
            }
        }

        var tokens = new List<long>();
        Native.Token token;
        Native.transcribe_token_init(&token);
        for (var i = 0; i < Native.transcribe_n_tokens(session); i++)
        {
            if (Native.transcribe_get_token(session, i, &token) == Native.Ok && token.Text != null)
            {
                tokens.Add(token.StartMs);
            }
        }

        var segments = new List<TimedSpan>();
        var texts = new List<string>();
        Native.Segment segment;
        Native.transcribe_segment_init(&segment);
        for (var i = 0; i < Native.transcribe_n_segments(session); i++)
        {
            if (Native.transcribe_get_segment(session, i, &segment) == Native.Ok)
            {
                segments.Add(new TimedSpan(segment.StartMs, segment.EndMs));
                texts.Add(Native.ReadString(segment.Text));
            }
        }

        if (timestamps == Native.TimestampsWord)
        {
            // Every segment keeps its place in the audio, even when its decode was cut short, but
            // some or all of its words can be missing from the rows.
            var complete = segments.SelectMany((span, i) => WordRows.Complete(texts[i], [.. words.Where(row => row.Group == i)], span, i)).ToList();
            var estimated = complete.Count(row => row.Estimated);
            if (estimated > 0)
            {
                logger.LogInformation("{Model} gave no times for {Count} of {Total} words, so theirs are estimated.", name, estimated, complete.Count);
            }

            return new DecodeRun(complete, [], segments, stoppedEarly) { TruncatedSegments = stoppedEarly ? FindTruncated(texts) : null };
        }

        // On audio longer than one window, an early stop returns before the library joins the
        // windows, so the rows hold only the last window, with times from its own start. The guard
        // can't place those times, so it fails instead of cutting at a wrong one.
        if (stoppedEarly && last - first > LongFormSamples)
        {
            throw new TranscribeCppException($"transcribe.cpp stopped the decode early ({Native.Describe(status)}) in audio longer than {LongFormSamples / AudioDecoder.SampleRate} s.", status);
        }

        return new DecodeRun(words, tokens, segments, stoppedEarly);
    }
}

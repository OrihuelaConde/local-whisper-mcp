using LocalWhisperMcp.TinyAsr;
using Microsoft.Extensions.Logging.Abstractions;

namespace LocalWhisperMcp.Tests;

/// <summary>Runs a TinyASR pack itself, when <c>LOCAL_WHISPER_TEST_TINYASR</c> names one next to its support files.</summary>
public sealed class TinyAsrModelTests
{
    private const string SkipReason = "Set LOCAL_WHISPER_TEST_TINYASR to the path of tinyasr-en-es-it-pt.tzf.gz, with the VAD and language detection models next to it, to run this test.";

    private static readonly string? ModelPath = Environment.GetEnvironmentVariable("LOCAL_WHISPER_TEST_TINYASR");

    [Fact]
    public async Task Silence_gives_no_segments_and_no_language()
    {
        Assert.SkipWhen(ModelPath is null, SkipReason);
        var silence = new float[AudioDecoder.SampleRate * 5];
        using var model = new TinyAsrModel(ModelPath!, 4, NullLogger.Instance);

        var result = await model.TranscribeAsync(silence, new SpeechRequest("es"), null, CancellationToken.None);
        var language = await TinyAsrLanguageDetector.DetectAsync(Support(TinyAsrPacks.LidFileName), Support(TinyAsrPacks.VadFileName), silence, ["en", "es"], CancellationToken.None);

        Assert.Empty(result.Segments);
        Assert.Null(result.Language);
        Assert.Null(language);
    }

    [Fact]
    public async Task Samples_that_arent_finite_and_other_languages_are_rejected()
    {
        Assert.SkipWhen(ModelPath is null, SkipReason);
        using var model = new TinyAsrModel(ModelPath!, 4, NullLogger.Instance);

        await Assert.ThrowsAsync<ArgumentException>("samples", () => model.TranscribeAsync([0, float.NaN], new SpeechRequest("es"), null, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>("language", () => model.TranscribeAsync([0], new SpeechRequest("ja"), null, CancellationToken.None));
    }

    [Fact]
    public async Task A_cancelled_transcription_stops()
    {
        Assert.SkipWhen(ModelPath is null, SkipReason);
        using var model = new TinyAsrModel(ModelPath!, 4, NullLogger.Instance);
        using var cancellation = new CancellationTokenSource();
        var progress = new CancelOnFirstReport(cancellation);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => model.TranscribeAsync(new float[AudioDecoder.SampleRate * 600], new SpeechRequest("es"), progress, cancellation.Token));

        Assert.Equal(1, progress.Reports);
    }

    [Fact]
    public void A_file_that_isnt_a_pack_fails_with_a_clear_error()
    {
        Assert.SkipWhen(ModelPath is null, SkipReason);

        var error = Assert.Throws<TinyAsrException>(() => new TinyAsrModel(Support(TinyAsrPacks.LidFileName), 4, NullLogger.Instance));

        Assert.StartsWith("tinyasr couldn't load tinyasr-tinylid.bin.gz:", error.Message);
    }

    private static string Support(string fileName) => Path.Combine(Path.GetDirectoryName(ModelPath)!, fileName);

    private sealed class CancelOnFirstReport(CancellationTokenSource source) : IProgress<int>
    {
        public int Reports { get; private set; }

        public void Report(int value)
        {
            Reports++;
            source.Cancel();
        }
    }
}

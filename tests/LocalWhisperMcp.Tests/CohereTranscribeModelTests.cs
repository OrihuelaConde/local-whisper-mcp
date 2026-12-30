using Microsoft.Extensions.Logging.Abstractions;

namespace LocalWhisperMcp.Tests;

/// <summary>Runs the Cohere Transcribe model itself, when <c>LOCAL_WHISPER_TEST_COHERE</c> names its GGUF file.</summary>
public sealed class CohereTranscribeModelTests
{
    private const string Skip = "Set LOCAL_WHISPER_TEST_COHERE to the path of cohere-transcribe-2.0-Q8_0.gguf to run this test.";

    private static readonly string? ModelPath = Environment.GetEnvironmentVariable("LOCAL_WHISPER_TEST_COHERE");

    [Fact]
    public async Task Silence_gives_no_segments_and_an_unsupported_language_is_rejected()
    {
        Assert.SkipWhen(ModelPath is null, Skip);
        using var model = new TranscribeCppModel(ModelPath!, "cpu", 8, NullLogger.Instance);

        Assert.Equal(["ar", "de", "el", "en", "es", "fr", "it", "ja", "ko", "nl", "pl", "pt", "vi", "zh"], model.Languages.Order(StringComparer.Ordinal));
        var result = await model.TranscribeAsync(new float[AudioDecoder.SampleRate * 5], new SpeechRequest("auto"), null, CancellationToken.None);
        Assert.Empty(result.Segments);
        await Assert.ThrowsAsync<ArgumentException>(() => model.TranscribeAsync(new float[AudioDecoder.SampleRate], new SpeechRequest("ru"), null, CancellationToken.None));
    }

    [Fact]
    public async Task Cancellation_stops_a_long_transcription()
    {
        Assert.SkipWhen(ModelPath is null, Skip);
        using var model = new TranscribeCppModel(ModelPath!, "cpu", 8, NullLogger.Instance);
        var samples = new float[AudioDecoder.SampleRate * 600];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = 0.1f * MathF.Sin(2 * MathF.PI * 440 * i / AudioDecoder.SampleRate);
        }

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => model.TranscribeAsync(samples, new SpeechRequest("es"), null, cancellation.Token));

        // The library checks for cancellation between pieces of up to 35 s, which take a few seconds each here.
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"The run took {watch.Elapsed.TotalSeconds:F1} s to stop.");
    }
}

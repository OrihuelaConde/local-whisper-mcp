namespace LocalWhisperMcp.TinyAsr;

/// <summary>Finds which language is spoken in a recording, so the server knows which TinyASR pack to use.</summary>
/// <remarks>
/// It runs tinylid, a model of 4 MB in the tinyasr library, on the speech that Silero VAD finds.
/// tinylid hears the first 30 seconds of speech, so a recording that switches languages counts as the first one.
/// </remarks>
internal static class TinyAsrLanguageDetector
{
    // Speech may start late, after music or silence, so the search goes on in windows of this length.
    private const int WindowSamples = AudioDecoder.SampleRate * 120;

    /// <summary>Finds the language of a recording.</summary>
    /// <param name="lidPath">The path to the tinylid model.</param>
    /// <param name="vadPath">The path to the VAD model.</param>
    /// <param name="samples">The 16 kHz mono samples.</param>
    /// <param name="candidates">The language codes to choose from.</param>
    /// <param name="cancellationToken">The token to cancel the detection.</param>
    /// <returns>One of the candidates with its probability among them, or <see langword="null"/> if there is no speech.</returns>
    /// <exception cref="TinyAsrException">The library or a model couldn't load.</exception>
    public static Task<(string Code, float Probability)?> DetectAsync(string lidPath, string vadPath, float[] samples, IReadOnlyCollection<string> candidates, CancellationToken cancellationToken) =>
        Task.Run(() => Detect(lidPath, vadPath, samples, candidates, cancellationToken), cancellationToken);

    private static unsafe (string Code, float Probability)? Detect(string lidPath, string vadPath, float[] samples, IReadOnlyCollection<string> candidates, CancellationToken cancellationToken)
    {
        var library = TinyAsrLibrary.Instance;
        var lid = TinyAsrLibrary.ReadModelFile(lidPath);
        var vad = TinyAsrLibrary.ReadModelFile(vadPath);
        nint model;
        fixed (byte* bytes = lid)
        {
            model = library.LidLoad(bytes, (nuint)lid.Length);
        }

        if (model == 0)
        {
            throw new TinyAsrException($"tinyasr couldn't load {Path.GetFileName(lidPath)}.");
        }

        try
        {
            fixed (byte* bytes = vad)
            {
                if (library.LidSetVad(model, bytes, (nuint)vad.Length) != 0)
                {
                    throw new TinyAsrException($"tinyasr couldn't load {Path.GetFileName(vadPath)}.");
                }
            }

            var buffer = new byte[64];
            fixed (byte* codes = TranscribeCpp.TranscribeCppLibrary.Utf8(string.Join(',', candidates)), found = buffer)
            {
                for (var offset = 0; offset < samples.Length; offset += WindowSamples)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    float probability;
                    int status;
                    fixed (float* window = &samples[offset])
                    {
                        status = library.LidDetect(model, window, (nuint)Math.Min(WindowSamples, samples.Length - offset), codes, found, (nuint)buffer.Length, &probability);
                    }

                    if (status == 1)
                    {
                        return (TinyAsrLibrary.ReadString(buffer), probability);
                    }

                    if (status < 0)
                    {
                        throw new TinyAsrException("tinyasr couldn't detect the language of the audio.");
                    }
                }
            }

            return null;
        }
        finally
        {
            library.LidFree(model);
        }
    }
}

using LocalWhisperMcp.TinyAsr;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace LocalWhisperMcp;

/// <summary>Implements the <c>download</c> command, which fetches models before the first transcription.</summary>
internal static class ModelDownloadCommand
{
    /// <summary>Downloads the requested models, and the VAD model if any of them is a Whisper model.</summary>
    /// <param name="names">The model names; empty for the default model.</param>
    /// <param name="settings">The server settings.</param>
    /// <param name="warnings">The settings warnings to print first.</param>
    /// <returns>The process exit code: 0 on success, 1 if a download failed, or 2 for an unknown model.</returns>
    public static async Task<int> RunAsync(IReadOnlyList<string> names, ServerSettings settings, IReadOnlyList<string> warnings)
    {
        using var loggerFactory = LoggerFactory.Create(logging => logging
            .AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace)
            .AddSimpleConsole(options =>
            {
                options.SingleLine = true;
                options.ColorBehavior = LoggerColorBehavior.Disabled;
            }));
        var logger = loggerFactory.CreateLogger("download");
        foreach (var warning in warnings)
        {
            logger.LogWarning("{Warning}", warning);
        }

        var models = names.Count == 0 ? [settings.DefaultModel] : names.Select(name => ModelCatalog.Normalize(name) ?? name).ToArray();
        if (models.FirstOrDefault(name => !ModelCatalog.KnownModels.Contains(name) && ModelCatalog.GetEngine(name) != SpeechEngine.TinyAsr) is { } unknown)
        {
            Console.Error.WriteLine($"Unknown model '{unknown}'. Models: {string.Join(", ", ModelCatalog.KnownModels)}.");
            return 2;
        }

        using var store = new ModelStore(settings.ModelsDirectory, logger);
        var exitCode = 0;
        var fileNames = models.SelectMany(name => GetFileNames(name, settings.DefaultLanguage)).Distinct().ToList();
        if (models.Any(name => ModelCatalog.GetEngine(name) == SpeechEngine.Whisper))
        {
            fileNames.Add(ModelCatalog.VadModelFileName);
        }

        foreach (var fileName in fileNames)
        {
            var download = store.Ensure(fileName);
            while (!download.Completion.IsCompleted)
            {
                await Task.WhenAny(download.Completion, Task.Delay(TimeSpan.FromSeconds(5)));
                if (!download.Completion.IsCompleted && download.GetStatus() is { Percent: { } percent } status)
                {
                    logger.LogInformation("{File}: {Percent:F0}% of {Megabytes:F0} MB.", fileName, percent, status.TotalBytes / 1e6);
                }
            }

            try
            {
                // Standard output carries only the paths, so scripts can use them.
                Console.WriteLine(await download.Completion);
            }
            catch (Exception)
            {
                // The store already logged the error.
                exitCode = 1;
            }
        }

        return exitCode;
    }

    /// <summary>Gets the files that a model needs, except Whisper's VAD model.</summary>
    /// <param name="name">The model name.</param>
    /// <param name="language">The default language, which chooses the TinyASR pack.</param>
    /// <returns>The file names. For <c>tinyasr</c> without a default language, only its support files: the first transcription downloads the pack.</returns>
    internal static IEnumerable<string> GetFileNames(string name, string language)
    {
        if (ModelCatalog.GetEngine(name) != SpeechEngine.TinyAsr)
        {
            return [ModelCatalog.GetFileName(name)];
        }

        var pack = name == TinyAsrPacks.ModelName ? TinyAsrPacks.FindModel(language) : name;
        return [.. TinyAsrPacks.SupportFiles.Select(file => file.FileName), .. pack is null ? Array.Empty<string>() : [ModelCatalog.GetFileName(pack)]];
    }
}

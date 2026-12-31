using LocalWhisperMcp.TinyAsr;

namespace LocalWhisperMcp;

/// <summary>Writes the advice that status gives Claude: how to hand over the audio, and which model to pass.</summary>
/// <remarks>
/// With the extension alone, without the skill, this is all that Claude knows about using the server.
/// It travels in the status reply because some clients drop the server instructions, and because the
/// server already knows the facts that a fixed text can only describe as conditions, such as the
/// default model or whether this build runs Parakeet. The model rules match the ones in
/// plugin/skills/local-whisper/SKILL.md, so both give the same answer when the skill is installed too.
/// </remarks>
internal static class UsageGuidance
{
    private const string ParakeetLanguages =
        "Bulgarian, Croatian, Czech, Danish, Dutch, English, Estonian, Finnish, French, German, Greek, Hungarian, Italian, Latvian, " +
        "Lithuanian, Maltese, Polish, Portuguese, Romanian, Russian, Slovak, Slovenian, Spanish, Swedish, or Ukrainian";

    private const string CohereLanguages =
        "Arabic, Chinese, Dutch, English, French, German, Greek, Italian, Japanese, Korean, Polish, Portuguese, Spanish, or Vietnamese";

    /// <summary>Builds the advice for this computer.</summary>
    /// <param name="facts">What the server knows about the computer and the settings.</param>
    /// <returns>The advice.</returns>
    public static Guidance Build(GuidanceFacts facts) => new(DescribeAudio(facts), DescribeModel(facts));

    private static List<string> DescribeAudio(GuidanceFacts facts)
    {
        List<string> steps =
        [
            "A file inside the inbox or an allowed root: pass its absolute path as it is.",
            $"Any other file, such as a chat attachment or a file elsewhere on the computer: copy it into the inbox, {facts.Inbox}, keeping its name, and pass the path of the copy. " +
            "If this chat runs in the cloud and is linked to the computer, ask for write access to the inbox with the device tool that requests folder access, and then copy the file with the device tool that writes files. " +
            "Copy only into the inbox: the server deletes the copy there after transcribing it, and nowhere else. Tell the user that it did.",
            "If no tool can copy the file, ask the user for its full path on this computer.",
            "The user chose this server to keep the audio on their computer, so don't transcribe it another way or send it to an online service.",
        ];
        if (!facts.Ffmpeg)
        {
            var install = OperatingSystem.IsWindows() ? ", with winget install --id Gyan.FFmpeg"
                : OperatingSystem.IsMacOS() ? ", with brew install ffmpeg"
                : string.Empty;
            steps.Add($"ffmpeg isn't installed, so only WAV, Ogg Opus, and MP3 work. For M4A, FLAC, or video, ask the user to install ffmpeg{install}.");
        }

        return steps;
    }

    private static List<string> DescribeModel(GuidanceFacts facts)
    {
        var parakeet = facts.CanUse(ModelCatalog.ParakeetUltra);

        // Without a GPU, Cohere Transcribe takes too long to offer it.
        var cohere = facts.RunsOnCpu != true && facts.CanUse(ModelCatalog.CohereTranscribe2);
        var ownDefault = facts.DefaultModel != ServerSettings.DefaultModelName;
        var useWhisper = ownDefault ? $"pass {ServerSettings.DefaultModelName}" : "omit model";

        List<string> cases = ["The user names a model: pass it."];
        if (facts.CanUse(TinyAsrPacks.ModelName))
        {
            cases.Add($"The user puts speed or a small download before accuracy: pass {TinyAsrPacks.ModelName}. It makes about twice as many errors, so don't choose it for another reason.");
        }

        if (ownDefault)
        {
            var languages = DescribeLanguages(facts.DefaultModel);
            cases.Add(
                $"The user set {facts.DefaultModel} as the default model: omit model, even when a later case fits. " +
                $"Go on only if the user asks for the best possible accuracy{(languages is null ? string.Empty : $", or the audio isn't in {languages}")}.");
        }

        if (cohere)
        {
            cases.Add(
                "The user asks for the best possible accuracy, you have no hints to pass, " +
                (facts.RunsOnCpu is null ? "the user hasn't said that the computer has no GPU, " : string.Empty) +
                $"and the audio is in {CohereLanguages}: pass {ModelCatalog.CohereTranscribe2}. " +
                "Skip this case for speech with voseo, such as Rioplatense Spanish (Argentina, Uruguay), because it changes the verb forms." +
                (facts.IsInstalled(ModelCatalog.CohereTranscribe2) ? string.Empty : " It isn't installed: tell the user first that it downloads 2.35 GB."));
        }

        if (parakeet)
        {
            var download = facts.IsInstalled(ModelCatalog.ParakeetUltra) ? string.Empty : " Its first use downloads about 740 MB.";
            cases.Add($"You have names to pass in hints, or the audio isn't in {ParakeetLanguages}: {useWhisper}. If you don't know the language of the audio, assume the one the user writes in.");
            if (facts.RunsOnCpu == true)
            {
                cases.Add($"Otherwise: pass {ModelCatalog.ParakeetUltra}, because this computer transcribes on the CPU, where it's many times faster.{download}");
                return cases;
            }

            cases.Add(
                $"The recording is long (several minutes or more) or has background noise{(facts.RunsOnCpu is null ? ", or the user says that the computer has no GPU" : string.Empty)}: " +
                $"pass {ModelCatalog.ParakeetUltra}.{download}");
        }

        cases.Add($"Otherwise: {useWhisper}.");
        return cases;
    }

    /// <summary>Names the languages of a default model, when it doesn't cover the ones that Whisper does.</summary>
    private static string? DescribeLanguages(string model) => model switch
    {
        ModelCatalog.ParakeetUltra => ParakeetLanguages,
        ModelCatalog.CohereTranscribe2 => CohereLanguages,
        _ when ModelCatalog.GetEngine(model) == SpeechEngine.TinyAsr => "a language that it covers",
        _ when model.Contains(".en", StringComparison.Ordinal) => "English",
        _ => null,
    };
}

/// <summary>Holds what the server knows when it writes the advice.</summary>
/// <param name="DefaultModel">The default model from the settings.</param>
/// <param name="RunsOnCpu">Whether Whisper runs on the CPU here, or <see langword="null"/> while no model has run to tell.</param>
/// <param name="InstalledModels">The names of the installed speech models.</param>
/// <param name="AutoDownload">Whether the server may download a missing model.</param>
/// <param name="HasTranscribeCpp">Whether this build includes transcribe.cpp.</param>
/// <param name="HasTinyAsr">Whether this build includes tinyasr.</param>
/// <param name="Inbox">The inbox folder.</param>
/// <param name="Ffmpeg">Whether ffmpeg is installed.</param>
internal sealed record GuidanceFacts(
    string DefaultModel,
    bool? RunsOnCpu,
    IReadOnlyList<string> InstalledModels,
    bool AutoDownload,
    bool HasTranscribeCpp,
    bool HasTinyAsr,
    string Inbox,
    bool Ffmpeg)
{
    /// <summary>Checks whether a model is installed.</summary>
    /// <param name="model">The model name; <c>tinyasr</c> stands for any of its packs.</param>
    /// <returns><see langword="true"/> if its file is in the models directory.</returns>
    public bool IsInstalled(string model) => model == TinyAsrPacks.ModelName
        ? InstalledModels.Any(name => ModelCatalog.GetEngine(name) == SpeechEngine.TinyAsr)
        : InstalledModels.Contains(model);

    /// <summary>Checks whether a call that passes the model can work here.</summary>
    /// <param name="model">The name of a model that runs on transcribe.cpp or tinyasr.</param>
    /// <returns><see langword="true"/> if this build runs it, and it's installed or can be downloaded.</returns>
    public bool CanUse(string model) =>
        (ModelCatalog.GetEngine(model) == SpeechEngine.TinyAsr ? HasTinyAsr : HasTranscribeCpp) && (AutoDownload || IsInstalled(model));
}

/// <summary>Tells Claude how to use the server on this computer.</summary>
/// <param name="Audio">How to give transcribe a file it can read.</param>
/// <param name="Model">The cases that decide the model argument; the first one that matches wins.</param>
internal sealed record Guidance(IReadOnlyList<string> Audio, IReadOnlyList<string> Model);

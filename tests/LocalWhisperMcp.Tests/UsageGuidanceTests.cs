using System.ComponentModel;
using System.Reflection;

namespace LocalWhisperMcp.Tests;

public sealed class UsageGuidanceTests
{
    private static readonly GuidanceFacts Gpu = new(
        ServerSettings.DefaultModelName,
        RunsOnCpu: false,
        InstalledModels: [],
        AutoDownload: true,
        HasTranscribeCpp: true,
        HasTinyAsr: true,
        Inbox: "/home/me/.local-whisper-mcp/inbox",
        Ffmpeg: true);

    [Fact]
    public void With_a_gpu_parakeet_is_for_long_or_noisy_audio_and_whisper_for_the_rest()
    {
        var model = UsageGuidance.Build(Gpu).Model;

        Assert.Contains(model, line => line.StartsWith("The recording is long", StringComparison.Ordinal) && line.Contains("pass parakeet-ultra"));
        Assert.Equal("Otherwise: omit model.", model[^1]);
        Assert.DoesNotContain(model, line => line.Contains("no GPU"));
    }

    [Fact]
    public void On_the_cpu_parakeet_is_the_rule_and_cohere_is_not_offered()
    {
        var model = UsageGuidance.Build(Gpu with { RunsOnCpu = true }).Model;

        Assert.StartsWith("Otherwise: pass parakeet-ultra", model[^1]);
        Assert.DoesNotContain(model, line => line.Contains("cohere-transcribe-2"));
    }

    [Fact]
    public void Before_a_model_has_run_the_user_can_tell_that_there_is_no_gpu()
    {
        var model = UsageGuidance.Build(Gpu with { RunsOnCpu = null }).Model;

        Assert.Contains(model, line => line.Contains("or the user says that the computer has no GPU: pass parakeet-ultra"));
        Assert.Contains(model, line => line.Contains("hasn't said that the computer has no GPU") && line.Contains("cohere-transcribe-2"));
    }

    [Theory]
    [InlineData("base", null)]
    [InlineData("small.en-q5_1", "the audio isn't in English")]
    [InlineData("parakeet-ultra", "the audio isn't in Bulgarian")]
    [InlineData("cohere-transcribe-2", "the audio isn't in Arabic")]
    [InlineData("tinyasr", "the audio isn't in a language that it covers")]
    public void The_default_that_the_user_set_wins_over_the_later_cases(string defaultModel, string? exception)
    {
        var model = UsageGuidance.Build(Gpu with { DefaultModel = defaultModel }).Model.ToList();

        var own = model.FindIndex(line => line.StartsWith($"The user set {defaultModel} as the default model: omit model", StringComparison.Ordinal));
        Assert.InRange(own, 1, model.FindIndex(line => line.StartsWith("The recording is long", StringComparison.Ordinal)) - 1);
        Assert.Equal(exception is not null, model[own].Contains("the audio isn't in"));
        Assert.Contains(exception ?? "best possible accuracy.", model[own]);

        // Past that case, omitting the model would run the default that didn't fit.
        Assert.Equal($"Otherwise: pass {ServerSettings.DefaultModelName}.", model[^1]);
    }

    [Fact]
    public void Models_that_cannot_run_here_are_not_offered()
    {
        var bare = UsageGuidance.Build(Gpu with { HasTranscribeCpp = false, HasTinyAsr = false }).Model;
        var offline = UsageGuidance.Build(Gpu with { AutoDownload = false, InstalledModels = ["parakeet-ultra"] }).Model;

        Assert.Equal(["The user names a model: pass it.", "Otherwise: omit model."], bare);
        Assert.Contains(offline, line => line.Contains("pass parakeet-ultra"));
        Assert.DoesNotContain(offline, line => line.Contains("tinyasr") || line.Contains("cohere-transcribe-2"));
    }

    [Fact]
    public void Download_sizes_show_only_for_models_that_are_missing()
    {
        var missing = string.Join('\n', UsageGuidance.Build(Gpu).Model);
        var installed = string.Join('\n', UsageGuidance.Build(Gpu with { InstalledModels = ["parakeet-ultra", "cohere-transcribe-2"] }).Model);

        Assert.Contains("740 MB", missing);
        Assert.Contains("2.35 GB", missing);
        Assert.DoesNotContain("downloads", installed);
    }

    [Fact]
    public void The_audio_steps_name_the_inbox_and_mention_ffmpeg_only_when_it_is_missing()
    {
        Assert.Contains(UsageGuidance.Build(Gpu).Audio, line => line.Contains(Gpu.Inbox));
        Assert.DoesNotContain(UsageGuidance.Build(Gpu).Audio, line => line.Contains("ffmpeg"));
        Assert.Contains(UsageGuidance.Build(Gpu with { Ffmpeg = false }).Audio, line => line.Contains("ffmpeg isn't installed"));
    }

    [Fact]
    public void Instructions_and_descriptions_fit_the_2048_characters_that_claude_code_keeps()
    {
        var methods = typeof(TranscriptionTools).GetMethods(BindingFlags.Public | BindingFlags.Static);
        var descriptions = methods.Select(method => method.GetCustomAttribute<DescriptionAttribute>())
            .Concat(methods.SelectMany(method => method.GetParameters()).Select(parameter => parameter.GetCustomAttribute<DescriptionAttribute>()))
            .OfType<DescriptionAttribute>()
            .Select(attribute => attribute.Description)
            .Append(ServerInfo.Instructions)
            .ToList();

        Assert.True(descriptions.Count > 4);
        Assert.All(descriptions, text => Assert.InRange(text.Length, 1, 2048));
    }
}

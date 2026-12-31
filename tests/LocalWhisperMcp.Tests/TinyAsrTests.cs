using LocalWhisperMcp.TinyAsr;
using LocalWhisperMcp.TranscribeCpp;

namespace LocalWhisperMcp.Tests;

public sealed class TinyAsrTests
{
    [Fact]
    public void The_catalog_maps_every_pack_to_tinyasr_with_a_pinned_address_and_hash()
    {
        Assert.Equal(38, TinyAsrPacks.Models.Count);
        Assert.All([.. TinyAsrPacks.Models, .. TinyAsrPacks.SupportFiles], model =>
        {
            var uri = ModelCatalog.GetDownloadUri(model.FileName);
            Assert.NotNull(uri);
            Assert.StartsWith("https://huggingface.co/TelegramMessenger/TinyASR/resolve/0b8ad96c026b90e3d47e20fa2b3d7b0c87a68239/", uri.AbsoluteUri);
            Assert.Matches("^[0-9a-f]{64}$", ModelCatalog.GetPinnedSha256(model.FileName)!);
            Assert.True(ModelCatalog.IsTinyAsrFile(model.FileName));
        });
        Assert.All(TinyAsrPacks.Models, model =>
        {
            Assert.Equal(SpeechEngine.TinyAsr, ModelCatalog.GetEngine(model.Name));
            Assert.Equal(model.FileName, ModelCatalog.GetFileName(model.Name));
            Assert.Equal(model.Name, ModelCatalog.GetModelName(model.FileName));
        });
        Assert.Equal(40, TinyAsrPacks.Models.Concat(TinyAsrPacks.SupportFiles).Select(model => model.Sha256).Distinct().Count());
        Assert.False(ModelCatalog.IsTinyAsrFile("ggml-base.bin"));
    }

    [Fact]
    public void One_name_stands_for_all_the_packs()
    {
        Assert.Equal(SpeechEngine.TinyAsr, ModelCatalog.GetEngine("tinyasr"));
        Assert.Single(ModelCatalog.KnownModels, name => name.StartsWith("tinyasr", StringComparison.Ordinal));
        Assert.Equal("tinyasr", ModelCatalog.GetEngineName(SpeechEngine.TinyAsr));
        Assert.Null(TranscriptionTools.PromptFor(SpeechEngine.TinyAsr, "Mirtha Legrand"));
    }

    [Theory]
    [InlineData("es", "tinyasr-en-es-it-pt", "es")]
    [InlineData("en", "tinyasr-en-ru-uk", "en")]
    [InlineData("fa", "tinyasr-fa", "fa")]
    [InlineData("bn", "tinyasr-bn", "bn")]
    [InlineData("zh", "tinyasr-zh", "zh-Hans")]
    [InlineData("ar", "tinyasr-ar", "ar")]
    [InlineData("no", "tinyasr-nl-sv-no-da-is-af", "no-Bokmål")]
    [InlineData("nn", "tinyasr-nl-sv-no-da-is-af", "no-Nynorsk")]
    [InlineData("ku-Sorani", "tinyasr-ku", "ku-Sorani")]
    public void A_language_chooses_its_pack_and_the_code_the_pack_uses(string language, string model, string code)
    {
        Assert.Equal(model, TinyAsrPacks.FindModel(language));
        Assert.Equal(code, TinyAsrPacks.GetLanguageCode(model, language));
    }

    [Fact]
    public void A_language_without_a_pack_and_a_pack_without_the_language_give_null()
    {
        Assert.Null(TinyAsrPacks.FindModel("sw"));
        Assert.Null(TinyAsrPacks.GetLanguageCode("tinyasr-zh", "es"));
        Assert.Empty(TinyAsrPacks.GetDetectableLanguages("base"));
    }

    [Fact]
    public void Every_detectable_language_has_a_pack()
    {
        Assert.Equal(TinyAsrPacks.DetectableLanguages.Count, TinyAsrPacks.DetectableLanguages.Distinct().Count());
        Assert.All(TinyAsrPacks.DetectableLanguages, language => Assert.NotNull(TinyAsrPacks.FindModel(language)));
        Assert.Equal(["en", "es", "it", "pt"], TinyAsrPacks.GetDetectableLanguages("tinyasr-en-es-it-pt"));
        Assert.Equal(["zh"], TinyAsrPacks.GetDetectableLanguages("tinyasr-zh"));
    }

    [Fact]
    public void A_download_brings_the_support_files_and_the_pack_of_the_default_language()
    {
        Assert.Equal([TinyAsrPacks.VadFileName, TinyAsrPacks.LidFileName], ModelDownloadCommand.GetFileNames("tinyasr", "auto"));
        Assert.Equal([TinyAsrPacks.VadFileName, TinyAsrPacks.LidFileName, "tinyasr-en-es-it-pt.tzf.gz"], ModelDownloadCommand.GetFileNames("tinyasr", "es"));
        Assert.Equal([TinyAsrPacks.VadFileName, TinyAsrPacks.LidFileName, "tinyasr-zh.tzf.gz"], ModelDownloadCommand.GetFileNames("tinyasr-zh", "es"));
        Assert.Equal(["ggml-base.bin"], ModelDownloadCommand.GetFileNames("base", "es"));
    }

    [Theory]
    [InlineData(false, 20, 4)]
    [InlineData(true, 20, 8)]
    [InlineData(true, 12, 6)]
    [InlineData(true, 8, 4)]
    [InlineData(true, 2, 4)]
    public void More_threads_need_full_speed_and_enough_processors(bool fullSpeed, int processors, int expected) =>
        Assert.Equal(expected, TinyAsrModel.GetMaxThreads(fullSpeed, processors));

    [Fact]
    public void Turning_power_throttling_off_works_on_every_system()
    {
        Assert.True(PowerThrottling.Disable());
        Assert.Equal(OperatingSystem.IsWindows(), PowerThrottling.IsDisabled);
    }

    [Fact]
    public void Words_are_read_from_the_librarys_json()
    {
        var words = new List<TimedWord>();

        TinyAsrModel.ReadWords("""[{"text":"\"Hola\",","start":0.32,"end":0.6,"join":false,"extra":{"a":[1]}},{"text":" ","start":1,"end":1,"join":false},{"text":"ñandú.","start":61.0006,"end":61.5,"join":true}]"""u8, 3, words);
        TinyAsrModel.ReadWords("[]"u8, 4, words);

        Assert.Equal([new TimedWord("\"Hola\",", 320, 600, 3), new TimedWord("ñandú.", 61_001, 61_500, 3, true)], words);
    }

    [Fact]
    public void Joined_words_have_no_space_and_full_width_marks_end_a_sentence()
    {
        var segments = SegmentBuilder.Build(
        [
            new("你", 0, 100, 0),
            new("好。", 100, 200, 0, true),
            new("很", 300, 400, 0, true),
            new("OK", 400, 500, 0),
            new("吗？", 500, 600, 0, true),
        ]);

        Assert.Equal(["你好。", "很 OK吗？"], segments.Select(segment => segment.Text));
    }
}

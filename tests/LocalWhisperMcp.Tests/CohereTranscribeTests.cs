using LocalWhisperMcp.TranscribeCpp;

namespace LocalWhisperMcp.Tests;

public sealed class CohereTranscribeTests
{
    private const string FileName = "cohere-transcribe-2.0-Q8_0.gguf";

    [Fact]
    public void The_catalog_pins_the_address_and_the_hash()
    {
        Assert.Equal(SpeechEngine.TranscribeCpp, ModelCatalog.GetEngine("cohere-transcribe-2"));
        Assert.Equal(FileName, ModelCatalog.GetFileName("cohere-transcribe-2"));
        Assert.Equal("cohere-transcribe-2", ModelCatalog.GetModelName(FileName));
        Assert.Equal("cohere-transcribe-2", ModelCatalog.Normalize(" Cohere-Transcribe-2.0-Q8_0.gguf "));
        Assert.Contains("cohere-transcribe-2", ModelCatalog.KnownModels);
        Assert.Equal(
            "https://huggingface.co/handy-computer/cohere-transcribe-2.0-gguf/resolve/c5ee570b152bafdede71a08da15a10526d889209/cohere-transcribe-2.0-Q8_0.gguf",
            ModelCatalog.GetDownloadUri(FileName)?.AbsoluteUri);
        Assert.Equal("5541edf296d1c2eac72aa299d653ad750dc1161c8986e1a3df560c3f1507d9ca", ModelCatalog.GetPinnedSha256(FileName));
        Assert.Null(ModelCatalog.GetModelName("cohere-transcribe-2.0-nano-Q8_0.gguf"));
    }

    [Fact]
    public void An_unsupported_language_names_the_model_and_its_languages()
    {
        TranscribeCppModel.CheckLanguage(["es", "ja"], "ja", "cohere-transcribe-2");

        var exception = Assert.Throws<ArgumentException>(() => TranscribeCppModel.CheckLanguage(["ja", "es"], "ru", "cohere-transcribe-2"));

        Assert.StartsWith("cohere-transcribe-2 doesn't support the language 'ru'. It supports es, ja.", exception.Message);
    }

    [Fact]
    public void The_finest_timestamps_up_to_tokens_are_requested()
    {
        Assert.Equal(Native.TimestampsToken, TranscribeCppModel.ChooseTimestamps(Native.TimestampsToken));
        Assert.Equal(Native.TimestampsWord, TranscribeCppModel.ChooseTimestamps(Native.TimestampsWord));
        Assert.Throws<TranscribeCppException>(() => TranscribeCppModel.ChooseTimestamps(2));
    }

    [Fact]
    public void Words_that_match_the_text_keep_their_times()
    {
        TimedWord[] words = [Word("Hola,", 100, 400), Word("¿qué", 500, 700), Word("tal?", 700, 900)];

        Assert.Equal(words, WordRows.Complete("Hola, ¿qué tal?", words, new TimedSpan(0, 1_000), 0));
    }

    [Fact]
    public void Words_the_aligner_left_out_come_back_between_their_neighbors()
    {
        // "casa" holds "a", which must match the word that comes after it.
        var words = WordRows.Complete("Voy de casa a la escuela mañana.", [Word("Voy", 0, 200), Word("a", 2_000, 2_100), Word("la", 2_100, 2_300)], new TimedSpan(0, 5_000), 3);

        Assert.Equal(["Voy", "de", "casa", "a", "la", "escuela", "mañana."], words.Select(word => word.Text));
        Assert.Equal([false, true, true, false, false, true, true], words.Select(word => word.Estimated));
        Assert.All(words, word => Assert.Equal(3, word.Group));
        Assert.All(words.Zip(words.Skip(1)), pair => Assert.True(pair.First.StartMs <= pair.Second.StartMs && pair.First.EndMs <= pair.Second.EndMs));
        Assert.InRange(words[2].EndMs, 200, 2_000);
        Assert.InRange(words[^1].EndMs, 2_300, 5_000);
    }

    [Theory]
    [InlineData("")]
    [InlineData("otra cosa")]
    public void A_segment_whose_rows_are_missing_or_dont_follow_its_text_keeps_the_text(string rows)
    {
        var words = WordRows.Complete("Una frase. Otra frase.", [.. rows.Split(' ').Select(row => Word(row, 0, 100))], new TimedSpan(1_000, 3_000), 0);

        Assert.Equal(["Una frase.", "Otra frase."], SegmentBuilder.Build(words).Select(segment => segment.Text));
        Assert.All(words, word => Assert.True(word.Estimated && word.StartMs >= 1_000 && word.EndMs <= 3_000));
    }

    [Fact]
    public void Text_without_a_time_at_the_ends_stays_next_to_the_speech()
    {
        var words = WordRows.Complete("Son 15 metros 20", [Word("metros", 5_000, 5_500)], new TimedSpan(0, 30_000), 0);

        Assert.Equal(["Son", "15", "metros", "20"], words.Select(word => word.Text));
        Assert.InRange(words[0].StartMs, 4_000, 5_000);
        Assert.InRange(words[^1].EndMs, 5_500, 6_000);
    }

    [Fact]
    public void Punctuation_without_a_time_stays_with_the_word_before_it()
    {
        var words = WordRows.Complete("Quoi ? Rien", [Word("Quoi", 0, 300), Word("Rien", 600, 900)], new TimedSpan(0, 1_000), 0);

        Assert.Equal(["Quoi ?", "Rien"], SegmentBuilder.Build(words).Select(segment => segment.Text));
        Assert.DoesNotContain(words, word => word.Estimated);
    }

    [Fact]
    public void Japanese_words_join_without_spaces_and_end_sentences_at_their_own_marks()
    {
        var words = WordRows.Complete("今日は。AIの話？", [Word("今日", 0, 300), Word("は。", 300, 500), Word("AI", 700, 900), Word("の", 900, 1_000), Word("話？", 1_000, 1_300)], new TimedSpan(0, 1_500), 0);

        Assert.Equal(["今日は。", "AIの話？"], SegmentBuilder.Build(words).Select(segment => segment.Text));
    }

    [Fact]
    public void A_passage_returned_as_one_word_is_split_at_its_sentences()
    {
        var segments = SegmentBuilder.Build(WordRows.Complete("今日は晴れ。明日は雨。", [Word("今日は晴れ。明日は雨。", 0, 22_000)], new TimedSpan(0, 22_000), 0));

        Assert.Equal(["今日は晴れ。", "明日は雨。"], segments.Select(segment => segment.Text));
        Assert.Equal(TimeSpan.FromMilliseconds(12_000), segments[0].End);
        Assert.Equal(TimeSpan.FromMilliseconds(22_000), segments[1].End);
    }

    [Fact]
    public void An_opening_mark_without_a_time_goes_with_the_word_after_it()
    {
        var spanish = WordRows.Complete("Hola. ¿Cómo estás?", [Word("Hola.", 0, 500), Word("Cómo", 600, 900), Word("estás?", 900, 1_200)], new TimedSpan(0, 2_000), 0);
        var english = WordRows.Complete("Hello. \"World\".", [Word("Hello.", 0, 500), Word("World", 600, 900)], new TimedSpan(0, 2_000), 0);
        var japanese = WordRows.Complete("今日は。「明日は？」", [Word("今日は。", 0, 500), Word("明日は", 600, 900)], new TimedSpan(0, 2_000), 0);

        Assert.Equal(["Hola.", "¿Cómo estás?"], SegmentBuilder.Build(spanish).Select(segment => segment.Text));
        Assert.Equal(["Hello.", "\"World\"."], SegmentBuilder.Build(english).Select(segment => segment.Text));
        Assert.Equal(["今日は。", "「明日は？」"], SegmentBuilder.Build(japanese).Select(segment => segment.Text));
    }

    [Fact]
    public void A_short_word_isnt_found_at_the_start_of_an_untimed_one()
    {
        var words = WordRows.Complete("Voy al parque (a) casa", [Word("Voy", 0, 200), Word("a", 2_000, 2_100), Word("casa", 2_200, 2_500)], new TimedSpan(0, 3_000), 0);

        Assert.Equal("Voy al parque (a) casa", Assert.Single(SegmentBuilder.Build(words)).Text);
        Assert.Equal(2_200, words[^1].StartMs);
        Assert.Contains(words, word => word.Text == "al" && word.Estimated);
    }

    [Fact]
    public void Quoted_sentences_without_spaces_are_split_after_their_closing_marks()
    {
        var segments = SegmentBuilder.Build(WordRows.Complete("彼は言った。「今日は晴れ。」明日は雨。", [], new TimedSpan(0, 30_000), 0));

        Assert.Equal(["彼は言った。", "「今日は晴れ。」", "明日は雨。"], segments.Select(segment => segment.Text));
    }

    [Fact]
    public void Estimated_times_never_pass_the_next_word()
    {
        var words = WordRows.Complete("Uno. Dos y tres", [Word("Dos", 9_900, 11_000), Word("tres", 10_900, 11_500)], new TimedSpan(10_000, 20_000), 0);

        Assert.All(words.Zip(words.Skip(1)), pair => Assert.True(pair.First.StartMs <= pair.Second.StartMs));
    }

    [Fact]
    public void Korean_keeps_its_spaces()
    {
        var words = WordRows.Complete("안녕하세요 여러분.", [Word("안녕하세요", 0, 500), Word("여러분.", 600, 900)], new TimedSpan(0, 1_000), 0);

        Assert.Equal("안녕하세요 여러분.", Assert.Single(SegmentBuilder.Build(words)).Text);
    }

    [Theory]
    [InlineData("今日は。", "明日は。", "今日は。明日は。")]
    [InlineData("안녕.", "여러분.", "안녕. 여러분.")]
    [InlineData("Hola.", "Chau.", "Hola. Chau.")]
    public void Plain_text_joins_segments_as_the_script_does(string first, string second, string expected)
    {
        var result = new TranscriptionResult(
            [new TranscriptSegment(TimeSpan.Zero, TimeSpan.FromSeconds(1), first), new TranscriptSegment(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), second)],
            [],
            TimeSpan.FromSeconds(2),
            null);

        Assert.Equal(expected, TranscriptFormatter.Format(result, "txt"));
    }

    [Fact]
    public void The_truncated_segment_is_the_longest_and_any_other_beyond_speech()
    {
        Assert.Equal([1], TranscribeCppModel.FindTruncated([new string('a', 500), new string('a', 800), "hola"]));
        Assert.Equal([0, 2], TranscribeCppModel.FindTruncated([new string('a', 1_100), new string('a', 700), new string('a', 2_000)]));
        Assert.Equal([1], TranscribeCppModel.FindTruncated([new string('a', 700), new string('の', 550)]));
        Assert.Empty(TranscribeCppModel.FindTruncated([]));
    }

    [Fact]
    public void A_truncated_segment_of_a_long_recording_is_cut_in_the_middle_and_the_rest_is_kept()
    {
        var calls = new List<(long Start, long End)>();
        var signals = new List<LoopSignal>();
        var words = LoopGuard.Transcribe(
            (start, end) =>
            {
                calls.Add((start, end));
                return start == 0 && end == 90_000
                    ? new DecodeRun(
                        [Word("uno.", 1_000, 2_000), .. Enumerable.Range(0, 200).Select(i => Word("no", 30_000 + (i * 150), 30_150 + (i * 150), 1) with { Estimated = true }), Word("tres.", 61_000, 62_000, 2)],
                        [],
                        [new TimedSpan(0, 30_000), new TimedSpan(30_000, 60_000), new TimedSpan(60_000, 90_000)],
                        true) { TruncatedSegments = [1] }
                    : new DecodeRun([Word($"parte{calls.Count}", 0, 100)], [], [new TimedSpan(0, end - start)], false);
            },
            90_000,
            (signal, repaired) => signals.Add(signal));

        Assert.Equal([(0L, 90_000L), (30_000L, 45_000L), (45_000L, 60_000L)], calls);
        Assert.Equal(["uno.", "parte2", "parte3", "tres."], words.Select(word => word.Text));
        Assert.Single(signals);
    }

    [Fact]
    public void A_truncated_segment_before_a_silence_is_cut_inside_its_own_audio()
    {
        // The library leaves out the pieces without text, so nothing follows the only segment.
        var calls = new List<(long Start, long End)>();
        LoopGuard.Transcribe(
            (start, end) =>
            {
                calls.Add((start, end));
                return end - start > 60_000
                    ? new DecodeRun([Word("x", 0, 35_000) with { Estimated = true }], [], [new TimedSpan(0, 35_000)], true) { TruncatedSegments = [0] }
                    : new DecodeRun([], [], [], false);
            },
            300_000);

        Assert.Equal([(0L, 300_000L), (0L, 17_500L), (17_500L, 35_000L)], calls);
    }

    [Fact]
    public void A_truncated_stretch_that_cant_be_split_keeps_its_words_unless_a_phrase_repeats()
    {
        static DecodeRun Run(IEnumerable<string> texts) => new(
            [.. texts.Select((text, i) => Word(text, i, i + 1) with { Estimated = true })],
            [],
            [new TimedSpan(0, 150)],
            true) { TruncatedSegments = [0] };

        // Both halves of 150 ms are too short to hold a word.
        var speech = LoopGuard.Transcribe((_, _) => Run(["todo", "esto", "se", "queda"]), 150);
        var loop = LoopGuard.Transcribe((_, _) => Run(["antes", .. Enumerable.Repeat(new[] { "de", "la", "Universidad" }, 9).SelectMany(phrase => phrase)]), 150);

        Assert.Equal(["todo", "esto", "se", "queda"], speech.Select(word => word.Text));
        Assert.Equal(["antes"], loop.Select(word => word.Text));
    }

    [Fact]
    public void A_repeated_phrase_with_estimated_times_cuts_its_segment_in_the_middle()
    {
        var words = Enumerable.Range(0, 24).Select(i => Word(new[] { "de", "la", "Universidad" }[i % 3], 10_000 + (i * 100), 10_100 + (i * 100), 1) with { Estimated = true });

        var signal = LoopGuard.Detect(new DecodeRun([.. words], [], [new TimedSpan(0, 10_000), new TimedSpan(10_000, 40_000)], false));

        Assert.True(signal?.CutInMiddle);
        Assert.Equal(10_000, signal?.PileUpMs);
    }

    private static TimedWord Word(string text, long start, long end, int group = 0) => new(text, start, end, group);
}

namespace LocalWhisperMcp.TranscribeCpp;

/// <summary>Finds and repairs the stretches where a model's decoder got stuck repeating itself.</summary>
/// <remarks>
/// Parakeet-ultra's model file gives the decoder a symbol budget per segment instead of per frame,
/// so a decoder that keeps predicting a duration of zero emits thousands of tokens in one instant
/// and drops the rest of the segment, while the run reports success. Speech reaches about 21
/// tokens in 2 seconds; the loops measured in the proof of concept reached more than 1,400. A
/// second run of the same audio, cut in two where the decoder got stuck, transcribes it normally.
/// The measurements are in <c>poc/TRANSCRIBE-CPP-RESULTS.md</c> on the
/// <c>poc/transcribe-cpp-evaluation</c> branch.
/// Cohere Transcribe has no token times. Its decoder stops at an output budget instead, and the
/// library reports that, so a loop there shows as a segment that used up the budget. The words of
/// such a segment have no reliable times, so the guard cuts it in the middle.
/// </remarks>
internal static class LoopGuard
{
    /// <summary>The number of tokens in <see cref="StuckWindowMs"/> that means the decoder is stuck.</summary>
    public const int StuckTokens = 60;

    /// <summary>The window for <see cref="StuckTokens"/>, in milliseconds.</summary>
    public const long StuckWindowMs = 2000;

    /// <summary>The shortest phrase, in words, whose repetition counts as a loop.</summary>
    public const int MinPhraseWords = 3;

    /// <summary>The number of times in a row a phrase must repeat to count as a loop.</summary>
    public const int MinPhraseRepeats = 8;

    /// <summary>The number of nested repairs before the guard keeps what it has.</summary>
    public const int MaxDepth = 3;

    // A repaired stretch starts this much before its segment, so the first word isn't clipped.
    private const long LeadMs = 300;

    // A piece shorter than this has no word to transcribe.
    private const long MinPieceMs = 100;

    private const int MaxPhraseWords = 10;

    /// <summary>Looks for a sign that the decoder got stuck.</summary>
    /// <param name="run">The output of one decode.</param>
    /// <returns>Where and why the decoder got stuck, or <see langword="null"/> if the output looks normal.</returns>
    /// <remarks>
    /// The signals are tried in order of how precisely they place the cut: the token rate first,
    /// then the library's own stop, then a repeated phrase. A phrase's first word can start a few
    /// tens of milliseconds before the stuck frame; on a 0 dB recording of the proof of concept, a
    /// cut there gave a repair that ended in invented words. So the phrase decides only when
    /// nothing else fires.
    /// </remarks>
    public static LoopSignal? Detect(DecodeRun run) => Detect(run, 0);

    /// <summary>Transcribes a stretch of audio, transcribing again any part where the decoder got stuck.</summary>
    /// <param name="decode">Decodes the audio from a start to an end, in milliseconds, and returns times relative to that start.</param>
    /// <param name="durationMs">The length of the audio, in milliseconds.</param>
    /// <param name="onSignal">Receives each signal, and whether the guard transcribes that stretch again (<see langword="true"/>) or keeps only the words before it.</param>
    /// <returns>The words with times from the start of the audio, each with a group that is unique per decoded segment.</returns>
    public static IReadOnlyList<TimedWord> Transcribe(Func<long, long, DecodeRun> decode, long durationMs, Action<LoopSignal, bool>? onSignal = null)
    {
        var words = new List<TimedWord>();
        var groups = 0;
        Transcribe(decode, 0, durationMs, 0, words, ref groups, onSignal);
        return words;
    }

    private static LoopSignal? Detect(DecodeRun run, int firstSegment)
    {
        // Only the segments from firstSegment on: the ones before it were handled already.
        var fromMs = firstSegment > 0 && firstSegment < run.Segments.Count ? run.Segments[firstSegment].StartMs : long.MinValue;
        var tokens = run.TokenStartsMs.Where(start => start >= fromMs).ToList();
        for (var i = 0; i + StuckTokens <= tokens.Count; i++)
        {
            if (tokens[i + StuckTokens - 1] - tokens[i] < StuckWindowMs)
            {
                // The window can start up to 2 s before the pile-up, even in the previous segment,
                // so the pile-up itself names the stuck segment.
                return new LoopSignal(tokens[i], $"{StuckTokens} tokens in under {StuckWindowMs / 1000} s") { PileUpMs = tokens[i + StuckTokens - 1], TokensPiledUp = true };
            }
        }

        var phrase = FindRepeatedPhrase([.. run.Words.Where(word => word.Group >= firstSegment)], run.Segments);
        if (run.TruncatedSegments is not null)
        {
            var truncated = run.TruncatedSegments.Where(segment => segment >= firstSegment && segment < run.Segments.Count).DefaultIfEmpty(-1).Min();
            if (truncated < 0 || phrase?.PileUpMs < run.Segments[truncated].StartMs)
            {
                return phrase;
            }

            // Without a repeated phrase, nothing tells the loop from the speech before it, so a
            // stretch that can't be split keeps all its words.
            var span = run.Segments[truncated];
            var loop = phrase is not null && (truncated + 1 >= run.Segments.Count || phrase.PileUpMs < run.Segments[truncated + 1].StartMs) ? phrase : null;
            return new LoopSignal(loop?.AtMs ?? span.StartMs, loop?.Reason ?? "the decode used up its output budget") { PileUpMs = span.StartMs, TokensPiledUp = loop is not null, CutInMiddle = true };
        }

        // Parakeet's decode doesn't stop early in transcribe.cpp 0.6.0, but the status is handled
        // in case a later version does.
        if (run.StoppedEarly)
        {
            var at = tokens.Count > 0 ? tokens[^1] : run.Words.Count > 0 ? run.Words[^1].StartMs : 0;
            return new LoopSignal(at, "the library stopped the decode early") { TokensPiledUp = true };
        }

        return phrase;
    }

    private static void Transcribe(Func<long, long, DecodeRun> decode, long startMs, long endMs, int depth, List<TimedWord> output, ref int groups, Action<LoopSignal, bool>? onSignal)
    {
        var run = decode(startMs, endMs).Shift(startMs);
        Repair(decode, run, 0, startMs, endMs, depth, output, ref groups, onSignal);
    }

    // Handles the segments of a run from firstSegment on: it keeps the ones before a loop,
    // transcribes the looping one again in two parts, and then looks at the rest for another loop.
    private static void Repair(Func<long, long, DecodeRun> decode, DecodeRun run, int firstSegment, long startMs, long endMs, int depth, List<TimedWord> output, ref int groups, Action<LoopSignal, bool>? onSignal)
    {
        var signal = Detect(run, firstSegment);
        if (signal is null)
        {
            Append(run.Words.Where(word => word.Group >= firstSegment), output, ref groups);
            return;
        }

        var segments = run.Segments;
        var stuck = segments.Count == 0 ? -1 : Math.Max(firstSegment, segments.FindLastIndex(segment => segment.StartMs <= signal.PileUpMs));

        // The decoder never reached the rest of the stuck segment, so the segment ends where the
        // next one starts, or at the end of the stretch, not where its words end.
        // Times can run past the stretch by a few samples, so the bounds are kept in order.
        var segmentStart = stuck < 0 ? startMs : Math.Clamp(segments[stuck].StartMs, startMs, endMs);
        // A model that times words and not tokens is the exception: its segments end where the audio
        // of their decode does.
        var segmentEnd = signal.CutInMiddle && stuck >= 0
            ? Math.Clamp(segments[stuck].EndMs, segmentStart, endMs)
            : Math.Max(segmentStart, stuck >= 0 && stuck + 1 < segments.Count ? Math.Min(segments[stuck + 1].StartMs, endMs) : endMs);
        var at = Math.Clamp(signal.AtMs, segmentStart, segmentEnd);

        // Times that were estimated from the text can't say where the loop starts in the audio.
        var cut = signal.CutInMiddle ? segmentStart + ((segmentEnd - segmentStart) / 2) : at;

        // The lead keeps the first word whole, without reaching back into the previous segment.
        var previousEnd = stuck > 0 ? segments[stuck - 1].EndMs : startMs;
        var pieceStart = Math.Max(Math.Max(startMs, previousEnd), segmentStart - LeadMs);
        // A cut within the lead of the segment's start would leave the second piece without one,
        // so the segment is transcribed again whole, from the lead on.
        var pieces = (cut - segmentStart < LeadMs
                ? new[] { (First: pieceStart, Last: segmentEnd) }
                : [(First: pieceStart, Last: cut), (First: cut, Last: segmentEnd)])
            .Where(piece => piece.Last - piece.First >= MinPieceMs)
            .ToList();

        // Pieces too short to hold a word can't repair anything, and a piece that is the whole
        // stretch again would decode the same audio the same way.
        var repairable = depth < MaxDepth && pieces.Count > 0 && pieces.All(piece => piece.First != startMs || piece.Last != endMs);
        onSignal?.Invoke(signal, repairable);

        Append(run.Words.Where(word => word.Group >= firstSegment && word.Group < stuck), output, ref groups);
        if (repairable)
        {
            foreach (var (first, last) in pieces)
            {
                Transcribe(decode, first, last, depth + 1, output, ref groups, onSignal);
            }
        }
        else if (signal.TokensPiledUp)
        {
            Append(run.Words.Where(word => word.Group >= firstSegment && (stuck < 0 || word.Group == stuck) && word.StartMs < at), output, ref groups);
        }
        else
        {
            // A phrase can really be said over and over, as in a chant or a drill, at a normal
            // pace. Without a pile-up of tokens, the words stay.
            Append(run.Words.Where(word => word.Group >= firstSegment && (stuck < 0 || word.Group == stuck)), output, ref groups);
        }

        if (stuck >= 0 && stuck + 1 < segments.Count)
        {
            Repair(decode, run, stuck + 1, startMs, endMs, depth, output, ref groups, onSignal);
        }
    }

    private static void Append(IEnumerable<TimedWord> words, List<TimedWord> output, ref int groups)
    {
        var mapped = new Dictionary<int, int>();
        foreach (var word in words)
        {
            if (!mapped.TryGetValue(word.Group, out var group))
            {
                group = groups++;
                mapped[word.Group] = group;
            }

            output.Add(word with { Group = group });
        }
    }

    private static LoopSignal? FindRepeatedPhrase(IReadOnlyList<TimedWord> words, List<TimedSpan> segments)
    {
        var keys = words.Select(word => new string([.. word.Text.Where(char.IsLetterOrDigit)]).ToLowerInvariant()).ToArray();
        for (var i = 0; i < keys.Length; i++)
        {
            for (var size = MinPhraseWords; size <= MaxPhraseWords && i + (size * MinPhraseRepeats) <= keys.Length; size++)
            {
                var repeats = 1;
                while (i + ((repeats + 1) * size) <= keys.Length && Same(keys, i, i + (repeats * size), size))
                {
                    repeats++;
                }

                if (repeats >= MinPhraseRepeats)
                {
                    // An estimated time only names the segment, whose own span is real.
                    var estimated = words[i].Estimated && words[i].Group < segments.Count;
                    return new LoopSignal(words[i].StartMs, $"a phrase of {size} words {repeats} times in a row")
                    {
                        PileUpMs = estimated ? segments[words[i].Group].StartMs : words[i].StartMs,
                        CutInMiddle = estimated,
                    };
                }
            }
        }

        return null;
    }

    private static bool Same(string[] keys, int first, int second, int size)
    {
        for (var k = 0; k < size; k++)
        {
            if (keys[first + k] != keys[second + k] || keys[first + k].Length == 0)
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>Represents one word of a transcript with its times.</summary>
/// <param name="Text">The word, with its punctuation.</param>
/// <param name="StartMs">The start, in milliseconds.</param>
/// <param name="EndMs">The end, in milliseconds.</param>
/// <param name="Group">The decoded segment the word belongs to; a new group starts a new transcript segment.</param>
/// <param name="Joined">Whether the word follows the previous one without a space, as Chinese characters do.</param>
internal readonly record struct TimedWord(string Text, long StartMs, long EndMs, int Group, bool Joined = false)
{
    /// <summary>Gets a value indicating whether the times are estimated from the text, because the model gave none.</summary>
    public bool Estimated { get; init; }
}

/// <summary>Represents a span of time.</summary>
/// <param name="StartMs">The start, in milliseconds.</param>
/// <param name="EndMs">The end, in milliseconds.</param>
internal readonly record struct TimedSpan(long StartMs, long EndMs);

/// <summary>Represents the output of one decode.</summary>
/// <param name="Words">The words, whose group is the index of their segment.</param>
/// <param name="TokenStartsMs">The start of each token, in milliseconds.</param>
/// <param name="Segments">The segments that the model cut the audio into.</param>
/// <param name="StoppedEarly">Whether the library stopped the decode before the end, because it was repeating itself or ran out of output budget.</param>
internal sealed record DecodeRun(IReadOnlyList<TimedWord> Words, IReadOnlyList<long> TokenStartsMs, List<TimedSpan> Segments, bool StoppedEarly)
{
    /// <summary>Gets the segments whose decode ran out of output budget, for a model that times words and not tokens; <see langword="null"/> for the others.</summary>
    public IReadOnlyCollection<int>? TruncatedSegments { get; init; }

    /// <summary>Moves every time by an offset.</summary>
    /// <param name="offsetMs">The offset, in milliseconds.</param>
    /// <returns>The same output with shifted times.</returns>
    public DecodeRun Shift(long offsetMs) => offsetMs == 0 ? this : new(
        [.. Words.Select(word => word with { StartMs = word.StartMs + offsetMs, EndMs = word.EndMs + offsetMs })],
        [.. TokenStartsMs.Select(start => start + offsetMs)],
        [.. Segments.Select(segment => new TimedSpan(segment.StartMs + offsetMs, segment.EndMs + offsetMs))],
        StoppedEarly)
    {
        TruncatedSegments = TruncatedSegments,
    };
}

/// <summary>Describes where and why the decoder got stuck.</summary>
/// <param name="AtMs">The time to cut at, in milliseconds: where the stretch that shows the loop starts.</param>
/// <param name="Reason">What showed it.</param>
internal sealed record LoopSignal(long AtMs, string Reason)
{
    /// <summary>Gets a time inside the loop itself, which names the segment that got stuck.</summary>
    public long PileUpMs { get; init; } = AtMs;

    /// <summary>Gets a value indicating whether the decoder piled tokens up, which speech never does, rather than repeating a phrase at a normal pace.</summary>
    public bool TokensPiledUp { get; init; }

    /// <summary>Gets a value indicating whether the segment is cut in the middle, because no time says where in it the loop starts.</summary>
    public bool CutInMiddle { get; init; }
}

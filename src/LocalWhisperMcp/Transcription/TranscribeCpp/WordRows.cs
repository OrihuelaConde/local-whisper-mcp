namespace LocalWhisperMcp.TranscribeCpp;

/// <summary>Completes a segment's timed words with any text of the segment that has no time.</summary>
/// <remarks>
/// Cohere Transcribe writes the text first and then aligns its words with the audio. A word it
/// can't align has no row, and when the alignment of a whole piece fails, the piece has none. The
/// segment's text always has everything, so it decides what the transcript says, and the rows only
/// say when. Text without a row gets times estimated from its position between the timed words.
/// </remarks>
internal static class WordRows
{
    private const string Breaks = "。？！、，";
    private const string Closers = "」』）》】”’\"')]»";
    private const string Openers = "「『（《【“‘([{«¿¡";

    /// <summary>Returns the words of a segment, with nothing of its text left out.</summary>
    /// <param name="text">The segment's text.</param>
    /// <param name="words">The timed words of the segment, in order.</param>
    /// <param name="span">The segment's span.</param>
    /// <param name="group">The index of the segment.</param>
    /// <returns>The words; joined again, they give the segment's text.</returns>
    public static IReadOnlyList<TimedWord> Complete(string text, IReadOnlyList<TimedWord> words, TimedSpan span, int group)
    {
        var result = new List<TimedWord>();
        var position = 0;
        var previousEnd = span.StartMs;
        var unspaced = text.Any(TextJoining.IsChineseOrJapanese);
        foreach (var word in words)
        {
            var spoken = word.Text.Trim();
            if (spoken.Length == 0)
            {
                continue;
            }

            var at = Find(text, spoken, position, unspaced);
            if (at < 0)
            {
                // The rows don't follow the text, so they can't place it.
                result.Clear();
                Add(result, text, 0, text.Length, span.StartMs, span.EndMs, group, estimated: true);
                return result;
            }

            // An opening mark that has no row of its own belongs to the word after it.
            var end = at + spoken.Length;
            at = OpeningStart(text, position, at);
            AddGap(result, text, position, at, previousEnd, word.StartMs, group);

            // Without spaces, the model can return a whole passage as one word. Its sentences are
            // split here, with times estimated inside the word's own.
            Add(result, text, at, end, word.StartMs, word.EndMs, group, estimated: false);
            position = end;
            previousEnd = word.EndMs;
        }

        AddGap(result, text, position, text.Length, previousEnd, span.EndMs, group);
        return result;
    }

    private static int OpeningStart(string text, int first, int at)
    {
        var start = at;
        while (start > first && (Openers.Contains(text[start - 1]) || (text[start - 1] == '"' && (start - 1 == 0 || char.IsWhiteSpace(text[start - 2])))))
        {
            start--;
        }

        return start;
    }

    // Prefers a whole word, so a short word isn't found inside an untimed one. Text without spaces
    // has no whole words, and its rows follow each other, so the next match is the right one.
    private static int Find(string text, string word, int from, bool unspaced)
    {
        var first = -1;
        for (var at = text.IndexOf(word, from, StringComparison.Ordinal); at >= 0; at = at + 1 < text.Length ? text.IndexOf(word, at + 1, StringComparison.Ordinal) : -1)
        {
            var next = at + word.Length;
            if (unspaced
                || ((at == 0 || !char.IsLetterOrDigit(text[at - 1]) || !char.IsLetterOrDigit(word[0]))
                    && (next == text.Length || !char.IsLetterOrDigit(text[next]) || !char.IsLetterOrDigit(word[^1]))))
            {
                return at;
            }

            first = first < 0 ? at : first;
        }

        return first;
    }

    private static void AddGap(List<TimedWord> result, string text, int first, int last, long startMs, long endMs, int group)
    {
        var gap = text[first..last];
        if (string.IsNullOrWhiteSpace(gap))
        {
            return;
        }

        if (result.Count > 0 && !gap.Any(char.IsLetterOrDigit))
        {
            // Punctuation on its own, as in French "Quoi ?", belongs to the word before it.
            result[^1] = result[^1] with { Text = result[^1].Text + gap.TrimEnd() };
            return;
        }

        // Before the first timed word or after the last one, the segment can hold silence, so the
        // text stays next to its neighbor for about as long as saying it takes.
        var spokenMs = gap.Sum(character => char.IsWhiteSpace(character) ? 0 : TextJoining.IsChineseOrJapanese(character) ? 200L : 80L);
        if (last == text.Length)
        {
            endMs = Math.Max(startMs, result.Count > 0 ? Math.Min(endMs, startMs + spokenMs) : endMs);
        }
        else
        {
            // Rows can overlap by a few milliseconds; the estimate never starts after the next word.
            startMs = Math.Min(startMs, endMs);
            if (first == 0)
            {
                startMs = Math.Max(startMs, endMs - spokenMs);
            }
        }

        Add(result, text, first, last, startMs, endMs, group, estimated: true);
    }

    // Adds a stretch of the text as words, sharing the time among them by their length.
    private static void Add(List<TimedWord> result, string text, int first, int last, long startMs, long endMs, int group, bool estimated)
    {
        var pieces = Split(text, first, last);
        long Time(int position) => startMs + ((endMs - startMs) * (position - first) / Math.Max(1, last - first));
        foreach (var (start, end) in pieces)
        {
            result.Add(new TimedWord(text[start..end], pieces.Count == 1 ? startMs : Time(start), pieces.Count == 1 ? endMs : Time(end), group, Joined: start > 0 && !char.IsWhiteSpace(text[start - 1]))
            {
                Estimated = estimated,
            });
        }
    }

    private static List<(int Start, int End)> Split(string text, int first, int last)
    {
        var pieces = new List<(int, int)>();
        var start = first;
        for (var i = first; i < last; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                if (i > start)
                {
                    pieces.Add((start, i));
                }

                start = i + 1;
            }
            else if (Breaks.Contains(text[i]))
            {
                while (i + 1 < last && (Breaks.Contains(text[i + 1]) || Closers.Contains(text[i + 1])))
                {
                    i++;
                }

                pieces.Add((start, i + 1));
                start = i + 1;
            }
        }

        if (last > start)
        {
            pieces.Add((start, last));
        }

        return pieces;
    }
}

namespace LocalWhisperMcp;

/// <summary>Decides where text needs spaces, for scripts that write words without them.</summary>
internal static class TextJoining
{
    /// <summary>Checks whether two pieces of text need a space between them.</summary>
    /// <param name="left">The text before.</param>
    /// <param name="right">The text after.</param>
    /// <returns><see langword="false"/> if the text on either side of the join is Chinese or Japanese; Korean uses spaces.</returns>
    public static bool NeedsSpace(string left, string right) =>
        left.Length > 0 && right.Length > 0 && !IsChineseOrJapanese(left[^1]) && !IsChineseOrJapanese(right[0]);

    /// <summary>Checks whether a character belongs to Chinese or Japanese writing, including its punctuation.</summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for ideographs, kana, and full-width punctuation.</returns>
    public static bool IsChineseOrJapanese(char character) => character
        is (>= '\u3001' and <= '\u30FF') // CJK punctuation, hiragana, and katakana
        or (>= '\u31F0' and <= '\u31FF') // Small katakana
        or (>= '\u3400' and <= '\u4DBF') // Ideographs, extension A
        or (>= '\u4E00' and <= '\u9FFF') // Ideographs
        or (>= '\uF900' and <= '\uFAFF') // Compatibility ideographs
        or (>= '\uFF01' and <= '\uFF9F'); // Full-width forms and half-width katakana
}

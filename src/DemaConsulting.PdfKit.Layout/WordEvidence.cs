namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The words of an analysis result that appear unbroken in its text, counted by form, so that the hyphen of a word
///     broken at a line end can be judged by how the document itself writes the word.
/// </summary>
/// <remarks>
///     <para>
///         Two counts are kept, both case-insensitive and by letters only: the words without a hyphen ("understanding")
///         and the words with hyphens between letters ("well-known"; U+2010 and U+2011 count as the hyphen-minus). A word
///         is taken as it is written between spaces with the punctuation around it removed; a word with a digit or any
///         other character inside, a word that begins or ends with a hyphen, and hidden words are not counted. The
///         last word of a line that ends in a hyphen and the first word of the next line are fragments of a broken word
///         and are not counted either, so a break is never evidence for itself.
///     </para>
///     <para>
///         Building the index costs one pass over the words of the result and memory for the distinct words; it is
///         built once, on first use, and read-only afterwards, so it is safe to share between threads.
///     </para>
/// </remarks>
internal sealed class WordEvidence
{
    /// <summary>
    ///     The number of occurrences of each word without a hyphen.
    /// </summary>
    private readonly Dictionary<string, int> _joined = new(StringComparer.Ordinal);

    /// <summary>
    ///     The number of occurrences of each word with hyphens.
    /// </summary>
    private readonly Dictionary<string, int> _hyphenated = new(StringComparer.Ordinal);

    /// <summary>
    ///     Counts the words of blocks.
    /// </summary>
    /// <param name="blocks">The blocks.</param>
    /// <returns>The evidence.</returns>
    public static WordEvidence Build(IEnumerable<PdfLayoutBlock> blocks)
    {
        var evidence = new WordEvidence();
        foreach (var block in blocks)
        {
            evidence.Add(block);
        }

        return evidence;
    }

    /// <summary>
    ///     Gets how often a word occurs without a hyphen.
    /// </summary>
    /// <param name="word">The letters of the word; a hyphen in it gives zero.</param>
    /// <returns>The number of occurrences.</returns>
    public int CountJoined(string word) => _joined.GetValueOrDefault(Normalize(word));

    /// <summary>
    ///     Gets how often a word occurs with hyphens.
    /// </summary>
    /// <param name="word">The letters of the word with its hyphens.</param>
    /// <returns>The number of occurrences.</returns>
    public int CountHyphenated(string word) => _hyphenated.GetValueOrDefault(Normalize(word));

    /// <summary>
    ///     Brings a word to the form that is counted: lowercase, the hyphens U+2010 and U+2011 as the hyphen-minus, and
    ///     without soft hyphens.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The counted form.</returns>
    internal static string Normalize(string word)
    {
        return new string(word
            .Where(character => character != HyphenatedBreak.SoftHyphen)
            .Select(character => HyphenatedBreak.IsHyphen(character) ? '-' : char.ToLowerInvariant(character))
            .ToArray());
    }

    /// <summary>
    ///     Counts the unbroken words of one block.
    /// </summary>
    /// <param name="block">The block.</param>
    private void Add(PdfLayoutBlock block)
    {
        var continues = false;
        foreach (var line in block.Lines)
        {
            var words = line.Words.Where(word => !word.IsHidden && word.Text.Length > 0).Select(word => word.Text).ToList();
            if (words.Count == 0)
            {
                continue;
            }

            // The first word goes on a word broken at the end of the previous line, the last begins one broken here
            var broken = EndsBroken(words[^1]);
            for (var index = continues ? 1 : 0; index < words.Count - (broken ? 1 : 0); index++)
            {
                Count(words[index]);
            }

            continues = broken;
        }
    }

    /// <summary>
    ///     Decides whether a word ends in a hyphen or a soft hyphen, the way a word broken at a line end does.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>True when its last character is a hyphen.</returns>
    private static bool EndsBroken(string word) => HyphenatedBreak.IsHyphen(word[^1]) || word[^1] == HyphenatedBreak.SoftHyphen;

    /// <summary>
    ///     Counts one word if it is made of letters, with hyphens between them.
    /// </summary>
    /// <param name="word">The word as written, with the punctuation around it.</param>
    private void Count(string word)
    {
        // Leave out the punctuation around the word, but not a hyphen
        var start = 0;
        var end = word.Length;
        while (start < end && !IsCounted(word[start]) && !HyphenatedBreak.IsHyphen(word[start]))
        {
            start++;
        }

        while (end > start && !IsCounted(word[end - 1]) && !HyphenatedBreak.IsHyphen(word[end - 1]))
        {
            end--;
        }

        // A word of letters and hyphens between them is counted; any other character inside makes it no word
        var token = word[start..end];
        var hyphenated = false;
        for (var index = 0; index < token.Length; index++)
        {
            var character = token[index];
            if (HyphenatedBreak.IsHyphen(character))
            {
                if (index == 0 || index == token.Length - 1 || HyphenatedBreak.IsHyphen(token[index - 1]))
                {
                    return;
                }

                hyphenated = true;
            }
            else if (!HyphenatedBreak.IsWordLetter(character))
            {
                return;
            }
        }

        if (token.Length == 0)
        {
            return;
        }

        var counts = hyphenated ? _hyphenated : _joined;
        var key = Normalize(token);
        counts[key] = counts.GetValueOrDefault(key) + 1;
    }

    /// <summary>
    ///     Decides whether a character belongs to a word rather than to the punctuation around it: a letter, a combining
    ///     mark, or a digit (a digit makes the word uncounted).
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>True for a letter, a mark, or a digit.</returns>
    private static bool IsCounted(char character) => char.IsLetterOrDigit(character) || HyphenatedBreak.IsWordLetter(character);
}

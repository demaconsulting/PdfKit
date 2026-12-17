using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The rules that join two lines of a block into one paragraph: what stands between the end of one line and the
///     start of the next, and whether a hyphen at the line end is kept.
/// </summary>
/// <remarks>
///     See <see cref="PdfLayoutBlock.GetText"/> for the rules as users see them. Stateless and thread-safe.
/// </remarks>
internal static class HyphenatedBreak
{
    /// <summary>
    ///     The soft hyphen (U+00AD), which only marks where a word may be broken.
    /// </summary>
    public const char SoftHyphen = '\u00AD';

    /// <summary>
    ///     Decides whether a character is a hyphen a word may be broken at: the hyphen-minus (U+002D), the hyphen
    ///     (U+2010), or the non-breaking hyphen (U+2011).
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>True for a hyphen.</returns>
    public static bool IsHyphen(char character) => character is '-' or '\u2010' or '\u2011';

    /// <summary>
    ///     Decides whether a character is a hyphen or a dash that joins the two sides of a range, code, or compound:
    ///     a hyphen, the figure dash (U+2012), or the en dash (U+2013).
    /// </summary>
    /// <remarks>
    ///     The minus sign (U+2212) is an operator and the em dash (U+2014) sets a clause apart, so a line end after
    ///     either keeps its space.
    /// </remarks>
    /// <param name="character">The character.</param>
    /// <returns>True for a hyphen or a dash of a range.</returns>
    public static bool IsDash(char character) => IsHyphen(character) || character is '\u2012' or '\u2013';

    /// <summary>
    ///     Decides whether a character is a letter of a word: a letter or a combining mark.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>True for a letter or a combining mark.</returns>
    public static bool IsWordLetter(char character) =>
        char.IsLetter(character) || char.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark;

    /// <summary>
    ///     Joins the text built so far with the next line: drops a trailing soft hyphen, joins across a hyphen or a
    ///     dash between letters or digits, keeping or removing the hyphen, or adds a space.
    /// </summary>
    /// <param name="builder">The text built so far; not empty.</param>
    /// <param name="next">The text of the next line; not empty.</param>
    /// <param name="options">The text options, whose de-hyphenation and compound prefixes decide the hyphen.</param>
    /// <param name="context">The result the block belongs to, whose words are the evidence, or null.</param>
    public static void AppendSeparator(StringBuilder builder, string next, PdfBlockTextOptions options, LayoutTextContext? context)
    {
        var last = builder[^1];

        // A soft hyphen only marks a break: remove it and join the word
        if (last == SoftHyphen)
        {
            builder.Length--;
            return;
        }

        // A hyphen or a dash between two letters or digits joins a word, a range, or a code: no space. Only the hyphen
        // after a letter, before a lowercase letter, can be the break of a word, and only some of those are removed
        if (IsDash(last) && builder.Length >= 2 && char.IsLetterOrDigit(builder[^2]) && char.IsLetterOrDigit(next[0]))
        {
            if (options.Dehyphenate && IsHyphen(last) && char.IsLetter(builder[^2]) && char.IsLower(next[0]) && IsTypesetterBreak(builder, next, options, context))
            {
                builder.Length--;
            }

            return;
        }

        builder.Append(' ');
    }

    /// <summary>
    ///     Decides whether a hyphen at a line end, after a letter and before a lowercase letter, was put there by the
    ///     typesetter (and is removed) or is the hyphen of a compound (and is kept).
    /// </summary>
    /// <param name="builder">The text built so far, ending in the hyphen.</param>
    /// <param name="next">The text of the next line.</param>
    /// <param name="options">The text options.</param>
    /// <param name="context">The result the block belongs to, whose words are the evidence, or null.</param>
    /// <returns>True when the hyphen is a break of a word.</returns>
    private static bool IsTypesetterBreak(StringBuilder builder, string next, PdfBlockTextOptions options, LayoutTextContext? context)
    {
        var left = LeftFragment(builder);
        var right = RightFragment(next);

        // The document's own spelling decides first: the more frequent form wins and a tie keeps the hyphen
        if (context?.Evidence is { } evidence)
        {
            var joined = evidence.CountJoined(left + right);
            var hyphenated = evidence.CountHyphenated(left + "-" + right);
            if (joined != hyphenated)
            {
                return joined > hyphenated;
            }

            if (joined > 0)
            {
                return false;
            }
        }

        // Without evidence, a hyphen inside the fragments, or after a word that is known to form compounds, is a compound's
        return !ContainsHyphen(left) && !ContainsHyphen(right) && !options.IsCompoundPrefix(left);
    }

    /// <summary>
    ///     Reads the letters and hyphens that end the text before its trailing hyphen.
    /// </summary>
    /// <param name="builder">The text, ending in a hyphen.</param>
    /// <returns>The fragment, for example "under" or "state-of-the".</returns>
    private static string LeftFragment(StringBuilder builder)
    {
        var end = builder.Length - 1;
        var start = end;
        while (start > 0 && (IsWordLetter(builder[start - 1]) || IsHyphen(builder[start - 1])))
        {
            start--;
        }

        return builder.ToString(start, end - start).TrimStart('-', '\u2010', '\u2011');
    }

    /// <summary>
    ///     Reads the letters and hyphens that start the next line.
    /// </summary>
    /// <param name="next">The text of the next line, starting with a letter.</param>
    /// <returns>The fragment without trailing hyphens, for example "standing" or "of-the-art".</returns>
    private static string RightFragment(string next)
    {
        var end = 0;
        while (end < next.Length && (IsWordLetter(next[end]) || IsHyphen(next[end])))
        {
            end++;
        }

        return next[..end].TrimEnd('-', '\u2010', '\u2011');
    }

    /// <summary>
    ///     Decides whether a fragment holds a hyphen.
    /// </summary>
    /// <param name="fragment">The fragment.</param>
    /// <returns>True when a character is a hyphen.</returns>
    private static bool ContainsHyphen(string fragment) => fragment.Any(IsHyphen);
}

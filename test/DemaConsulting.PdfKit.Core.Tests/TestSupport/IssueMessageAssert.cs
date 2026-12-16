using System.Text.RegularExpressions;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Checks that an issue message reads cleanly when it is quoted to a user.
/// </summary>
/// <remarks>
///     A message is a sentence: it starts with a capital letter, ends with a period, has no doubled spaces, no
///     placeholder that was never replaced, and no run of three or more words that it says twice within one clause
///     (or a whole clause that it says twice).
/// </remarks>
internal static partial class IssueMessageAssert
{
    /// <summary>
    ///     The number of words that make a repeated phrase.
    /// </summary>
    private const int PhraseLength = 3;

    /// <summary>
    ///     Asserts that every message reads cleanly.
    /// </summary>
    /// <param name="messages">The messages to check; must contain at least one.</param>
    public static void AllReadCleanly(IEnumerable<string> messages)
    {
        var list = messages.Distinct(StringComparer.Ordinal).ToList();
        Assert.NotEmpty(list);
        foreach (var message in list)
        {
            ReadsCleanly(message);
        }
    }

    /// <summary>
    ///     Asserts that one message reads cleanly.
    /// </summary>
    /// <param name="message">The message.</param>
    public static void ReadsCleanly(string message)
    {
        Assert.False(string.IsNullOrWhiteSpace(message), "The message is empty.");
        Assert.True(char.IsUpper(message[0]), $"The message does not start with a capital letter: {message}");
        Assert.True(message.EndsWith('.'), $"The message does not end with a period: {message}");
        Assert.False(message.Contains("  ", StringComparison.Ordinal), $"The message has a doubled space: {message}");
        Assert.False(message.EndsWith("..", StringComparison.Ordinal), $"The message ends with doubled periods: {message}");
        Assert.False(Placeholder().IsMatch(message), $"The message has a placeholder that was not replaced: {message}");
        Assert.Null(FindRepeatedPhrase(message));
    }

    /// <summary>
    ///     Finds a phrase of three or more words that one clause of a message says twice, or a clause that the
    ///     message repeats whole. A phrase that two different clauses share is legitimate wording, not a duplicate.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The first repeated phrase, or <see langword="null"/> when there is none.</returns>
    private static string? FindRepeatedPhrase(string message)
    {
        var clauses = Clause().Split(message)
            .Select(clause => Word().Matches(clause).Select(match => match.Value.ToLowerInvariant()).ToArray())
            .Where(words => words.Length > 0)
            .ToArray();

        // A clause of at least a phrase's length that appears twice
        var wholeClauses = new HashSet<string>(StringComparer.Ordinal);
        foreach (var words in clauses.Where(words => words.Length >= PhraseLength))
        {
            if (!wholeClauses.Add(string.Join(' ', words)))
            {
                return $"{string.Join(' ', words)} (in: {message})";
            }
        }

        // A phrase that repeats inside one clause
        foreach (var words in clauses)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var index = 0; index + PhraseLength <= words.Length; index++)
            {
                var phrase = string.Join(' ', words, index, PhraseLength);
                if (!seen.Add(phrase))
                {
                    return $"{phrase} (in: {message})";
                }
            }
        }

        return null;
    }

    /// <summary>
    ///     Matches the punctuation that separates the clauses of a message.
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex(@"[.;:,!?()\u2013\u2014]")]
    private static partial Regex Clause();

    /// <summary>
    ///     Matches a placeholder of a composite format string that was never replaced.
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex(@"\{\d+(,-?\d+)?(:[^}]*)?\}")]
    private static partial Regex Placeholder();

    /// <summary>
    ///     Matches a word, which is a run of letters and digits.
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();
}

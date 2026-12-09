namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of block text: how the lines of a <see cref="PdfLayoutBlock"/> are joined.
/// </summary>
/// <remarks>
///     An immutable record; use a <c>with</c> expression to change a value. Safe to share between threads.
/// </remarks>
public sealed record PdfBlockTextOptions
{
    /// <summary>
    ///     Gets the default options: line breaks kept, no de-hyphenation.
    /// </summary>
    public static PdfBlockTextOptions Default { get; } = new();

    /// <summary>
    ///     Gets a value indicating whether the lines are joined with line feeds (U+000A), each line as drawn. Default
    ///     true. When false the lines are joined into one paragraph: with one space, or without one across a soft
    ///     hyphen or a hyphenated word break (see <see cref="PdfLayoutBlock.GetText"/>).
    /// </summary>
    public bool LineBreaks { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether, when the lines are joined into one paragraph, a hyphen (U+002D or U+2010)
    ///     at a line end after a letter is removed when the next line starts with a lowercase letter. Default false,
    ///     because the rule also joins a compound word that happens to break at its own hyphen ("well-" and "known"
    ///     give "wellknown"). Has no effect while <see cref="LineBreaks"/> is true.
    /// </summary>
    public bool Dehyphenate { get; init; }
}

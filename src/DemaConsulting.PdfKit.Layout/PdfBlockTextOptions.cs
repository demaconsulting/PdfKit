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

    /// <summary>
    ///     Gets a value indicating whether the ligature characters U+FB00 to U+FB06 and U+FB13 to U+FB17 in the text are
    ///     expanded into their letters ("fi", "ffl", ...), as <see cref="PdfTextNormalizer.ExpandLigatures"/> does.
    ///     Default false, which keeps the text exactly as the fonts map the glyphs.
    /// </summary>
    /// <remarks>
    ///     Applied by <see cref="PdfLayoutBlock.GetText"/> (and so by the page and document text) to the joined text of
    ///     the block, after the lines are joined and hyphens are removed. The words, lines, and letters of the layout keep
    ///     the text of their glyphs; <see cref="PdfLayoutBlock.Text"/> is always the text with the default options.
    /// </remarks>
    public bool ExpandLigatures { get; init; }

    /// <summary>
    ///     Gets the Unicode normalization form applied to the joined text of a block (after
    ///     <see cref="ExpandLigatures"/>); <see cref="PdfUnicodeNormalization.None"/> by default. Must be a defined value.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfUnicodeNormalization.NFKC"/> also expands the ligatures and turns the other compatibility
    ///     characters (full-width and presentation forms, superscripts, fractions) into ordinary ones; use it for search
    ///     and for text a language model reads. Using an undefined value makes <see cref="PdfLayoutBlock.GetText"/> throw
    ///     <see cref="ArgumentOutOfRangeException"/>.
    /// </remarks>
    public PdfUnicodeNormalization UnicodeNormalization { get; init; } = PdfUnicodeNormalization.None;
}

namespace DemaConsulting.PdfKit;

/// <summary>
///     The text of a page found by <see cref="PdfTextExtractor"/>: the positioned letters and the plain text in
///     content order.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Text"/> is the simple concatenation of the letters' text in the order the content shows them,
///         forms included where they are drawn: no spaces, line breaks, or reordering are inserted, so text that the
///         content positions as separate words or lines without space characters runs together, and text the content
///         shows out of reading order stays out of order. Grouping letters into words and lines is left to the caller
///         (the positions of <see cref="Letters"/> support it).
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfPageText
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPageText"/> class.
    /// </summary>
    /// <param name="letters">The letters in content order.</param>
    /// <param name="text">The plain text in content order.</param>
    /// <param name="isTruncated">Whether the text is incomplete because a limit was reached.</param>
    internal PdfPageText(IReadOnlyList<PdfLetter> letters, string text, bool isTruncated = false)
    {
        Letters = letters is PdfLetter[] array ? Array.AsReadOnly(array) : letters;
        Text = text;
        IsTruncated = isTruncated;
    }

    /// <summary>
    ///     Gets the letters in content order.
    /// </summary>
    public IReadOnlyList<PdfLetter> Letters { get; }

    /// <summary>
    ///     Gets the plain text in content order: each letter's text (or
    ///     <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> when unknown), with each replacement-text span
    ///     written once in place of its letters when <see cref="PdfTextExtractionOptions.ApplyActualText"/> is set.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets a value indicating whether the text is incomplete because a limit was reached: the text length limit
    ///     of extraction (<see cref="PdfTextExtractionOptions.MaxTextLength"/>), or a limit of the interpreter that
    ///     stopped the run (an issue of kind <see cref="PdfContentIssueKind.OperationLimitReached"/>). The letters and
    ///     the text found before the limit are kept.
    /// </summary>
    public bool IsTruncated { get; }

    /// <summary>
    ///     Returns the plain text.
    /// </summary>
    /// <returns><see cref="Text"/>.</returns>
    public override string ToString() => Text;
}

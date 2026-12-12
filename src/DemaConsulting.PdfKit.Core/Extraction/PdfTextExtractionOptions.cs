namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of text extraction with <see cref="PdfTextExtractor"/>.
/// </summary>
/// <remarks>
///     An immutable record; <see cref="Default"/> holds the default values, and <see langword="with"/> changes a copy.
///     Thread-safe.
/// </remarks>
public sealed record PdfTextExtractionOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfTextExtractionOptions Default { get; } = new();

    /// <summary>
    ///     Gets a value indicating whether invisible text (rendering mode 3, such as the text layer of a scanned page)
    ///     is extracted; true by default. When false, invisible glyphs give no letters and no text.
    /// </summary>
    public bool IncludeInvisibleText { get; init; } = true;

    /// <summary>
    ///     Gets the text that <see cref="PdfPageText.Text"/> holds for a glyph whose Unicode text is unknown; U+FFFD
    ///     (the replacement character) by default. An empty string drops such glyphs from the text; their letters are
    ///     kept either way, with a null <see cref="PdfLetter.Text"/>. Must not be null (the extractor's constructor
    ///     refuses null).
    /// </summary>
    public string UnmappedCharacter { get; init; } = "\uFFFD";

    /// <summary>
    ///     Gets a value indicating whether <see cref="PdfPageText.Text"/> replaces the glyphs of a marked-content
    ///     sequence that has an <c>/ActualText</c> entry by that replacement text; true by default. Letters always
    ///     keep their own decoded text and report their span (<see cref="PdfLetter.ActualText"/>), whatever this
    ///     value.
    /// </summary>
    public bool ApplyActualText { get; init; } = true;

    /// <summary>
    ///     Gets the largest number of UTF-16 code units of text extracted from one page; 16,000,000 by default. Must
    ///     not be negative (the extractor's constructor refuses a negative value).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Every letter's text (or <see cref="UnmappedCharacter"/> when it has none) and every replacement text
    ///         read from an <c>/ActualText</c> entry counts, whether it ends up in <see cref="PdfPageText.Text"/> or
    ///         only in the letters, so the limit bounds the memory of both. When the next letter or replacement text
    ///         would exceed it, extraction keeps what it has, records no further letters and text, and sets
    ///         <see cref="PdfPageText.IsTruncated"/>.
    ///     </para>
    ///     <para>
    ///         The limit protects against hostile content that repeats long text through a fan-out of forms. The default
    ///         keeps at most about 64 MB of text per page (the letters' text and the plain text), far above real pages,
    ///         which hold some thousands of characters.
    ///     </para>
    /// </remarks>
    public int MaxTextLength { get; init; } = 16_000_000;

    /// <summary>
    ///     Gets the largest number of issues kept in <see cref="PdfPageText.Issues"/>; 1,000 by default. Must not be
    ///     negative (the extractor's constructor refuses a negative value).
    /// </summary>
    /// <remarks>
    ///     Hostile or badly damaged content can produce millions of defects; the limit bounds the memory of the list.
    ///     When it is spent, one issue of kind <see cref="PdfExtractionIssueKind.IssueLimitReached"/> is added and
    ///     later issues are dropped, except issues of kind <see cref="PdfExtractionIssueKind.LimitReached"/>, which
    ///     explain an incomplete result and are always kept. Spending the budget does not set
    ///     <see cref="PdfPageText.IsTruncated"/>: the text is not affected.
    /// </remarks>
    public int MaxIssues { get; init; } = 1_000;
}

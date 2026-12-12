namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of problem that extraction reports in a <see cref="PdfExtractionIssue"/>.
/// </summary>
/// <remarks>
///     <para>
///         <b>This enumeration is not exhaustive.</b> Later versions add members (for example for hidden text,
///         optional content, form fields, or embedded files), so consumers must handle a value they do not know, for
///         instance with a <see langword="default"/> branch that treats it as <see cref="Other"/>. The numeric values
///         are explicit and are never renumbered or reused.
///     </para>
///     <para>
///         The kinds group the finer <see cref="PdfContentIssueKind"/> and <see cref="PdfStructureIssueKind"/> values
///         by what a consumer does about them: which part of the content is affected and whether information was
///         lost. The original kind is not lost: <see cref="PdfExtractionIssue.Context"/> carries it under the key
///         <c>source</c> for issues derived from a content or structure issue.
///     </para>
/// </remarks>
public enum PdfExtractionIssueKind
{
    /// <summary>
    ///     A problem that no other kind describes.
    /// </summary>
    Other = 0,

    /// <summary>
    ///     A lexical defect of content-stream data that the parser recovered from (stray delimiters, unterminated
    ///     strings, operands without an operator, over-long operators, inline images without an end).
    /// </summary>
    ContentSyntax = 1,

    /// <summary>
    ///     A defect found while executing operations: an unknown operator, operands that do not fit the operator, an
    ///     operator out of context, an unbalanced <c>Q</c> or marked-content end, or state nested too deep. The
    ///     operation is skipped or tolerated.
    /// </summary>
    ContentOperation = 2,

    /// <summary>
    ///     A named resource (font, XObject, graphics state, and so on) that the resources do not define or that cannot
    ///     be read.
    /// </summary>
    MissingResource = 3,

    /// <summary>
    ///     A defect of a font (one of <see cref="PdfDocumentFont.Warnings"/>): the text or the widths of the glyphs it
    ///     shows may be wrong. One issue is reported per warning, once per font and page.
    /// </summary>
    FontDefect = 4,

    /// <summary>
    ///     A stream whose data could not be read: a page, form XObject, or glyph-procedure content stream that cannot
    ///     be decoded (its content is lost), or a font stream refused because the font byte limit was spent.
    /// </summary>
    UnreadableStream = 5,

    /// <summary>
    ///     A form XObject or Type 3 glyph that draws itself, or forms nested deeper than the limit; the recursive
    ///     content is skipped.
    /// </summary>
    RecursiveContent = 6,

    /// <summary>
    ///     A limit cut work short, so the result is incomplete or approximate.
    ///     <see cref="PdfExtractionIssue.LimitName"/> names the limit and <see cref="PdfExtractionIssue.LimitValue"/>
    ///     gives its configured value. Whenever <see cref="PdfPageText.IsTruncated"/> is set, at least one issue of
    ///     this kind explains it.
    /// </summary>
    LimitReached = 7,

    /// <summary>
    ///     The budget of issues was spent (<see cref="PdfTextExtractionOptions.MaxIssues"/> or the interpreter's issue
    ///     limit): later issues are dropped, but the extraction continues. This does not mean the text is incomplete.
    /// </summary>
    IssueLimitReached = 8,

    /// <summary>
    ///     Glyphs without Unicode text (see <see cref="PdfLetter.HasUnicode"/>). One issue is reported per affected
    ///     font, with the number of its glyphs in <see cref="PdfExtractionIssue.Count"/>.
    /// </summary>
    UnmappedGlyphs = 9,

    /// <summary>
    ///     A defect of the document's logical structure tree that is not a limit.
    /// </summary>
    StructureDefect = 10,
}

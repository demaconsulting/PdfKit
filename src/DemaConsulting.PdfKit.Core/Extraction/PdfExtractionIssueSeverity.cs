namespace DemaConsulting.PdfKit;

/// <summary>
///     How much a <see cref="PdfExtractionIssue"/> matters to the consumer of the extracted content.
/// </summary>
/// <remarks>
///     Like <see cref="PdfExtractionIssueKind"/>, this enumeration is not exhaustive: later versions may add members,
///     so consumers must handle a value they do not know (treat it as <see cref="Warning"/>). The numeric values are
///     explicit and increase with severity.
/// </remarks>
public enum PdfExtractionIssueSeverity
{
    /// <summary>
    ///     Something worth knowing that lost no content, for example an approximate reading order.
    /// </summary>
    Information = 0,

    /// <summary>
    ///     A defect that was tolerated, but the content may be wrong or missing: a font defect, operands that did not
    ///     fit an operator, or glyphs without Unicode text.
    /// </summary>
    Warning = 1,

    /// <summary>
    ///     Content is known to be lost or the result is incomplete: an unreadable stream, or a limit that cut the
    ///     extraction short.
    /// </summary>
    Error = 2,
}

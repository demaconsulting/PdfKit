using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One defect found in content-stream data, recorded instead of an exception so that reading can continue.
/// </summary>
/// <remarks>
///     <see cref="PdfContentParser"/> records an issue for every lexical defect it recovers from (see
///     <see cref="PdfContentIssueKind"/>), together with where it was found; <see cref="PdfContentInterpreter"/> also
///     records every defect it finds while executing operations and reports both kinds with their
///     <see cref="Location"/>. Instances are immutable and thread-safe.
/// </remarks>
/// <param name="Kind">The kind of defect.</param>
/// <param name="Message">A description of the defect and of how it was handled, in English, for diagnostics.</param>
/// <param name="Offset">
///     The zero-based byte offset of the defect in the parsed content, or -1 when the defect has no single position.
/// </param>
/// <param name="OperationIndex">
///     The index of the related operation in the sequence the parser returns (the operation that received or is
///     missing data), or -1 when no operation results from the defective bytes.
/// </param>
public sealed record PdfContentIssue(PdfContentIssueKind Kind, string Message, int Offset, int OperationIndex)
{
    /// <summary>
    ///     Gets the content and operation the issue belongs to, set when content interpretation reports the issue;
    ///     null for issues of the parser alone.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfContentLocation.OperationIndex"/> equals <see cref="OperationIndex"/>, and the scope tells which
    ///     page, form XObject, or Type 3 glyph procedure holds the operation.
    /// </remarks>
    public PdfContentLocation? Location { get; init; }

    /// <summary>
    ///     Gets the decoded font the issue is about, set by content interpretation on the issue that reports a font
    ///     loaded with defects (kind <see cref="PdfContentIssueKind.FontError"/>); null otherwise.
    /// </summary>
    /// <remarks>
    ///     The message of such an issue names only the first defect: <see cref="PdfDocumentFont.Warnings"/> of this
    ///     font lists every one.
    /// </remarks>
    public PdfDocumentFont? Font { get; init; }

    /// <summary>
    ///     Gets the resource name (such as <c>/F2</c>) of the font the issue is about, or null when the issue is not
    ///     about a font or the font was not selected by a resource name.
    /// </summary>
    public PdfName? FontResourceName { get; init; }

    /// <summary>
    ///     Gets the name of the limit the issue reports (for example <c>MaxOperations</c>, <c>MaxGlyphs</c>,
    ///     <c>MaxImages</c>, <c>MaxShadings</c>, <c>MaxPathSegments</c>, <c>MaxIssues</c>, or <c>MaxFontBytes</c>: the
    ///     name of the <see cref="PdfInterpreterOptions"/> property), or null for issues that are not about a limit.
    /// </summary>
    public string? LimitName { get; init; }

    /// <summary>
    ///     Gets the configured value of the limit named by <see cref="LimitName"/>, or null when the issue is not about
    ///     a limit.
    /// </summary>
    public long? LimitValue { get; init; }
}

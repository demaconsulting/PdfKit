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
}

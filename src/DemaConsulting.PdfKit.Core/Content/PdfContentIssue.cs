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
public sealed record PdfContentIssue(PdfContentIssueKind Kind, string Message, int Offset, int OperationIndex) : IPdfIssue
{
    /// <summary>
    ///     The code set when the issue was created, or null for the default of its kind.
    /// </summary>
    private readonly string? _code;

    /// <summary>
    ///     Gets the stable, machine-readable code that says why the issue was recorded, one of the constants of
    ///     <see cref="PdfErrorCodes"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Each <see cref="Kind"/> has a general code (for example <see cref="PdfErrorCodes.ContentOperandMismatch"/>
    ///         for <see cref="PdfContentIssueKind.OperandMismatch"/>); where the interpreter knows a finer reason the
    ///         code is more specific than the kind: <see cref="PdfErrorCodes.ResourceMissing"/> (with
    ///         <see cref="ResourceCategory"/> and <see cref="ResourceName"/>), <see cref="PdfErrorCodes.TextNoFont"/>,
    ///         <see cref="PdfErrorCodes.ContentNoCurrentPoint"/>, and <see cref="PdfErrorCodes.ContentColorOperatorSpace"/>.
    ///         It is never null or empty and, unlike <see cref="Message"/>, does not change between versions.
    ///     </para>
    /// </remarks>
    public string Code
    {
        get => _code ?? GetDefaultCode(Kind);
        init
        {
            ArgumentException.ThrowIfNullOrEmpty(value);
            _code = value;
        }
    }

    /// <summary>
    ///     Gets how much the issue matters: <see cref="PdfIssueSeverity.Error"/> when content is known to be lost
    ///     (<see cref="PdfContentIssueKind.UnreadableContent"/>) or a limit cut the work short
    ///     (<see cref="PdfContentIssueKind.OperationLimitReached"/>), otherwise <see cref="PdfIssueSeverity.Warning"/>
    ///     because the defect was tolerated.
    /// </summary>
    public PdfIssueSeverity Severity => Kind is PdfContentIssueKind.UnreadableContent or PdfContentIssueKind.OperationLimitReached
        ? PdfIssueSeverity.Error
        : PdfIssueSeverity.Warning;

    /// <summary>
    ///     Gets the zero-based index of the page whose content holds the issue, or null for an issue of the parser alone
    ///     and for content that does not belong to a page.
    /// </summary>
    public int? PageIndex => Location?.Scope.Page?.Index;

    /// <summary>
    ///     Gets the indirect object that holds the content (the form XObject, or the page), or null when the issue has
    ///     no <see cref="Location"/> or the content is direct.
    /// </summary>
    public PdfObjectId? ObjectId => Location?.Scope.ObjectId;

    /// <summary>
    ///     Gets the category of the resource a missing-resource issue is about (<c>Font</c>, <c>XObject</c>,
    ///     <c>ExtGState</c>, <c>ColorSpace</c>, <c>Pattern</c>, <c>Shading</c>, or <c>Properties</c>: the key of the
    ///     resource dictionary), or null when the issue is not about a named resource.
    /// </summary>
    public string? ResourceCategory { get; init; }

    /// <summary>
    ///     Gets the name of the resource a missing-resource issue is about (for example <c>/F2</c>), or null when the
    ///     issue is not about a named resource.
    /// </summary>
    public PdfName? ResourceName { get; init; }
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
    ///     The message of such an issue names only the first defect: <see cref="PdfDocumentFont.Issues"/> of this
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

    /// <summary>
    ///     Gets the general code of a kind of issue.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The code, one of the constants of <see cref="PdfErrorCodes"/>.</returns>
    private static string GetDefaultCode(PdfContentIssueKind kind) => kind switch
    {
        PdfContentIssueKind.SyntaxError => PdfErrorCodes.ContentSyntaxError,
        PdfContentIssueKind.UnexpectedToken => PdfErrorCodes.ContentUnexpectedToken,
        PdfContentIssueKind.OperandsWithoutOperator => PdfErrorCodes.ContentOperandsWithoutOperator,
        PdfContentIssueKind.TooManyOperands => PdfErrorCodes.ContentTooManyOperands,
        PdfContentIssueKind.OperatorTooLong => PdfErrorCodes.ContentOperatorTooLong,
        PdfContentIssueKind.InlineImageEndNotFound => PdfErrorCodes.ContentInlineImageEndNotFound,
        PdfContentIssueKind.UnknownOperator => PdfErrorCodes.ContentUnknownOperator,
        PdfContentIssueKind.OperandMismatch => PdfErrorCodes.ContentOperandMismatch,
        PdfContentIssueKind.OperatorOutOfContext => PdfErrorCodes.ContentOperatorOutOfContext,
        PdfContentIssueKind.UnbalancedRestore => PdfErrorCodes.ContentUnbalancedRestore,
        PdfContentIssueKind.StateDepthExceeded or PdfContentIssueKind.RecursionDepthExceeded => PdfErrorCodes.LimitNestingDepth,
        PdfContentIssueKind.UnbalancedMarkedContent => PdfErrorCodes.ContentUnbalancedMarkedContent,
        PdfContentIssueKind.MissingResource => PdfErrorCodes.ResourceMissing,
        PdfContentIssueKind.FontError => PdfErrorCodes.FontInvalid,
        PdfContentIssueKind.RecursiveForm => PdfErrorCodes.ContentRecursiveForm,
        PdfContentIssueKind.OperationLimitReached => PdfErrorCodes.LimitExceeded,
        PdfContentIssueKind.UnreadableContent => PdfErrorCodes.ContentUnreadable,
        PdfContentIssueKind.IssueLimitReached => PdfErrorCodes.LimitIssues,
        _ => PdfErrorCodes.IssueOther,
    };
}

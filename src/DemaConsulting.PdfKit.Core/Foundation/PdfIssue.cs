using System.Collections.ObjectModel;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One problem found while reading or extracting content from a document, a page, or its structure, recorded instead
///     of an exception so that the work can continue and the caller can tell what was skipped, tolerated, or cut short.
///     This is the shared diagnostic of the readers and extractors (<see cref="PdfDocument.Issues"/>,
///     <see cref="PdfPageText.Issues"/>, <see cref="PdfForm.Issues"/>, the structure tree, the annotation reader, the
///     font reader) and of the layout results; it implements <see cref="IPdfIssue"/>.
/// </summary>
/// <remarks>
///     <para>
///         Extraction of damaged or hostile files never fails for content defects; it extracts what it can. Without
///         a record of what went wrong, a caller cannot tell a clean page from one that lost text. The issues of a
///         page are in <see cref="PdfPageText.Issues"/> (and the corresponding members of the layout and structure
///         results), together with <see cref="PdfTextStatistics.UnmappedGlyphCount"/>.
///     </para>
///     <para>
///         <b>Shape.</b> <see cref="Kind"/>, <see cref="Severity"/>, <see cref="Message"/>, and <see cref="Code"/> are
///         always present; every other member is optional context that is set when it applies. New kinds and new context are added in
///         later versions without changing this type: the typed optional members cover the common cases and
///         <see cref="Context"/> is open-ended for the rest. Consumers must handle kinds and severities they do not
///         know (see <see cref="PdfIssueKind"/>), and should not parse <see cref="Message"/>, which is
///         English text for people.
///     </para>
///     <para>
///         The type has a public constructor so that layers built on Core (such as the layout analyzer) and tests can
///         create issues of the same shape. Instances are immutable and thread-safe.
///     </para>
/// </remarks>
/// <param name="Kind">What kind of problem it is (not exhaustive).</param>
/// <param name="Severity">How much it matters (not exhaustive).</param>
/// <param name="Message">
///     A description in English, for diagnostics. Issues about a font start with <c>font F2 (BaseFont): </c> (the
///     resource name when known, and the base font name with its subset tag).
/// </param>
public sealed record PdfIssue(PdfIssueKind Kind, PdfIssueSeverity Severity, string Message) : IPdfIssue
{
    /// <summary>
    ///     The context of an issue that has none.
    /// </summary>
    private static readonly ReadOnlyDictionary<string, string> EmptyContext = new(new Dictionary<string, string>());

    /// <summary>
    ///     The code set when the issue was created, or null for the default of its kind.
    /// </summary>
    private readonly string? _code;

    /// <summary>
    ///     Gets the stable, machine-readable code that says why the issue was recorded, one of the constants of
    ///     <see cref="PdfErrorCodes"/>.
    /// </summary>
    /// <remarks>
    ///     Each <see cref="Kind"/> has a general code (for example <see cref="PdfErrorCodes.TextHidden"/> for
    ///     <see cref="PdfIssueKind.HiddenText"/>). An issue derived from a <see cref="PdfContentIssue"/>
    ///     carries that issue's <see cref="PdfContentIssue.Code"/>, which can be finer than the kind (a missing resource,
    ///     text shown before a font is selected). A kind that a later version adds and this version does not know has the
    ///     code <see cref="PdfErrorCodes.IssueOther"/>. The code is never null or empty and, unlike
    ///     <see cref="Message"/>, does not change between versions.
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
    ///     Gets the zero-based index of the page the issue was found on, or null for an issue that belongs to the
    ///     document (or to no particular page).
    /// </summary>
    public int? PageIndex { get; init; }

    /// <summary>
    ///     Gets the content stream and operation the issue was found at, or null when it has no such location.
    /// </summary>
    public PdfContentLocation? Location { get; init; }

    /// <summary>
    ///     Gets the resource name of the font the issue is about (for example <c>/F2</c>), or null.
    /// </summary>
    public PdfName? FontResourceName { get; init; }

    /// <summary>
    ///     Gets the base font name of the font the issue is about, with its subset tag when it has one, or null.
    /// </summary>
    public string? FontName { get; init; }

    /// <summary>
    ///     Gets the indirect object the issue is about (a font, a structure element, or a stream), or null.
    /// </summary>
    public PdfObjectId? ObjectId { get; init; }

    /// <summary>
    ///     Gets the name of the limit that was reached (for example <c>MaxOperations</c>, <c>MaxTextLength</c>,
    ///     <c>MaxLetters</c>, or <c>MaxNodes</c>: the name of the option that configures it), or null when the issue
    ///     is not about a limit.
    /// </summary>
    public string? LimitName { get; init; }

    /// <summary>
    ///     Gets the configured value of the limit named by <see cref="LimitName"/>, or null.
    /// </summary>
    public long? LimitValue { get; init; }

    /// <summary>
    ///     Gets a count the issue summarizes (for example the number of glyphs of a font without Unicode text), or
    ///     null.
    /// </summary>
    public int? Count { get; init; }

    /// <summary>
    ///     Gets open-ended context as name and value pairs; empty when there is none, never null.
    /// </summary>
    /// <remarks>
    ///     Issues derived from a content or structure issue carry the name of the original kind under <c>source</c>;
    ///     those derived from a missing-resource content issue also carry <c>resourceCategory</c> and
    ///     <c>resourceName</c>.
    ///     Later versions add keys for new kinds of issue (for example an optional content group or an annotation)
    ///     without changing the type, so consumers must ignore keys they do not know.
    /// </remarks>
    public IReadOnlyDictionary<string, string> Context { get; init; } = EmptyContext;

    /// <summary>
    ///     Gets the general code of a kind of issue.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The code, one of the constants of <see cref="PdfErrorCodes"/>.</returns>
    private static string GetDefaultCode(PdfIssueKind kind) => kind switch
    {
        PdfIssueKind.ContentSyntax => PdfErrorCodes.ContentSyntaxError,
        PdfIssueKind.ContentOperation => PdfErrorCodes.ContentOperandMismatch,
        PdfIssueKind.MissingResource => PdfErrorCodes.ResourceMissing,
        PdfIssueKind.FontDefect => PdfErrorCodes.FontDefect,
        PdfIssueKind.UnreadableStream => PdfErrorCodes.ContentUnreadable,
        PdfIssueKind.RecursiveContent => PdfErrorCodes.ContentRecursiveForm,
        PdfIssueKind.LimitReached => PdfErrorCodes.LimitExceeded,
        PdfIssueKind.IssueLimitReached => PdfErrorCodes.LimitIssues,
        PdfIssueKind.UnmappedGlyphs => PdfErrorCodes.TextUnmappedGlyphs,
        PdfIssueKind.StructureDefect => PdfErrorCodes.StructureDefect,
        PdfIssueKind.PageTreeCycle => PdfErrorCodes.PageTreeCycle,
        PdfIssueKind.SkippedPageTreeNode => PdfErrorCodes.PageTreeSkippedNode,
        PdfIssueKind.InvalidPageContents => PdfErrorCodes.PageInvalidContents,
        PdfIssueKind.ReplacedObject => PdfErrorCodes.FormatReplacedObject,
        PdfIssueKind.PageAccessFailure => PdfErrorCodes.PageAccessFailure,
        PdfIssueKind.HiddenText => PdfErrorCodes.TextHidden,
        PdfIssueKind.OptionalContent => PdfErrorCodes.OptionalContentDefect,
        PdfIssueKind.FormDefect => PdfErrorCodes.FormDefect,
        PdfIssueKind.AnnotationAppearance => PdfErrorCodes.AnnotationAppearance,
        PdfIssueKind.EmbeddedFileDefect => PdfErrorCodes.EmbeddedFileDefect,
        PdfIssueKind.MetadataDefect => PdfErrorCodes.MetadataDefect,
        PdfIssueKind.ImageDefect => PdfErrorCodes.ImageDefect,
        PdfIssueKind.ConflictingTrailers => PdfErrorCodes.FormatConflictingTrailers,
        PdfIssueKind.PrivateUseCharacters => PdfErrorCodes.TextPrivateUse,
        PdfIssueKind.AnnotationDefect => PdfErrorCodes.AnnotationDefect,
        PdfIssueKind.PagesNotRecoverable => PdfErrorCodes.PagesNoneRecoverable,
        PdfIssueKind.JavaScriptDefect => PdfErrorCodes.JavaScriptDefect,
        PdfIssueKind.FileStructureRepaired => PdfErrorCodes.FormatStructureRepaired,
        PdfIssueKind.EncryptionUnreadable => PdfErrorCodes.EncryptionUnreadable,
        _ => PdfErrorCodes.IssueOther,
    };
}

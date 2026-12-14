using System.Collections.ObjectModel;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One problem found while extracting content from a page or document, recorded instead of an exception so that
///     extraction can continue and the caller can tell what was skipped, tolerated, or cut short.
/// </summary>
/// <remarks>
///     <para>
///         Extraction of damaged or hostile files never fails for content defects; it extracts what it can. Without
///         a record of what went wrong, a caller cannot tell a clean page from one that lost text. The issues of a
///         page are in <see cref="PdfPageText.Issues"/> (and the corresponding members of the layout and structure
///         results), together with <see cref="PdfPageText.UnmappedGlyphCount"/>.
///     </para>
///     <para>
///         <b>Shape.</b> <see cref="Kind"/>, <see cref="Severity"/>, and <see cref="Message"/> are always present;
///         every other member is optional context that is set when it applies. New kinds and new context are added in
///         later versions without changing this type: the typed optional members cover the common cases and
///         <see cref="Context"/> is open-ended for the rest. Consumers must handle kinds and severities they do not
///         know (see <see cref="PdfExtractionIssueKind"/>), and should not parse <see cref="Message"/>, which is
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
public sealed record PdfExtractionIssue(PdfExtractionIssueKind Kind, PdfExtractionIssueSeverity Severity, string Message)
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
    ///     <see cref="PdfExtractionIssueKind.HiddenText"/>). An issue derived from a <see cref="PdfContentIssue"/>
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
    private static string GetDefaultCode(PdfExtractionIssueKind kind) => kind switch
    {
        PdfExtractionIssueKind.ContentSyntax => PdfErrorCodes.ContentSyntaxError,
        PdfExtractionIssueKind.ContentOperation => PdfErrorCodes.ContentOperandMismatch,
        PdfExtractionIssueKind.MissingResource => PdfErrorCodes.ResourceMissing,
        PdfExtractionIssueKind.FontDefect => PdfErrorCodes.FontDefect,
        PdfExtractionIssueKind.UnreadableStream => PdfErrorCodes.ContentUnreadable,
        PdfExtractionIssueKind.RecursiveContent => PdfErrorCodes.ContentRecursiveForm,
        PdfExtractionIssueKind.LimitReached => PdfErrorCodes.LimitExceeded,
        PdfExtractionIssueKind.IssueLimitReached => PdfErrorCodes.LimitIssues,
        PdfExtractionIssueKind.UnmappedGlyphs => PdfErrorCodes.TextUnmappedGlyphs,
        PdfExtractionIssueKind.StructureDefect => PdfErrorCodes.StructureDefect,
        PdfExtractionIssueKind.PageTreeCycle => PdfErrorCodes.PageTreeCycle,
        PdfExtractionIssueKind.SkippedPageTreeNode => PdfErrorCodes.PageTreeSkippedNode,
        PdfExtractionIssueKind.InvalidPageContents => PdfErrorCodes.PageInvalidContents,
        PdfExtractionIssueKind.ReplacedObject => PdfErrorCodes.FormatReplacedObject,
        PdfExtractionIssueKind.PageAccessFailure => PdfErrorCodes.PageAccessFailure,
        PdfExtractionIssueKind.HiddenText => PdfErrorCodes.TextHidden,
        PdfExtractionIssueKind.OptionalContent => PdfErrorCodes.OptionalContentDefect,
        PdfExtractionIssueKind.FormDefect => PdfErrorCodes.FormDefect,
        PdfExtractionIssueKind.AnnotationAppearance => PdfErrorCodes.AnnotationAppearance,
        PdfExtractionIssueKind.EmbeddedFileDefect => PdfErrorCodes.EmbeddedFileDefect,
        PdfExtractionIssueKind.MetadataDefect => PdfErrorCodes.MetadataDefect,
        PdfExtractionIssueKind.ImageDefect => PdfErrorCodes.ImageDefect,
        PdfExtractionIssueKind.ConflictingTrailers => PdfErrorCodes.FormatConflictingTrailers,
        PdfExtractionIssueKind.PrivateUseCharacters => PdfErrorCodes.TextPrivateUse,
        _ => PdfErrorCodes.IssueOther,
    };
}

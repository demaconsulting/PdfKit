using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A problem found by <see cref="PdfUaChecker"/>, or recorded by the structure builder for content drawn outside
///     any tag or artifact (<see cref="PdfStructureBuilder.UntaggedContentIssues"/>).
/// </summary>
/// <remarks>
///     An immutable value, thread-safe. The checker finds common structural problems only; an empty result does not
///     mean that the document conforms to PDF/UA. The issue implements <see cref="IPdfIssue"/>: <see cref="Code"/> is
///     the stable code of the <see cref="Kind"/> (one of the <c>PdfErrorCodes.Ua*</c> constants) and
///     <see cref="Severity"/> is <see cref="PdfIssueSeverity.Error"/> for a conformance failure and
///     <see cref="PdfIssueSeverity.Warning"/> for a problem that may be a false alarm. The issue has no object
///     location, so <see cref="IPdfIssue.ObjectId"/> is null.
/// </remarks>
/// <param name="Kind">What kind of problem it is.</param>
/// <param name="Message">A description of the problem.</param>
/// <param name="PageIndex">The zero-based index of the page concerned, or <see langword="null"/> for the document.</param>
public sealed record PdfUaIssue(PdfUaIssueKind Kind, string Message, int? PageIndex = null) : IPdfIssue
{
    /// <summary>
    ///     Gets the stable, machine-readable code of the <see cref="Kind"/>, one of the <c>PdfErrorCodes.Ua*</c>
    ///     constants; a kind that a later version adds and this version does not know has
    ///     <see cref="PdfErrorCodes.IssueOther"/>.
    /// </summary>
    public string Code => Kind switch
    {
        PdfUaIssueKind.NotTagged => PdfErrorCodes.UaNotTagged,
        PdfUaIssueKind.UntaggedContent => PdfErrorCodes.UaUntaggedContent,
        PdfUaIssueKind.MissingAlternateDescription => PdfErrorCodes.UaMissingAlternateDescription,
        PdfUaIssueKind.MissingLanguage => PdfErrorCodes.UaMissingLanguage,
        PdfUaIssueKind.MissingTitle => PdfErrorCodes.UaMissingTitle,
        PdfUaIssueKind.DisplayTitleNotSet => PdfErrorCodes.UaDisplayTitleNotSet,
        PdfUaIssueKind.MissingPdfUaIdentification => PdfErrorCodes.UaMissingIdentification,
        PdfUaIssueKind.TableStructure => PdfErrorCodes.UaTableStructure,
        PdfUaIssueKind.UnreferencedAnnotation => PdfErrorCodes.UaUnreferencedAnnotation,
        PdfUaIssueKind.TabOrderNotStructure => PdfErrorCodes.UaTabOrderNotStructure,
        PdfUaIssueKind.UnreliableStructure => PdfErrorCodes.UaUnreliableStructure,
        PdfUaIssueKind.ListStructure => PdfErrorCodes.UaListStructure,
        PdfUaIssueKind.HeadingStructure => PdfErrorCodes.UaHeadingStructure,
        PdfUaIssueKind.FontNotEmbedded => PdfErrorCodes.UaFontNotEmbedded,
        PdfUaIssueKind.NotdefGlyph => PdfErrorCodes.UaNotdefGlyph,
        PdfUaIssueKind.MissingAnnotationDescription => PdfErrorCodes.UaMissingAnnotationDescription,
        _ => PdfErrorCodes.IssueOther,
    };

    /// <summary>
    ///     Gets how much the issue matters: <see cref="PdfIssueSeverity.Warning"/> for
    ///     <see cref="PdfUaIssueKind.UnreliableStructure"/> and <see cref="PdfUaIssueKind.NotdefGlyph"/>, which the
    ///     checker cannot be sure are failures, and <see cref="PdfIssueSeverity.Error"/> for every other kind.
    /// </summary>
    public PdfIssueSeverity Severity => Kind is PdfUaIssueKind.UnreliableStructure or PdfUaIssueKind.NotdefGlyph
        ? PdfIssueSeverity.Warning
        : PdfIssueSeverity.Error;

    /// <inheritdoc/>
    PdfObjectId? IPdfIssue.ObjectId => null;
}

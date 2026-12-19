using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A problem found by <see cref="PdfAChecker"/>.
/// </summary>
/// <remarks>
///     An immutable value, thread-safe. The checker finds common problems only; an empty result does not mean that the
///     document conforms to PDF/A. The issue implements <see cref="IPdfIssue"/>: <see cref="Code"/> is the stable code
///     of the <see cref="Kind"/> (one of the <c>PdfErrorCodes.PdfA*</c> constants) and <see cref="Severity"/> is
///     always <see cref="PdfIssueSeverity.Error"/>, because each problem is a conformance failure. The issue has no
///     page or object location, so <see cref="IPdfIssue.PageIndex"/> and <see cref="IPdfIssue.ObjectId"/> are null.
/// </remarks>
/// <param name="Kind">What kind of problem it is.</param>
/// <param name="Message">A description of the problem.</param>
public sealed record PdfAIssue(PdfAIssueKind Kind, string Message) : IPdfIssue
{
    /// <summary>
    ///     Gets the stable, machine-readable code of the <see cref="Kind"/>, one of the <c>PdfErrorCodes.PdfA*</c>
    ///     constants; a kind that a later version adds and this version does not know has
    ///     <see cref="PdfErrorCodes.IssueOther"/>.
    /// </summary>
    public string Code => Kind switch
    {
        PdfAIssueKind.MissingIdentification => PdfErrorCodes.PdfAMissingIdentification,
        PdfAIssueKind.IdentificationMismatch => PdfErrorCodes.PdfAIdentificationMismatch,
        PdfAIssueKind.NotTagged => PdfErrorCodes.PdfANotTagged,
        PdfAIssueKind.MissingLanguage => PdfErrorCodes.PdfAMissingLanguage,
        PdfAIssueKind.MissingOutputIntent => PdfErrorCodes.PdfAMissingOutputIntent,
        PdfAIssueKind.InvalidOutputIntent => PdfErrorCodes.PdfAInvalidOutputIntent,
        PdfAIssueKind.MissingExtensionSchema => PdfErrorCodes.PdfAMissingExtensionSchema,
        PdfAIssueKind.InformationMismatch => PdfErrorCodes.PdfAInformationMismatch,
        PdfAIssueKind.MissingFileIdentifier => PdfErrorCodes.PdfAMissingFileIdentifier,
        PdfAIssueKind.VersionNotSupported => PdfErrorCodes.PdfAVersionNotSupported,
        PdfAIssueKind.Encrypted => PdfErrorCodes.PdfAEncrypted,
        PdfAIssueKind.FontNotEmbedded => PdfErrorCodes.PdfAFontNotEmbedded,
        PdfAIssueKind.MissingUnicodeMapping => PdfErrorCodes.PdfAMissingUnicodeMapping,
        PdfAIssueKind.ForbiddenFilter => PdfErrorCodes.PdfAForbiddenFilter,
        PdfAIssueKind.ForbiddenAction => PdfErrorCodes.PdfAForbiddenAction,
        PdfAIssueKind.ExternalContent => PdfErrorCodes.PdfAExternalContent,
        PdfAIssueKind.ForbiddenFeature => PdfErrorCodes.PdfAForbiddenFeature,
        PdfAIssueKind.EmbeddedFileNotAssociated => PdfErrorCodes.PdfAEmbeddedFileNotAssociated,
        PdfAIssueKind.UnsupportedConformance => PdfErrorCodes.PdfAUnsupportedConformance,
        PdfAIssueKind.EmbeddedFileNotPdfA => PdfErrorCodes.PdfAEmbeddedFileNotPdfA,
        PdfAIssueKind.DeviceColorSpace => PdfErrorCodes.PdfADeviceColorSpace,
        _ => PdfErrorCodes.IssueOther,
    };

    /// <summary>
    ///     Gets how much the issue matters: always <see cref="PdfIssueSeverity.Error"/>, because each problem the
    ///     checker reports is a conformance failure.
    /// </summary>
    public PdfIssueSeverity Severity => PdfIssueSeverity.Error;

    /// <inheritdoc/>
    int? IPdfIssue.PageIndex => null;

    /// <inheritdoc/>
    PdfObjectId? IPdfIssue.ObjectId => null;
}

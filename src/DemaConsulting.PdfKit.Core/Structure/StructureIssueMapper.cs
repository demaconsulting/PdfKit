using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Turns the defects of the structure tree reader into <see cref="PdfIssue"/> values.
/// </summary>
/// <remarks>
///     Keeping the mapping in one place gives every defect kind its own code (see <see cref="PdfErrorCodes"/>) and
///     makes the table reviewable. All members are stateless and thread-safe.
/// </remarks>
internal static class StructureIssueMapper
{
    /// <summary>
    ///     Creates the issue for a defect of the structure tree.
    /// </summary>
    /// <remarks>
    ///     The limits of the tree reader become <see cref="PdfIssueKind.LimitReached"/> warnings that name the option
    ///     (and carry its value); the sharing and cycles the reader tolerates become information; every other defect is a
    ///     <see cref="PdfIssueKind.StructureDefect"/> warning. Each kind has its own code; the name of the kind is
    ///     the context entry <see cref="IssueFactory.SourceKey"/>.
    /// </remarks>
    /// <param name="kind">The kind of defect.</param>
    /// <param name="objectId">The object concerned, or null.</param>
    /// <param name="message">The description.</param>
    /// <param name="options">The options the tree is read with, which hold the limit values.</param>
    /// <returns>The issue; its page index is null, because the tree belongs to the document.</returns>
    internal static PdfIssue FromStructure(StructureIssueKind kind, PdfObjectId? objectId, string message, PdfStructureReadOptions options)
    {
        var (issueKind, severity, code, limitName, limitValue) = kind switch
        {
            StructureIssueKind.NodeLimitReached =>
                (PdfIssueKind.LimitReached, PdfIssueSeverity.Warning, PdfErrorCodes.LimitExceeded, nameof(PdfStructureReadOptions.MaxNodes), (long?)options.MaxNodes),
            StructureIssueKind.DepthExceeded =>
                (PdfIssueKind.LimitReached, PdfIssueSeverity.Warning, PdfErrorCodes.LimitExceeded, nameof(PdfStructureReadOptions.MaxDepth), (long?)options.MaxDepth),
            StructureIssueKind.ParentTreeDepthExceeded =>
                (PdfIssueKind.LimitReached, PdfIssueSeverity.Warning, PdfErrorCodes.LimitNestingDepth, "ParentTreeDepth", (long?)NumberTreeReader.MaxDepth),
            StructureIssueKind.SharedElement =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Information, PdfErrorCodes.StructureSharedElement, null, null),
            StructureIssueKind.CyclicElement =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Information, PdfErrorCodes.StructureCyclicElement, null, null),
            StructureIssueKind.InvalidKid =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureInvalidKid, null, null),
            StructureIssueKind.MissingType =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureMissingType, null, null),
            StructureIssueKind.RoleMapCycle =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureRoleMapCycle, null, null),
            StructureIssueKind.MissingPage =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureMissingPage, null, null),
            StructureIssueKind.InvalidAttribute =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureInvalidAttribute, null, null),
            StructureIssueKind.UnresolvedObject =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureUnresolvedObject, null, null),
            _ => (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureDefect, null, null),
        };

        return new PdfIssue(issueKind, severity, message)
        {
            Code = code,
            ObjectId = objectId,
            LimitName = limitName,
            LimitValue = limitValue,
            Context = IssueFactory.CreateContext(IssueFactory.SourceKey, kind.ToString()),
        };
    }
}

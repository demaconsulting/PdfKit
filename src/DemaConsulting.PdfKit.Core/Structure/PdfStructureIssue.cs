using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A defect found while reading a structure tree: a part that was skipped, cut, or could not be interpreted.
/// </summary>
/// <remarks>
///     Reported by <see cref="PdfStructureTree.Issues"/> so that callers can audit what malformed or hostile data was
///     left out; reading a structure tree never throws for it. An immutable value, thread-safe.
/// </remarks>
/// <param name="Kind">What kind of defect it is.</param>
/// <param name="ObjectId">
///     The identifier of the object concerned (usually the structure element) when it is an indirect object;
///     otherwise null.
/// </param>
/// <param name="Message">A description of the defect and what was done about it.</param>
public sealed record PdfStructureIssue(PdfStructureIssueKind Kind, PdfObjectId? ObjectId, string Message);

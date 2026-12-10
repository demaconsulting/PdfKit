namespace DemaConsulting.PdfKit;

/// <summary>
///     A problem found by <see cref="PdfUaChecker"/>, or recorded by the structure builder for content drawn outside
///     any tag or artifact (<see cref="PdfStructureBuilder.UntaggedContentIssues"/>).
/// </summary>
/// <remarks>
///     An immutable value, thread-safe. The checker finds common structural problems only; an empty result does not
///     mean that the document conforms to PDF/UA.
/// </remarks>
/// <param name="Kind">What kind of problem it is.</param>
/// <param name="Message">A description of the problem.</param>
/// <param name="PageIndex">The zero-based index of the page concerned, or <see langword="null"/> for the document.</param>
public sealed record PdfUaIssue(PdfUaIssueKind Kind, string Message, int? PageIndex = null);

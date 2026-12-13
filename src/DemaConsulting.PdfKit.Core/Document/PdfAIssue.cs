namespace DemaConsulting.PdfKit;

/// <summary>
///     A problem found by <see cref="PdfAChecker"/>.
/// </summary>
/// <remarks>
///     An immutable value, thread-safe. The checker finds common problems only; an empty result does not mean that the
///     document conforms to PDF/A.
/// </remarks>
/// <param name="Kind">What kind of problem it is.</param>
/// <param name="Message">A description of the problem.</param>
public sealed record PdfAIssue(PdfAIssueKind Kind, string Message);

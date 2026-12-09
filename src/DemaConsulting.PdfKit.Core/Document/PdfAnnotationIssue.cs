using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A defect found while reading a page's annotations: an entry that was skipped, or a part of an annotation that
///     could not be read.
/// </summary>
/// <remarks>
///     Reported by <see cref="PdfPage.GetAnnotations(out IReadOnlyList{PdfAnnotationIssue})"/> so that callers can audit
///     what malformed data was left out; reading annotations never throws for it. An immutable value, thread-safe.
/// </remarks>
/// <param name="Index">
///     The zero-based position of the entry in the page's <c>/Annots</c> array, or -1 when the defect concerns the
///     array itself.
/// </param>
/// <param name="ObjectId">The identifier of the annotation object when the entry is a reference; otherwise null.</param>
/// <param name="Message">A description of the defect and what was done about it.</param>
public sealed record PdfAnnotationIssue(int Index, PdfObjectId? ObjectId, string Message);

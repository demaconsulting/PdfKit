namespace DemaConsulting.PdfKit;

/// <summary>
///     A range of pages, both ends included: an element of the <c>/PrintPageRange</c> viewer preference, the page ranges
///     a viewer's print dialog starts with (ISO 32000-2 §12.2, PDF 1.7).
/// </summary>
/// <remarks>
///     The indexes are zero-based, like every page index of the library, while the file stores one-based page numbers.
///     A range of one page has <see cref="FirstPageIndex"/> equal to <see cref="LastPageIndex"/>. The record does not
///     check its values; <see cref="PdfViewerPreferences.SetPrintPageRanges"/> refuses a negative index and an inverted
///     range, and reading skips them. Instances are immutable.
/// </remarks>
/// <param name="FirstPageIndex">The zero-based index of the first page of the range.</param>
/// <param name="LastPageIndex">The zero-based index of the last page of the range; at least <paramref name="FirstPageIndex"/> in a valid range.</param>
public sealed record PdfPageRange(int FirstPageIndex, int LastPageIndex);

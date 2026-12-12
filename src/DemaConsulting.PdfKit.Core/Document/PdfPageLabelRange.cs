namespace DemaConsulting.PdfKit;

/// <summary>
///     One range of pages of a document that are labeled in the same way: an entry of the document's page label number
///     tree (ISO 32000-2 §12.4.2).
/// </summary>
/// <remarks>
///     A range starts at <see cref="StartPageIndex"/> and lasts until the start of the next range (or the last page).
///     The page at <c>StartPageIndex + k</c> has the number <c>FirstNumber + k</c>, written in <see cref="Style"/>
///     after <see cref="Prefix"/>. Use <see cref="PdfPageLabels.GetLabel(int)"/> for the label of a page; this record
///     is the stored description. Instances are immutable.
/// </remarks>
/// <param name="StartPageIndex">The zero-based index of the first page of the range.</param>
/// <param name="Style">How the page number is written.</param>
/// <param name="Prefix">The text before the number (<c>/P</c>), or null when the range has none.</param>
/// <param name="FirstNumber">The number of the first page of the range (<c>/St</c>); 1 when the range does not give one.</param>
public sealed record PdfPageLabelRange(int StartPageIndex, PdfPageLabelStyle Style, string? Prefix, int FirstNumber);

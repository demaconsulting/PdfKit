namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A column of a page: the horizontal extent shared by the blocks that lie in it.
/// </summary>
/// <remarks>
///     Columns are found from the blocks of the page's dominant text direction and numbered in that direction (left to
///     right for upright text). A block that spans several columns (a title or a full-width paragraph) belongs to none
///     of them. An immutable record with value equality, safe to share between threads.
/// </remarks>
/// <param name="Index">The index of the column, from 0, in the page's dominant text direction.</param>
/// <param name="DisplayBounds">The bounds of the column's blocks in display space.</param>
public sealed record PdfLayoutColumn(int Index, PdfDisplayRectangle DisplayBounds);

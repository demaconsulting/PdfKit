namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The kind of a layout item: a text block or a figure.
/// </summary>
/// <remarks>
///     Lets a consumer walk the items of a page in reading order and handle text and images without type tests; the
///     kind always matches the item's type (<see cref="PdfLayoutBlock"/> or <see cref="PdfLayoutFigure"/>).
/// </remarks>
public enum PdfLayoutItemKind
{
    /// <summary>
    ///     A text block (<see cref="PdfLayoutBlock"/>): a paragraph, heading, caption, or other group of lines.
    /// </summary>
    Block,

    /// <summary>
    ///     A figure (<see cref="PdfLayoutFigure"/>): an image region of the page, or a tagged figure.
    /// </summary>
    Figure,
}

using System.Globalization;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A figure: an image region of a page, placed in the reading order among the text blocks.
/// </summary>
/// <remarks>
///     <para>
///         On a page analyzed by geometry, a figure is a drawn image that is large enough to be content (not a bullet,
///         rule, or other decoration) and is not a page or text background (see <see cref="PdfFigureOptions"/>); its
///         <see cref="PdfLayoutItem.DisplayBounds"/> are the image's display bounds clipped to the page, and
///         <see cref="Image"/> is the image with its data. On a page taken from the tagged structure, a figure comes
///         from a figure-like element and may carry an <see cref="AlternateDescription"/> and the
///         <see cref="Text"/> tagged inside it.
///     </para>
///     <para>
///         Instances are immutable once returned by the analysis and safe to share between threads; the image data
///         belongs to the document, which must stay open to decode it.
///     </para>
/// </remarks>
public sealed class PdfLayoutFigure : PdfLayoutItem
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutFigure"/> class.
    /// </summary>
    /// <param name="displayBounds">The bounds of the figure in display space.</param>
    /// <param name="image">The image of the figure, or null.</param>
    /// <param name="contentKey">The content-order key of the figure's first content.</param>
    internal PdfLayoutFigure(PdfDisplayRectangle displayBounds, PdfPageImage? image, LayoutContentKey contentKey)
        : base(PdfLayoutItemKind.Figure, displayBounds, contentKey)
    {
        Image = image;
    }

    /// <summary>
    ///     Gets the image of the figure with its placement and data, or null for a tagged figure without an image.
    /// </summary>
    public PdfPageImage? Image { get; }

    /// <summary>
    ///     Gets the alternate description (<c>/Alt</c>) of the structure element of a tagged figure, or null.
    /// </summary>
    public string? AlternateDescription { get; internal init; }

    /// <summary>
    ///     Gets the text tagged inside a structured figure (such as the labels of a chart), or null.
    /// </summary>
    public string? Text { get; internal init; }

    /// <summary>
    ///     Gets the letters tagged inside a structured figure (the letters of <see cref="Text"/>), so every letter of a
    ///     page is found in exactly one block, figure, or decoration; empty for a figure found from a drawn image.
    /// </summary>
    public IReadOnlyList<PdfLetter> Letters { get; internal init; } = [];

    /// <summary>
    ///     Describes the figure, for diagnostics.
    /// </summary>
    /// <returns>For example <c>Figure 72,100 200x150</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"Figure {DisplayBounds.X:0.##},{DisplayBounds.Y:0.##} {DisplayBounds.Width:0.##}x{DisplayBounds.Height:0.##}");
}

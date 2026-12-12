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
    ///     Gets the blocks of the figure's caption on this page, in reading order; empty when the figure has none.
    ///     Never null.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The caption blocks are items of <see cref="PdfLayoutPage.Items"/> too (nothing is taken out of the
    ///         reading order), as the caption of a <see cref="PdfLayoutTable"/> is; this property only says which
    ///         blocks they are. <see cref="CaptionSource"/> says how they were found.
    ///     </para>
    ///     <para>
    ///         <b>Tagged.</b> On a page laid out from the structure, the <c>/Caption</c> children of the figure's
    ///         structure element are the caption (<see cref="PdfLayoutSource.Structure"/>). Their text is a block of
    ///         its own, read before the figure when the caption is the first content of the element and after it
    ///         otherwise, and is not part of <see cref="Text"/> or <see cref="Letters"/>.
    ///     </para>
    ///     <para>
    ///         <b>Geometric.</b> A figure without a tagged caption (every figure of a page analyzed by geometry) gets
    ///         the body block that lies directly below it, or else directly above it
    ///         (<see cref="PdfLayoutSource.Geometry"/>), when the block is upright, outside the tables and lists of
    ///         the page, and
    ///         <list type="bullet">
    ///             <item><description>
    ///                 its horizontal extent overlaps the figure's by at least half of the narrower of the two, and
    ///                 the gap between them is at most 1.5 times the block's line size (and the block may overlap the
    ///                 figure by at most half its line size);
    ///             </description></item>
    ///             <item><description>
    ///                 and its text starts with a figure label and a number (<c>Figure 3</c>, <c>Fig. 3</c>,
    ///                 <c>Figure A-1</c>, <c>Abbildung 3</c>, <c>Abb. 3</c>, <c>Figura</c>, <c>Figur</c>,
    ///                 <c>Figuur</c>, <c>Illustration</c>, and the Chinese and Japanese <c>图</c>, <c>圖</c>,
    ///                 <c>図</c> followed by a number; case ignored) and has at most four lines, or, below the figure
    ///                 only, it is in a distinct caption style: at most three lines, a dominant font size of at most
    ///                 92 % of the page's body font size, and a bold or italic dominant style.
    ///             </description></item>
    ///         </list>
    ///         Each block is the caption of at most one figure; when several candidates compete, a block with a label
    ///         wins over one with only the style, then the smaller gap. The rule is a heuristic: a paragraph that
    ///         begins with "Figure 3 shows" right below a figure is taken for its caption.
    ///     </para>
    /// </remarks>
    public IReadOnlyList<PdfLayoutBlock> CaptionBlocks { get; internal set; } = [];

    /// <summary>
    ///     Gets the text of the caption (the blocks' texts, separated by line feeds), or null when the figure has no
    ///     caption on this page.
    /// </summary>
    public string? CaptionText =>
        CaptionBlocks.Count > 0 ? string.Join('\n', CaptionBlocks.Select(block => block.Text)) : null;

    /// <summary>
    ///     Gets how the caption was found: <see cref="PdfLayoutSource.Structure"/> for the <c>/Caption</c> element of a
    ///     tagged figure, <see cref="PdfLayoutSource.Geometry"/> for a block found by its position and text; null when
    ///     the figure has no caption.
    /// </summary>
    public PdfLayoutSource? CaptionSource { get; internal set; }

    /// <summary>
    ///     Describes the figure, for diagnostics.
    /// </summary>
    /// <returns>For example <c>Figure 72,100 200x150</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"Figure {DisplayBounds.X:0.##},{DisplayBounds.Y:0.##} {DisplayBounds.Width:0.##}x{DisplayBounds.Height:0.##}");
}

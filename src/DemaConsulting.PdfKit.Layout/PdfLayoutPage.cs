namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The layout of one page: its blocks and figures in reading order, its decorations, its columns, and how it was
///     analyzed.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Items"/> is the page's content as one sequence in reading order, text blocks and figures
///         together (tell them apart by <see cref="PdfLayoutItem.Kind"/>); <see cref="Blocks"/> and
///         <see cref="Figures"/> are the same items filtered by kind. Running headers, footers, page numbers, margin
///         texts, and artifacts are kept out of the items and reported in <see cref="Decorations"/>.
///     </para>
///     <para>
///         <see cref="Source"/> states whether the page was laid out from the tagged structure (items in logical order
///         with structure types) or by geometry. Every analyzed letter of the page is in exactly one block, figure, or
///         decoration. Instances are immutable and safe to share between threads.
///     </para>
/// </remarks>
public sealed class PdfLayoutPage
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutPage"/> class.
    /// </summary>
    /// <param name="items">The items of the page in reading order, numbered.</param>
    internal PdfLayoutPage(IReadOnlyList<PdfLayoutItem> items)
    {
        Items = items;
        Blocks = [.. items.OfType<PdfLayoutBlock>()];
        Figures = [.. items.OfType<PdfLayoutFigure>()];
    }

    /// <summary>
    ///     Gets the zero-based index of the page in its document.
    /// </summary>
    public int PageIndex { get; internal init; }

    /// <summary>
    ///     Gets where the layout comes from: the tagged structure or the page geometry.
    /// </summary>
    public PdfLayoutSource Source { get; internal init; }

    /// <summary>
    ///     Gets the width of the page as displayed, in points.
    /// </summary>
    public double Width { get; internal init; }

    /// <summary>
    ///     Gets the height of the page as displayed, in points.
    /// </summary>
    public double Height { get; internal init; }

    /// <summary>
    ///     Gets the blocks and figures of the page in reading order (<see cref="PdfLayoutItem.ReadingIndex"/> is the
    ///     position in this list).
    /// </summary>
    public IReadOnlyList<PdfLayoutItem> Items { get; }

    /// <summary>
    ///     Gets the text blocks of the page in reading order.
    /// </summary>
    public IReadOnlyList<PdfLayoutBlock> Blocks { get; }

    /// <summary>
    ///     Gets the figures of the page in reading order.
    /// </summary>
    public IReadOnlyList<PdfLayoutFigure> Figures { get; }

    /// <summary>
    ///     Gets the decorations of the page (running headers, footers, page numbers, margin texts, and artifacts), kept
    ///     out of the reading order: artifacts first in content order, then repeating blocks top to bottom.
    /// </summary>
    public IReadOnlyList<PdfLayoutDecoration> Decorations { get; internal init; } = [];

    /// <summary>
    ///     Gets the columns of the page, numbered in its dominant text direction; empty when none were detected.
    /// </summary>
    public IReadOnlyList<PdfLayoutColumn> Columns { get; internal init; } = [];

    /// <summary>
    ///     Gets how much of the page's content the structure tree accounts for, when the document's structure was read
    ///     (it is usable and the mode is <see cref="PdfLayoutMode.Automatic"/>); otherwise null.
    /// </summary>
    public PdfStructureCoverage? Coverage { get; internal init; }

    /// <summary>
    ///     Gets the body font size of the page: the size most letters of its blocks have, in points; 0 when the page
    ///     has no text.
    /// </summary>
    public double BodyFontSize { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether a limit cut the page's letters short: the letter limit of the layout options
    ///     or a limit of PdfKitCore's text extraction.
    /// </summary>
    public bool IsTruncated { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the reading order is approximate because the page has more items than the
    ///     reading order's graph limit (see <see cref="PdfReadingOrderOptions.MaxGraphItems"/>).
    /// </summary>
    public bool IsReadingOrderApproximate { get; internal init; }

    /// <summary>
    ///     Returns the text of the page: the texts of its blocks in reading order, separated by blank lines.
    /// </summary>
    /// <remarks>
    ///     Figures and decorations contribute no text; blocks without text are skipped.
    /// </remarks>
    /// <param name="options">How each block's lines are joined, or null for <see cref="PdfBlockTextOptions.Default"/>.</param>
    /// <returns>The text of the page.</returns>
    public string GetText(PdfBlockTextOptions? options = null) =>
        string.Join("\n\n", Blocks.Select(block => block.GetText(options)).Where(text => text.Length > 0));

    /// <summary>
    ///     Describes the page, for diagnostics.
    /// </summary>
    /// <returns>For example <c>page 1 Geometry 12 items</c>.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"page {PageIndex + 1} {Source} {Items.Count} items");
}

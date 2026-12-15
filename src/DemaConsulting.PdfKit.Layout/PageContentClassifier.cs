namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Decides what kind of content a page has (<see cref="PdfLayoutContentKind"/>) and shares the rule for a scanned
///     page's text layer with the hidden text issue.
/// </summary>
/// <remarks>
///     <para>
///         <b>Text layer rule.</b> At least half of the letters seen are hidden by the invisible rendering mode (and
///         there is at least one): <see cref="IsOcrTextLayer"/>. The "likely an OCR text layer" wording of the hidden
///         text issue (<see cref="LayoutIssues.HiddenText"/>) uses the same function, so the property and the message
///         never disagree. The letters seen are the letters of the layout (the body, the decorations, and the letters
///         tagged inside figures) plus the hidden letters the layout left out (<see cref="PdfHiddenTextHandling.Exclude"/>);
///         letters beyond the letter limit are not counted.
///     </para>
///     <para>
///         <b>Image rule.</b> A page without any letter whose largest drawn, visible image covers at least
///         <see cref="ScanImageCoverage"/> of the page is <see cref="PdfLayoutContentKind.ImageOnly"/>. The image is not
///         decoded: only its display bounds clipped to the page count. A page analyzed with
///         <see cref="PdfLayoutOptions.IncludeImages"/> off has no images and is never image only.
///     </para>
///     <para>
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class PageContentClassifier
{
    /// <summary>
    ///     The part of the page area a drawn image must cover for a page without letters to be image only.
    /// </summary>
    internal const double ScanImageCoverage = 0.5;

    /// <summary>
    ///     Decides whether the invisible letters of a page are its text layer: at least one, and at least half of the
    ///     letters seen.
    /// </summary>
    /// <param name="invisibleLetters">The number of letters hidden by the invisible rendering mode.</param>
    /// <param name="lettersSeen">The number of letters classified, hidden or not.</param>
    /// <returns>True when the page's text is probably the text layer of a scan.</returns>
    internal static bool IsOcrTextLayer(int invisibleLetters, int lettersSeen) =>
        invisibleLetters > 0 && invisibleLetters * 2 >= lettersSeen;

    /// <summary>
    ///     Decides the kind of content of a page.
    /// </summary>
    /// <param name="items">The body items of the page.</param>
    /// <param name="decorations">The decorations of the page.</param>
    /// <param name="hiddenGlyphCount">The number of hidden letters the extraction saw, whether the layout kept them or not.</param>
    /// <param name="hiddenReasonCounts">The number of hidden letters per single reason.</param>
    /// <param name="imageCoverage">The part of the page area the largest drawn image covers (see <see cref="Coverage"/>).</param>
    /// <returns>The kind of content.</returns>
    internal static PdfLayoutContentKind Classify(
        IReadOnlyList<PdfLayoutItem> items,
        IReadOnlyList<PdfLayoutDecoration> decorations,
        int hiddenGlyphCount,
        IReadOnlyDictionary<PdfHiddenReasons, int> hiddenReasonCounts,
        double imageCoverage)
    {
        // The letters of the layout, and how many of them are hidden; hidden letters the layout left out count too
        var letters = items.OfType<PdfLayoutBlock>().Select(block => block.Letters)
            .Concat(decorations.Select(decoration => decoration.Block.Letters))
            .Concat(items.OfType<PdfLayoutFigure>().Select(figure => figure.Letters))
            .SelectMany(group => group)
            .ToList();
        var hiddenInLayout = letters.Count(letter => letter.IsHidden);
        var lettersSeen = letters.Count + Math.Max(0, hiddenGlyphCount - hiddenInLayout);
        if (lettersSeen == 0)
        {
            return imageCoverage >= ScanImageCoverage ? PdfLayoutContentKind.ImageOnly : PdfLayoutContentKind.Empty;
        }

        return IsOcrTextLayer(hiddenReasonCounts.GetValueOrDefault(PdfHiddenReasons.InvisibleRenderMode), lettersSeen)
            ? PdfLayoutContentKind.OcrLayer
            : PdfLayoutContentKind.Text;
    }

    /// <summary>
    ///     Computes the part of the page area that the largest of some images covers, each clipped to the page.
    /// </summary>
    /// <param name="images">The images.</param>
    /// <param name="pageWidth">The display width of the page.</param>
    /// <param name="pageHeight">The display height of the page.</param>
    /// <returns>The coverage in [0, 1]; 0 without a drawn, visible image or for a page without area.</returns>
    internal static double Coverage(IEnumerable<PdfPageImage> images, double pageWidth, double pageHeight)
    {
        var pageArea = pageWidth * pageHeight;
        if (!double.IsFinite(pageArea) || pageArea <= 0.0)
        {
            return 0.0;
        }

        var largest = 0.0;
        foreach (var image in images)
        {
            if (!image.IsDrawn || image.IsHidden || image.DisplayBounds is not { } bounds)
            {
                continue;
            }

            var width = Math.Min(pageWidth, bounds.Right) - Math.Max(0.0, bounds.X);
            var height = Math.Min(pageHeight, bounds.Bottom) - Math.Max(0.0, bounds.Y);
            if (width > 0.0 && height > 0.0)
            {
                largest = Math.Max(largest, width * height / pageArea);
            }
        }

        return Math.Min(largest, 1.0);
    }
}

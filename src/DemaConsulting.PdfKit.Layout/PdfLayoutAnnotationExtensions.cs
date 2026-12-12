namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Conveniences that read the text under annotations from a layout page: the text a highlight marks and the text
///     a link covers, grouped into words as the layout found them.
/// </summary>
/// <remarks>
///     <para>
///         PdfKitCore offers the same for the letters of a page (<see cref="PdfTextMarkupAnnotation.GetMarkedText"/>,
///         <see cref="PdfLinkAnnotation.GetLinkText"/>), which joins letters by their gaps. These overloads use the
///         layout page's words instead (<see cref="PdfLayoutPage.GetTextIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>),
///         so the text has the word breaks and the reading order the analysis found, and a word the annotation only
///         grazes is not quoted (see <see cref="PdfLayoutPage.GetWordsIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>
///         for the rule). The annotation must belong to the page the layout was made from; nothing checks it.
///     </para>
///     <para>
///         Static and thread-safe.
///     </para>
/// </remarks>
public static class PdfLayoutAnnotationExtensions
{
    /// <summary>
    ///     Gets the words of the layout page that a text markup annotation marks.
    /// </summary>
    /// <param name="annotation">The highlight, underline, squiggly underline, or strikeout; must not be null.</param>
    /// <param name="page">The layout of the annotation's page; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The words in <see cref="PdfTextMarkupAnnotation.QuadPoints"/> (in the rectangle when there are none), in reading order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotation"/> or <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public static IReadOnlyList<PdfLayoutWord> GetMarkedWords(this PdfTextMarkupAnnotation annotation, PdfLayoutPage page, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        ArgumentNullException.ThrowIfNull(page);
        return page.GetWordsIn(RegionsOf(annotation.QuadPoints, annotation.Rectangle), rule);
    }

    /// <summary>
    ///     Gets the text a text markup annotation marks, for example the words under a highlight.
    /// </summary>
    /// <param name="annotation">The highlight, underline, squiggly underline, or strikeout; must not be null.</param>
    /// <param name="page">The layout of the annotation's page; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The marked text (see <see cref="PdfLayoutPage.GetTextIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>); empty when nothing is under the annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotation"/> or <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public static string GetMarkedText(this PdfTextMarkupAnnotation annotation, PdfLayoutPage page, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        ArgumentNullException.ThrowIfNull(page);
        return page.GetTextIn(RegionsOf(annotation.QuadPoints, annotation.Rectangle), rule);
    }

    /// <summary>
    ///     Gets the words of the layout page that a link covers.
    /// </summary>
    /// <param name="link">The link; must not be null.</param>
    /// <param name="page">The layout of the link's page; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The words in <see cref="PdfLinkAnnotation.QuadPoints"/> (in the rectangle when there are none), in reading order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="link"/> or <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public static IReadOnlyList<PdfLayoutWord> GetLinkWords(this PdfLinkAnnotation link, PdfLayoutPage page, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(page);
        return page.GetWordsIn(RegionsOf(link.QuadPoints, link.Rectangle), rule);
    }

    /// <summary>
    ///     Gets the text a link covers, the label of a <c>[text](uri)</c> Markdown link.
    /// </summary>
    /// <param name="link">The link; must not be null.</param>
    /// <param name="page">The layout of the link's page; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text under the link (see <see cref="PdfLayoutPage.GetTextIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>); empty when there is none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="link"/> or <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public static string GetLinkText(this PdfLinkAnnotation link, PdfLayoutPage page, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(page);
        return page.GetTextIn(RegionsOf(link.QuadPoints, link.Rectangle), rule);
    }

    /// <summary>
    ///     Returns the regions an annotation covers: its quadrilaterals, or its rectangle when it has none.
    /// </summary>
    /// <param name="quadPoints">The annotation's quadrilaterals.</param>
    /// <param name="rectangle">The annotation's rectangle.</param>
    /// <returns>The regions in page space.</returns>
    private static IReadOnlyList<PdfQuadrilateral> RegionsOf(IReadOnlyList<PdfQuadrilateral> quadPoints, PdfRectangle rectangle) =>
        quadPoints.Count > 0 ? quadPoints : [PdfQuadrilateral.FromRectangle(rectangle, PdfMatrix.Identity)];
}

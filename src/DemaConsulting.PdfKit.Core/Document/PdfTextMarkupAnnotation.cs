namespace DemaConsulting.PdfKit;

/// <summary>
///     A text markup annotation: a highlight, underline, squiggly underline, or strikeout over text
///     (<c>/Subtype /Highlight</c>, <c>/Underline</c>, <c>/Squiggly</c>, or <c>/StrikeOut</c>).
/// </summary>
/// <remarks>
///     <para>
///         The marked text is covered by the quadrilaterals of <c>/QuadPoints</c>, one per line or run, which
///         <see cref="QuadPoints"/> gives in page space. The standard writes each as four points counterclockwise
///         from the lower left; most producers write them upper left, upper right, lower left, lower right. Both
///         orders are recognized, so <see cref="PdfQuadrilateral.BottomLeft"/> to
///         <see cref="PdfQuadrilateral.BottomRight"/> follows the text along its baseline side and
///         <see cref="PdfQuadrilateral.TopLeft"/> is above it. Map a quadrilateral to display space with
///         <see cref="PdfPage.ToDisplay(PdfQuadrilateral)"/>. The subtype is <see cref="PdfAnnotation.Subtype"/>.
///     </para>
///     <para>
///         Thread-safe snapshot; see <see cref="PdfAnnotation"/>.
///     </para>
/// </remarks>
public sealed class PdfTextMarkupAnnotation : PdfAnnotation
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTextMarkupAnnotation"/> class.
    /// </summary>
    /// <param name="source">The annotation dictionary with its position, rectangles, and reading context.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfTextMarkupAnnotation(AnnotationSource source)
        : base(source) =>
        QuadPoints = ReadQuadPoints(source);

    /// <summary>
    ///     Gets the marked areas in page space (<c>/QuadPoints</c>), in the written order; groups with a value that is
    ///     not a number are skipped and a trailing partial group is ignored, so the list may be empty.
    /// </summary>
    public IReadOnlyList<PdfQuadrilateral> QuadPoints { get; }

    /// <summary>
    ///     Gets the letters of the page's text that the annotation marks, in content order.
    /// </summary>
    /// <remarks>
    ///     The letters in <see cref="QuadPoints"/> (in <see cref="PdfAnnotation.Rectangle"/> when there are none),
    ///     selected by <paramref name="rule"/> (see <see cref="PdfOverlapRule"/>); rotated quadrilaterals are handled
    ///     exactly. Letters drawn by annotation appearances (<see cref="PdfLetter.SourceAnnotation"/>) are not part of
    ///     the page's own text and are left out.
    /// </remarks>
    /// <param name="text">The text of the annotation's page (<see cref="PdfTextExtractor.Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>); must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The marked letters; empty when none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public IReadOnlyList<PdfLetter> GetMarkedLetters(PdfPageText text, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        PdfRegionGeometry.RequireRule(rule);
        return PdfRegionGeometry.SelectUnder(text, QuadPoints, Rectangle, rule);
    }

    /// <summary>
    ///     Gets the text the annotation marks, for example the words under a highlight.
    /// </summary>
    /// <remarks>
    ///     The text of <see cref="GetMarkedLetters"/>, joined as <see cref="PdfPageText.GetTextIn(PdfQuadrilateral, PdfOverlapRule)"/>
    ///     does, in content order. For text grouped into words and lines use the PdfKitLayout overload
    ///     (<c>GetMarkedText(PdfLayoutPage)</c> of <c>PdfLayoutAnnotationExtensions</c>).
    /// </remarks>
    /// <param name="text">The text of the annotation's page; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The marked text; empty when nothing is under the annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public string GetMarkedText(PdfPageText text, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        PdfRegionGeometry.JoinLetters(GetMarkedLetters(text, rule), "\uFFFD");
}

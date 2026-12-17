using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A link annotation (<c>/Subtype /Link</c>): an area of the page that leads to a destination or performs an action
///     when activated.
/// </summary>
/// <remarks>
///     <para>
///         A link has either an action (<c>/A</c>, for example a URI or a go-to action) or a destination (<c>/Dest</c>,
///         explicit or named); the standard does not permit both, but both are read when present. Destinations are
///         resolved to page indexes in the document, named destinations through the catalog's <c>/Dests</c> dictionary
///         and <c>/Names /Dests</c> name tree (see <see cref="PdfDestination"/>). The optional <c>/QuadPoints</c> give
///         the exact areas of a link over text that is not axis-aligned or spans lines.
///     </para>
///     <para>
///         <strong>Finding where a link goes.</strong> The target is in one of two places. Links written by most
///         producers, and the ones <see cref="PdfPage.AddLinkAnnotation(PdfRectangle, Uri, string?, IReadOnlyList{PdfQuadrilateral}?)"/>
///         and <see cref="PdfPage.AddLinkAnnotation(PdfRectangle, PdfDestinationTarget, string?, IReadOnlyList{PdfQuadrilateral}?)"/>
///         write, have an <see cref="Action"/>: a <see cref="PdfUriAction"/> for a web address
///         (<see cref="PdfUriAction.Uri"/>) or a <see cref="PdfGoToAction"/> for a place in this document, whose
///         <see cref="PdfGoToAction.Destination"/> holds the page (<see cref="PdfDestination.PageIndex"/>) and the
///         position. Older links have a <see cref="Destination"/> (<c>/Dest</c>) instead. So <see cref="Destination"/>
///         alone is <see langword="null"/> for most internal links: look at both, as the example does.
///     </para>
///     <para>
///         Thread-safe snapshot; see <see cref="PdfAnnotation"/>.
///     </para>
/// </remarks>
/// <example>
///     List where each link of a page goes, and where the target view starts on the target page in display space:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("manual.pdf");
///     foreach (var link in document.Pages[0].GetAnnotations().OfType&lt;PdfLinkAnnotation&gt;())
///     {
///         // An internal link has a destination of its own (/Dest) or in a go-to action (/A)
///         var destination = link.Destination ?? (link.Action as PdfGoToAction)?.Destination;
///         if (destination?.PageIndex is { } index)
///         {
///             var target = document.Pages[index];
///             var (x, y) = destination.Left is { } left &amp;&amp; destination.Top is { } top
///                 ? target.ToDisplay(left, top)
///                 : new PdfPoint(0, 0);
///             Console.WriteLine($"{link.Rectangle}: page {index + 1}, {destination.Kind}, view at ({x:F0}, {y:F0}) from the top left");
///         }
///         else if (link.Action is PdfUriAction { Uri: { } uri })
///         {
///             Console.WriteLine($"{link.Rectangle}: {uri}");
///         }
///         else if (destination is { Name: { } name })
///         {
///             Console.WriteLine($"{link.Rectangle}: named destination '{name}' was not found");
///         }
///     }
///     </code>
/// </example>
public sealed class PdfLinkAnnotation : PdfAnnotation
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLinkAnnotation"/> class.
    /// </summary>
    /// <param name="source">The annotation dictionary with its position, rectangles, and reading context.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfLinkAnnotation(AnnotationSource source)
        : base(source)
    {
        Action = PdfAction.Read(source.Dictionary.Get(PdfNames.A), source.Resolver, source.Document);
        Destination = PdfDestination.Read(source.Dictionary.Get(PdfNames.Dest), source.Resolver, source.Document);
        QuadPoints = ReadQuadPoints(source);
    }

    /// <summary>
    ///     Gets the action performed when the link is activated (<c>/A</c>), or <see langword="null"/> when the link has
    ///     none (or it is not a dictionary).
    /// </summary>
    public PdfAction? Action { get; }

    /// <summary>
    ///     Gets the destination shown when the link is activated (<c>/Dest</c>), or <see langword="null"/> when the link
    ///     has none.
    /// </summary>
    public PdfDestination? Destination { get; }

    /// <summary>
    ///     Gets the areas of the link in page space (<c>/QuadPoints</c>), oriented as described for text markup
    ///     annotations; empty when absent, in which case <see cref="PdfAnnotation.Rectangle"/> is the area.
    /// </summary>
    public IReadOnlyList<PdfQuadrilateral> QuadPoints { get; }

    /// <summary>
    ///     Gets the letters of the page's text under the link, in content order.
    /// </summary>
    /// <remarks>
    ///     The letters in <see cref="QuadPoints"/>, or in <see cref="PdfAnnotation.Rectangle"/> when there are none,
    ///     selected by <paramref name="rule"/> (see <see cref="PdfOverlapRule"/>). Letters drawn by annotation
    ///     appearances (<see cref="PdfLetter.SourceAnnotation"/>) are left out.
    /// </remarks>
    /// <param name="text">The text of the link's page (<see cref="PdfTextExtractor.Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>); must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The letters under the link; empty when none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public IReadOnlyList<PdfLetter> GetLinkLetters(PdfPageText text, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        PdfRegionGeometry.RequireRule(rule);
        return PdfRegionGeometry.SelectUnder(text, QuadPoints, Rectangle, rule);
    }

    /// <summary>
    ///     Gets the text under the link, the label of a <c>[text](uri)</c> Markdown link.
    /// </summary>
    /// <remarks>
    ///     The text of <see cref="GetLinkLetters"/>, joined as <see cref="PdfPageText.GetTextIn(PdfQuadrilateral, PdfOverlapRule)"/>
    ///     does. For text grouped into words and lines use the PdfKitLayout overload (<c>GetLinkText(PdfLayoutPage)</c>
    ///     of <c>PdfLayoutAnnotationExtensions</c>).
    /// </remarks>
    /// <param name="text">The text of the link's page; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text under the link; empty when there is none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public string GetLinkText(PdfPageText text, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        PdfRegionGeometry.JoinLetters(GetLinkLetters(text, rule), "\uFFFD");
}

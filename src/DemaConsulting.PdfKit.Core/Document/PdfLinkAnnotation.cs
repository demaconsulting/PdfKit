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
///         Thread-safe snapshot; see <see cref="PdfAnnotation"/>.
///     </para>
/// </remarks>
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
        Action = PdfAction.Read(source.Dictionary.Get(PdfName.A), source.Resolver, source.Document);
        Destination = PdfDestination.Read(source.Dictionary.Get(PdfName.Dest), source.Resolver, source.Document);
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
}

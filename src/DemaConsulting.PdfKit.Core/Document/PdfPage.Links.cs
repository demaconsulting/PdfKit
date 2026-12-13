using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The link members of <see cref="PdfPage"/>: adding link annotations.
/// </summary>
public sealed partial class PdfPage
{
    /// <summary>
    ///     The print flag of an annotation (bit 3 of <c>/F</c>).
    /// </summary>
    private const int PrintFlag = 4;

    /// <summary>
    ///     Adds a link annotation that opens a URI when activated (<c>/Subtype /Link</c> with a URI action).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The annotation is a new indirect object appended to the page's <c>/Annots</c> array, with no visible
    ///         border and the print flag set. For a tagged document, put the link text in a <see cref="PdfStandardStructureType.Link"/>
    ///         element and add the returned annotation to it with
    ///         <see cref="PdfStructureElementBuilder.AddAnnotation(PdfPage, PdfReference)"/>; give it a
    ///         <paramref name="contents"/> description, which PDF/UA requires.
    ///     </para>
    ///     <para>
    ///         <paramref name="quadPoints"/> give the exact areas of a link over text that wraps or is not axis-aligned;
    ///         without them the rectangle is the area.
    ///     </para>
    /// </remarks>
    /// <param name="rectangle">The area of the link in default user space.</param>
    /// <param name="uri">The URI; must not be empty and must hold only ASCII characters (escape others as the URI standard requires).</param>
    /// <param name="contents">The description of the link for assistive technology (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="quadPoints">The areas of the link, or <see langword="null"/> or empty for the rectangle.</param>
    /// <returns>The reference to the new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="uri"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="uri"/> is empty or not ASCII.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfReference AddLinkAnnotation(
        PdfRectangle rectangle,
        string uri,
        string? contents = null,
        IReadOnlyList<PdfQuadrilateral>? quadPoints = null)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (uri.Length == 0 || uri.Any(character => character is < ' ' or > '~'))
        {
            throw new ArgumentException("The URI must not be empty and must hold only printable ASCII characters.", nameof(uri));
        }

        var action = new PdfDictionary
        {
            ["S"] = new PdfName("URI"),
            ["URI"] = new PdfString(System.Text.Encoding.ASCII.GetBytes(uri)),
        };
        return AddLink(rectangle, PdfName.A, action, contents, quadPoints);
    }

    /// <summary>
    ///     Adds a link annotation that goes to a page of the document when activated (<c>/Subtype /Link</c> with a
    ///     go-to action).
    /// </summary>
    /// <remarks>
    ///     See <see cref="AddLinkAnnotation(PdfRectangle, string, string?, IReadOnlyList{PdfQuadrilateral}?)"/> for the
    ///     annotation. The destination shows the target page at the given point at the top left of the window, or fits
    ///     the whole page when no point is given.
    /// </remarks>
    /// <param name="rectangle">The area of the link in default user space.</param>
    /// <param name="target">The page to go to; must not be null and must belong to the same document.</param>
    /// <param name="left">The horizontal coordinate on the target page, or <see langword="null"/> to keep the current one.</param>
    /// <param name="top">The vertical coordinate on the target page, or <see langword="null"/> to keep the current one.</param>
    /// <param name="contents">The description of the link for assistive technology (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="quadPoints">The areas of the link, or <see langword="null"/> or empty for the rectangle.</param>
    /// <returns>The reference to the new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="target"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the target page is not a page of the same document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfReference AddLinkAnnotation(
        PdfRectangle rectangle,
        PdfPage target,
        double? left = null,
        double? top = null,
        string? contents = null,
        IReadOnlyList<PdfQuadrilateral>? quadPoints = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (left is { } x && !double.IsFinite(x))
        {
            throw new ArgumentOutOfRangeException(nameof(left), left, "The coordinate must be finite.");
        }

        if (top is { } y && !double.IsFinite(y))
        {
            throw new ArgumentOutOfRangeException(nameof(top), top, "The coordinate must be finite.");
        }

        if (!ReferenceEquals(target.Document, Document) || target.ObjectId is not { } targetId)
        {
            throw new ArgumentException("The target must be a page of the same document.", nameof(target));
        }

        PdfObject leftValue = left is { } l ? new PdfReal(l) : PdfNull.Instance;
        PdfObject topValue = top is { } t ? new PdfReal(t) : PdfNull.Instance;
        PdfArray destination = left is null && top is null
            ? [new PdfReference(targetId), new PdfName("Fit")]
            : [new PdfReference(targetId), new PdfName("XYZ"), leftValue, topValue, PdfNull.Instance];
        var action = new PdfDictionary { ["S"] = new PdfName("GoTo"), ["D"] = destination };
        return AddLink(rectangle, PdfName.A, action, contents, quadPoints);
    }

    /// <summary>
    ///     Adds a link annotation that goes to a named destination of the document when activated (<c>/Subtype /Link</c>
    ///     with a go-to action that names the destination).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The method has its own name because <see cref="AddLinkAnnotation(PdfRectangle, string, string?, IReadOnlyList{PdfQuadrilateral}?)"/>
    ///         already takes a string, the URI. The action is <c>&lt;&lt; /S /GoTo /D (name) &gt;&gt;</c>: the name is
    ///         written as a text string and looked up in the catalog's <c>/Names /Dests</c> name tree (see
    ///         <see cref="PdfDocument.NamedDestinationBuilder"/> for registering names). The name does not have to be
    ///         registered yet, so a link may be added before the destination it names, and the link is read back as a
    ///         <see cref="PdfGoToAction"/> whose <see cref="PdfDestination.Name"/> is the name.
    ///     </para>
    ///     <para>
    ///         The annotation is a new indirect object appended to the page's <c>/Annots</c> array, with no visible
    ///         border and the print flag set, as for the other link methods. For a tagged document, put the link text in
    ///         a <see cref="PdfStandardStructureType.Link"/> element and add the returned annotation to it with
    ///         <see cref="PdfStructureElementBuilder.AddAnnotation(PdfPage, PdfReference)"/>; give it a
    ///         <paramref name="contents"/> description, which PDF/UA requires.
    ///     </para>
    /// </remarks>
    /// <param name="rectangle">The area of the link in default user space.</param>
    /// <param name="destinationName">The name of the destination; must not be empty or longer than 4096 characters.</param>
    /// <param name="contents">The description of the link for assistive technology (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="quadPoints">The areas of the link, or <see langword="null"/> or empty for the rectangle.</param>
    /// <returns>The reference to the new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="destinationName"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destinationName"/> is empty or too long.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfReference AddNamedDestinationLink(
        PdfRectangle rectangle,
        string destinationName,
        string? contents = null,
        IReadOnlyList<PdfQuadrilateral>? quadPoints = null)
    {
        PdfDestinationTarget.RequireName(destinationName);
        var action = new PdfDictionary
        {
            ["S"] = new PdfName("GoTo"),
            ["D"] = PdfDestinationTarget.EncodeName(destinationName),
        };
        return AddLink(rectangle, PdfName.A, action, contents, quadPoints);
    }

    /// <summary>
    ///     Adds a link annotation with an action to the page.
    /// </summary>
    /// <param name="rectangle">The area.</param>
    /// <param name="actionKey">The entry for the action.</param>
    /// <param name="action">The action dictionary.</param>
    /// <param name="contents">The description, or null.</param>
    /// <param name="quadPoints">The areas, or null.</param>
    /// <returns>The reference to the annotation.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    private PdfReference AddLink(
        PdfRectangle rectangle,
        PdfName actionKey,
        PdfDictionary action,
        string? contents,
        IReadOnlyList<PdfQuadrilateral>? quadPoints)
    {
        var tracker = RequireTracker();
        var annotation = new PdfDictionary
        {
            [PdfName.Type] = new PdfName("Annot"),
            [PdfName.Subtype] = new PdfName("Link"),
            ["Rect"] = rectangle.ToPdfArray(),
            ["Border"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(0)]),
            ["F"] = new PdfInteger(PrintFlag),
            [actionKey] = action,
        };
        if (contents is not null)
        {
            annotation[PdfName.Contents] = PdfString.FromText(contents);
        }

        if (quadPoints is { Count: > 0 })
        {
            // The order viewers write: top left, top right, bottom left, bottom right
            annotation["QuadPoints"] = new PdfArray(quadPoints.SelectMany(quad => new[]
            {
                quad.TopLeft, quad.TopRight, quad.BottomLeft, quad.BottomRight,
            }).SelectMany(point => new PdfObject[] { new PdfReal(point.X), new PdfReal(point.Y) }));
        }

        var reference = tracker.Add(annotation);
        var existing = Dictionary.Get(PdfName.Annots);
        if (existing is not null && _resolver.Resolve(existing) is PdfArray annotations)
        {
            annotations.Add(reference);
        }
        else
        {
            Dictionary[PdfName.Annots] = new PdfArray([reference]);
        }

        return reference;
    }
}

using System.Diagnostics.CodeAnalysis;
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
    /// <param name="uri">The URI, written as given (<see cref="Uri.OriginalString"/>); it must not be empty and must hold only ASCII characters (escape others as the URI standard requires).</param>
    /// <param name="contents">The description of the link for assistive technology (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="quadPoints">The areas of the link, or <see langword="null"/> or empty for the rectangle.</param>
    /// <returns>The reference to the new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="uri"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="uri"/> is empty or not ASCII.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters",
        Justification = "The overloads differ in the type of their first parameter, so a call can never match two of them; the optional tail is the same on each (see the API design standard).")]
    [SuppressMessage("ApiDesign", "RS0027:API with optional parameter(s) should have the most parameters among its public overloads",
        Justification = "The overloads are alternatives for different kinds of input, not successive extensions of one another.")]
    public PdfReference AddLinkAnnotation(
        PdfRectangle rectangle,
        Uri uri,
        string? contents = null,
        IReadOnlyList<PdfQuadrilateral>? quadPoints = null)
    {
        ArgumentNullException.ThrowIfNull(uri);
        var text = uri.OriginalString;
        if (text.Length == 0 || text.Any(character => character is < ' ' or > '~'))
        {
            throw new ArgumentException("The URI must not be empty and must hold only printable ASCII characters.", nameof(uri));
        }

        var action = new PdfDictionary
        {
            ["S"] = new PdfName("URI"),
            ["URI"] = new PdfString(System.Text.Encoding.ASCII.GetBytes(text)),
        };
        return AddLink(rectangle, PdfNames.A, action, contents, quadPoints);
    }

    /// <summary>
    ///     Adds a link annotation that goes to a destination of the document when activated (<c>/Subtype /Link</c> with
    ///     a go-to action).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The destination is a page with a view (<see cref="PdfDestinationTarget.Fit(PdfPage)"/>,
    ///         <see cref="PdfDestinationTarget.Position(PdfPage, double?, double?, double?)"/>, and the other factories)
    ///         or a name (<see cref="PdfDestinationTarget.Named(string)"/>). A named destination is written as a text
    ///         string and looked up in the catalog's <c>/Names /Dests</c> name tree (see
    ///         <see cref="PdfDocument.NamedDestinationBuilder"/> for registering names). The name does not have to be
    ///         registered yet, so a link may be added before the destination it names, and the link is read back as a
    ///         <see cref="PdfGoToAction"/> whose <see cref="PdfDestination.Name"/> is the name. There is no separate
    ///         method for named destinations: this overload with <see cref="PdfDestinationTarget.Named(string)"/> is the way.
    ///     </para>
    ///     <para>
    ///         The annotation is as described for <see cref="AddLinkAnnotation(PdfRectangle, Uri, string?, IReadOnlyList{PdfQuadrilateral}?)"/>.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Register a named destination, link to it, and read the link back (the target of an internal link is in the
    ///     <see cref="PdfLinkAnnotation.Action"/>, not in <see cref="PdfLinkAnnotation.Destination"/>):
    ///     <code language="csharp">
    ///     using DemaConsulting.PdfKit;
    ///
    ///     using var document = PdfDocument.Create();
    ///     var contents = document.AddPage(PdfPageSize.A4);
    ///     var chapter = document.AddPage(PdfPageSize.A4);
    ///
    ///     // Register the name and link to it; the name may also be registered after the link is added
    ///     document.NamedDestinationBuilder.Add("chapter-1", PdfDestinationTarget.Position(chapter, left: 72, top: 760));
    ///     contents.AddLinkAnnotation(new PdfRectangle(72, 700, 160, 714), PdfDestinationTarget.Named("chapter-1"), "Chapter 1");
    ///     document.Save("linked.pdf");
    ///
    ///     // Reading it back: the link has an action, a go-to action whose destination holds the name and the page it leads to
    ///     using var reopened = PdfDocument.Open("linked.pdf");
    ///     var link = (PdfLinkAnnotation)reopened.Pages[0].GetAnnotations()[0];
    ///     var destination = ((PdfGoToAction)link.Action!).Destination!;
    ///     Console.WriteLine($"{destination.Name} -&gt; page {destination.PageIndex + 1}"); // chapter-1 -&gt; page 2
    ///     </code>
    /// </example>
    /// <param name="rectangle">The area of the link in default user space.</param>
    /// <param name="destination">The destination to go to; an explicit one must lead to a page of the same document.</param>
    /// <param name="contents">The description of the link for assistive technology (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="quadPoints">The areas of the link, or <see langword="null"/> or empty for the rectangle.</param>
    /// <returns>The reference to the new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="destination"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the destination's page is not a page of the same document.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters",
        Justification = "The overloads differ in the type of their first parameter, so a call can never match two of them; the optional tail is the same on each (see the API design standard).")]
    [SuppressMessage("ApiDesign", "RS0027:API with optional parameter(s) should have the most parameters among its public overloads",
        Justification = "The overloads are alternatives for different kinds of input, not successive extensions of one another.")]
    public PdfReference AddLinkAnnotation(
        PdfRectangle rectangle,
        PdfDestinationTarget destination,
        string? contents = null,
        IReadOnlyList<PdfQuadrilateral>? quadPoints = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        _ = RequireTracker();
        var document = Document ?? throw new InvalidOperationException("The page does not belong to a document that can add objects.");
        var action = new PdfDictionary
        {
            ["S"] = new PdfName("GoTo"),
            ["D"] = destination.ToObject(document),
        };
        return AddLink(rectangle, PdfNames.A, action, contents, quadPoints);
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
        _ = RequireTracker();
        var annotation = new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("Annot"),
            [PdfNames.Subtype] = new PdfName("Link"),
            ["Rect"] = rectangle.ToPdfArray(),
            ["Border"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(0)]),
            ["F"] = new PdfInteger(PrintFlag),
            [actionKey] = action,
        };
        if (contents is not null)
        {
            annotation[PdfNames.Contents] = PdfString.FromText(contents);
        }

        if (quadPoints is { Count: > 0 })
        {
            // The order viewers write: top left, top right, bottom left, bottom right
            annotation["QuadPoints"] = new PdfArray(quadPoints.SelectMany(quad => new[]
            {
                quad.TopLeft, quad.TopRight, quad.BottomLeft, quad.BottomRight,
            }).SelectMany(point => new PdfObject[] { new PdfReal(point.X), new PdfReal(point.Y) }));
        }

        return AppendAnnotation(annotation, out _);
    }

    /// <summary>
    ///     Adds an annotation dictionary to the document as a new indirect object and appends it to the page's
    ///     <c>/Annots</c> array, creating the array when the page has none.
    /// </summary>
    /// <param name="annotation">The annotation dictionary.</param>
    /// <param name="index">Receives the position of the annotation in <c>/Annots</c>.</param>
    /// <returns>The reference to the annotation.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    internal PdfReference AppendAnnotation(PdfDictionary annotation, out int index)
    {
        var reference = RequireTracker().Add(annotation);
        var existing = Dictionary.Get(PdfNames.Annots);
        if (existing is not null && _resolver.Resolve(existing) is PdfArray annotations)
        {
            annotations.Add(reference);
            index = annotations.Count - 1;
        }
        else
        {
            Dictionary[PdfNames.Annots] = new PdfArray([reference]);
            index = 0;
        }

        return reference;
    }
}

using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A destination in the document: the page a link or action leads to and how that page is shown.
/// </summary>
/// <remarks>
///     <para>
///         A destination is written either explicitly, as an array <c>[page /Kind parameters…]</c> (ISO 32000-2
///         §12.3.2.2), or by name. A name written as a name object is looked up in the catalog's <c>/Dests</c>
///         dictionary (PDF 1.1) and a name written as a string in the <c>/Names /Dests</c> name tree (PDF 1.2); each is
///         also tried in the other place, as other readers do. The named value is an explicit array or a dictionary
///         whose <c>/D</c> entry is one.
///     </para>
///     <para>
///         The page is resolved to its position in the document by object identity: <see cref="PageIndex"/> is the
///         zero-based index of the page in <see cref="PdfDocument.Pages"/>, and <see cref="IsResolved"/> is
///         <see langword="true"/> when it is known. An integer in place of the page, which the standard allows only
///         for remote destinations but some producers write for local ones, is read as a zero-based page index when
///         such a page exists. The position parameters (<see cref="Left"/>, <see cref="Top"/>, <see cref="Right"/>,
///         <see cref="Bottom"/>) are in the default user space of the target page, as written; map them to the
///         target page's display space with <see cref="PdfPage.ToDisplay(double, double)"/>. A parameter that is
///         missing, null, or not a number is <see langword="null"/>.
///     </para>
///     <para>
///         A destination is read when its annotation or action is read and never throws for malformed data: a name
///         that is not found, an array without a page in the document, or an unknown view type gives a destination
///         with <see cref="IsResolved"/> <see langword="false"/> or <see cref="Kind"/>
///         <see cref="PdfDestinationKind.Unknown"/>. The instance is an immutable snapshot and thread-safe;
///         <see cref="ExplicitDestination"/> is the document's own mutable array.
///     </para>
/// </remarks>
public sealed class PdfDestination
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfDestination"/> class; the values are set by the factory.
    /// </summary>
    private PdfDestination()
    {
    }

    /// <summary>
    ///     Gets the name of a named destination, decoded as text; <see langword="null"/> for an explicit destination.
    /// </summary>
    public string? Name { get; private init; }

    /// <summary>
    ///     Gets the view type of the destination.
    /// </summary>
    public PdfDestinationKind Kind { get; private init; }

    /// <summary>
    ///     Gets the zero-based index of the target page in the document, or <see langword="null"/> when the page is
    ///     not one of the document's pages or the destination could not be read.
    /// </summary>
    public int? PageIndex { get; private init; }

    /// <summary>
    ///     Gets the identifier of the target page object when the destination refers to it by reference, whether or
    ///     not the page is found in the document.
    /// </summary>
    public PdfObjectId? PageObjectId { get; private init; }

    /// <summary>
    ///     Gets the left coordinate of <see cref="PdfDestinationKind.XYZ"/>, <see cref="PdfDestinationKind.FitV"/>,
    ///     <see cref="PdfDestinationKind.FitBV"/>, and <see cref="PdfDestinationKind.FitR"/> destinations.
    /// </summary>
    public double? Left { get; private init; }

    /// <summary>
    ///     Gets the top coordinate of <see cref="PdfDestinationKind.XYZ"/>, <see cref="PdfDestinationKind.FitH"/>,
    ///     <see cref="PdfDestinationKind.FitBH"/>, and <see cref="PdfDestinationKind.FitR"/> destinations.
    /// </summary>
    public double? Top { get; private init; }

    /// <summary>
    ///     Gets the right coordinate of a <see cref="PdfDestinationKind.FitR"/> destination.
    /// </summary>
    public double? Right { get; private init; }

    /// <summary>
    ///     Gets the bottom coordinate of a <see cref="PdfDestinationKind.FitR"/> destination.
    /// </summary>
    public double? Bottom { get; private init; }

    /// <summary>
    ///     Gets the magnification of an <see cref="PdfDestinationKind.XYZ"/> destination; <see langword="null"/> or 0
    ///     keeps the current magnification.
    /// </summary>
    public double? Zoom { get; private init; }

    /// <summary>
    ///     Gets the explicit destination array, as written or as found through the name; <see langword="null"/> when
    ///     there is none (for example a name that is not found).
    /// </summary>
    public PdfArray? ExplicitDestination { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the target page was found in the document (<see cref="PageIndex"/> has a
    ///     value).
    /// </summary>
    public bool IsResolved => PageIndex is not null;

    /// <summary>
    ///     Describes the destination, for diagnostics.
    /// </summary>
    /// <returns>The name (if any), the view type, and the page index or "unresolved".</returns>
    public override string ToString() =>
        $"{(Name is null ? string.Empty : $"'{Name}' ")}{Kind} {(PageIndex is { } index ? $"page {index}" : "unresolved")}";

    /// <summary>
    ///     Reads a destination: an explicit array, a name or string to look up, or a dictionary with <c>/D</c>.
    /// </summary>
    /// <remarks>
    ///     Never throws for malformed data; a value that cannot be loaded gives an unresolved destination.
    /// </remarks>
    /// <param name="value">The destination value (for example a link's <c>/Dest</c> or a GoTo action's <c>/D</c>).</param>
    /// <param name="resolver">The resolver for references; must not be null.</param>
    /// <param name="document">
    ///     The document whose pages and named destinations resolve the destination; <see langword="null"/> when there
    ///     is none, which leaves names unresolved and pages unknown.
    /// </param>
    /// <returns>The destination, or <see langword="null"/> when the value is absent or null.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfDestination? Read(PdfObject? value, IPdfObjectResolver resolver, PdfDocument? document)
    {
        var resolved = NameTreeReader.TryResolve(value, resolver);
        switch (resolved)
        {
            case null or PdfNull:
                return null;

            case PdfName or PdfString:
                return ReadNamed(resolved, resolver, document);

            case PdfDictionary dictionary when NameTreeReader.TryResolve(dictionary.Get(PdfNames.D), resolver) is PdfArray array:
                return ReadExplicit(array, null, resolver, document);

            case PdfArray array:
                return ReadExplicit(array, null, resolver, document);

            default:
                return new PdfDestination();
        }
    }

    /// <summary>
    ///     Reads a named destination by looking the name up in the document.
    /// </summary>
    /// <param name="name">The name: a name object or a string.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="document">The document, or <see langword="null"/>.</param>
    /// <returns>The destination; unresolved when the name is not found or its value is not a destination.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static PdfDestination ReadNamed(PdfObject name, IPdfObjectResolver resolver, PdfDocument? document)
    {
        var text = name is PdfName pdfName ? pdfName.Value : ((PdfString)name).ToText();
        PdfObject? target;
        try
        {
            target = document?.FindNamedDestination(name);
        }
        catch (PdfException)
        {
            // A damaged catalog, /Dests, or name tree leaves the name unresolved
            target = null;
        }

        // The named value is an explicit array, or a dictionary whose /D is one
        if (target is PdfDictionary dictionary)
        {
            target = NameTreeReader.TryResolve(dictionary.Get(PdfNames.D), resolver);
        }

        return target is PdfArray array ? ReadExplicit(array, text, resolver, document) : new PdfDestination { Name = text };
    }

    /// <summary>
    ///     Reads an explicit destination array.
    /// </summary>
    /// <param name="array">The array <c>[page /Kind parameters…]</c>.</param>
    /// <param name="name">The name it was found under, or <see langword="null"/>.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="document">The document, or <see langword="null"/>.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static PdfDestination ReadExplicit(PdfArray array, string? name, IPdfObjectResolver resolver, PdfDocument? document)
    {
        // The view type and its parameters, each a number or null
        var kind = array.Count > 1 && NameTreeReader.TryResolve(array[1], resolver) is PdfName kindName ? ParseKind(kindName) : PdfDestinationKind.Unknown;
        double? Parameter(int index) =>
            index < array.Count && NameTreeReader.TryResolve(array[index], resolver) is PdfNumber number ? number.ToDouble() : null;

        // The page: a reference or dictionary found among the document's pages, or an integer page index
        var (pageIndex, pageObjectId) = array.Count > 0 ? ReadPage(array[0], resolver, document) : (null, null);
        return kind switch
        {
            PdfDestinationKind.XYZ => Create(Parameter(2), Parameter(3), null, null, Parameter(4)),
            PdfDestinationKind.FitH or PdfDestinationKind.FitBH => Create(null, Parameter(2), null, null, null),
            PdfDestinationKind.FitV or PdfDestinationKind.FitBV => Create(Parameter(2), null, null, null, null),
            PdfDestinationKind.FitR => Create(Parameter(2), Parameter(5), Parameter(4), Parameter(3), null),
            _ => Create(null, null, null, null, null),
        };

        // Every kind shares the name, page, and array; only the parameters differ
        PdfDestination Create(double? left, double? top, double? right, double? bottom, double? zoom) => new()
        {
            Name = name,
            Kind = kind,
            PageIndex = pageIndex,
            PageObjectId = pageObjectId,
            Left = left,
            Top = top,
            Right = right,
            Bottom = bottom,
            Zoom = zoom,
            ExplicitDestination = array,
        };
    }

    /// <summary>
    ///     Finds the page an explicit destination names.
    /// </summary>
    /// <param name="page">The first element of the array.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="document">The document, or <see langword="null"/>.</param>
    /// <returns>The page index (when found) and the page object identifier (when written as a reference).</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static (int? Index, PdfObjectId? ObjectId) ReadPage(PdfObject page, IPdfObjectResolver resolver, PdfDocument? document)
    {
        var objectId = (page as PdfReference)?.Id;
        if (document is null)
        {
            return (null, objectId);
        }

        try
        {
            var index = NameTreeReader.TryResolve(page, resolver) switch
            {
                PdfDictionary dictionary => document.FindPageIndex(dictionary),
                PdfInteger number when number.Value >= 0 && number.Value < document.PageCount => (int)number.Value,
                _ => null,
            };
            return (index, objectId);
        }
        catch (PdfException)
        {
            // A page tree that cannot be read leaves the page unknown
            return (null, objectId);
        }
    }

    /// <summary>
    ///     Maps the name of a view type to its kind.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The kind; <see cref="PdfDestinationKind.Unknown"/> for a name the standard does not define.</returns>
    private static PdfDestinationKind ParseKind(PdfName name) => name.Value switch
    {
        "XYZ" => PdfDestinationKind.XYZ,
        "Fit" => PdfDestinationKind.Fit,
        "FitH" => PdfDestinationKind.FitH,
        "FitV" => PdfDestinationKind.FitV,
        "FitR" => PdfDestinationKind.FitR,
        "FitB" => PdfDestinationKind.FitB,
        "FitBH" => PdfDestinationKind.FitBH,
        "FitBV" => PdfDestinationKind.FitBV,
        _ => PdfDestinationKind.Unknown,
    };
}

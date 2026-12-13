using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A destination to write: a place in the document that an outline item, a named destination, or a link leads to,
///     given as a page with a view (ISO 32000-2 §12.3.2.2) or as the name of a named destination.
/// </summary>
/// <remarks>
///     <para>
///         The counterpart of the <see cref="PdfDestination"/> read model: every factory writes the explicit
///         destination array <c>[page /Kind parameters…]</c> that <see cref="PdfDestination"/> reads back with the same
///         <see cref="PdfDestination.Kind"/>, <see cref="PdfDestination.PageIndex"/>, and position values. The position
///         values are in the default user space of the target page (see <see cref="PdfPage.ToDisplay(double, double)"/>
///         for the display space); a <see langword="null"/> value is written as the PDF null, which keeps the viewer's
///         current value. <see cref="Named"/> leads to a destination registered under a name (see
///         <see cref="PdfNamedDestinationBuilder"/>) instead, which may be registered before or after the item that
///         uses it.
///     </para>
///     <para>
///         The page must be a page of the document the destination is written to, which is checked when it is written.
///         Instances are immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfDestinationTarget
{
    /// <summary>
    ///     The longest destination name, in characters, which keeps the name within what readers accept.
    /// </summary>
    internal const int MaxNameLength = 4_096;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfDestinationTarget"/> class.
    /// </summary>
    /// <param name="page">The target page, or <see langword="null"/> for a named destination.</param>
    /// <param name="kind">The view type.</param>
    /// <param name="parameters">The position values, in the order the view type writes them.</param>
    /// <param name="name">The name of a named destination, or <see langword="null"/>.</param>
    private PdfDestinationTarget(PdfPage? page, PdfDestinationKind kind, IReadOnlyList<double?> parameters, string? name)
    {
        Page = page;
        Kind = kind;
        Name = name;
        Left = kind switch
        {
            PdfDestinationKind.XYZ or PdfDestinationKind.FitV or PdfDestinationKind.FitBV or PdfDestinationKind.FitR => parameters[0],
            _ => null,
        };
        Top = kind switch
        {
            PdfDestinationKind.XYZ => parameters[1],
            PdfDestinationKind.FitH or PdfDestinationKind.FitBH => parameters[0],
            PdfDestinationKind.FitR => parameters[3],
            _ => null,
        };
        Right = kind == PdfDestinationKind.FitR ? parameters[2] : null;
        Bottom = kind == PdfDestinationKind.FitR ? parameters[1] : null;
        Zoom = kind == PdfDestinationKind.XYZ ? parameters[2] : null;
    }

    /// <summary>
    ///     Gets the target page, or <see langword="null"/> for a named destination.
    /// </summary>
    public PdfPage? Page { get; }

    /// <summary>
    ///     Gets the view type; <see cref="PdfDestinationKind.Unknown"/> for a named destination.
    /// </summary>
    public PdfDestinationKind Kind { get; }

    /// <summary>
    ///     Gets the name of the named destination, or <see langword="null"/> for an explicit destination.
    /// </summary>
    public string? Name { get; }

    /// <summary>
    ///     Gets a value indicating whether the destination is given by name.
    /// </summary>
    public bool IsNamed => Name is not null;

    /// <summary>
    ///     Gets the left coordinate of an XYZ, FitV, FitBV, or FitR destination; <see langword="null"/> when the view
    ///     has none or keeps the current one.
    /// </summary>
    public double? Left { get; }

    /// <summary>
    ///     Gets the top coordinate of an XYZ, FitH, FitBH, or FitR destination; <see langword="null"/> when the view
    ///     has none or keeps the current one.
    /// </summary>
    public double? Top { get; }

    /// <summary>
    ///     Gets the right coordinate of a FitR destination.
    /// </summary>
    public double? Right { get; }

    /// <summary>
    ///     Gets the bottom coordinate of a FitR destination.
    /// </summary>
    public double? Bottom { get; }

    /// <summary>
    ///     Gets the magnification of an XYZ destination; <see langword="null"/> or 0 keeps the current magnification.
    /// </summary>
    public double? Zoom { get; }

    /// <summary>
    ///     Creates a destination that fits the whole page in the window (<c>/Fit</c>).
    /// </summary>
    /// <param name="page">The target page; must not be null.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    public static PdfDestinationTarget Fit(PdfPage page) => Explicit(page, PdfDestinationKind.Fit);

    /// <summary>
    ///     Creates a destination that fits the page's bounding box in the window (<c>/FitB</c>).
    /// </summary>
    /// <param name="page">The target page; must not be null.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    public static PdfDestinationTarget FitBoundingBox(PdfPage page) => Explicit(page, PdfDestinationKind.FitB);

    /// <summary>
    ///     Creates a destination that shows a point of the page at the upper-left corner of the window, magnified
    ///     (<c>/XYZ</c>).
    /// </summary>
    /// <param name="page">The target page; must not be null.</param>
    /// <param name="left">The horizontal coordinate, or <see langword="null"/> to keep the current one.</param>
    /// <param name="top">The vertical coordinate, or <see langword="null"/> to keep the current one.</param>
    /// <param name="zoom">The magnification (1 is 100 percent), or <see langword="null"/> or 0 to keep the current one.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is not finite or <paramref name="zoom"/> is negative.</exception>
    public static PdfDestinationTarget Position(PdfPage page, double? left, double? top, double? zoom = null)
    {
        if (zoom is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(zoom), zoom, "The magnification must not be negative.");
        }

        return Explicit(page, PdfDestinationKind.XYZ, left, top, zoom);
    }

    /// <summary>
    ///     Creates a destination that fits the page width in the window with a coordinate at the top edge
    ///     (<c>/FitH</c>).
    /// </summary>
    /// <param name="page">The target page; must not be null.</param>
    /// <param name="top">The vertical coordinate at the top edge, or <see langword="null"/> to keep the current one.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="top"/> is not finite.</exception>
    public static PdfDestinationTarget FitWidth(PdfPage page, double? top) => Explicit(page, PdfDestinationKind.FitH, top);

    /// <summary>
    ///     Creates a destination that fits the page height in the window with a coordinate at the left edge
    ///     (<c>/FitV</c>).
    /// </summary>
    /// <param name="page">The target page; must not be null.</param>
    /// <param name="left">The horizontal coordinate at the left edge, or <see langword="null"/> to keep the current one.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="left"/> is not finite.</exception>
    public static PdfDestinationTarget FitHeight(PdfPage page, double? left) => Explicit(page, PdfDestinationKind.FitV, left);

    /// <summary>
    ///     Creates a destination that fits the width of the page's bounding box in the window with a coordinate at the
    ///     top edge (<c>/FitBH</c>).
    /// </summary>
    /// <param name="page">The target page; must not be null.</param>
    /// <param name="top">The vertical coordinate at the top edge, or <see langword="null"/> to keep the current one.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="top"/> is not finite.</exception>
    public static PdfDestinationTarget FitBoundingBoxWidth(PdfPage page, double? top) => Explicit(page, PdfDestinationKind.FitBH, top);

    /// <summary>
    ///     Creates a destination that fits the height of the page's bounding box in the window with a coordinate at the
    ///     left edge (<c>/FitBV</c>).
    /// </summary>
    /// <param name="page">The target page; must not be null.</param>
    /// <param name="left">The horizontal coordinate at the left edge, or <see langword="null"/> to keep the current one.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="left"/> is not finite.</exception>
    public static PdfDestinationTarget FitBoundingBoxHeight(PdfPage page, double? left) => Explicit(page, PdfDestinationKind.FitBV, left);

    /// <summary>
    ///     Creates a destination that fits a rectangle of the page in the window (<c>/FitR</c>).
    /// </summary>
    /// <param name="page">The target page; must not be null.</param>
    /// <param name="rectangle">The rectangle in default user space.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate of the rectangle is not finite.</exception>
    public static PdfDestinationTarget FitRectangle(PdfPage page, PdfRectangle rectangle) =>
        Explicit(page, PdfDestinationKind.FitR, rectangle.Left, rectangle.Bottom, rectangle.Right, rectangle.Top);

    /// <summary>
    ///     Creates a destination that leads to the named destination registered under a name.
    /// </summary>
    /// <remarks>
    ///     The name is written as a text string, which is how <see cref="PdfDestination"/> reads it back, and is looked
    ///     up in the catalog's <c>/Names /Dests</c> name tree (see <see cref="PdfNamedDestinationBuilder"/>). Whether
    ///     the name is registered is not checked, so a destination may be created before its name is registered.
    /// </remarks>
    /// <param name="name">The name; must not be empty or longer than 4096 characters.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty or too long.</exception>
    public static PdfDestinationTarget Named(string name)
    {
        RequireName(name);
        return new PdfDestinationTarget(null, PdfDestinationKind.Unknown, [], name);
    }

    /// <summary>
    ///     Checks the name of a destination.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty or too long.</exception>
    internal static void RequireName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length is 0 or > MaxNameLength)
        {
            throw new ArgumentException($"The destination name must have between 1 and {MaxNameLength} characters.", nameof(name));
        }
    }

    /// <summary>
    ///     Encodes the name of a destination as the string that is written for it.
    /// </summary>
    /// <param name="name">The name, already checked.</param>
    /// <returns>The text string.</returns>
    internal static PdfString EncodeName(string name) => PdfString.FromText(name);

    /// <summary>
    ///     Writes the destination as the value of a <c>/Dest</c> entry: the explicit array or the name string.
    /// </summary>
    /// <param name="document">The document the destination is written to; must not be null.</param>
    /// <returns>The array or string.</returns>
    /// <exception cref="ArgumentException">Thrown when the target page is not a page of <paramref name="document"/>.</exception>
    internal PdfObject ToObject(PdfDocument document) => Name is { } name ? EncodeName(name) : ToArray(document);

    /// <summary>
    ///     Writes the explicit destination array.
    /// </summary>
    /// <param name="document">The document the destination is written to; must not be null.</param>
    /// <returns>The array <c>[page /Kind parameters…]</c>.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the destination is named, or the target page is not a page of <paramref name="document"/>.
    /// </exception>
    internal PdfArray ToArray(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (Page is null)
        {
            throw new ArgumentException("A named destination has no page, so it cannot be written as an explicit destination.");
        }

        Validate(document);
        var array = new PdfArray { new PdfReference(Page.ObjectId!.Value), new PdfName(Kind.ToString()) };
        foreach (var value in Values())
        {
            array.Add(value is { } number ? new PdfReal(number) : PdfNull.Instance);
        }

        return array;
    }

    /// <summary>
    ///     Checks that the destination can be written to a document: a named destination always can, and an explicit one
    ///     when its page is an indirect page of that document.
    /// </summary>
    /// <param name="document">The document the destination is written to; must not be null.</param>
    /// <exception cref="ArgumentException">Thrown when the target page is not a page of <paramref name="document"/>.</exception>
    internal void Validate(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (Page is not null && (!ReferenceEquals(Page.Document, document) || Page.ObjectId is null))
        {
            throw new ArgumentException("The destination's page must be a page of the document the destination is written to.");
        }
    }

    /// <summary>
    ///     Creates an explicit destination after checking the page and the values.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="kind">The view type.</param>
    /// <param name="parameters">The position values in the order the view type writes them.</param>
    /// <returns>The destination.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is not finite.</exception>
    private static PdfDestinationTarget Explicit(PdfPage page, PdfDestinationKind kind, params double?[] parameters)
    {
        ArgumentNullException.ThrowIfNull(page);
        foreach (var value in parameters)
        {
            if (value is { } number && !double.IsFinite(number))
            {
                throw new ArgumentOutOfRangeException(nameof(parameters), number, "A destination coordinate must be finite.");
            }
        }

        return new PdfDestinationTarget(page, kind, parameters, null);
    }

    /// <summary>
    ///     Lists the position values of the view type in the order its array holds them.
    /// </summary>
    /// <returns>The values; none for the views without parameters.</returns>
    private IEnumerable<double?> Values() => Kind switch
    {
        PdfDestinationKind.XYZ => [Left, Top, Zoom],
        PdfDestinationKind.FitH or PdfDestinationKind.FitBH => [Top],
        PdfDestinationKind.FitV or PdfDestinationKind.FitBV => [Left],
        PdfDestinationKind.FitR => [Left, Bottom, Right, Top],
        _ => [],
    };
}

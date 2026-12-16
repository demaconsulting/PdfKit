using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An annotation of a page: a note, link, highlight, or other object associated with a location on the page.
/// </summary>
/// <remarks>
///     <para>
///         Annotations are listed by <see cref="PdfPage.GetAnnotations()"/> from the page's <c>/Annots</c> array (ISO
///         32000-2 §12.5). Every annotation exposes the entries common to all types: its <see cref="Subtype"/>, its
///         rectangle in page space (<see cref="Rectangle"/>) and in the page's display space
///         (<see cref="DisplayRectangle"/>, origin top-left, y downward, as for extracted letters), its text
///         (<see cref="Contents"/>), unique name, modification date, and flags, and the entries of markup annotations
///         (author, subject, popup, and reply relationships), which are <see langword="null"/> for other types. Links
///         are <see cref="PdfLinkAnnotation"/>; highlight, underline, squiggly, and strikeout annotations are
///         <see cref="PdfTextMarkupAnnotation"/>; popups are <see cref="PdfPopupAnnotation"/>; notes and state changes
///         are <see cref="PdfTextAnnotation"/>; free text is <see cref="PdfFreeTextAnnotation"/>. Every other type,
///         known or not, is a <see cref="PdfAnnotation"/> whose <see cref="Dictionary"/> gives access to the remaining
///         entries.
///     </para>
///     <para>
///         The popup and reply relationships are resolved among the annotations of the same page: <see cref="Popup"/>
///         and <see cref="InReplyTo"/> are the annotations <see cref="PopupId"/> and <see cref="InReplyToId"/> refer to
///         when those are on the page; the identifiers are kept either way. <see cref="Replies"/> is the inverse of
///         <see cref="InReplyTo"/>, and <see cref="GetReviewState"/> resolves a reviewer's decision from the
///         replies that record a state.
///     </para>
///     <para>
///         Reading never throws for malformed data. An entry of <c>/Annots</c> that is not a dictionary, has no valid
///         <c>/Rect</c> (four finite numbers), or cannot be loaded is skipped and reported as a
///         <see cref="PdfIssueKind.AnnotationDefect"/> issue (see <see cref="PdfPage.ReadAnnotations"/>); other entries that are missing, of the wrong type, or cannot be loaded
///         read as <see langword="null"/> (or <see cref="PdfAnnotationFlags.None"/>, or an empty list). An instance is
///         an immutable snapshot of the annotation when it was read and is thread-safe; <see cref="Dictionary"/> is the
///         document's own mutable dictionary. Instances are created only by the library.
///     </para>
/// </remarks>
public partial class PdfAnnotation
{
    /// <summary>
    ///     The name of the rectangle entry.
    /// </summary>
    private static readonly PdfName RectKey = new("Rect");

    /// <summary>
    ///     The name of the unique name entry.
    /// </summary>
    private static readonly PdfName UniqueNameKey = new("NM");

    /// <summary>
    ///     The name of the modification date entry.
    /// </summary>
    private static readonly PdfName ModifiedKey = new("M");

    /// <summary>
    ///     The name of the flags entry.
    /// </summary>
    private static readonly PdfName FlagsKey = new("F");

    /// <summary>
    ///     The name of the author entry of markup annotations.
    /// </summary>
    private static readonly PdfName TitleKey = new("T");

    /// <summary>
    ///     The name of the subject entry of markup annotations.
    /// </summary>
    private static readonly PdfName SubjectKey = new("Subj");

    /// <summary>
    ///     The name of the popup entry of markup annotations.
    /// </summary>
    private static readonly PdfName PopupKey = new("Popup");

    /// <summary>
    ///     The name of the in-reply-to entry of markup annotations.
    /// </summary>
    private static readonly PdfName InReplyToKey = new("IRT");

    /// <summary>
    ///     The name of the reply type entry of markup annotations.
    /// </summary>
    private static readonly PdfName ReplyTypeKey = new("RT");

    /// <summary>
    ///     The name of the creation date entry of markup annotations.
    /// </summary>
    private static readonly PdfName CreationDateKey = new("CreationDate");

    /// <summary>
    ///     The name of the optional content entry.
    /// </summary>
    private static readonly PdfName OptionalContentKey = new("OC");

    /// <summary>
    ///     The document that evaluates the optional content entry, or <see langword="null"/> when the annotation was
    ///     read without one.
    /// </summary>
    private readonly PdfDocument? _document;

    /// <summary>
    ///     The resolver that loads the objects the annotation refers to, such as its appearance streams.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The name of the quadrilaterals entry of links and text markup annotations.
    /// </summary>
    private static readonly PdfName QuadPointsKey = new("QuadPoints");

    /// <summary>
    ///     The number of values per quadrilateral in <c>/QuadPoints</c>.
    /// </summary>
    private const int ValuesPerQuadrilateral = 8;

    /// <summary>
    ///     The subtypes of markup annotations (ISO 32000-2 §12.5.6.2, Table 171).
    /// </summary>
    private static readonly HashSet<string> MarkupSubtypes = new(StringComparer.Ordinal)
    {
        "Text", "FreeText", "Line", "Square", "Circle", "Polygon", "PolyLine", "Highlight", "Underline", "Squiggly",
        "StrikeOut", "Caret", "Stamp", "Ink", "FileAttachment", "Sound", "Redact", "Projection",
    };

    /// <summary>
    ///     The subtypes read as text markup annotations.
    /// </summary>
    private static readonly HashSet<string> TextMarkupSubtypes = new(StringComparer.Ordinal)
    {
        "Highlight", "Underline", "Squiggly", "StrikeOut",
    };

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfAnnotation"/> class, reading the common entries.
    /// </summary>
    /// <param name="source">The annotation dictionary with its position, rectangles, and reading context.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfAnnotation(AnnotationSource source)
    {
        // Identity and geometry, as validated by the page reader
        Dictionary = source.Dictionary;
        ObjectId = source.ObjectId;
        Index = source.Index;
        Rectangle = source.Rectangle;
        DisplayRectangle = source.DisplayRectangle;
        Subtype = source.Resolve(PdfNames.Subtype) as PdfName;
        IsMarkup = Subtype is not null && MarkupSubtypes.Contains(Subtype.Value);

        // Common entries
        Contents = source.ReadText(PdfNames.Contents);
        Name = source.ReadText(UniqueNameKey);
        RawModificationDate = source.ReadText(ModifiedKey);
        ModificationDate = PdfDate.TryParse(RawModificationDate, out var modified) ? modified : null;
        Flags = ReadFlags(source.Resolve(FlagsKey));

        // Markup entries; the relationships are references to other annotations
        Title = source.ReadText(TitleKey);
        Subject = source.ReadText(SubjectKey);
        PopupId = (source.Dictionary.Get(PopupKey) as PdfReference)?.Id;
        InReplyToId = (source.Dictionary.Get(InReplyToKey) as PdfReference)?.Id;
        ReplyType = source.Resolve(ReplyTypeKey) as PdfName;
        RawCreationDate = source.ReadText(CreationDateKey);
        CreationDate = PdfDate.TryParse(RawCreationDate, out var created) ? created : null;

        // Optional content: the entry as stored, and the document that evaluates it
        OptionalContent = source.Dictionary.Get(OptionalContentKey);
        _document = source.Document ?? source.Resolver as PdfDocument;
        _resolver = source.Resolver;
    }

    /// <summary>
    ///     Determines whether the annotation was read from the document that <paramref name="resolver"/> belongs to.
    ///     Object identifiers are only unique within one document, so this is checked before an identifier is used to
    ///     refer to the annotation.
    /// </summary>
    /// <param name="resolver">The resolver of the document to compare with.</param>
    /// <param name="document">The document that owns the resolver, or <see langword="null"/> when there is none.</param>
    /// <returns><see langword="true"/> when the annotation belongs to the same document; otherwise, <see langword="false"/>.</returns>
    internal bool IsOwnedBy(IPdfObjectResolver resolver, PdfDocument? document) =>
        ReferenceEquals(_resolver, resolver) || (_document is not null && ReferenceEquals(_document, document));

    /// <summary>
    ///     Gets the annotation type (<c>/Subtype</c>), for example <c>/Link</c>, <c>/Text</c>, or <c>/Highlight</c>;
    ///     <see langword="null"/> when it is missing or not a name.
    /// </summary>
    public PdfName? Subtype { get; }

    /// <summary>
    ///     Gets the annotation dictionary as stored in the document.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary, for the entries that have no typed member: a direct edit is saved, and the
    ///     properties of this read model, which was read once, do not change with it (read the annotations again).
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the identifier of the annotation object, or <see langword="null"/> when it is written directly in
    ///     <c>/Annots</c>.
    /// </summary>
    public PdfObjectId? ObjectId { get; }

    /// <summary>
    ///     Gets the zero-based position of the annotation's entry in the page's <c>/Annots</c> array.
    /// </summary>
    public int Index { get; }

    /// <summary>
    ///     Gets the annotation rectangle (<c>/Rect</c>) in page space (default user space, y upward), normalized.
    /// </summary>
    public PdfRectangle Rectangle { get; }

    /// <summary>
    ///     Gets the annotation rectangle in the page's display space (see <see cref="PdfPage.DisplayTransform"/>).
    /// </summary>
    public PdfDisplayRectangle DisplayRectangle { get; }

    /// <summary>
    ///     Gets the text of the annotation (<c>/Contents</c>), or <see langword="null"/>.
    /// </summary>
    public string? Contents { get; }

    /// <summary>
    ///     Gets the unique name of the annotation on its page (<c>/NM</c>), or <see langword="null"/>.
    /// </summary>
    public string? Name { get; }

    /// <summary>
    ///     Gets the modification date as written (<c>/M</c>), which may be a date string or free text; or
    ///     <see langword="null"/>.
    /// </summary>
    public string? RawModificationDate { get; }

    /// <summary>
    ///     Gets the modification date parsed from <see cref="RawModificationDate"/>, or <see langword="null"/> when it is
    ///     missing or not a PDF date.
    /// </summary>
    public DateTimeOffset? ModificationDate { get; }

    /// <summary>
    ///     Gets the annotation flags (<c>/F</c>).
    /// </summary>
    public PdfAnnotationFlags Flags { get; }

    /// <summary>
    ///     Gets a value indicating whether the subtype is a markup annotation type (ISO 32000-2 §12.5.6.2), such as a
    ///     note, highlight, or stamp, whose author, subject, popup, and replies are meaningful.
    /// </summary>
    public bool IsMarkup { get; }

    /// <summary>
    ///     Gets the author of a markup annotation (<c>/T</c>), or <see langword="null"/>.
    /// </summary>
    public string? Title { get; }

    /// <summary>
    ///     Gets the subject of a markup annotation (<c>/Subj</c>), or <see langword="null"/>.
    /// </summary>
    public string? Subject { get; }

    /// <summary>
    ///     Gets the identifier of the popup annotation of a markup annotation (<c>/Popup</c>), or
    ///     <see langword="null"/>.
    /// </summary>
    public PdfObjectId? PopupId { get; }

    /// <summary>
    ///     Gets the popup annotation <see cref="PopupId"/> refers to, when it is on the same page.
    /// </summary>
    public PdfPopupAnnotation? Popup { get; private set; }

    /// <summary>
    ///     Gets the identifier of the annotation this one replies to (<c>/IRT</c>), or <see langword="null"/>.
    /// </summary>
    public PdfObjectId? InReplyToId { get; }

    /// <summary>
    ///     Gets the annotation <see cref="InReplyToId"/> refers to, when it is on the same page.
    /// </summary>
    public PdfAnnotation? InReplyTo { get; private set; }

    /// <summary>
    ///     Gets the reply type (<c>/RT</c>): <c>/R</c> for a reply, <c>/Group</c> for a grouped annotation; or
    ///     <see langword="null"/> when absent (a reply by default when <see cref="InReplyToId"/> is set).
    /// </summary>
    public PdfName? ReplyType { get; }

    /// <summary>
    ///     Gets the creation date of a markup annotation as written (<c>/CreationDate</c>), which may be a date string
    ///     or free text; or <see langword="null"/>.
    /// </summary>
    public string? RawCreationDate { get; }

    /// <summary>
    ///     Gets the creation date of a markup annotation parsed from <see cref="RawCreationDate"/>, or
    ///     <see langword="null"/> when it is missing or not a PDF date.
    /// </summary>
    public DateTimeOffset? CreationDate { get; }

    /// <summary>
    ///     Gets the optional content entry (<c>/OC</c>) as stored, a reference to an optional content group or
    ///     membership dictionary (the reference is kept); <see langword="null"/> when the annotation has none.
    /// </summary>
    /// <remarks>
    ///     An annotation with an entry that is off is hidden by viewers; see <see cref="IsOptionalContentVisible"/>.
    ///     Only the annotation's own entry is considered: optional content inside its appearance stream is not
    ///     evaluated.
    /// </remarks>
    public PdfObject? OptionalContent { get; }

    /// <summary>
    ///     Determines whether the annotation is visible with respect to optional content: its <c>/OC</c> entry
    ///     evaluated against the owning document's optional content.
    /// </summary>
    /// <remarks>
    ///     Never throws for malformed data. An annotation without an <c>/OC</c> entry, one whose document has no
    ///     optional content, and one read without a document are visible.
    /// </remarks>
    /// <param name="context">The context, or <see langword="null"/> for <see cref="PdfOptionalContentContext.Default"/>.</param>
    /// <returns><see langword="true"/> when the annotation is visible.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public bool IsOptionalContentVisible(PdfOptionalContentContext? context = null) =>
        OptionalContent is null || _document?.OptionalContent is not { IsPresent: true } optionalContent || optionalContent.IsVisible(OptionalContent, context);

    /// <summary>
    ///     Describes the annotation, for diagnostics.
    /// </summary>
    /// <returns>The subtype and the page-space rectangle.</returns>
    public override string ToString() => $"{Subtype?.ToString() ?? "untyped"} annotation {Rectangle}";

    /// <summary>
    ///     Reads the annotations of a page.
    /// </summary>
    /// <param name="page">The page; must not be null.</param>
    /// <returns>
    ///     The annotations in <c>/Annots</c> order (empty when the page has none), and the entries skipped and the
    ///     defects found, in order.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfReadResult<IReadOnlyList<PdfAnnotation>, PdfIssue> ReadPage(PdfPage page)
    {
        var found = new List<PdfIssue>();
        var resolver = page.Resolver;

        // /Annots is an array (or a reference to one); anything else means no annotations
        var entry = page.Dictionary.Get(PdfNames.Annots);
        var annots = NameTreeReader.TryResolve(entry, resolver);
        if (annots is null && entry is not null)
        {
            found.Add(IssueFactory.CreateAnnotationEntryDefect(page.Index, null, (entry as PdfReference)?.Id, "The /Annots array cannot be loaded; no annotations are read."));
            return Result([], found);
        }

        if (annots is not PdfArray array)
        {
            if (annots is not null and not PdfNull)
            {
                found.Add(IssueFactory.CreateAnnotationEntryDefect(page.Index, null, (entry as PdfReference)?.Id, "/Annots is not an array; no annotations are read."));
            }

            return Result([], found);
        }

        // Each entry on its own: a damaged one is skipped and reported
        var context = new PageContext(resolver, page.Document, page.DisplayTransform);
        var annotations = new List<PdfAnnotation>(array.Count);
        for (var index = 0; index < array.Count; index++)
        {
            if (ReadEntry(array[index], index, context, out var problem) is { } annotation)
            {
                annotations.Add(annotation);
            }
            else
            {
                found.Add(IssueFactory.CreateAnnotationEntryDefect(
                    page.Index,
                    index,
                    (array[index] as PdfReference)?.Id,
                    problem,
                    FindSubtype(array[index], resolver)));
            }
        }

        LinkRelationships(annotations);
        return Result(annotations.AsReadOnly(), found);
    }

    /// <summary>
    ///     Finds the <c>/Subtype</c> of an <c>/Annots</c> entry that was skipped, so that its issue can name it.
    /// </summary>
    /// <param name="entry">The entry of the array.</param>
    /// <param name="resolver">The resolver for references.</param>
    /// <returns>The subtype name without the slash, or null when the entry is not a dictionary that has one.</returns>
    private static string? FindSubtype(PdfObject entry, IPdfObjectResolver resolver) =>
        NameTreeReader.TryResolve(entry, resolver) is PdfDictionary dictionary
            ? (NameTreeReader.TryResolve(dictionary.Get(PdfNames.Subtype), resolver) as PdfName)?.Value
            : null;

    /// <summary>
    ///     Packs the annotations and the issues of a page read.
    /// </summary>
    /// <param name="annotations">The annotations.</param>
    /// <param name="issues">The issues, which the result takes over.</param>
    /// <returns>The result.</returns>
    private static PdfReadResult<IReadOnlyList<PdfAnnotation>, PdfIssue> Result(IReadOnlyList<PdfAnnotation> annotations, List<PdfIssue> issues) =>
        new(annotations, issues.AsReadOnly());

    /// <summary>
    ///     Reads the quadrilaterals of <c>/QuadPoints</c>, eight numbers each.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The standard lists the four points counterclockwise from the lower left of the text, while most
    ///         producers write them in "Z" order (upper left, upper right, lower left, lower right). Both are
    ///         recognized: the first two points give the text direction (the bottom or top edge), the other two points
    ///         are paired with them in the same direction, and the edge to the left of the text direction is the top.
    ///         The corners are then assigned so that <see cref="PdfQuadrilateral.BottomLeft"/> to
    ///         <see cref="PdfQuadrilateral.BottomRight"/> runs along the text and <see cref="PdfQuadrilateral.TopLeft"/>
    ///         is above <see cref="PdfQuadrilateral.BottomLeft"/>. When the first two points coincide, the points are
    ///         taken in the standard's order.
    ///     </para>
    ///     <para>
    ///         A group with a value that is not a number is skipped; a trailing group of fewer than eight values is
    ///         ignored.
    ///     </para>
    /// </remarks>
    /// <param name="source">The annotation.</param>
    /// <returns>The quadrilaterals in page space, in the written order; empty when there are none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private protected static IReadOnlyList<PdfQuadrilateral> ReadQuadPoints(AnnotationSource source)
    {
        if (source.Resolve(QuadPointsKey) is not PdfArray array)
        {
            return [];
        }

        var quadrilaterals = new List<PdfQuadrilateral>(array.Count / ValuesPerQuadrilateral);
        var values = new double[ValuesPerQuadrilateral];
        for (var start = 0; start + ValuesPerQuadrilateral <= array.Count; start += ValuesPerQuadrilateral)
        {
            if (TryReadNumbers(array, start, values, source.Resolver))
            {
                quadrilaterals.Add(Orient(values));
            }
        }

        return quadrilaterals.AsReadOnly();
    }

    /// <summary>
    ///     Reads one entry of <c>/Annots</c>.
    /// </summary>
    /// <param name="entry">The entry: an annotation dictionary or a reference to one.</param>
    /// <param name="index">The position of the entry.</param>
    /// <param name="context">The page's reading context.</param>
    /// <param name="problem">The reason the entry was skipped, when it was.</param>
    /// <returns>The annotation, or <see langword="null"/> when the entry is skipped.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static PdfAnnotation? ReadEntry(PdfObject entry, int index, PageContext context, out string problem)
    {
        problem = string.Empty;
        try
        {
            // The entry must be an annotation dictionary with a valid rectangle that has a display image
            if (context.Resolver.Resolve(entry) is not PdfDictionary dictionary)
            {
                problem = "The entry is not an annotation dictionary; it is skipped.";
                return null;
            }

            if (!PdfRectangle.TryRead(dictionary.Get(RectKey), context.Resolver, out var rectangle) ||
                !PdfQuadrilateral.TryCreate(PdfMatrix.Identity, rectangle.Left, rectangle.Bottom, rectangle.Right, rectangle.Top, out var outline) ||
                !PdfDisplayRectangle.TryCreate(context.DisplayTransform, outline, out var displayRectangle))
            {
                problem = "The annotation has no valid /Rect of four finite numbers; it is skipped.";
                return null;
            }

            // The subtype chooses the class that reads the type's own entries
            var source = new AnnotationSource(
                dictionary,
                (entry as PdfReference)?.Id,
                index,
                rectangle,
                displayRectangle,
                context.Resolver,
                context.Document);
            return (source.Resolve(PdfNames.Subtype) as PdfName)?.Value switch
            {
                "Link" => new PdfLinkAnnotation(source),
                "Popup" => new PdfPopupAnnotation(source),
                "Text" => new PdfTextAnnotation(source),
                "FreeText" => new PdfFreeTextAnnotation(source),
                { } subtype when TextMarkupSubtypes.Contains(subtype) => new PdfTextMarkupAnnotation(source),
                _ => new PdfAnnotation(source),
            };
        }
        catch (PdfException exception)
        {
            problem = $"The annotation cannot be loaded ({exception.Message}); it is skipped.";
            return null;
        }
    }

    /// <summary>
    ///     Connects popups, their parents, and replies among the annotations of one page.
    /// </summary>
    /// <param name="annotations">The annotations of the page.</param>
    private static void LinkRelationships(List<PdfAnnotation> annotations)
    {
        // The first annotation with an identifier wins when /Annots names an object twice
        var byId = new Dictionary<PdfObjectId, PdfAnnotation>();
        foreach (var annotation in annotations.Where(annotation => annotation.ObjectId is not null))
        {
            byId.TryAdd(annotation.ObjectId!.Value, annotation);
        }

        PdfAnnotation? Find(PdfObjectId? id) => id is { } key ? byId.GetValueOrDefault(key) : null;
        foreach (var annotation in annotations)
        {
            annotation.Popup = Find(annotation.PopupId) as PdfPopupAnnotation;
            var target = Find(annotation.InReplyToId);
            annotation.InReplyTo = ReferenceEquals(target, annotation) ? null : target;
            if (annotation is PdfPopupAnnotation popup)
            {
                popup.SetParent(Find(popup.ParentId));
            }
        }

        // The replies of each annotation, in /Annots order, indexed once for the whole page
        foreach (var group in annotations.Where(annotation => annotation.InReplyTo is not null).GroupBy(annotation => annotation.InReplyTo!))
        {
            group.Key.Replies = group.ToArray();
        }
    }

    /// <summary>
    ///     Reads the flags, keeping undefined bits; an unsigned 32-bit value is accepted.
    /// </summary>
    /// <param name="value">The resolved <c>/F</c> value.</param>
    /// <returns>The flags; <see cref="PdfAnnotationFlags.None"/> when missing, not an integer, or out of range.</returns>
    private static PdfAnnotationFlags ReadFlags(PdfObject? value) =>
        value is PdfInteger { Value: >= int.MinValue and <= uint.MaxValue } flags
            ? (PdfAnnotationFlags)unchecked((int)flags.Value)
            : PdfAnnotationFlags.None;

    /// <summary>
    ///     Reads eight numbers of an array.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="start">The index of the first number.</param>
    /// <param name="values">Receives the numbers.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns><see langword="true"/> when every value is a number.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static bool TryReadNumbers(PdfArray array, int start, double[] values, IPdfObjectResolver resolver)
    {
        for (var offset = 0; offset < values.Length; offset++)
        {
            if (NameTreeReader.TryResolve(array[start + offset], resolver) is not PdfNumber number)
            {
                return false;
            }

            values[offset] = number.ToDouble();
        }

        return true;
    }

    /// <summary>
    ///     Assigns four written points to the corners of a quadrilateral (see <see cref="ReadQuadPoints"/>).
    /// </summary>
    /// <param name="values">The eight coordinates x1 y1 … x4 y4.</param>
    /// <returns>The quadrilateral.</returns>
    private static PdfQuadrilateral Orient(double[] values)
    {
        var first = (X: values[0], Y: values[1]);
        var second = (X: values[2], Y: values[3]);
        var third = (X: values[4], Y: values[5]);
        var fourth = (X: values[6], Y: values[7]);

        // Without a text direction, take the standard's counterclockwise order as written
        var dx = second.X - first.X;
        var dy = second.Y - first.Y;
        if (Math.Abs(dx) < double.Epsilon && Math.Abs(dy) < double.Epsilon)
        {
            return new PdfQuadrilateral(first, second, third, fourth);
        }

        // Pair the other edge with the first in the same direction: "Z" order writes it forward, the standard backward
        var (start, end) = ((fourth.X - third.X) * dx) + ((fourth.Y - third.Y) * dy) >= 0 ? (third, fourth) : (fourth, third);

        // The edge on the left of the text direction is the top one
        var above = ((start.X - first.X) * -dy) + ((start.Y - first.Y) * dx) >= 0;
        return above
            ? new PdfQuadrilateral(first, second, end, start)
            : new PdfQuadrilateral(start, end, second, first);
    }

    /// <summary>
    ///     The reading context shared by the annotations of one page.
    /// </summary>
    /// <param name="Resolver">The resolver of the page's document.</param>
    /// <param name="Document">The page's document, or <see langword="null"/> when the page has none.</param>
    /// <param name="DisplayTransform">The page's display transformation.</param>
    private sealed record PageContext(IPdfObjectResolver Resolver, PdfDocument? Document, PdfMatrix DisplayTransform);
}

/// <summary>
///     An annotation dictionary with its position, validated rectangles, and reading context, from which the
///     annotation classes read their entries.
/// </summary>
/// <param name="Dictionary">The annotation dictionary.</param>
/// <param name="ObjectId">The identifier of the annotation object, or <see langword="null"/> when it is direct.</param>
/// <param name="Index">The position of the entry in <c>/Annots</c>.</param>
/// <param name="Rectangle">The rectangle in page space.</param>
/// <param name="DisplayRectangle">The rectangle in display space.</param>
/// <param name="Resolver">The resolver for references.</param>
/// <param name="Document">The document that resolves destinations, or <see langword="null"/>.</param>
internal readonly record struct AnnotationSource(
    PdfDictionary Dictionary,
    PdfObjectId? ObjectId,
    int Index,
    PdfRectangle Rectangle,
    PdfDisplayRectangle DisplayRectangle,
    IPdfObjectResolver Resolver,
    PdfDocument? Document)
{
    /// <summary>
    ///     Resolves an entry of the annotation dictionary, treating a value that cannot be loaded as absent.
    /// </summary>
    /// <param name="key">The entry name.</param>
    /// <returns>The resolved value, or <see langword="null"/> when it cannot be loaded.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfObject? Resolve(PdfName key) => NameTreeReader.TryResolve(Dictionary.Get(key), Resolver);

    /// <summary>
    ///     Reads a text string entry of the annotation dictionary.
    /// </summary>
    /// <param name="key">The entry name.</param>
    /// <returns>The decoded text, or <see langword="null"/> when the entry is missing or not a string.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public string? ReadText(PdfName key) => (Resolve(key) as PdfString)?.ToText();
}

using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds documents with annotations, actions, and named destinations from low-level objects, as another producer
///     would write them.
/// </summary>
/// <remarks>
///     PdfKit has no annotation-writing API, so the tests of annotation reading create the dictionaries themselves
///     and add them to pages of a created document. Not thread-safe; each test builds its own document.
/// </remarks>
internal static class AnnotationTestFile
{
    /// <summary>
    ///     Creates a document with the given number of US Letter pages.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <returns>The new document; the caller disposes it.</returns>
    public static PdfDocument CreateDocument(int pageCount = 2)
    {
        var document = PdfDocument.Create();
        for (var index = 0; index < pageCount; index++)
        {
            document.AddPage(PdfPageSize.Letter);
        }

        return document;
    }

    /// <summary>
    ///     Creates an annotation dictionary with a subtype and a rectangle.
    /// </summary>
    /// <param name="subtype">The subtype name, for example <c>Link</c>.</param>
    /// <param name="left">The left edge.</param>
    /// <param name="bottom">The bottom edge.</param>
    /// <param name="right">The right edge.</param>
    /// <param name="top">The top edge.</param>
    /// <returns>The new dictionary.</returns>
    public static PdfDictionary Annotation(string subtype, double left = 100, double bottom = 600, double right = 200, double top = 620) => new()
    {
        [PdfNames.Type] = new PdfName("Annot"),
        [PdfNames.Subtype] = new PdfName(subtype),
        ["Rect"] = Numbers(left, bottom, right, top),
    };

    /// <summary>
    ///     Adds an annotation to a page as an indirect object at the end of its <c>/Annots</c> array.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="annotation">The annotation dictionary.</param>
    /// <returns>The reference to the added annotation.</returns>
    public static PdfReference Add(PdfDocument document, PdfPage page, PdfDictionary annotation)
    {
        var reference = document.AddObject(annotation);
        AddEntry(page, reference);
        return reference;
    }

    /// <summary>
    ///     Adds a raw entry (a direct dictionary or any other value) at the end of a page's <c>/Annots</c> array.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="entry">The entry.</param>
    public static void AddEntry(PdfPage page, PdfObject entry)
    {
        if (page.Dictionary.Get(PdfNames.Annots) is not PdfArray annots)
        {
            annots = [];
            page.Dictionary[PdfNames.Annots] = annots;
        }

        annots.Add(entry);
    }

    /// <summary>
    ///     Gets a reference to a page of a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="index">The page index.</param>
    /// <returns>The reference to the page object.</returns>
    public static PdfReference PageReference(PdfDocument document, int index) =>
        new(document.Pages[index].ObjectId!.Value);

    /// <summary>
    ///     Creates an array of numbers, whole numbers as integers.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>The new array.</returns>
    public static PdfArray Numbers(params double[] values) =>
        [.. values.Select(value => double.IsInteger(value) ? new PdfInteger((long)value) : (PdfObject)new PdfReal(value))];

    /// <summary>
    ///     Creates an action dictionary of the given type.
    /// </summary>
    /// <param name="type">The action type, for example <c>URI</c>.</param>
    /// <returns>The new dictionary.</returns>
    public static PdfDictionary Action(string type) => new()
    {
        [PdfNames.Type] = new PdfName("Action"),
        ["S"] = new PdfName(type),
    };

    /// <summary>
    ///     Creates a link annotation whose action is the given dictionary.
    /// </summary>
    /// <param name="action">The action dictionary.</param>
    /// <returns>The new link annotation dictionary.</returns>
    public static PdfDictionary LinkWithAction(PdfDictionary action)
    {
        var link = Annotation("Link");
        link[PdfNames.A] = action;
        return link;
    }

    /// <summary>
    ///     Creates a link annotation whose destination is the given value.
    /// </summary>
    /// <param name="destination">The destination value: an array, a name, or a string.</param>
    /// <returns>The new link annotation dictionary.</returns>
    public static PdfDictionary LinkWithDestination(PdfObject destination)
    {
        var link = Annotation("Link");
        link[PdfNames.Dest] = destination;
        return link;
    }

    /// <summary>
    ///     Gets the single annotation of the first page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The annotation.</returns>
    public static PdfAnnotation SingleAnnotation(PdfDocument document) =>
        Assert.Single(document.Pages[0].GetAnnotations());
}

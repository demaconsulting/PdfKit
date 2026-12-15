using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     Builds the structure tree of a document created with PdfKitCore through its public object model: elements,
///     marked-content identifiers, and the catalog entries of a tagged document.
/// </summary>
/// <remarks>
///     <para>
///         Adapted from the helper of the PdfKitCore tests (which is internal to that test project). PdfKitCore writes
///         no structure itself, so tests that build tagged pages with the content builder (which writes the marked
///         content with MCIDs) add the structure as indirect objects with <see cref="PdfDocument.AddObject"/>. Each
///         element is added under its parent in call order, so kids are in the order the test adds them;
///         <see cref="Finish"/> writes the catalog's <c>/StructTreeRoot</c> and <c>/MarkInfo</c>.
///     </para>
///     <para>
///         Not thread-safe; one builder per document.
///     </para>
/// </remarks>
internal sealed class TestStructureBuilder
{
    /// <summary>
    ///     The document the structure is added to.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     The root's kids.
    /// </summary>
    private readonly PdfArray _rootKids = [];

    /// <summary>
    ///     The element dictionaries, by their references.
    /// </summary>
    private readonly Dictionary<PdfReference, PdfDictionary> _elements = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="TestStructureBuilder"/> class.
    /// </summary>
    /// <param name="document">The created document.</param>
    public TestStructureBuilder(PdfDocument document)
    {
        _document = document;
        Root = new PdfDictionary { [new PdfName("Type")] = new PdfName("StructTreeRoot"), ["K"] = _rootKids };
        RootReference = document.AddObject(Root);
    }

    /// <summary>
    ///     Gets the structure tree root dictionary, for entries such as <c>/RoleMap</c>.
    /// </summary>
    public PdfDictionary Root { get; }

    /// <summary>
    ///     Gets the reference to the structure tree root.
    /// </summary>
    public PdfReference RootReference { get; }

    /// <summary>
    ///     Adds an element under a parent.
    /// </summary>
    /// <param name="parent">The parent element, or null for a kid of the root.</param>
    /// <param name="type">The structure type.</param>
    /// <param name="page">The element's page, or null to inherit.</param>
    /// <param name="entries">Further entries of the element, or null.</param>
    /// <returns>The reference to the element.</returns>
    public PdfReference Element(PdfReference? parent, string type, PdfPage? page = null, PdfDictionary? entries = null)
    {
        var element = entries ?? [];
        element[new PdfName("Type")] = new PdfName("StructElem");
        element["S"] = new PdfName(type);
        element[new PdfName("P")] = parent ?? RootReference;
        element["K"] = new PdfArray();
        if (page is not null)
        {
            element["Pg"] = new PdfReference(page.ObjectId!.Value);
        }

        var reference = _document.AddObject(element);
        _elements[reference] = element;
        KidsOf(parent).Add(reference);
        return reference;
    }

    /// <summary>
    ///     Adds an MCID kid to an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="mcid">The marked-content identifier.</param>
    /// <returns>This builder.</returns>
    public TestStructureBuilder Mcid(PdfReference element, int mcid)
    {
        KidsOf(element).Add(new PdfInteger(mcid));
        return this;
    }

    /// <summary>
    ///     Adds a marked-content reference dictionary on a given page to an element, for elements with content on
    ///     several pages.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="mcid">The marked-content identifier.</param>
    /// <param name="page">The page holding the marked content.</param>
    /// <returns>This builder.</returns>
    public TestStructureBuilder Mcr(PdfReference element, int mcid, PdfPage page)
    {
        KidsOf(element).Add(new PdfDictionary
        {
            [new PdfName("Type")] = new PdfName("MCR"),
            ["MCID"] = new PdfInteger(mcid),
            ["Pg"] = new PdfReference(page.ObjectId!.Value),
        });
        return this;
    }

    /// <summary>
    ///     Writes the catalog's <c>/StructTreeRoot</c> and <c>/MarkInfo</c>.
    /// </summary>
    /// <param name="suspects">Whether the mark information says the tags are suspect.</param>
    public void Finish(bool suspects = false)
    {
        _document.Catalog["StructTreeRoot"] = RootReference;
        _document.Catalog["MarkInfo"] = new PdfDictionary
        {
            ["Marked"] = PdfBoolean.FromValue(true),
            ["Suspects"] = PdfBoolean.FromValue(suspects),
        };
    }

    /// <summary>
    ///     Gets the kids array of an element or of the root.
    /// </summary>
    /// <param name="element">The element, or null for the root.</param>
    /// <returns>The kids array.</returns>
    private PdfArray KidsOf(PdfReference? element) => element is null ? _rootKids : (PdfArray)_elements[element]["K"];
}

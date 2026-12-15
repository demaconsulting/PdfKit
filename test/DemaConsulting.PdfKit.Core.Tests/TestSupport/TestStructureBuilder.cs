using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds the structure tree of a document created with PdfKit through its public object model: elements,
///     content references, the parent tree, and the catalog entries of a tagged document.
/// </summary>
/// <remarks>
///     <para>
///         PdfKit writes no structure itself, so tests that build tagged documents with the content builder (which
///         writes the marked content with MCIDs) add the structure as indirect objects with
///         <see cref="PdfDocument.AddObject"/>. Each element is added under its parent in call order, so kids are in
///         the order the test adds them; <see cref="Finish"/> writes the root, the parent tree, and the mark
///         information.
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
    ///     The parent tree's pairs, by key.
    /// </summary>
    private readonly SortedDictionary<int, PdfObject> _parentTree = [];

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
        Root = new PdfDictionary { [PdfNames.Type] = new PdfName("StructTreeRoot"), ["K"] = _rootKids };
        RootReference = document.AddObject(Root);
    }

    /// <summary>
    ///     Gets the structure tree root dictionary, for entries such as <c>/RoleMap</c> and <c>/ClassMap</c>.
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
        element[PdfNames.Type] = new PdfName("StructElem");
        element["S"] = new PdfName(type);
        element[PdfNames.P] = parent ?? RootReference;
        element["K"] = new PdfArray();
        if (page is not null)
        {
            element["Pg"] = PageReference(page);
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
    ///     Adds a marked-content reference dictionary to an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="mcid">The marked-content identifier.</param>
    /// <param name="page">The page, or null to inherit.</param>
    /// <param name="stream">The form stream holding the sequence, or null for page content.</param>
    /// <returns>This builder.</returns>
    public TestStructureBuilder Mcr(PdfReference element, int mcid, PdfPage? page = null, PdfReference? stream = null)
    {
        var mcr = new PdfDictionary { [PdfNames.Type] = new PdfName("MCR"), ["MCID"] = new PdfInteger(mcid) };
        if (page is not null)
        {
            mcr["Pg"] = PageReference(page);
        }

        if (stream is not null)
        {
            mcr["Stm"] = stream;
        }

        KidsOf(element).Add(mcr);
        return this;
    }

    /// <summary>
    ///     Adds an object reference dictionary to an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="target">The referenced object.</param>
    /// <param name="page">The page, or null to inherit.</param>
    /// <returns>This builder.</returns>
    public TestStructureBuilder Objr(PdfReference element, PdfReference target, PdfPage? page = null)
    {
        var objr = new PdfDictionary { [PdfNames.Type] = new PdfName("OBJR"), ["Obj"] = target };
        if (page is not null)
        {
            objr["Pg"] = PageReference(page);
        }

        KidsOf(element).Add(objr);
        return this;
    }

    /// <summary>
    ///     Sets a parent tree entry.
    /// </summary>
    /// <param name="key">The key (a page's or form's <c>/StructParents</c>, or an annotation's <c>/StructParent</c>).</param>
    /// <param name="value">An array of element references by MCID, or one element reference.</param>
    /// <returns>This builder.</returns>
    public TestStructureBuilder ParentTree(int key, PdfObject value)
    {
        _parentTree[key] = value;
        return this;
    }

    /// <summary>
    ///     Writes the root's parent tree and the catalog's <c>/StructTreeRoot</c> and <c>/MarkInfo</c>.
    /// </summary>
    /// <param name="marked">Whether the mark information says the document is tagged.</param>
    /// <param name="suspects">Whether the mark information says the tags are suspect.</param>
    public void Finish(bool marked = true, bool suspects = false)
    {
        if (_parentTree.Count > 0)
        {
            Root["ParentTree"] = _document.AddObject(new PdfDictionary
            {
                ["Nums"] = new PdfArray(_parentTree.SelectMany(pair => new[] { new PdfInteger(pair.Key), pair.Value })),
            });
            Root["ParentTreeNextKey"] = new PdfInteger(_parentTree.Keys.Max() + 1);
        }

        _document.Catalog["StructTreeRoot"] = RootReference;
        _document.Catalog["MarkInfo"] = new PdfDictionary
        {
            ["Marked"] = PdfBoolean.FromValue(marked),
            ["Suspects"] = PdfBoolean.FromValue(suspects),
        };
    }

    /// <summary>
    ///     Gets a reference to a page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The reference.</returns>
    public static PdfReference PageReference(PdfPage page) => new(page.ObjectId!.Value);

    /// <summary>
    ///     Gets the kids array of an element or of the root.
    /// </summary>
    /// <param name="element">The element, or null for the root.</param>
    /// <returns>The kids array.</returns>
    private PdfArray KidsOf(PdfReference? element) => element is null ? _rootKids : (PdfArray)_elements[element]["K"];
}

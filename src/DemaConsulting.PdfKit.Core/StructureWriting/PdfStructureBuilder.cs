using System.Text;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.StructureWriting;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Writes the logical structure of a tagged PDF (ISO 32000-2 §14.7 and §14.8) for a document: the structure tree
///     of elements, the marked-content bookkeeping that ties them to page content, and the entries that mark the
///     document as tagged. Obtained from <see cref="PdfDocument.StructureBuilder"/>.
/// </summary>
/// <remarks>
///     <para>
///         <strong>What it does and does not do.</strong> PdfKit lays nothing out and infers no structure: the caller,
///         for example a markdown compiler with its own layout engine, decides which element each piece of content
///         belongs to, where a table continues on the next page, and which repeated rows are artifacts. The builder
///         records that, and guarantees valid Tagged PDF bookkeeping: unique marked-content identifiers per page and
///         form, a complete parent tree, a role map for types of your own, an ID tree, and the catalog entries of a
///         tagged document.
///     </para>
///     <para>
///         <strong>Writing.</strong> Begin elements with <see cref="BeginElement(PdfStandardStructureType, PdfStructureElementBuilder?)"/>,
///         giving the parent explicitly (or none for a child of the structure tree root), so an element can stay open
///         across pages. Tag drawing with <see cref="PdfContentBuilder.Tag"/> and mark running headers, footers, and
///         other decoration with <see cref="PdfContentBuilder.Artifact"/>. Everything is added to the document as it
///         is created; the parent tree, ID tree, and catalog entries are completed when the document is saved, and
///         completed again, reusing the same objects, when it is saved again.
///     </para>
///     <para>
///         <strong>Tables and lists.</strong> A table is a <c>Table</c> element that holds <c>TR</c> rows (directly, or inside
///         <c>THead</c>, <c>TBody</c>, and <c>TFoot</c> sections), each row <c>TH</c> and <c>TD</c> cells, plus an optional
///         <c>Caption</c>; a list is an <c>L</c> element that holds <c>LI</c> items, each with an optional <c>Lbl</c> label and an
///         <c>LBody</c> body (<see cref="PdfStructureElementBuilder.ListNumbering"/> says how the labels count). Tag the text
///         with the cell, label, or body element (<see cref="PdfContentBuilder.Tag"/> on that element, or on a descendant),
///         and begin every element under its parent as above. The Layout package reads exactly this shape back as tables and
///         lists (<c>PdfLayoutPage.Regions</c> with the default options); an element between a table and its rows (a
///         <c>Div</c>, say), or text tagged on the row or item instead of on its cells, label, or body, is not read as a
///         cell, label, or body. Its <c>PdfLayoutRegion</c> page has an end-to-end example and what to check when the
///         regions are empty.
///     </para>
///     <para>
///         <strong>Incremental updates.</strong> The builder also works for a document opened from a file. When the
///         document already has a structure tree, the builder <em>appends</em> to it: new top-level elements become
///         further kids of the structure tree root, the existing parent tree entries are kept and new keys start after
///         them (<c>/ParentTreeNextKey</c> is honored), and role map and class map entries are added to the existing
///         maps. It refuses what it cannot merge safely, with <see cref="InvalidOperationException"/>: a structure tree
///         root that is not a dictionary, or a structure tree root or parent tree that cannot be read completely, a page that already has structure (<c>/StructParents</c>)
///         getting more tagged content, an element of a type that the existing role map maps differently, and
///         identifiers when an ID tree exists. An incremental save then writes the new objects and the changed root,
///         catalog, and pages, and keeps existing signatures valid.
///     </para>
///     <para>
///         <strong>Form XObjects.</strong> Content of a form XObject is tagged in the form's own content builder; its
///         marked-content references name the form (<c>/Stm</c>) and the page it is painted on (<c>/Pg</c>), and the
///         form gets a <c>/StructParents</c> key. A tagged form can be painted on one page, once, directly on the page.
///     </para>
///     <para>
///         PDF 2.0 namespaces are not written. The version of the document is raised to 1.4 when a save writes structure
///         and the version is lower, because tagged PDF needs PDF 1.4; a later version is kept. Not
///         thread-safe, like its document.
///     </para>
/// </remarks>
/// <example>
///     Write a tagged, PDF/UA-identified document: a heading, a paragraph with a link tied to its annotation, a table that
///     continues on a second page under a repeated header row that is marked as an artifact, and footer artifacts, then check
///     it with PdfUaChecker:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Create();
///     var structure = document.StructureBuilder;
///     document.Language = "en-US";
///     structure.EnablePdfUa("Inventory report");   // title in the information and the XMP metadata, PDF/UA-1 identification
///
///     // PDF/UA needs embedded fonts (the standard fonts are not embedded)
///     var font = PdfEmbeddedFont.Load("OpenSans-Regular.ttf");
///     var page1 = document.AddPage(PdfPageSize.A4);
///     var page2 = document.AddPage(PdfPageSize.A4);
///     var content1 = page1.BeginContent();
///     var content2 = page2.BeginContent();
///
///     // Begin elements with an explicit parent (none: a child of the structure tree root), so they can stay open across pages
///     var root = structure.BeginElement(PdfStandardStructureType.Document);
///
///     var heading = structure.BeginElement(PdfStandardStructureType.H1, root);
///     using (content1.Tag(heading))
///     {
///         content1.BeginText().SetFont(font, 20).MoveText(72, 780).ShowText("Inventory").EndText();
///     }
///
///     heading.End();
///
///     // A paragraph whose last words are a link: the P element tags the first words, the Link element tags the link text
///     // and holds the link annotation, which makes the annotation reachable through the structure
///     var paragraph = structure.BeginElement(PdfStandardStructureType.P, root);
///     const string lead = "Prices are listed at ";
///     using (content1.Tag(paragraph))
///     {
///         content1.BeginText().SetFont(font, 11).MoveText(72, 750).ShowText(lead).EndText();
///     }
///
///     var link = structure.BeginElement(PdfStandardStructureType.Link, paragraph);
///     var linkX = 72 + font.MeasureWidth(lead, 11);
///     var linkText = "example.com/prices";
///     using (content1.Tag(link))
///     {
///         content1.BeginText().SetFont(font, 11).MoveText(linkX, 750).ShowText(linkText).EndText();
///     }
///
///     var area = new PdfRectangle(linkX, 746, linkX + font.MeasureWidth(linkText, 11), 760);
///     link.AddAnnotation(page1, page1.AddLinkAnnotation(area, new Uri("https://example.com/prices"), contents: "Price list"));
///     link.End();
///     paragraph.End();
///
///     // One Table element for the whole table, even though it continues on the next page: tag each cell on the page it is
///     // drawn on (the builder records the page of every piece of content)
///     string[][] rows = [["Item", "Quantity"], ["Bolts", "120"], ["Nuts", "80"], ["Washers", "300"], ["Screws", "45"]];
///     double[] columns = [72, 300];
///     var table = structure.BeginElement(PdfStandardStructureType.Table, root);
///
///     void DrawRow(PdfContentBuilder content, string[] cells, double y, bool isHeader)
///     {
///         var row = structure.BeginElement(PdfStandardStructureType.TR, table);
///         for (var column = 0; column &lt; cells.Length; column++)
///         {
///             var cell = structure.BeginElement(isHeader ? PdfStandardStructureType.TH : PdfStandardStructureType.TD, row);
///             if (isHeader)
///             {
///                 cell.TableScope = PdfStructureTableScope.Column;
///             }
///
///             using (content.Tag(cell))
///             {
///                 content.BeginText().SetFont(font, 11).MoveText(columns[column], y).ShowText(cells[column]).EndText();
///             }
///
///             cell.End();
///         }
///
///         row.End();
///     }
///
///     DrawRow(content1, rows[0], 700, isHeader: true);
///     DrawRow(content1, rows[1], 680, isHeader: false);
///     DrawRow(content1, rows[2], 660, isHeader: false);
///
///     // The header row repeated at the top of page 2 is drawn as an artifact: readers see it, but it is not part of the
///     // structure, so assistive technology does not read the header twice. The table continues with the next data rows
///     using (content2.Artifact())
///     {
///         content2.BeginText().SetFont(font, 11)
///             .MoveText(columns[0], 780).ShowText(rows[0][0])
///             .MoveText(columns[1] - columns[0], 0).ShowText(rows[0][1])
///             .EndText();
///     }
///
///     DrawRow(content2, rows[3], 760, isHeader: false);
///     DrawRow(content2, rows[4], 740, isHeader: false);
///     table.End();
///
///     // Page numbers are pagination artifacts (footers)
///     foreach (var (content, number) in new[] { (content1, 1), (content2, 2) })
///     {
///         using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Footer))
///         {
///             content.BeginText().SetFont(font, 9).MoveText(280, 40).ShowText($"Page {number}").EndText();
///         }
///     }
///
///     root.End();
///     content1.Finish();
///     content2.Finish();
///     document.Save("inventory.pdf");
///
///     // Check the saved file the way a consumer reads it. An empty result does not prove conformance (use a validator
///     // such as veraPDF for that); it means none of the common problems was found
///     using var saved = PdfDocument.Open("inventory.pdf");
///     foreach (var issue in PdfUaChecker.Check(saved))
///     {
///         Console.WriteLine($"{issue.Kind} ({(issue.PageIndex is { } index ? $"page {index + 1}" : "document")}): {issue.Message}");
///     }
///     </code>
/// </example>
public sealed partial class PdfStructureBuilder
{
    /// <summary>
    ///     The structure tree root entry of the catalog.
    /// </summary>
    private static readonly PdfName StructTreeRootKey = new("StructTreeRoot");

    /// <summary>
    ///     The kids entry of the root and of elements.
    /// </summary>
    private static readonly PdfName KidsKey = new("K");

    /// <summary>
    ///     The mark information entry of the catalog.
    /// </summary>
    private static readonly PdfName MarkInfoKey = new("MarkInfo");

    /// <summary>
    ///     The role map entry of the root.
    /// </summary>
    private static readonly PdfName RoleMapKey = new("RoleMap");

    /// <summary>
    ///     The class map entry of the root.
    /// </summary>
    private static readonly PdfName ClassMapKey = new("ClassMap");

    /// <summary>
    ///     The parent tree entry of the root.
    /// </summary>
    private static readonly PdfName ParentTreeKey = new("ParentTree");

    /// <summary>
    ///     The next key entry of the root.
    /// </summary>
    private static readonly PdfName ParentTreeNextKeyKey = new("ParentTreeNextKey");

    /// <summary>
    ///     The ID tree entry of the root.
    /// </summary>
    private static readonly PdfName IdTreeKey = new("IDTree");

    /// <summary>
    ///     The page entry of elements and references.
    /// </summary>
    private static readonly PdfName PageKey = new("Pg");

    /// <summary>
    ///     The tab order entry of pages.
    /// </summary>
    private static readonly PdfName TabsKey = new("Tabs");

    /// <summary>
    ///     The viewer preferences entry of the catalog.
    /// </summary>
    private static readonly PdfName ViewerPreferencesKey = new("ViewerPreferences");

    /// <summary>
    ///     The title display entry of the viewer preferences.
    /// </summary>
    private static readonly PdfName DisplayDocTitleKey = new("DisplayDocTitle");

    /// <summary>
    ///     The lowest PDF version that supports tagged PDF.
    /// </summary>
    private static readonly Version TaggedPdfVersion = new(1, 4);

    /// <summary>
    ///     The structure type names, by standard type.
    /// </summary>
    private static readonly PdfName[] TypeNames = [.. Enum.GetNames<PdfStandardStructureType>().Select(name => new PdfName(name))];

    /// <summary>
    ///     The document.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     Adds an object to the document.
    /// </summary>
    private readonly Func<PdfObject, PdfReference> _add;

    /// <summary>
    ///     Replaces an object of the document.
    /// </summary>
    private readonly Action<PdfObjectId, PdfObject> _set;

    /// <summary>
    ///     The identifiers in use, by identifier.
    /// </summary>
    private readonly Dictionary<string, PdfStructureElementBuilder> _ids = new(StringComparer.Ordinal);

    /// <summary>
    ///     The classes defined through this builder, by name.
    /// </summary>
    private readonly HashSet<PdfName> _classes = [];

    /// <summary>
    ///     The pages that have structure, by dictionary identity, for their tab order.
    /// </summary>
    private readonly Dictionary<PdfDictionary, PdfPage> _pages = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The pages whose <c>/Tabs</c> this builder set to <c>S</c>, by dictionary identity, with the value it replaced
    ///     (null when there was none).
    /// </summary>
    private readonly Dictionary<PdfDictionary, PdfObject?> _tabsEarlier = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     Whether this builder wrote the <c>/DisplayDocTitle</c> entry (it was not already true).
    /// </summary>
    private bool _titleOwned;

    /// <summary>
    ///     The value of <c>/DisplayDocTitle</c> that this builder replaced, or null when there was none.
    /// </summary>
    private PdfObject? _titleEarlier;

    /// <summary>
    ///     The viewer preferences dictionary this builder created, or null when it did not create one.
    /// </summary>
    private PdfDictionary? _createdPreferences;

    /// <summary>
    ///     Whether this builder wrote the ID tree currently in the root.
    /// </summary>
    private bool _idTreeWritten;

    /// <summary>
    ///     The untagged content found while drawing, under <see cref="PdfUntaggedContentHandling.Report"/>.
    /// </summary>
    private readonly List<PdfUaIssue> _untagged = [];

    /// <summary>
    ///     The structure tree root dictionary, or null before the first element is begun.
    /// </summary>
    private PdfDictionary? _root;

    /// <summary>
    ///     The reference to the structure tree root.
    /// </summary>
    private PdfReference? _rootReference;

    /// <summary>
    ///     The kids array of the root.
    /// </summary>
    private PdfArray? _rootKids;

    /// <summary>
    ///     The bookkeeping of keys and MCIDs, created with the root.
    /// </summary>
    private StructureBookkeeper? _bookkeeper;

    /// <summary>
    ///     Whether the root already had an ID tree that this builder did not write.
    /// </summary>
    private bool _foreignIdTree;

    /// <summary>
    ///     The objects of the ID tree written so far, reused by later writes.
    /// </summary>
    private readonly List<PdfObjectId> _idTreePool = [];

    /// <summary>
    ///     The number of elements that are open.
    /// </summary>
    private int _openElements;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStructureBuilder"/> class.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="add">Adds an indirect object to the document.</param>
    /// <param name="set">Replaces an indirect object of the document.</param>
    internal PdfStructureBuilder(PdfDocument document, Func<PdfObject, PdfReference> add, Action<PdfObjectId, PdfObject> set)
    {
        _document = document;
        _add = add;
        _set = set;
    }

    /// <summary>
    ///     Gets or sets what happens when content is drawn on a page outside any tag or artifact; the default is
    ///     <see cref="PdfUntaggedContentHandling.Allow"/>.
    /// </summary>
    /// <remarks>
    ///     Checked by the content builders of pages (see <see cref="PdfUntaggedContentHandling"/>); drawing is any
    ///     painting of a path, showing of text, or drawing of an image or form. Untagged content makes a document
    ///     unusable for assistive technology, which is why PDF/UA forbids it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not defined.</exception>
    public PdfUntaggedContentHandling UntaggedContent
    {
        get;
        set => field = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The handling value is not defined.");
    }

    /// <summary>
    ///     Gets the untagged content recorded under <see cref="PdfUntaggedContentHandling.Report"/>, one issue per
    ///     content builder, in the order found.
    /// </summary>
    public IReadOnlyList<PdfUaIssue> UntaggedContentIssues => _untagged;

    /// <summary>
    ///     Gets or sets a value indicating whether saving asks readers to show the document title instead of the file
    ///     name (<c>/ViewerPreferences</c> <c>/DisplayDocTitle true</c>); the default is <see langword="true"/>.
    /// </summary>
    /// <remarks>
    ///     The builder writes the value that <see cref="PdfViewerPreferences.DisplayDocTitle"/> of
    ///     <see cref="PdfDocument.ViewerPreferences"/> reads, when it completes, which happens before every save, so a
    ///     caller sees it through that member after the first save (or after the file is opened). When this
    ///     property is true, completing the builder sets the entry to <see langword="true"/>, which replaces an explicit
    ///     <see langword="false"/> the caller set there; set this property to false to keep a value the caller owns.
    ///     Turning it off after the builder wrote the entry restores the value the entry had before, or removes the
    ///     dictionary the builder created.
    /// </remarks>
    public bool DisplayDocumentTitle { get; set; } = true;

    /// <summary>
    ///     Gets or sets a value indicating whether saving sets the tab order of the pages that have tagged content or
    ///     annotations to follow the structure (<c>/Tabs /S</c>); the default is <see langword="true"/>.
    /// </summary>
    public bool TabOrderFollowsStructure { get; set; } = true;

    /// <summary>
    ///     Gets a value indicating whether an element has been begun, so that the document has a structure tree root
    ///     written by this builder.
    /// </summary>
    public bool IsStarted => _root is not null;

    /// <summary>
    ///     Gets the number of elements that are still open; saving requires none.
    /// </summary>
    public int OpenElementCount => _openElements;

    /// <summary>
    ///     Begins an element of a standard structure type.
    /// </summary>
    /// <remarks>
    ///     The structure tree root is created, or opened for appending when the document has one, by the first call.
    ///     The element becomes the next kid of <paramref name="parent"/>, or of the root without one.
    /// </remarks>
    /// <param name="type">The standard type.</param>
    /// <param name="parent">The open parent element, or <see langword="null"/> for a child of the root.</param>
    /// <returns>The new, open element.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="type"/> is not defined.</exception>
    /// <exception cref="ArgumentException">Thrown when the parent belongs to another document's builder.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the parent has ended, or the document's existing structure cannot be appended to (see the class
    ///     remarks).
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElementBuilder BeginElement(PdfStandardStructureType type, PdfStructureElementBuilder? parent = null)
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "The structure type is not defined.");
        }

        return Begin(TypeNames[(int)type], type, parent);
    }

    /// <summary>
    ///     Begins an element of a type of your own and maps it to a standard type in the role map.
    /// </summary>
    /// <remarks>
    ///     The role map (<c>/RoleMap</c>) tells readers which standard type to treat the element as, so a consumer
    ///     that knows only the standard types still understands the document. The tag written for its content is the
    ///     type of your own.
    /// </remarks>
    /// <param name="customType">The type name; must not be empty or a standard type name.</param>
    /// <param name="mapsTo">The standard type the name is mapped to.</param>
    /// <param name="parent">The open parent element, or <see langword="null"/> for a child of the root.</param>
    /// <returns>The new, open element.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the name is null, empty, or a standard type name, or the parent belongs to another document's
    ///     builder.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="mapsTo"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the parent has ended, the role map already maps the name to another standard type, or the
    ///     document's existing structure cannot be appended to.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureElementBuilder BeginElement(string customType, PdfStandardStructureType mapsTo, PdfStructureElementBuilder? parent = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(customType);
        if (!Enum.IsDefined(mapsTo))
        {
            throw new ArgumentOutOfRangeException(nameof(mapsTo), mapsTo, "The structure type is not defined.");
        }

        if (Enum.TryParse<PdfStandardStructureType>(customType, ignoreCase: false, out var standard) && Enum.IsDefined(standard))
        {
            throw new ArgumentException($"{customType} is a standard structure type; use the overload for standard types.", nameof(customType));
        }

        CheckParent(parent);
        EnsureRoot();

        // Map the name, refusing a conflicting earlier mapping, before anything is added
        var name = new PdfName(customType);
        var target = TypeNames[(int)mapsTo];
        var roleMap = EnsureMap(RoleMapKey);
        if (_document.Resolve(roleMap.Get(name)) is PdfName existing && existing != target)
        {
            throw new InvalidOperationException($"The role map already maps {name} to {existing}, not {target}.");
        }

        roleMap[name] = target;
        return Begin(name, mapsTo, parent);
    }

    /// <summary>
    ///     Defines a class of attributes (an entry of the class map, <c>/ClassMap</c>) that elements can share with
    ///     <see cref="PdfStructureElementBuilder.AddClass"/>.
    /// </summary>
    /// <param name="className">The class name; must not be empty and not already defined.</param>
    /// <param name="owner">The attribute owner, for example <c>Table</c>.</param>
    /// <param name="attributes">
    ///     The attributes by name; must not be null. An attribute named <c>O</c> is ignored: the owner is the
    ///     <paramref name="owner"/> argument.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the name is empty or the class is already defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the document's existing structure cannot be appended to.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void DefineClass(string className, PdfName owner, IEnumerable<KeyValuePair<PdfName, PdfObject>> attributes)
    {
        ArgumentException.ThrowIfNullOrEmpty(className);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(attributes);
        EnsureRoot();
        var name = new PdfName(className);
        var classMap = EnsureMap(ClassMapKey);
        if (classMap.ContainsKey(name))
        {
            throw new ArgumentException($"The class {name} is already defined.", nameof(className));
        }

        // The owner parameter decides /O: an attribute named O would overwrite it, so it is left out
        var definition = new PdfDictionary { ["O"] = owner };
        foreach (var (key, value) in attributes)
        {
            if (key.Value != "O")
            {
                definition[key] = value;
            }
        }

        classMap[name] = definition;
        _classes.Add(name);
    }

    /// <summary>
    ///     Marks the document as conforming to PDF/UA-1 in its metadata and sets its title: the title in the document
    ///     information and in the XMP metadata (<c>dc:title</c>), the PDF/UA identification (<c>pdfuaid:part</c> 1) in the
    ///     XMP metadata, and <see cref="DisplayDocumentTitle"/>.
    /// </summary>
    /// <remarks>
    ///     This writes the identification only; it does not make the document conform. Use <see cref="PdfUaChecker"/>
    ///     to look for common problems, and a PDF/UA validator for conformance. Existing XMP metadata is kept and
    ///     extended.
    /// </remarks>
    /// <param name="title">The document title; must not be empty.</param>
    /// <exception cref="ArgumentException">Thrown when the title is null or empty.</exception>
    /// <exception cref="PdfFormatException">Thrown when existing XMP metadata cannot be read.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void EnablePdfUa(string title)
    {
        ArgumentException.ThrowIfNullOrEmpty(title);
        PdfUaMetadata.Write(_document, title);
        DisplayDocumentTitle = true;
    }

    /// <summary>
    ///     Completes the structure for a save: raises the document version to 1.4 when it is lower (tagged PDF needs it),
    ///     checks that no element is open, finishes the tagged forms, and writes the
    ///     parent tree, ID tree, root entries, page entries, and catalog entries. Does nothing when no element was begun.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an element is still open, or a tagged form is not finished or was not painted on a page.
    /// </exception>
    internal void Complete()
    {
        if (_root is null || _bookkeeper is null || _rootReference is null)
        {
            return;
        }

        if (_openElements > 0)
        {
            throw new InvalidOperationException($"The document cannot be saved with {_openElements} structure element(s) still open; end them first.");
        }

        // Tagged PDF needs PDF 1.4 (ISO 32000-2 §14.8): a lower version is raised, so the saved file never predates it
        if (_document.Version < TaggedPdfVersion)
        {
            _document.Version = TaggedPdfVersion;
        }

        // Tagged forms: their marked-content references name the form and the page, and the form needs its key
        CompleteTaggedForms();

        // The root's entries
        var root = _root;
        root[ParentTreeKey] = _bookkeeper.WriteParentTree(_add, _set);
        root[ParentTreeNextKeyKey] = new PdfInteger(_bookkeeper.NextKey);
        WriteIdTree(root);

        // The tab order of the pages that have structure; a page this builder changed gets its earlier value back when
        // the option is turned off before a later save
        if (TabOrderFollowsStructure)
        {
            SetStructureTabOrder();
        }
        else
        {
            RestoreTabOrder();
        }

        // The catalog: the title preference and the language are the caller's; the structure entries are ours
        WriteDisplayDocTitle();
    }

    /// <summary>
    ///     Finishes the tagged forms: points each marked-content reference at its form and page, and gives the form its
    ///     structure parent key, so the parent tree can resolve content painted through the form.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a tagged form is not finished, was not painted on a page, or was painted on a page that is not an
    ///     indirect object.
    /// </exception>
    private void CompleteTaggedForms()
    {
        foreach (var owner in _bookkeeper!.Owners.Where(entry => entry.Owner is PdfFormXObject))
        {
            var form = (PdfFormXObject)owner.Owner;
            var reference = form.Reference
                ?? throw new InvalidOperationException("A form XObject with tagged content must be finished before the document is saved.");
            var page = owner.PaintedOn
                ?? throw new InvalidOperationException("A form XObject with tagged content must be painted on a page before the document is saved.");
            var pageId = page.ObjectId ?? throw new InvalidOperationException("The page the tagged form is painted on is not an indirect object.");
            foreach (var mcr in owner.PendingReferences)
            {
                mcr["Stm"] = reference;
                mcr[PageKey] = new PdfReference(pageId);
            }

            if (_document.GetObject(reference.Id) is PdfStream stream)
            {
                stream.Dictionary[PdfNames.StructParents] = new PdfInteger(owner.Key);
            }
        }
    }

    /// <summary>
    ///     Sets the tab order of every page that has structure to follow the structure, remembering the earlier value of
    ///     a page this builder changes so that it can be restored.
    /// </summary>
    private void SetStructureTabOrder()
    {
        foreach (var dictionary in _pages.Values.Select(page => page.Dictionary))
        {
            var earlier = dictionary.Get(TabsKey);
            if (!_tabsEarlier.ContainsKey(dictionary) && earlier is not PdfName { Value: "S" })
            {
                _tabsEarlier[dictionary] = earlier;
            }

            dictionary[TabsKey] = new PdfName("S");
        }
    }

    /// <summary>
    ///     Gives the pages this builder changed their earlier tab order back, after the option was turned off.
    /// </summary>
    private void RestoreTabOrder()
    {
        foreach (var (page, earlier) in _tabsEarlier)
        {
            if (page.Get(TabsKey) is PdfName { Value: "S" })
            {
                RestoreEntry(page, TabsKey, earlier);
            }
        }

        _tabsEarlier.Clear();
    }

    /// <summary>
    ///     Writes <c>/DisplayDocTitle</c> when <see cref="DisplayDocumentTitle"/> is set; otherwise removes the entry
    ///     this builder wrote earlier, keeping the other viewer preferences.
    /// </summary>
    private void WriteDisplayDocTitle()
    {
        var catalog = _document.Catalog;
        var preferences = _document.Resolve(catalog.Get(ViewerPreferencesKey)) as PdfDictionary;
        if (DisplayDocumentTitle)
        {
            if (preferences is null)
            {
                preferences = [];
                catalog[ViewerPreferencesKey] = preferences;
                _createdPreferences = preferences;
            }

            if (!_titleOwned && preferences.Get(DisplayDocTitleKey) is not PdfBoolean { Value: true })
            {
                _titleOwned = true;
                _titleEarlier = preferences.Get(DisplayDocTitleKey);
            }

            preferences[DisplayDocTitleKey] = PdfBoolean.True;
            return;
        }

        if (preferences is null || !_titleOwned)
        {
            return;
        }

        _titleOwned = false;
        if (preferences.Get(DisplayDocTitleKey) is PdfBoolean { Value: true })
        {
            RestoreEntry(preferences, DisplayDocTitleKey, _titleEarlier);
        }

        _titleEarlier = null;

        // A preferences dictionary this builder created and nothing else uses goes away with its entry
        if (ReferenceEquals(preferences, _createdPreferences) && preferences.Count == 0)
        {
            catalog.Remove(ViewerPreferencesKey);
            _createdPreferences = null;
        }
    }

    /// <summary>
    ///     Gives an entry its earlier value back, or removes it when it had none.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The entry.</param>
    /// <param name="earlier">The earlier value, or null.</param>
    private static void RestoreEntry(PdfDictionary dictionary, PdfName key, PdfObject? earlier)
    {
        if (earlier is null)
        {
            dictionary.Remove(key);
        }
        else
        {
            dictionary[key] = earlier;
        }
    }

    /// <summary>
    ///     Allocates the next marked-content identifier of a page or form for an element and records the kid.
    /// </summary>
    /// <param name="element">The element the content belongs to.</param>
    /// <param name="owner">The page or form that the content builder is for.</param>
    /// <returns>The marked-content identifier.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the element has ended, belongs to another document, the owner is not a page or form of this
    ///     document, or the page already has structure that this builder did not write.
    /// </exception>
    internal int AllocateMarkedContent(PdfStructureElementBuilder element, object owner)
    {
        if (!ReferenceEquals(element.Builder, this))
        {
            throw new ArgumentException("The element belongs to another document.", nameof(element));
        }

        var bookkeeper = _bookkeeper ?? throw new InvalidOperationException("The structure builder has not begun an element.");
        if (!element.IsOpen)
        {
            throw new InvalidOperationException($"The {element.Type} element has ended and cannot get more tagged content.");
        }

        switch (owner)
        {
            case PdfPage page:
                return AllocateOnPage(element, page, bookkeeper);

            case PdfFormXObject form:
                var entry = bookkeeper.GetOrAdd(form, form);
                var mcid = entry.Elements.Count;
                entry.Elements.Add(element.Reference);
                var reference = new PdfDictionary { [PdfNames.Type] = new PdfName("MCR"), ["MCID"] = new PdfInteger(mcid) };
                entry.PendingReferences.Add(reference);
                element.AddKid(reference);
                return mcid;

            default:
                throw new InvalidOperationException("Content can be tagged only on a page or a form XObject.");
        }
    }

    /// <summary>
    ///     Records that a tagged form is painted, and on which content.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <param name="paintedIn">The page or form whose content paints it.</param>
    /// <returns><see langword="true"/> when the form carries tagged content.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the form has tagged content and is painted inside another form, or more than once.
    /// </exception>
    internal bool NoteFormPainted(PdfFormXObject form, object paintedIn)
    {
        var entry = _bookkeeper?.Find(form);
        if (entry is null)
        {
            return false;
        }

        if (paintedIn is not PdfPage page)
        {
            throw new InvalidOperationException("A form XObject with tagged content can be painted only directly on a page.");
        }

        if (entry.PaintedOn is not null)
        {
            throw new InvalidOperationException("A form XObject with tagged content can be painted only once.");
        }

        entry.PaintedOn = page;
        _pages[page.Dictionary] = page;
        return true;
    }

    /// <summary>
    ///     Applies <see cref="UntaggedContent"/> to drawing outside any tag or artifact.
    /// </summary>
    /// <param name="owner">The page or form whose content builder draws.</param>
    /// <exception cref="InvalidOperationException">Thrown under <see cref="PdfUntaggedContentHandling.Throw"/>.</exception>
    internal void NoteUntaggedDrawing(object owner)
    {
        if (UntaggedContent == PdfUntaggedContentHandling.Allow || owner is not PdfPage page)
        {
            return;
        }

        var message = $"Content is drawn on page {page.Index + 1} outside any tag or artifact; wrap it in Tag or Artifact.";
        if (UntaggedContent == PdfUntaggedContentHandling.Throw)
        {
            throw new InvalidOperationException(message);
        }

        _untagged.Add(new PdfUaIssue(PdfUaIssueKind.UntaggedContent, message, page.Index));
    }

    /// <summary>
    ///     Registers an identifier for an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="old">Its current identifier, or null.</param>
    /// <param name="value">The new identifier, or null to remove it.</param>
    /// <exception cref="ArgumentException">Thrown when another element has the identifier.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the document has an ID tree that this builder did not write.</exception>
    internal void RegisterId(PdfStructureElementBuilder element, string? old, string? value)
    {
        if (value is not null)
        {
            if (_foreignIdTree)
            {
                throw new InvalidOperationException("The document already has an ID tree, which is not merged; identifiers cannot be added.");
            }

            if (_ids.TryGetValue(value, out var other) && !ReferenceEquals(other, element))
            {
                throw new ArgumentException($"The identifier '{value}' is already used by another element.", nameof(value));
            }
        }

        if (old is not null)
        {
            _ids.Remove(old);
            element.Dictionary.Remove(PdfNames.ID);
        }

        if (value is not null)
        {
            _ids[value] = element;
            element.Dictionary[PdfNames.ID] = PdfString.FromText(value);
        }
    }

    /// <summary>
    ///     Checks that a class is defined.
    /// </summary>
    /// <param name="name">The class name.</param>
    /// <exception cref="InvalidOperationException">Thrown when the class map does not define the class.</exception>
    internal void RequireClass(PdfName name)
    {
        if (!_classes.Contains(name) &&
            !(_root is not null && _document.Resolve(_root.Get(ClassMapKey)) is PdfDictionary map && map.ContainsKey(name)))
        {
            throw new InvalidOperationException($"The class {name} is not defined; define it with DefineClass first.");
        }
    }

    /// <summary>
    ///     Adds an annotation to an element as an object reference kid and gives the annotation its parent tree key.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="page">The page that holds the annotation.</param>
    /// <param name="annotation">The annotation.</param>
    /// <exception cref="ArgumentException">Thrown when the reference does not lead to a dictionary, or is not in the page's <c>/Annots</c>.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the element has ended, the annotation has structure already, or the page belongs to another document.</exception>
    internal void AddAnnotation(PdfStructureElementBuilder element, PdfPage page, PdfReference annotation)
    {
        if (!ReferenceEquals(element.Builder, this))
        {
            throw new ArgumentException("The element belongs to another document.", nameof(element));
        }

        var bookkeeper = _bookkeeper ?? throw new InvalidOperationException("The structure builder has not begun an element.");
        if (!ReferenceEquals(page.Document, _document))
        {
            throw new InvalidOperationException("The page belongs to another document.");
        }

        var pageId = page.ObjectId ?? throw new InvalidOperationException("The page is not an indirect object.");
        if (_document.Resolve(annotation) is not PdfDictionary dictionary)
        {
            throw new ArgumentException("The reference does not lead to an annotation dictionary.", nameof(annotation));
        }

        // Only an annotation of this page can be reached through it, so any other dictionary is refused
        if (_document.Resolve(page.Dictionary.Get("Annots")) is not PdfArray annotations ||
            !annotations.Any(item => item is PdfReference listed && listed.Id == annotation.Id))
        {
            throw new ArgumentException("The annotation is not in the page's /Annots array.", nameof(annotation));
        }

        if (dictionary.ContainsKey(PdfNames.StructParent))
        {
            throw new InvalidOperationException("The annotation already belongs to the structure tree.");
        }

        if (!element.IsOpen)
        {
            throw new InvalidOperationException($"The {element.Type} element has ended and cannot get more kids.");
        }

        dictionary[PdfNames.StructParent] = new PdfInteger(bookkeeper.AddAnnotation(element.Reference));
        element.AddKid(new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("OBJR"),
            [PageKey] = new PdfReference(pageId),
            ["Obj"] = annotation,
        });
        _pages[page.Dictionary] = page;
    }

    /// <summary>
    ///     Records that an element was begun.
    /// </summary>
    private void ElementBegun() => _openElements++;

    /// <summary>
    ///     Records that an element ended.
    /// </summary>
    internal void ElementEnded() => _openElements--;

    /// <summary>
    ///     Begins an element.
    /// </summary>
    /// <param name="typeName">The type as written.</param>
    /// <param name="role">The standard type it has.</param>
    /// <param name="parent">The parent, or null.</param>
    /// <returns>The element.</returns>
    private PdfStructureElementBuilder Begin(PdfName typeName, PdfStandardStructureType role, PdfStructureElementBuilder? parent)
    {
        CheckParent(parent);
        EnsureRoot();
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("StructElem"),
            ["S"] = typeName,
        };
        var reference = _add(dictionary);
        dictionary[PdfNames.P] = parent is null ? _rootReference! : parent.Reference;
        var element = new PdfStructureElementBuilder(this, parent, typeName, role, dictionary, reference);
        if (parent is null)
        {
            _rootKids!.Add(reference);
        }
        else
        {
            parent.AddKid(reference);
            parent.ChildBegun();
        }

        ElementBegun();
        return element;
    }

    /// <summary>
    ///     Checks that a parent can get a child.
    /// </summary>
    /// <param name="parent">The parent, or null.</param>
    /// <exception cref="ArgumentException">Thrown when the parent belongs to another builder.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the parent has ended.</exception>
    private void CheckParent(PdfStructureElementBuilder? parent)
    {
        if (parent is null)
        {
            return;
        }

        if (!ReferenceEquals(parent.Builder, this))
        {
            throw new ArgumentException("The parent element belongs to another document.", nameof(parent));
        }

        if (!parent.IsOpen)
        {
            throw new InvalidOperationException($"The {parent.Type} element has ended and cannot get more kids.");
        }
    }

    /// <summary>
    ///     Allocates a marked-content identifier on a page.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="page">The page.</param>
    /// <param name="bookkeeper">The bookkeeping.</param>
    /// <returns>The identifier.</returns>
    private int AllocateOnPage(PdfStructureElementBuilder element, PdfPage page, StructureBookkeeper bookkeeper)
    {
        if (!ReferenceEquals(page.Document, _document))
        {
            throw new InvalidOperationException("The page belongs to another document.");
        }

        var pageId = page.ObjectId ?? throw new InvalidOperationException("The page is not an indirect object.");
        var entry = bookkeeper.Find(page.Dictionary);
        if (entry is null)
        {
            // A page that has structure from earlier cannot be numbered further without reading its content
            if (page.Dictionary.ContainsKey(PdfNames.StructParents))
            {
                throw new InvalidOperationException("The page already has structure (/StructParents) that this builder did not write; more tagged content cannot be added to it.");
            }

            entry = bookkeeper.GetOrAdd(page.Dictionary, page);
            page.Dictionary[PdfNames.StructParents] = new PdfInteger(entry.Key);
        }

        var mcid = entry.Elements.Count;
        entry.Elements.Add(element.Reference);
        _pages[page.Dictionary] = page;

        // An integer kid belongs to the element's own page; the first page the element's content is on becomes it
        element.PageId ??= SetPage(element, pageId);
        if (element.PageId == pageId)
        {
            element.AddKid(new PdfInteger(mcid));
        }
        else
        {
            element.AddKid(new PdfDictionary
            {
                [PdfNames.Type] = new PdfName("MCR"),
                [PageKey] = new PdfReference(pageId),
                ["MCID"] = new PdfInteger(mcid),
            });
        }

        return mcid;
    }

    /// <summary>
    ///     Sets the page of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="pageId">The page.</param>
    /// <returns>The page.</returns>
    private static PdfObjectId SetPage(PdfStructureElementBuilder element, PdfObjectId pageId)
    {
        element.Dictionary[PageKey] = new PdfReference(pageId);
        return pageId;
    }

    /// <summary>
    ///     Creates the structure tree root, or opens an existing one for appending, and marks the document as tagged.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when an existing structure tree cannot be appended to.</exception>
    private void EnsureRoot()
    {
        if (_root is not null)
        {
            return;
        }

        var catalog = _document.Catalog;
        long nextKey = 0;
        IReadOnlyDictionary<long, PdfObject> existingPairs = new Dictionary<long, PdfObject>();
        var entry = catalog.Get(StructTreeRootKey);

        // A present entry that is not a dictionary is damage that appending cannot repair, and replacing it would hide it
        if (entry is not null && entry is not PdfNull && _document.Resolve(entry) is not PdfDictionary)
        {
            throw new InvalidOperationException("The document's structure tree root is not a dictionary; it cannot be appended to.");
        }

        if (entry is not null && _document.Resolve(entry) is PdfDictionary existing)
        {
            nextKey = OpenExistingRoot(existing, entry, out existingPairs);
        }
        else
        {
            _rootKids = [];
            _root = new PdfDictionary { [PdfNames.Type] = new PdfName("StructTreeRoot"), [KidsKey] = _rootKids };
            _rootReference = _add(_root);
            catalog[StructTreeRootKey] = _rootReference;
        }

        _bookkeeper = new StructureBookkeeper(existingPairs, nextKey);

        // The catalog says the document is tagged
        var markInfo = _document.Resolve(catalog.Get(MarkInfoKey)) as PdfDictionary;
        if (markInfo is null)
        {
            markInfo = [];
            catalog[MarkInfoKey] = markInfo;
        }

        markInfo["Marked"] = PdfBoolean.True;
    }

    /// <summary>
    ///     Opens an existing structure tree root for appending: reads its parent tree, works out the next key, and adopts
    ///     the root and its kids.
    /// </summary>
    /// <param name="existing">The existing root dictionary.</param>
    /// <param name="entry">The catalog entry that names the root, which must be an indirect reference.</param>
    /// <param name="existingPairs">Receives the key and value pairs of the existing parent tree.</param>
    /// <returns>The next structure parent key to hand out.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the root is not an indirect object or the parent tree is too large to read completely.
    /// </exception>
    private long OpenExistingRoot(
        PdfDictionary existing,
        PdfObject entry,
        out IReadOnlyDictionary<long, PdfObject> existingPairs)
    {
        // Append to the existing tree: its root must be an indirect object, so that the change is an object update
        if (entry is not PdfReference existingReference)
        {
            throw new InvalidOperationException("The document's structure tree root is not an indirect object; it cannot be appended to.");
        }

        existingPairs = NumberTreeReader.ReadAll(existing.Get(ParentTreeKey), _document, out var cutoff);
        if (cutoff != NameTreeReader.Cutoffs.None)
        {
            throw new InvalidOperationException("The document's parent tree is too large to read completely; it cannot be appended to.");
        }

        // The next key follows the highest one; with none left (Int64.MaxValue is taken) it stays at the maximum
        // and the bookkeeper refuses to hand out keys
        var highestKey = existingPairs.Count == 0 ? -1 : existingPairs.Keys.Max();
        var nextKey = highestKey == long.MaxValue ? long.MaxValue : Math.Max(0, highestKey + 1);
        if (_document.Resolve(existing.Get(ParentTreeNextKeyKey)) is PdfInteger { Value: >= 0 } declared)
        {
            nextKey = Math.Max(nextKey, declared.Value);
        }

        _rootKids = OpenKids(existing);
        _foreignIdTree = existing.ContainsKey(IdTreeKey);
        _root = existing;
        _rootReference = existingReference;
        return nextKey;
    }

    /// <summary>
    ///     Gets the kids array of an existing root for appending, turning a single kid or a missing entry into an array.
    /// </summary>
    /// <param name="root">The existing root.</param>
    /// <returns>The array, which is the root's own.</returns>
    private PdfArray OpenKids(PdfDictionary root)
    {
        var entry = root.Get(KidsKey);
        if (entry is not null && _document.Resolve(entry) is PdfArray array)
        {
            return array;
        }

        // A single element kid (direct or indirect) becomes the first of an array
        array = entry is null || _document.Resolve(entry) is PdfNull ? [] : [entry];
        root[KidsKey] = array;
        return array;
    }

    /// <summary>
    ///     Gets a map of the root (role map or class map), creating it when missing.
    /// </summary>
    /// <param name="key">The entry of the root.</param>
    /// <returns>The map dictionary.</returns>
    private PdfDictionary EnsureMap(PdfName key)
    {
        if (_document.Resolve(_root!.Get(key)) is PdfDictionary map)
        {
            return map;
        }

        map = [];
        _root[key] = map;
        return map;
    }

    /// <summary>
    ///     Writes the ID tree for the identifiers in use.
    /// </summary>
    /// <param name="root">The root.</param>
    private void WriteIdTree(PdfDictionary root)
    {
        if (_ids.Count == 0)
        {
            // Without identifiers the tree this builder wrote goes away, and its objects are retired; a tree it did not
            // write is not its to remove
            if (_idTreeWritten)
            {
                root.Remove(IdTreeKey);
                foreach (var id in _idTreePool)
                {
                    _set(id, PdfNull.Instance);
                }

                _idTreeWritten = false;
            }

            return;
        }

        // The keys are the bytes of the elements' /ID strings, which RegisterId writes with PdfString.FromText
        var pairs = _ids
            .Select(pair => KeyValuePair.Create(PdfString.FromText(pair.Key).Bytes.ToArray(), (PdfObject)pair.Value.Reference))
            .OrderBy(pair => pair.Key, Comparer<byte[]>.Create((left, right) => left.AsSpan().SequenceCompareTo(right)))
            .ToList();

        // Reuse the nodes of the earlier write, and empty the ones no longer needed
        var used = 0;
        PdfReference Node(PdfDictionary node)
        {
            if (used < _idTreePool.Count)
            {
                var id = _idTreePool[used++];
                _set(id, node);
                return new PdfReference(id);
            }

            var reference = _add(node);
            _idTreePool.Add(reference.Id);
            used++;
            return reference;
        }

        root[IdTreeKey] = TreeWriter.WriteNameTree(pairs, Node);
        _idTreeWritten = true;
        for (var index = used; index < _idTreePool.Count; index++)
        {
            _set(_idTreePool[index], PdfNull.Instance);
        }
    }
}

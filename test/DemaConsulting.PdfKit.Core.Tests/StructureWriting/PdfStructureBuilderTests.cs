using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.StructureWriting;

/// <summary>
///     Unit tests for the PdfStructureBuilder unit.
/// </summary>
/// <remarks>
///     The builder is tested through a real document, which is its documented dependency: it adds its objects to the
///     document and completes them when the document is saved.
/// </remarks>
public class PdfStructureBuilderTests
{
    /// <summary>
    ///     Gets the structure tree root of a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The root dictionary.</returns>
    private static PdfDictionary Root(PdfDocument document) =>
        Assert.IsType<PdfDictionary>(document.Resolve(document.Catalog["StructTreeRoot"]));

    /// <summary>
    ///     Draws a line of text on a content builder.
    /// </summary>
    /// <param name="content">The content builder.</param>
    private static void Text(PdfContentBuilder content) =>
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Text").EndText();

    /// <summary>
    ///     Proves that the first element creates the structure tree root, marks the document as tagged, and is a kid of
    ///     the root with the root as parent, and that nothing is written before.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_BeginElement_FirstElement_CreatesRootAndMarksDocument()
    {
        // Arrange: a new document and its builder
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        Assert.False(builder.IsStarted);
        Assert.False(document.Catalog.TryGetValue("StructTreeRoot", out _));

        // Act: begin the first element
        var element = builder.BeginElement(PdfStandardStructureType.Document);

        // Assert: root with Type and K, mark information, the element's own entries
        var root = Root(document);
        Assert.True(builder.IsStarted);
        Assert.Equal("StructTreeRoot", Assert.IsType<PdfName>(root[PdfNames.Type]).Value);
        Assert.Equal(element.ObjectId, Assert.IsType<PdfReference>(Assert.Single(Assert.IsType<PdfArray>(root["K"]))).Id);
        Assert.True(Assert.IsType<PdfBoolean>(Assert.IsType<PdfDictionary>(document.Catalog["MarkInfo"])["Marked"]).Value);
        Assert.Same(builder, document.StructureBuilder);
        Assert.Equal(("StructElem", "Document"), (((PdfName)element.Dictionary[PdfNames.Type]).Value, ((PdfName)element.Dictionary["S"]).Value));
        Assert.Equal(document.Catalog["StructTreeRoot"], element.Dictionary[PdfNames.P]);
        Assert.True(element.IsOpen);
        Assert.Equal(1, builder.OpenElementCount);
    }

    /// <summary>
    ///     Proves that every standard type is written under its own name, and that the standard type is kept.
    /// </summary>
    /// <param name="type">The standard type.</param>
    [Theory]
    [MemberData(nameof(StandardTypes))]
    public void PdfStructureBuilder_BeginElement_StandardType_WritesTypeName(PdfStandardStructureType type)
    {
        // Arrange and act
        using var document = PdfDocument.Create();
        var element = document.StructureBuilder.BeginElement(type);

        // Assert: the name equals the member name
        Assert.Equal(type.ToString(), Assert.IsType<PdfName>(element.Dictionary["S"]).Value);
        Assert.Equal(type, element.StandardType);
    }

    /// <summary>
    ///     Gets every standard structure type.
    /// </summary>
    /// <returns>The theory data.</returns>
    public static TheoryData<PdfStandardStructureType> StandardTypes() =>
        [.. Enum.GetValues<PdfStandardStructureType>()];

    /// <summary>
    ///     Proves that an element can be begun under an explicit parent, in order, so a child is a kid of its parent and
    ///     ending the parent while a child is open is refused.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_BeginElement_ExplicitParent_AddsKidsInOrder()
    {
        // Arrange: a table with two rows
        using var document = PdfDocument.Create();
        var table = document.StructureBuilder.BeginElement(PdfStandardStructureType.Table);
        var first = document.StructureBuilder.BeginElement(PdfStandardStructureType.TR, table);
        var second = table.BeginChild(PdfStandardStructureType.TR);

        // Act and assert: kids in order, parents set, the open child blocks ending
        var kids = Assert.IsType<PdfArray>(table.Dictionary["K"]);
        Assert.Equal([first.ObjectId, second.ObjectId], kids.Select(kid => Assert.IsType<PdfReference>(kid).Id));
        Assert.Equal(table.Reference, first.Dictionary[PdfNames.P]);
        Assert.Same(table, first.Parent);
        Assert.Throws<InvalidOperationException>(table.End);
        first.End();
        second.End();
        table.End();
        Assert.Equal(0, document.StructureBuilder.OpenElementCount);
    }

    /// <summary>
    ///     Proves that invalid arguments are refused: an undefined type, an ended parent, a parent of another document,
    ///     and custom type names that are empty or standard.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_BeginElement_InvalidArguments_Refused()
    {
        // Arrange
        using var document = PdfDocument.Create();
        using var other = PdfDocument.Create();
        var builder = document.StructureBuilder;
        var ended = builder.BeginElement(PdfStandardStructureType.Div);
        ended.End();
        var foreign = other.StructureBuilder.BeginElement(PdfStandardStructureType.Div);

        // Act and assert
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.BeginElement((PdfStandardStructureType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.BeginElement("Mine", (PdfStandardStructureType)999));
        Assert.Throws<InvalidOperationException>(() => builder.BeginElement(PdfStandardStructureType.P, ended));
        Assert.Throws<ArgumentException>(() => builder.BeginElement(PdfStandardStructureType.P, foreign));
        Assert.Throws<ArgumentException>(() => builder.BeginElement(string.Empty, PdfStandardStructureType.P));
        Assert.Throws<ArgumentNullException>(() => builder.BeginElement(null!, PdfStandardStructureType.P));
        Assert.Throws<ArgumentException>(() => builder.BeginElement("Table", PdfStandardStructureType.P));
        Assert.Equal(0, builder.OpenElementCount);
    }

    /// <summary>
    ///     Proves that a type of your own is written under its name, mapped in the role map, that the same mapping may be
    ///     repeated, and that a conflicting mapping is refused.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_BeginElement_CustomType_AddsRoleMapEntry()
    {
        // Arrange and act: two elements of the same custom type
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        var first = builder.BeginElement("Callout", PdfStandardStructureType.Div);
        var second = builder.BeginElement("Callout", PdfStandardStructureType.Div, first);

        // Assert: one role map entry; type and role; a different mapping is refused and adds nothing
        var roleMap = Assert.IsType<PdfDictionary>(Root(document)["RoleMap"]);
        Assert.Equal("Div", Assert.IsType<PdfName>(roleMap["Callout"]).Value);
        Assert.Equal(("Callout", PdfStandardStructureType.Div), (second.Type.Value, second.StandardType));
        Assert.Throws<InvalidOperationException>(() => builder.BeginElement("Callout", PdfStandardStructureType.P));
        Assert.Equal(2, builder.OpenElementCount);
    }

    /// <summary>
    ///     Proves that classes are defined once in the class map, that elements can use only defined classes, and that
    ///     the class entry holds a name or an array of names.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_DefineClass_ClassMapEntry_UsableByElements()
    {
        // Arrange and act: define a class and use it
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        builder.DefineClass("Wide", new PdfName("Table"), [KeyValuePair.Create(new PdfName("ColSpan"), (PdfObject)new PdfInteger(2))]);
        var element = builder.BeginElement(PdfStandardStructureType.TD);
        element.AddClass("Wide");

        // Assert: the definition has its owner and attributes; the element names the class
        var definition = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(Root(document)["ClassMap"])["Wide"]);
        Assert.Equal(("Table", 2L), (Assert.IsType<PdfName>(definition["O"]).Value, Assert.IsType<PdfInteger>(definition["ColSpan"]).Value));
        Assert.Equal("Wide", Assert.IsType<PdfName>(element.Dictionary["C"]).Value);
        Assert.Throws<ArgumentException>(() => builder.DefineClass("Wide", new PdfName("Table"), []));
        Assert.Throws<InvalidOperationException>(() => element.AddClass("Missing"));
        Assert.Throws<ArgumentException>(() => element.AddClass("Wide"));
        Assert.Throws<ArgumentException>(() => builder.DefineClass(string.Empty, new PdfName("Table"), []));
        Assert.Throws<ArgumentNullException>(() => builder.DefineClass("X", null!, []));
        Assert.Throws<ArgumentNullException>(() => builder.DefineClass("X", new PdfName("Table"), null!));
        builder.DefineClass("Narrow", new PdfName("Table"), []);
        element.AddClass("Narrow");
        Assert.Equal(["Wide", "Narrow"], Assert.IsType<PdfArray>(element.Dictionary["C"]).Select(name => ((PdfName)name).Value));
    }

    /// <summary>
    ///     Proves that the owner of a class is the owner argument: an attribute named O cannot replace it.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_DefineClass_AttributeNamedOwner_DoesNotOverwriteOwner()
    {
        // Arrange and act: a class whose attributes hold an /O of their own
        using var document = PdfDocument.Create();
        document.StructureBuilder.DefineClass(
            "Odd",
            new PdfName("Table"),
            [KeyValuePair.Create(new PdfName("O"), (PdfObject)new PdfName("Layout")), KeyValuePair.Create(new PdfName("Scope"), (PdfObject)new PdfName("Row"))]);

        // Assert: the owner is the argument, and the other attribute is kept
        var definition = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(Root(document)["ClassMap"])["Odd"]);
        Assert.Equal("Table", Assert.IsType<PdfName>(definition["O"]).Value);
        Assert.Equal("Row", Assert.IsType<PdfName>(definition["Scope"]).Value);
    }

    /// <summary>
    ///     Proves that an identifier with non-ASCII characters is written as the element's /ID and as the ID tree key in
    ///     the same bytes, so that the tree reader finds the element by the string.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_IdTree_NonAsciiIdentifier_FoundByStringThroughTreeReader()
    {
        // Arrange: elements with a non-ASCII identifier and an ASCII one, saved and opened again
        byte[] saved;
        using (var built = PdfDocument.Create())
        {
            var content = built.AddPage(PdfPageSize.A4).BeginContent();
            var accented = built.StructureBuilder.BeginElement(PdfStandardStructureType.TH);
            accented.Id = "caf\u00E9-\u4E2D";
            var plain = built.StructureBuilder.BeginElement(PdfStandardStructureType.TH);
            plain.Id = "plain";
            using (content.Tag(accented))
            {
                Text(content);
            }

            content.Finish();
            accented.End();
            plain.End();
            saved = built.ToArray();
        }

        // Act: read the structure tree and look the identifiers up
        using var document = PdfDocument.Open(saved);
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var found = tree.FindById("caf\u00E9-\u4E2D");

        // Assert: the element is found by the string, and by the bytes of its own /ID
        Assert.NotNull(found);
        Assert.Equal("caf\u00E9-\u4E2D", found.Id?.ToText());
        Assert.Equal(found.ObjectId, tree.FindById(found.Id!.Bytes.Span)?.ObjectId);
        Assert.NotNull(tree.FindById("plain"));
        Assert.Null(tree.FindById("caf\u00E9"));
    }

    /// <summary>
    ///     Proves that saving writes the parent tree, the next key, the root entries of the identifiers, the page tab
    ///     order, and the title preference.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_Complete_Save_WritesBookkeepingEntries()
    {
        // Arrange: one tagged page with an identified element
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        document.Language = "de-DE";
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        using var element = builder.BeginElement(PdfStandardStructureType.P);
        element.Id = "p1";
        using (content.Tag(element))
        {
            Text(content);
        }

        content.Finish();
        element.End();

        // Act
        _ = document.ToArray();

        // Assert: tree entries, page and catalog entries
        var root = Root(document);
        var parentTree = Assert.IsType<PdfDictionary>(document.Resolve(root["ParentTree"]));
        var array = Assert.IsType<PdfArray>(parentTree["Nums"]);
        Assert.Equal(0L, Assert.IsType<PdfInteger>(array[0]).Value);
        Assert.Equal([element.ObjectId], Assert.IsType<PdfArray>(array[1]).Select(item => Assert.IsType<PdfReference>(item).Id));
        Assert.Equal(1L, Assert.IsType<PdfInteger>(root["ParentTreeNextKey"]).Value);
        Assert.IsType<PdfReference>(root["IDTree"]);
        Assert.Equal(0L, Assert.IsType<PdfInteger>(page.Dictionary["StructParents"]).Value);
        Assert.Equal("S", Assert.IsType<PdfName>(page.Dictionary["Tabs"]).Value);
        Assert.Equal("de-DE", document.Language);
        Assert.Equal("de-DE", ((PdfString)document.Catalog["Lang"]).ToText());
        Assert.True(Assert.IsType<PdfBoolean>(Assert.IsType<PdfDictionary>(document.Catalog["ViewerPreferences"])["DisplayDocTitle"]).Value);
    }

    /// <summary>
    ///     Proves that opening for editing creates the root of a document without structure (marking the document as
    ///     tagged), and opens the existing root of a tagged document with its kids and its next key.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_OpenForEditing_NewAndExistingTree_ReturnsRootKidsAndBookkeeper()
    {
        // Arrange: a document without structure, and a tagged document that was saved and opened again
        using var plain = PdfDocument.Create();
        using var tagged = PdfDocument.Create();
        var page = tagged.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        using (var element = tagged.StructureBuilder.BeginElement(PdfStandardStructureType.P))
        {
            using (content.Tag(element))
            {
                Text(content);
            }

            content.Finish();
        }

        using var reopened = PdfDocument.Open(tagged.ToArray());

        // Act
        var created = plain.StructureBuilder.OpenForEditing();
        var existing = reopened.StructureBuilder.OpenForEditing();

        // Assert: a new empty root is in the catalog and the document is marked
        Assert.Equal(plain.Catalog["StructTreeRoot"], created.Root);
        Assert.Empty(created.Kids);
        Assert.Equal(0, created.Bookkeeper.NextKey);
        Assert.True(Assert.IsType<PdfBoolean>(Assert.IsType<PdfDictionary>(plain.Catalog["MarkInfo"])["Marked"]).Value);

        // Assert: the existing root, with its one kid, and keys that continue after the page's key
        Assert.Equal(reopened.Catalog["StructTreeRoot"], existing.Root);
        Assert.Single(existing.Kids);
        Assert.Equal(1, existing.Bookkeeper.NextKey);
    }

    /// <summary>
    ///     Proves that a map of the root is created when missing and is the same dictionary the next time, for both the
    ///     role map and the class map.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_GetMap_CreatesAndReusesMap()
    {
        // Arrange: a document whose structure tree is open for editing
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        builder.OpenForEditing();
        Assert.False(Root(document).TryGetValue("RoleMap", out _));

        // Act
        var roleMap = builder.GetMap(new PdfName("RoleMap"));
        roleMap["Callout"] = new PdfName("P");
        var again = builder.GetMap(new PdfName("RoleMap"));
        var classMap = builder.GetMap(new PdfName("ClassMap"));

        // Assert: the maps are the root's own entries, created once
        Assert.Same(roleMap, again);
        Assert.Same(roleMap, document.Resolve(Root(document)["RoleMap"]));
        Assert.Same(classMap, document.Resolve(Root(document)["ClassMap"]));
        Assert.NotSame(roleMap, classMap);
    }

    /// <summary>
    ///     Proves that an object passed to the builder for an imported element is added to the document.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_AddElementObject_AddsObjectToDocument()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var element = new PdfDictionary { [PdfNames.Type] = new PdfName("StructElem"), ["S"] = new PdfName("P") };

        // Act
        var reference = document.StructureBuilder.AddElementObject(element);

        // Assert: the reference resolves to the same dictionary, which is saved with the document once it is reachable
        Assert.Same(element, document.Resolve(reference));
        document.Catalog["TestElement"] = reference;
        using var reopened = PdfDocument.Open(document.ToArray());
        Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Catalog["TestElement"]));
    }

    /// <summary>
    ///     Proves that a page noted with the builder gets its tab order from the structure at the next save, and that
    ///     a page that was not noted does not.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_NotePage_PageGetsTabOrderAtSave()
    {
        // Arrange: two pages, one noted
        using var document = PdfDocument.Create();
        var noted = document.AddPage(PdfPageSize.A4);
        var other = document.AddPage(PdfPageSize.A4);
        var builder = document.StructureBuilder;
        builder.OpenForEditing();

        // Act
        builder.NotePage(noted);
        _ = document.ToArray();

        // Assert
        Assert.Equal("S", Assert.IsType<PdfName>(noted.Dictionary["Tabs"]).Value);
        Assert.False(other.Dictionary.ContainsKey("Tabs"));
    }

    /// <summary>
    ///     Proves that the title preference and the tab order are not written when switched off, and that the language
    ///     can be removed.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_Complete_OptionsOff_WritesNeitherPreferenceNorTabs()
    {
        // Arrange: a tagged page with both options off
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        builder.DisplayDocumentTitle = false;
        builder.TabOrderFollowsStructure = false;
        document.Language = "en";
        document.Language = null;
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        using var element = builder.BeginElement(PdfStandardStructureType.P);
        using (content.Tag(element))
        {
            Text(content);
        }

        content.Finish();
        element.End();

        // Act
        _ = document.ToArray();

        // Assert
        Assert.False(document.Catalog.ContainsKey("ViewerPreferences"));
        Assert.False(document.Catalog.ContainsKey("Lang"));
        Assert.False(page.Dictionary.ContainsKey("Tabs"));
        Assert.Null(document.Language);
    }

    /// <summary>
    ///     Proves that saving a tagged document raises a version below 1.4 to 1.4 in the header (full save) and in the
    ///     catalog (incremental save of an opened document), and keeps a later version.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_Complete_OldVersion_RaisedToTaggedPdfVersion()
    {
        // Arrange and act: tagged documents of version 1.3 and 2.0, saved in full
        static byte[] Save(Version version)
        {
            using var document = PdfDocument.Create();
            document.Version = version;
            var content = document.AddPage(PdfPageSize.A4).BeginContent();
            using var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.P);
            using (content.Tag(element))
            {
                Text(content);
            }

            content.Finish();
            element.End();
            var saved = document.ToArray();
            Assert.Equal(version < new Version(1, 4) ? new Version(1, 4) : version, document.Version);
            return saved;
        }

        var old = Save(new Version(1, 3));
        var later = Save(new Version(2, 0));

        // Assert: the headers
        Assert.StartsWith("%PDF-1.4", System.Text.Encoding.ASCII.GetString(old, 0, 8), StringComparison.Ordinal);
        Assert.StartsWith("%PDF-2.0", System.Text.Encoding.ASCII.GetString(later, 0, 8), StringComparison.Ordinal);
        using (var reopened = PdfDocument.Open(old))
        {
            Assert.Equal(new Version(1, 4), reopened.Version);
        }

        // Arrange: an untagged 1.3 file, opened and given structure
        byte[] plain;
        using (var built = PdfDocument.Create())
        {
            built.Version = new Version(1, 3);
            built.AddPage(PdfPageSize.A4);
            plain = built.ToArray();
        }

        using var opened = PdfDocument.Open(plain);
        Assert.Equal(new Version(1, 3), opened.Version);
        var openedContent = opened.Pages[0].BeginContent();
        using var openedElement = opened.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (openedContent.Tag(openedElement))
        {
            Text(openedContent);
        }

        openedContent.Finish();
        openedElement.End();

        // Act: an incremental save cannot change the header, so the catalog raises the version
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert
        Assert.StartsWith("%PDF-1.3", System.Text.Encoding.ASCII.GetString(updated, 0, 8), StringComparison.Ordinal);
        using var result = PdfDocument.Open(updated);
        Assert.Equal(new Version(1, 3), result.HeaderVersion);
        Assert.Equal(new Version(1, 4), result.Version);
    }

    /// <summary>
    ///     Proves that a save with an element still open is refused, and works once the element has ended.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_Complete_OpenElement_SaveRefused()
    {
        // Arrange: an open element
        using var document = PdfDocument.Create();
        var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);

        // Act and assert
        Assert.Throws<InvalidOperationException>(() => document.ToArray());
        element.End();
        Assert.NotEmpty(document.ToArray());
    }

    /// <summary>
    ///     Proves that saving twice reuses the parent tree and ID tree objects instead of adding new ones.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_Complete_SavedTwice_ReusesTreeObjects()
    {
        // Arrange: 40 identified tagged pages, so both trees have several nodes
        using var document = PdfDocument.Create();
        using var root = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        for (var index = 0; index < 40; index++)
        {
            var content = document.AddPage(PdfPageSize.A4).BeginContent();
            using var element = root.BeginChild(PdfStandardStructureType.P);
            element.Id = "id-" + index;
            using (content.Tag(element))
            {
                Text(content);
            }

            content.Finish();
        }

        root.End();

        // Act: save twice
        _ = document.ToArray();
        var parentTree = Root(document)["ParentTree"];
        var idTree = Root(document)["IDTree"];
        var count = document.ToArray().Length;
        _ = document.ToArray();

        // Assert: the roots are the same objects, and the file does not grow
        Assert.Equal(parentTree, Root(document)["ParentTree"]);
        Assert.Equal(idTree, Root(document)["IDTree"]);
        Assert.Equal(count, document.ToArray().Length);
    }

    /// <summary>
    ///     Proves that an identifier is unique, can be changed and removed, and appears in the ID tree.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_RegisterId_Identifiers_UniqueAndInIdTree()
    {
        // Arrange: two elements
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        var first = builder.BeginElement(PdfStandardStructureType.TH);
        var second = builder.BeginElement(PdfStandardStructureType.TH);

        // Act: set, repeat, change, and clear
        first.Id = "a";
        Assert.Throws<ArgumentException>(() => second.Id = "a");
        first.Id = "b";
        second.Id = "a";
        second.Id = null;
        first.End();
        second.End();
        _ = document.ToArray();

        // Assert: only the remaining identifier is in the tree
        var tree = Assert.IsType<PdfDictionary>(document.Resolve(Root(document)["IDTree"]));
        var names = Assert.IsType<PdfArray>(tree["Names"]);
        Assert.Equal(("b", first.Reference), (((PdfString)names[0]).ToText(), names[1]));
        Assert.Equal(2, names.Count);
        Assert.Equal("b", first.Id);
        Assert.False(second.Dictionary.ContainsKey("ID"));
    }

    /// <summary>
    ///     Proves that the untagged-content handling is checked and applies to drawing outside tags on pages only: allowed
    ///     by default, recorded once per content builder when reporting, and refused before anything is written when
    ///     throwing.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_UntaggedContent_Handling_AllowReportThrow()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        var page = document.AddPage(PdfPageSize.A4);
        Assert.Equal(PdfUntaggedContentHandling.Allow, builder.UntaggedContent);
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.UntaggedContent = (PdfUntaggedContentHandling)99);

        // Act and assert: allowed without a record
        var content = page.BeginContent();
        Text(content);
        Assert.Empty(builder.UntaggedContentIssues);

        // Reporting records once per content builder, with the page
        builder.UntaggedContent = PdfUntaggedContentHandling.Report;
        Text(content);
        Text(content);
        var issue = Assert.Single(builder.UntaggedContentIssues);
        Assert.Equal((PdfUaIssueKind.UntaggedContent, 0), (issue.Kind, issue.PageIndex));
        content.Finish();

        // Throwing refuses the drawing
        builder.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var next = page.BeginContent();
        next.BeginText().SetFont(PdfStandardFont.Helvetica, 12);
        Assert.Throws<InvalidOperationException>(() => next.ShowText("x"));
    }

    /// <summary>
    ///     Proves that appending to an existing structure tree keeps its elements and parent tree entries, continues the
    ///     keys, adds to its role map, and refuses what cannot be merged: an ID tree, a conflicting role, and a page that
    ///     already has structure.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_BeginElement_ExistingTree_AppendsOrRefuses()
    {
        // Arrange: a saved tagged document with a role map and an ID tree, opened again
        byte[] saved;
        using (var built = PdfDocument.Create())
        {
            var content = built.AddPage(PdfPageSize.A4).BeginContent();
            using var element = built.StructureBuilder.BeginElement("Callout", PdfStandardStructureType.Div);
            element.Id = "c1";
            using (content.Tag(element))
            {
                Text(content);
            }

            content.Finish();
            element.End();
            saved = built.ToArray();
        }

        // Act: append a new page's element to the opened document
        using var document = PdfDocument.Open(saved);
        var builder = document.StructureBuilder;
        var page = document.AddPage(PdfPageSize.A4);
        var appended = builder.BeginElement("Note2", PdfStandardStructureType.Note);
        var content2 = page.BeginContent();
        using (content2.Tag(appended))
        {
            Text(content2);
        }

        content2.Finish();
        appended.End();
        _ = document.ToArray();

        // Assert: the old and the new kids, both mappings, the next key past the old one
        var root = Root(document);
        Assert.Equal(2, Assert.IsType<PdfArray>(root["K"]).Count);
        var roleMap = Assert.IsType<PdfDictionary>(document.Resolve(root["RoleMap"]));
        string[] mappedNames = ["Callout", "Note2"];
        Assert.Equal(["Div", "Note"], mappedNames.Select(name => ((PdfName)roleMap[name]).Value));
        Assert.Equal(2L, Assert.IsType<PdfInteger>(root["ParentTreeNextKey"]).Value);
        Assert.Equal(1L, Assert.IsType<PdfInteger>(page.Dictionary["StructParents"]).Value);

        // Refusals: an existing ID tree is not merged, a conflicting role is refused, an already tagged page is refused
        Assert.Throws<InvalidOperationException>(() => appended.Id = "n1");
        Assert.Throws<InvalidOperationException>(() => builder.BeginElement("Callout", PdfStandardStructureType.P));
        var tagged = document.Pages[0].BeginContent();
        using var again = builder.BeginElement(PdfStandardStructureType.P);
        Assert.Throws<InvalidOperationException>(() => tagged.Tag(again));
    }

    /// <summary>
    ///     Proves that a structure tree root that is a direct dictionary is refused rather than appended to, and that a
    ///     root with a single kid keeps it as the first kid of an array.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_BeginElement_UnmergeableRoot_Refused()
    {
        // Arrange: a document whose catalog holds the root directly
        using var direct = PdfDocument.Create();
        direct.Catalog["StructTreeRoot"] = new PdfDictionary { [PdfNames.Type] = new PdfName("StructTreeRoot") };

        // Act and assert
        Assert.Throws<InvalidOperationException>(() => direct.StructureBuilder.BeginElement(PdfStandardStructureType.P));

        // A root whose single kid is an element reference becomes the first of an array when appending
        using var single = PdfDocument.Create();
        var existingElement = single.AddObject(new PdfDictionary { ["S"] = new PdfName("Document") });
        var root = new PdfDictionary { [PdfNames.Type] = new PdfName("StructTreeRoot"), ["K"] = existingElement };
        single.Catalog["StructTreeRoot"] = single.AddObject(root);
        single.StructureBuilder.BeginElement(PdfStandardStructureType.P).End();
        Assert.Equal(2, Assert.IsType<PdfArray>(root["K"]).Count);
        Assert.Equal(existingElement, Assert.IsType<PdfArray>(root["K"])[0]);
    }

    /// <summary>
    ///     Proves that a document whose parent tree already uses the largest key refuses tagging more content, without
    ///     changing the page or the tree, instead of wrapping to a negative or repeated key.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_Tag_ParentTreeAtLargestKey_RefusedWithoutChange()
    {
        // Arrange: an existing structure tree whose parent tree has an entry at Int64.MaxValue, and a new page
        using var document = PdfDocument.Create();
        var parentTree = new PdfDictionary { ["Nums"] = new PdfArray([new PdfInteger(long.MaxValue), new PdfArray()]) };
        var root = new PdfDictionary { [PdfNames.Type] = new PdfName("StructTreeRoot"), ["K"] = new PdfArray(), ["ParentTree"] = parentTree };
        document.Catalog["StructTreeRoot"] = document.AddObject(root);
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        using var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.P);

        // Act / Assert: tagging needs a key for the page and is refused; nothing was recorded
        Assert.Throws<InvalidOperationException>(() => content.Tag(element));
        Assert.False(page.Dictionary.ContainsKey("StructParents"));
        Assert.False(element.Dictionary.ContainsKey("K"));
    }

    /// <summary>
    ///     Proves that the PDF/UA helper writes the title and the identification into new XMP metadata, keeps the
    ///     properties of existing metadata, and replaces an earlier title.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_EnablePdfUa_WritesIdentificationAndTitle()
    {
        // Arrange: existing XMP metadata with another property and an old title
        using var document = PdfDocument.Create();
        document.SetXmpMetadata("""
            <x:xmpmeta xmlns:x="adobe:ns:meta/"><rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"><rdf:Description rdf:about="" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:xmp="http://ns.adobe.com/xap/1.0/" xmp:CreatorTool="Tool"><dc:title><rdf:Alt><rdf:li xml:lang="x-default">Old</rdf:li></rdf:Alt></dc:title></rdf:Description></rdf:RDF></x:xmpmeta>
            """);

        // Act: enable, then again for a document without metadata
        document.StructureBuilder.EnablePdfUa("New title");
        var xmp = document.GetXmpMetadata();
        using var fresh = PdfDocument.Create();
        fresh.StructureBuilder.EnablePdfUa("Fresh");
        var freshXmp = fresh.GetXmpMetadata();

        // Assert: identification and new title, old title gone, other property kept; the information dictionary agrees
        Assert.Contains("pdfuaid:part", xmp, StringComparison.Ordinal);
        Assert.Contains(">1<", xmp, StringComparison.Ordinal);
        Assert.Contains("New title", xmp, StringComparison.Ordinal);
        Assert.DoesNotContain("Old", xmp, StringComparison.Ordinal);
        Assert.Contains("CreatorTool=\"Tool\"", xmp, StringComparison.Ordinal);
        Assert.Equal("New title", document.Info.Title);
        Assert.Contains("Fresh", freshXmp, StringComparison.Ordinal);
        Assert.Contains("xpacket", freshXmp, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => document.StructureBuilder.EnablePdfUa(string.Empty));
    }

    /// <summary>
    ///     Proves that a tagged form must be finished and painted on a page exactly once, directly on the page.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_TaggedForm_PaintingRules_Enforced()
    {
        // Arrange: a tagged form that is not finished
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        var page = document.AddPage(PdfPageSize.A4);
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 100, 20));
        var element = builder.BeginElement(PdfStandardStructureType.P);
        var formContent = form.BeginContent();
        using (formContent.Tag(element))
        {
            Text(formContent);
        }

        element.End();

        // Act and assert: unfinished, then finished but not painted, then painted twice, then inside another form
        Assert.Throws<InvalidOperationException>(() => document.ToArray());
        formContent.Finish();
        Assert.Throws<InvalidOperationException>(() => document.ToArray());
        var content = page.BeginContent();
        content.DrawForm(form);
        Assert.Throws<InvalidOperationException>(() => content.DrawForm(form, 10, 10));
        content.Finish();
        Assert.NotEmpty(document.ToArray());
        var outer = document.CreateFormXObject(new PdfRectangle(0, 0, 100, 20));
        var outerContent = outer.BeginContent();
        Assert.Throws<InvalidOperationException>(() => outerContent.DrawForm(form));
    }

    /// <summary>
    ///     Builds a saved-ready document with one tagged page.
    /// </summary>
    /// <param name="document">The new document.</param>
    /// <param name="page">The tagged page.</param>
    /// <param name="id">The identifier of the element, or null.</param>
    /// <returns>The builder of the document.</returns>
    private static PdfStructureBuilder TaggedPage(out PdfDocument document, out PdfPage page, string? id = null)
    {
        document = PdfDocument.Create();
        page = document.AddPage(PdfPageSize.A4);
        var builder = document.StructureBuilder;
        using var element = builder.BeginElement(PdfStandardStructureType.P);
        element.Id = id;
        var content = page.BeginContent();
        using (content.Tag(element))
        {
            Text(content);
        }

        content.Finish();
        return builder;
    }

    /// <summary>
    ///     Proves that a structure tree root that is present but not a dictionary, direct or through a reference, is
    ///     refused and left in the catalog instead of being replaced.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_BeginElement_NonDictionaryRoot_RefusedAndKept()
    {
        // Arrange and act: a direct name, and a reference to an integer
        using var direct = PdfDocument.Create();
        var name = new PdfName("Broken");
        direct.Catalog["StructTreeRoot"] = name;
        using var indirect = PdfDocument.Create();
        var reference = indirect.AddObject(new PdfInteger(7));
        indirect.Catalog["StructTreeRoot"] = reference;

        // Assert: refused, and the entries are unchanged
        Assert.Throws<InvalidOperationException>(() => direct.StructureBuilder.BeginElement(PdfStandardStructureType.P));
        Assert.Throws<InvalidOperationException>(() => indirect.StructureBuilder.BeginElement(PdfStandardStructureType.P));
        Assert.Same(name, direct.Catalog["StructTreeRoot"]);
        Assert.Equal(reference, indirect.Catalog["StructTreeRoot"]);
        Assert.False(direct.StructureBuilder.IsStarted);
    }

    /// <summary>
    ///     Proves that a drawing call that is refused for its content records no untagged content under reporting, and
    ///     that a valid call afterwards still does.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_UntaggedContent_RefusedCall_NotRecorded()
    {
        // Arrange: reporting, and a text object whose font cannot encode the text
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        builder.UntaggedContent = PdfUntaggedContentHandling.Report;
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        content.UnmappableCharacters = PdfUnmappableCharacterHandling.Throw;
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12);

        // Act: both text forms throw for the character
        Assert.Throws<ArgumentException>(() => content.ShowText("\u4E2D"));
        Assert.Throws<ArgumentException>(() => content.ShowText(PdfTextItem.FromString("\u4E2D")));

        // Assert: nothing recorded by the refused calls; the valid call records
        Assert.Empty(builder.UntaggedContentIssues);
        content.ShowText("x");
        Assert.Single(builder.UntaggedContentIssues);
    }

    /// <summary>
    ///     Proves that turning the tab order off after a save removes the entry the builder wrote and restores a value
    ///     that was there before, so the next save does not keep it.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_TabOrderFollowsStructure_TurnedOffAfterSave_RemovesOwnedEntry()
    {
        // Arrange: one page without a tab order, one with another
        var builder = TaggedPage(out var document, out var page);
        using var disposer = document;
        var other = document.AddPage(PdfPageSize.A4);
        other.Dictionary["Tabs"] = new PdfName("R");
        using (var element = builder.BeginElement(PdfStandardStructureType.P))
        {
            var content = other.BeginContent();
            using (content.Tag(element))
            {
                Text(content);
            }

            content.Finish();
        }

        // Act: save with the option on, then off
        _ = document.ToArray();
        Assert.Equal("S", ((PdfName)page.Dictionary["Tabs"]).Value);
        Assert.Equal("S", ((PdfName)other.Dictionary["Tabs"]).Value);
        builder.TabOrderFollowsStructure = false;
        _ = document.ToArray();

        // Assert: removed where it was ours alone, restored where it replaced a value
        Assert.False(page.Dictionary.ContainsKey("Tabs"));
        Assert.Equal("R", ((PdfName)other.Dictionary["Tabs"]).Value);
    }

    /// <summary>
    ///     Proves that the title preference the builder writes is the value <see cref="PdfViewerPreferences.DisplayDocTitle"/>
    ///     reads after the save, that an explicit false set through the viewer preferences is replaced by true unless
    ///     <see cref="PdfStructureBuilder.DisplayDocumentTitle"/> is off, and that turning the option off restores what
    ///     the viewer preferences held.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_DisplayDocumentTitle_ViewerPreferencesApi_SeesBuilderValueAndExplicitFalseIsReplaced()
    {
        // Arrange: a tagged page with an explicit false set through the API, one with the option off and the same false,
        // and one that sets nothing
        var replaced = TaggedPage(out var replacedDocument, out _);
        using var firstDisposer = replacedDocument;
        replacedDocument.ViewerPreferences.DisplayDocTitle = false;
        replacedDocument.ViewerPreferences.HideToolbar = true;
        var kept = TaggedPage(out var keptDocument, out _);
        using var secondDisposer = keptDocument;
        kept.DisplayDocumentTitle = false;
        keptDocument.ViewerPreferences.DisplayDocTitle = false;
        _ = TaggedPage(out var plainDocument, out _);
        using var thirdDisposer = plainDocument;
        Assert.Null(plainDocument.ViewerPreferences.DisplayDocTitle);

        // Act: save all three
        _ = replacedDocument.ToArray();
        _ = keptDocument.ToArray();
        _ = plainDocument.ToArray();

        // Assert: the builder's true is replaced over the explicit false, and the option off keeps the caller's false
        Assert.True(replacedDocument.ViewerPreferences.DisplayDocTitle);
        Assert.True(replacedDocument.ViewerPreferences.HideToolbar);
        Assert.False(keptDocument.ViewerPreferences.DisplayDocTitle);
        Assert.True(plainDocument.ViewerPreferences.IsPresent);
        Assert.True(plainDocument.ViewerPreferences.DisplayDocTitle);

        // Act: turn the option off and save again
        replaced.DisplayDocumentTitle = false;
        _ = replacedDocument.ToArray();

        // Assert: the entry the builder replaced is restored, the other preference stays
        Assert.False(replacedDocument.ViewerPreferences.DisplayDocTitle);
        Assert.True(replacedDocument.ViewerPreferences.HideToolbar);
    }

    /// <summary>
    ///     Proves that turning the title display off after a save removes only the entry the builder wrote, keeps the
    ///     other viewer preferences, and removes a preferences dictionary the builder created.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_DisplayDocumentTitle_TurnedOffAfterSave_RemovesOwnedEntry()
    {
        // Arrange: one document with viewer preferences of its own, one without
        var kept = TaggedPage(out var withPreferences, out _);
        using var firstDisposer = withPreferences;
        withPreferences.Catalog["ViewerPreferences"] = new PdfDictionary { ["HideToolbar"] = PdfBoolean.True };
        var created = TaggedPage(out var without, out _);
        using var secondDisposer = without;

        // Act: save with the option on, then off
        _ = withPreferences.ToArray();
        _ = without.ToArray();
        Assert.True(((PdfBoolean)((PdfDictionary)withPreferences.Catalog["ViewerPreferences"])["DisplayDocTitle"]).Value);
        Assert.True(without.Catalog.ContainsKey("ViewerPreferences"));
        kept.DisplayDocumentTitle = false;
        created.DisplayDocumentTitle = false;
        _ = withPreferences.ToArray();
        _ = without.ToArray();

        // Assert: the foreign preference stays, ours is gone, and the dictionary we created is gone
        var preferences = Assert.IsType<PdfDictionary>(withPreferences.Catalog["ViewerPreferences"]);
        Assert.False(preferences.ContainsKey("DisplayDocTitle"));
        Assert.True(((PdfBoolean)preferences["HideToolbar"]).Value);
        Assert.False(without.Catalog.ContainsKey("ViewerPreferences"));
    }

    /// <summary>
    ///     Proves that removing identifiers after a save rewrites the ID tree the builder wrote, and removing every
    ///     one removes the tree and retires its objects.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_IdTree_AllIdsRemovedAfterSave_RemovedAndRetired()
    {
        // Arrange: a document whose elements have identifiers, saved
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        using var first = builder.BeginElement(PdfStandardStructureType.Div);
        using var second = builder.BeginElement(PdfStandardStructureType.Div);
        first.Id = "a";
        second.Id = "b";
        first.End();
        second.End();
        _ = document.ToArray();
        var oldTree = Assert.IsType<PdfReference>(Root(document)["IDTree"]);
        Assert.IsType<PdfDictionary>(document.GetObject(oldTree.Id));

        // Act: remove one identifier, then the other, saving each time
        first.Id = null;
        _ = document.ToArray();
        var names = Assert.IsType<PdfArray>(Assert.IsType<PdfDictionary>(document.Resolve(Root(document)["IDTree"]))["Names"]);
        Assert.Equal(["b"], names.Where(item => item is PdfString).Select(item => ((PdfString)item).ToText()));
        second.Id = null;
        _ = document.ToArray();

        // Assert: no tree is left in the root, and its objects are retired
        Assert.False(Root(document).ContainsKey("IDTree"));
        Assert.IsType<PdfNull>(document.GetObject(oldTree.Id));
    }

    /// <summary>
    ///     Proves that an ID tree that the builder did not write is left alone when it adds elements without
    ///     identifiers.
    /// </summary>
    [Fact]
    public void PdfStructureBuilder_IdTree_ForeignTree_Kept()
    {
        // Arrange: a saved document with an ID tree, opened again
        byte[] saved;
        using (var built = PdfDocument.Create())
        {
            using var element = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);
            element.Id = "f";
            element.End();
            saved = built.ToArray();
        }

        // Act: append an element without an identifier and save
        using var opened = PdfDocument.Open(saved);
        opened.StructureBuilder.BeginElement(PdfStandardStructureType.P).End();
        _ = opened.ToArray();

        // Assert: the tree of the file is still there
        var names = Assert.IsType<PdfArray>(Assert.IsType<PdfDictionary>(opened.Resolve(Root(opened)["IDTree"]))["Names"]);
        Assert.Equal("f", ((PdfString)names[0]).ToText());
    }
}

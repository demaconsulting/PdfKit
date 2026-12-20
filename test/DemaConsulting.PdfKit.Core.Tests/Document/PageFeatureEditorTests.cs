using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the <see cref="PageFeatureEditor"/> class: the outline items, form fields, structure, and
///     document information that travel with imported pages, and what a removed page leaves behind.
/// </summary>
/// <remarks>
///     The documents are built with the public API and saved and opened again, so the source is read from a real file
///     and the result is read back by the public readers. The importer and the structure bookkeeping are documented
///     dependencies used as they are.
/// </remarks>
public class PageFeatureEditorTests
{
    /// <summary>
    ///     An outline item to build: a title, the page it leads to (or none), and its children.
    /// </summary>
    /// <param name="Title">The title.</param>
    /// <param name="Page">The page index the item leads to, or null.</param>
    /// <param name="Kids">The children.</param>
    private sealed record Item(string Title, int? Page, params Item[] Kids);

    /// <summary>
    ///     Proves that items that lead to imported pages are appended with explicit destinations to the page copies,
    ///     that an item that leads elsewhere is dropped, and that the links and counts are right.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Outlines_KeepsItemsOfImportedPages()
    {
        // Arrange: three pages with outline Ch1 (page 0) { S1 (page 1), S2 (page 2) } and Ch2 (page 2)
        using var source = Reopen(BuildOutlinedDocument(3, new Item("Ch1", 0, new Item("S1", 1), new Item("S2", 2)), new Item("Ch2", 2)));
        using var target = PdfDocument.Create();

        // Act: import pages 0 and 1
        var pages = target.ImportPages(source, [0, 1]);

        // Assert: Ch1 with S1 only; Ch2 is gone; destinations lead to the copies
        var root = OutlineRoot(target);
        var first = Assert.IsType<PdfDictionary>(target.Resolve(root["First"]));
        Assert.Equal(root["First"], root["Last"]);
        Assert.Equal(2, Assert.IsType<PdfInteger>(root["Count"]).Value);
        Assert.Equal("Ch1", ItemTitle(first));
        Assert.False(first.ContainsKey("Next"));
        Assert.Equal(1, Assert.IsType<PdfInteger>(first["Count"]).Value);
        Assert.Equal(pages[0].ObjectId, Assert.IsType<PdfReference>(Assert.IsType<PdfArray>(first["Dest"])[0]).Id);
        var child = Assert.IsType<PdfDictionary>(target.Resolve(first["First"]));
        Assert.Equal("S1", ItemTitle(child));
        Assert.Equal(first.Get("First"), first["Last"]);
        Assert.Equal(pages[1].ObjectId, Assert.IsType<PdfReference>(Assert.IsType<PdfArray>(child["Dest"])[0]).Id);
        Assert.Equal(root["First"], child["Parent"]);
    }

    /// <summary>
    ///     Proves that an item whose destination is not imported stays as a plain item without a destination when it
    ///     has kept descendants.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Outlines_ParentOfKeptKidsStaysPlain()
    {
        // Arrange: a chapter on page 0 with a section on page 1
        using var source = Reopen(BuildOutlinedDocument(2, new Item("Chapter", 0, new Item("Section", 1))));
        using var target = PdfDocument.Create();

        // Act: import page 1 only
        target.ImportPages(source, [1]);

        // Assert: the chapter has no destination and holds the section
        var chapter = Assert.IsType<PdfDictionary>(target.Resolve(OutlineRoot(target)["First"]));
        Assert.Equal("Chapter", ItemTitle(chapter));
        Assert.False(chapter.ContainsKey("Dest"));
        Assert.Equal("Section", ItemTitle(Assert.IsType<PdfDictionary>(target.Resolve(chapter["First"]))));
    }

    /// <summary>
    ///     Proves that a named destination and a GoTo action are resolved to explicit destinations, and that an action
    ///     that is not GoTo is kept.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Outlines_NamedAndActionDestinationsResolved()
    {
        // Arrange: items with a named destination, a GoTo action to a name, and a URI action
        byte[] bytes;
        using (var built = PdfDocument.Create())
        {
            var page = built.AddPage(PdfPageSize.A4);
            built.Catalog["Dests"] = new PdfDictionary { ["chap"] = new PdfArray([new PdfReference(page.ObjectId!.Value), new PdfName("Fit")]) };
            var root = new PdfDictionary { ["Type"] = new PdfName("Outlines") };
            var rootReference = built.AddObject(root);
            var items = new List<PdfReference>
            {
                built.AddObject(new PdfDictionary { ["Title"] = PdfString.FromText("Named"), ["Dest"] = new PdfName("chap") }),
                built.AddObject(new PdfDictionary
                {
                    ["Title"] = PdfString.FromText("Action"),
                    ["A"] = new PdfDictionary { ["S"] = new PdfName("GoTo"), ["D"] = new PdfName("chap") },
                }),
                built.AddObject(new PdfDictionary
                {
                    ["Title"] = PdfString.FromText("Web"),
                    ["A"] = new PdfDictionary { ["S"] = new PdfName("URI"), ["URI"] = PdfString.FromText("https://example.com") },
                }),
            };
            Link(built, rootReference, root, items);
            built.Catalog["Outlines"] = rootReference;
            bytes = built.ToArray();
        }

        using var source = PdfDocument.Open(bytes);
        using var target = PdfDocument.Create();

        // Act
        var pages = target.ImportPages(source, [0]);

        // Assert: explicit destinations for the first two, the URI action kept
        var named = Assert.IsType<PdfDictionary>(target.Resolve(OutlineRoot(target)["First"]));
        var action = Assert.IsType<PdfDictionary>(target.Resolve(named["Next"]));
        var web = Assert.IsType<PdfDictionary>(target.Resolve(action["Next"]));
        Assert.Equal(pages[0].ObjectId, Assert.IsType<PdfReference>(Assert.IsType<PdfArray>(named["Dest"])[0]).Id);
        Assert.Equal(pages[0].ObjectId, Assert.IsType<PdfReference>(Assert.IsType<PdfArray>(action["Dest"])[0]).Id);
        Assert.False(action.ContainsKey("A"));
        Assert.Equal("URI", Assert.IsType<PdfName>(Assert.IsType<PdfDictionary>(web["A"])["S"]).Value);
        Assert.Equal(3, Assert.IsType<PdfInteger>(OutlineRoot(target)["Count"]).Value);
    }

    /// <summary>
    ///     Proves that imported items follow the target's own items and can be grouped under one new item with a title.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Outlines_AppendedAfterOwnItemsUnderTitle()
    {
        // Arrange: a target with one outline item, and a source with one
        using var source = Reopen(BuildOutlinedDocument(1, new Item("Imported", 0)));
        using var target = BuildOutlinedDocument(1, new Item("Own", 0));

        // Act
        target.ImportPages(source, [0], new PdfImportOptions { OutlineTitle = "From source" });

        // Assert: Own, then the group holding Imported; links and counts cover both
        var root = OutlineRoot(target);
        var own = Assert.IsType<PdfDictionary>(target.Resolve(root["First"]));
        var group = Assert.IsType<PdfDictionary>(target.Resolve(own["Next"]));
        Assert.Equal("Own", ItemTitle(own));
        Assert.Equal("From source", ItemTitle(group));
        Assert.Equal(root["Last"], own["Next"]);
        Assert.Equal(root["First"], group["Prev"]);
        Assert.False(group.ContainsKey("Next"));
        Assert.Equal("Imported", ItemTitle(Assert.IsType<PdfDictionary>(target.Resolve(group["First"]))));
        Assert.Equal(3, Assert.IsType<PdfInteger>(root["Count"]).Value);
    }

    /// <summary>
    ///     Proves that the outline is not imported when the option is off.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Outlines_OptionOff_NothingImported()
    {
        // Arrange
        using var source = Reopen(BuildOutlinedDocument(1, new Item("Item", 0)));
        using var target = PdfDocument.Create();

        // Act
        target.ImportPages(source, [0], new PdfImportOptions { ImportOutlines = false });

        // Assert
        Assert.False(target.Catalog.ContainsKey("Outlines"));
    }

    /// <summary>
    ///     Proves that fields whose widgets are on imported pages come with their parent fields, only with the kids
    ///     that were imported, and that fields of other pages stay behind.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Forms_BringsFieldsWithParentsAndImportedKids()
    {
        // Arrange: a text field on page 0, a radio group with widgets on pages 0 and 1, a text field on page 1
        using var source = Reopen(BuildFormDocument());
        using var target = PdfDocument.Create();

        // Act: import page 0
        target.ImportPages(source, [0]);

        // Assert: Name and the radio group with one kid; Other is not imported
        var fields = Fields(target);
        Assert.Equal(["Name", "Group"], fields.Select(FieldName));
        var group = fields[1];
        var kids = Assert.IsType<PdfArray>(group["Kids"]);
        var kid = Assert.IsType<PdfDictionary>(target.Resolve(Assert.Single(kids)));
        Assert.Equal(target.Catalog.Get<PdfDictionary>("AcroForm", target)!.Get<PdfArray>("Fields", target)![1], kid["Parent"]);
        Assert.Equal("Btn", Assert.IsType<PdfName>(group["FT"]).Value);
        Assert.Equal(target.Pages[0].ObjectId, Assert.IsType<PdfReference>(kid["P"]).Id);
        var form = target.Catalog.Get<PdfDictionary>("AcroForm", target)!;
        Assert.Contains("Helv", form.Get<PdfDictionary>("DR", target)!.Get<PdfDictionary>("Font", target)!.Keys.Select(key => key.Value));
        Assert.Equal("/Helv 10 Tf 0 g", Assert.IsType<PdfString>(form["DA"]).ToText());
    }

    /// <summary>
    ///     Proves that a field whose name the target's form already uses is renamed by a numeric suffix, and that the
    ///     default appearance of the source is given to a field that has none when the target's differs.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Forms_NameCollision_RenamedWithSuffix()
    {
        // Arrange: a source with Name, imported into a target that already imported it once
        using var source = Reopen(BuildFormDocument());
        using var target = PdfDocument.Create();
        target.ImportPages(source, [0]);

        // Act: import the same page again, from a source with another default appearance
        using var other = Reopen(BuildFormDocument("/Cour 12 Tf 0 g"));
        target.ImportPages(other, [0]);
        target.ImportPages(other, [0]);

        // Assert: unique names; the later fields carry their own default appearance
        var names = Fields(target).Select(FieldName).ToList();
        Assert.Equal(["Name", "Group", "Name_2", "Group_2", "Name_3", "Group_3"], names);
        Assert.Equal("/Cour 12 Tf 0 g", Assert.IsType<PdfString>(Fields(target)[2]["DA"]).ToText());
    }

    /// <summary>
    ///     Proves that a page listed twice in one import gets widgets of its own in each copy, each referring to its
    ///     own page, with distinct fields (the second set renamed).
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Forms_SamePageTwice_EachCopyHasOwnWidgetsAndFields()
    {
        // Arrange
        using var source = Reopen(BuildFormDocument());
        using var target = PdfDocument.Create();

        // Act: import page 0 twice in one call
        var pages = target.ImportPages(source, [0, 0]);

        // Assert: the widgets are different objects and each refers to its own page
        var first = Assert.IsType<PdfArray>(pages[0].Dictionary["Annots"]);
        var second = Assert.IsType<PdfArray>(pages[1].Dictionary["Annots"]);
        Assert.Equal(2, first.Count);
        Assert.Equal(2, second.Count);
        for (var index = 0; index < 2; index++)
        {
            Assert.NotEqual(Assert.IsType<PdfReference>(first[index]).Id, Assert.IsType<PdfReference>(second[index]).Id);
            Assert.Equal(pages[0].ObjectId, Assert.IsType<PdfReference>(Assert.IsType<PdfDictionary>(target.Resolve(first[index]))["P"]).Id);
            Assert.Equal(pages[1].ObjectId, Assert.IsType<PdfReference>(Assert.IsType<PdfDictionary>(target.Resolve(second[index]))["P"]).Id);
        }

        // Both sets of fields exist, with distinct names, and each radio group holds the widget of its own page
        var fields = Fields(target);
        Assert.Equal(["Name", "Group", "Name_2", "Group_2"], fields.Select(FieldName));
        Assert.Equal(first[0], Assert.IsType<PdfReference>(target.Catalog.Get<PdfDictionary>("AcroForm", target)!.Get<PdfArray>("Fields", target)![0]));
        Assert.Equal(first[1], Assert.Single(Assert.IsType<PdfArray>(fields[1]["Kids"])));
        Assert.Equal(second[1], Assert.Single(Assert.IsType<PdfArray>(fields[3]["Kids"])));
    }
    /// <summary>
    ///     Proves that a signature field is imported empty: its value and appearance are dropped, so the target never
    ///     claims a valid signature.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Forms_SignedSignatureField_ImportedEmpty()
    {
        // Arrange: a signature field with a value and an appearance, and a text field
        using var source = Reopen(BuildFormDocument(signed: true));
        using var target = PdfDocument.Create();

        // Act
        target.ImportPages(source, [1]);

        // Assert: the field stays, without /V and /AP; the other field keeps its appearance
        var signature = Fields(target).Single(field => FieldName(field) == "Sign");
        Assert.Equal("Sig", Assert.IsType<PdfName>(signature["FT"]).Value);
        Assert.False(signature.ContainsKey("V"));
        Assert.False(signature.ContainsKey("AP"));
        Assert.DoesNotContain(target.Pages[0].Dictionary.Get<PdfArray>("Annots", target)!.Select(target.Resolve).OfType<PdfDictionary>(), widget => widget.ContainsKey("V") && widget.Get("FT") is PdfName { Value: "Sig" });
    }

    /// <summary>
    ///     Proves that the widgets stay on their pages but belong to no field when the form option is off.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Forms_OptionOff_NoFieldsImported()
    {
        // Arrange
        using var source = Reopen(BuildFormDocument());
        using var target = PdfDocument.Create();

        // Act
        target.ImportPages(source, [0], new PdfImportOptions { ImportFormFields = false });

        // Assert
        Assert.False(target.Catalog.ContainsKey("AcroForm"));
    }

    /// <summary>
    ///     Proves that the structure of the imported pages becomes elements of the target's tree under a wrapper, that
    ///     subtrees of other pages are pruned, and that the pages read back as usable.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Structure_ImportedPagesUsableUnderWrapper()
    {
        // Arrange: a tagged source of three pages (Document { P page 0, P page 1, P page 2 })
        using var source = Reopen(BuildTaggedDocument(3));
        using var target = PdfDocument.Create();

        // Act: import pages 2 and 0 under a Part element
        target.ImportPages(source, [2, 0], new PdfImportOptions { StructureWrapper = PdfStandardStructureType.Part });
        using var reopened = Reopen(target);

        // Assert: Part { Document { P, P } } reads back, the pages are usable, and the text is in the source's logical order (not the order of the import)
        var logical = PdfLogicalStructure.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(logical.IsTagged);
        Assert.All(logical.Pages, page => Assert.True(page.IsUsable));
        Assert.All(logical.Pages, page => Assert.Equal(1.0, page.Coverage.TextCoverage));
        var part = Assert.Single(logical.Elements);
        Assert.Equal("Part", part.Type.Value);
        Assert.Equal("Page 1 Page 3", string.Join(' ', part.Children.Single().Children.Select(child => child.GetText())));
        Assert.Equal(2, logical.Tree.ElementCount - 2);
        Assert.True(reopened.Catalog.Get<PdfDictionary>("MarkInfo", reopened)!.Get<PdfBoolean>("Marked", reopened)!.Value);
    }

    /// <summary>
    ///     Proves that structure is appended to a tagged target without losing its own, with keys that do not collide,
    ///     and that the annotation of an imported page keeps its element.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Structure_AppendsToExistingTreeWithAnnotations()
    {
        // Arrange: a tagged target page, and a tagged source page with a link annotation in a Link element
        using var target = BuildTaggedDocument(1);
        using var source = Reopen(BuildTaggedDocument(1, withLink: true));

        // Act
        target.ImportPages(source, [0]);
        using var reopened = Reopen(target);

        // Assert: both pages usable; the link annotation is found through its element
        var logical = PdfLogicalStructure.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, logical.Pages.Count);
        Assert.All(logical.Pages, page => Assert.True(page.IsUsable));
        var tree = logical.Tree;
        var link = Assert.Single(tree.EnumerateElements(), element => element.Type.Value == "Link");
        var annotation = reopened.Pages[1].GetAnnotations().Single();
        Assert.Same(link.Dictionary, tree.FindElement(annotation)?.Dictionary);
        var keys = reopened.Pages.Select(page => Assert.IsType<PdfInteger>(page.Dictionary["StructParents"]).Value).ToList();
        Assert.Equal(2, keys.Distinct().Count());
    }

    /// <summary>
    ///     Proves that a custom type the target maps differently is given the standard type the source resolves it to,
    ///     that other entries are added to the role map, and that a class the target defines is renamed.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Structure_RoleMapAndClassConflicts_Resolved()
    {
        // Arrange: the target maps Callout to P and defines class Red; the source maps Callout to Div and Memo to P
        using var target = BuildTaggedDocument(1, customType: ("Callout", PdfStandardStructureType.P), className: "Red");
        using var source = Reopen(BuildTaggedDocument(1, customType: ("Callout", PdfStandardStructureType.Div), className: "Red", extraType: "Memo"));

        // Act
        target.ImportPages(source, [0]);
        using var reopened = Reopen(target);

        // Assert: the imported Callout became Div, Memo is mapped, and the imported class has a new name
        var tree = PdfStructureTreeOf(reopened);
        var imported = tree.EnumerateElements().Where(element => element.Dictionary.Get("S") is PdfName { Value: "Div" } or PdfName { Value: "Memo" }).ToList();
        Assert.Contains(imported, element => element.Type.Value == "Div");
        Assert.Equal("P", tree.RoleMap[new PdfName("Callout")].Value);
        Assert.Equal("P", tree.RoleMap[new PdfName("Memo")].Value);
        var classes = tree.EnumerateElements().SelectMany(element => element.Classes).Select(name => name.Value).Distinct().Order().ToList();
        Assert.Equal(["Red", "Red_2"], classes);
    }

    /// <summary>
    ///     Proves that the structure of a source is left out when the option is off, and when it has none for the
    ///     imported pages.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Structure_OptionOffOrNothingTagged_NoTreeCreated()
    {
        // Arrange: a tagged source, and an untagged one
        using var tagged = Reopen(BuildTaggedDocument(1));
        using var plain = Reopen(BuildOutlinedDocument(1));

        // Act
        using var off = PdfDocument.Create();
        off.ImportPages(tagged, [0], new PdfImportOptions { ImportStructure = false });
        using var untagged = PdfDocument.Create();
        untagged.ImportPages(plain, [0]);

        // Assert: no tree, not marked
        Assert.False(off.Catalog.ContainsKey("StructTreeRoot"));
        Assert.False(untagged.Catalog.ContainsKey("StructTreeRoot"));
        Assert.False(untagged.Catalog.ContainsKey("MarkInfo"));
    }

    /// <summary>
    ///     Proves that the document information and XMP metadata of the source are taken only when the option is on and
    ///     the target has none.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Info_CopiedOnlyWhenRequestedAndTargetHasNone()
    {
        // Arrange: a source with a title, and an empty and a titled target
        using var source = BuildOutlinedDocument(1);
        source.Info.Title = "Source title";
        source.SetXmpMetadata("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"/>");
        using var source2 = Reopen(source);
        using var by_default = PdfDocument.Create();
        using var wanting = PdfDocument.Create();
        using var titled = PdfDocument.Create();
        titled.Info.Title = "Own title";

        // Act
        by_default.ImportPages(source2, [0]);
        wanting.ImportPages(source2, [0], new PdfImportOptions { CopyDocumentInfo = true });
        titled.ImportPages(source2, [0], new PdfImportOptions { CopyDocumentInfo = true });

        // Assert
        Assert.Null(by_default.Info.Title);
        Assert.Equal("Source title", wanting.Info.Title);
        Assert.NotNull(wanting.GetXmpMetadata());
        Assert.Equal("Own title", titled.Info.Title);
    }

    /// <summary>
    ///     Proves that removing a page drops the outline items that lead to it (an item with kept kids stays plain),
    ///     fixing the links and counts.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_RemovePage_Outlines_DropsItemsOfRemovedPage()
    {
        // Arrange: Ch1 (page 0) { S1 (page 1), S2 (page 0) }, Ch2 (page 1)
        using var document = Reopen(BuildOutlinedDocument(2, new Item("Ch1", 0, new Item("S1", 1), new Item("S2", 0)), new Item("Ch2", 1)));

        // Act
        document.RemovePage(1);

        // Assert: Ch1 with S2 only; Ch2 and S1 are gone
        var root = OutlineRoot(document);
        var chapter = Assert.IsType<PdfDictionary>(document.Resolve(root["First"]));
        Assert.Equal(root["First"], root["Last"]);
        Assert.Equal(2, Assert.IsType<PdfInteger>(root["Count"]).Value);
        Assert.Equal(chapter.Get("First"), chapter["Last"]);
        Assert.Equal("S2", ItemTitle(Assert.IsType<PdfDictionary>(document.Resolve(chapter["First"]))));

        // Act: remove the page the chapter and its section lead to
        document.RemovePage(0);

        // Assert: nothing is left, and the root has no items
        Assert.False(OutlineRoot(document).ContainsKey("First"));
        Assert.False(OutlineRoot(document).ContainsKey("Count"));
    }

    /// <summary>
    ///     Proves that a parent item whose own page is removed stays as a plain item while it has kept kids.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_RemovePage_Outlines_ParentWithKeptKidsStaysPlain()
    {
        // Arrange
        using var document = Reopen(BuildOutlinedDocument(2, new Item("Chapter", 0, new Item("Section", 1))));

        // Act
        document.RemovePage(0);

        // Assert
        var chapter = Assert.IsType<PdfDictionary>(document.Resolve(OutlineRoot(document)["First"]));
        Assert.False(chapter.ContainsKey("Dest"));
        Assert.Equal("Section", ItemTitle(Assert.IsType<PdfDictionary>(document.Resolve(chapter["First"]))));
    }

    /// <summary>
    ///     Proves that removing a page takes its widgets out of their fields, and fields and parents left without
    ///     widgets out of the form, while fields with other widgets stay.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_RemovePage_Forms_RemovesFieldsOfRemovedPage()
    {
        // Arrange: Name and Group on page 0 (Group has a second widget on page 1), Other on page 1
        using var document = Reopen(BuildFormDocument());

        // Act: remove page 0
        document.RemovePage(0);

        // Assert: Name is gone; Group stays with its widget of page 1; Other stays
        var fields = Fields(document);
        Assert.Equal(["Group", "Other"], fields.Select(FieldName));
        Assert.Single(Assert.IsType<PdfArray>(fields[0]["Kids"]));

        // Act: remove the last page
        document.RemovePage(0);

        // Assert: no field is left
        Assert.Empty(Fields(document));
    }

    /// <summary>
    ///     Proves that removing a page removes its structure content, prunes the elements left empty, drops the parent
    ///     tree keys, and leaves the other pages usable; and that moving a page changes nothing in the structure.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_RemovePage_Structure_PrunesEmptiedElementsAndKeepsOthersUsable()
    {
        // Arrange: a tagged document of three pages
        using var document = Reopen(BuildTaggedDocument(3));
        var before = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken).Tree.ElementCount;

        // Act: move a page, then remove another
        document.MovePage(0, 2);
        Assert.Equal(before, PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken).Tree.ElementCount);
        document.RemovePage(0);
        using var reopened = Reopen(document);

        // Assert: one paragraph less, two pages, both usable, with their text
        var logical = PdfLogicalStructure.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(before - 1, logical.Tree.ElementCount);
        Assert.Equal(2, logical.Pages.Count);
        Assert.All(logical.Pages, page => Assert.True(page.IsUsable));
        var parentTree = logical.Tree.Dictionary!.Get<PdfDictionary>("ParentTree", reopened)!;
        Assert.NotNull(parentTree);
        Assert.Equal(2, NumberTreeReader.ReadAll(parentTree, reopened, out _).Count);
    }

    /// <summary>
    ///     Proves that the default options import outlines, form fields, and structure but not the document
    ///     information, and that the options are immutable values with a shared default instance.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Options_Defaults_ImportFeaturesButNotInfo()
    {
        // Act
        var options = PdfImportOptions.Default;

        // Assert
        Assert.True(options.ImportOutlines);
        Assert.True(options.ImportFormFields);
        Assert.True(options.ImportStructure);
        Assert.False(options.CopyDocumentInfo);
        Assert.Null(options.OutlineTitle);
        Assert.Null(options.StructureWrapper);
        Assert.Same(options, PdfImportOptions.Default);
    }

    /// <summary>
    ///     Proves that a null options argument means the default options for both import methods.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_NullOptions_UsesDefaults()
    {
        // Arrange
        using var source = BuildOutlinedDocument(1);
        using var target = PdfDocument.Create();

        // Act
        var imported = target.ImportPages(source, [0], null);
        var appended = target.AppendDocument(source, null);

        // Assert: both added their pages with the defaults (a null options value is not an error)
        Assert.Single(imported);
        Assert.Single(appended);
        Assert.Equal(2, target.PageCount);
    }

    /// <summary>
    ///     Proves that the outline is imported to a bounded depth: items nested deeper than the limit are left out
    ///     instead of exhausting the stack.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Outlines_VeryDeepOutline_DepthBounded()
    {
        // Arrange: a chain of 80 nested items that all lead to the one page
        var chain = new Item("Item 80", 0);
        for (var level = 79; level >= 1; level--)
        {
            chain = new Item($"Item {level}", 0, chain);
        }

        using var source = Reopen(BuildOutlinedDocument(1, chain));
        using var target = PdfDocument.Create();

        // Act
        target.ImportPages(source, [0]);

        // Assert: the chain is cut at the depth limit
        var depth = 0;
        var item = Assert.IsType<PdfDictionary>(target.Resolve(OutlineRoot(target)["First"]));
        while (true)
        {
            depth++;
            if (target.Resolve(item.Get("First")) is not PdfDictionary child)
            {
                break;
            }

            item = child;
        }

        Assert.Equal(64, depth);
    }

    /// <summary>
    ///     Proves that an import with structure is refused when the target's structure tree cannot be appended to, and
    ///     works when the structure is left out.
    /// </summary>
    [Fact]
    public void PageFeatureEditor_Import_Structure_UnmergeableTargetTree_RefusedUnlessOff()
    {
        // Arrange: a tagged source, and a target whose structure tree root is a direct dictionary
        using var source = Reopen(BuildTaggedDocument(1));
        using var target = PdfDocument.Create();
        target.Catalog["StructTreeRoot"] = new PdfDictionary { ["Type"] = new PdfName("StructTreeRoot") };

        // Act and assert: the import with structure is refused; without structure the page is imported
        Assert.Throws<InvalidOperationException>(() => target.ImportPages(source, [0]));
        var pages = target.ImportPages(source, [0], new PdfImportOptions { ImportStructure = false });
        Assert.Single(pages);
    }

    // ------------------------------------------------------------------------------------------------------------
    // Fixtures
    // ------------------------------------------------------------------------------------------------------------

    /// <summary>
    ///     Saves a document and opens the result, so the tests read what a file holds.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The opened copy.</returns>
    private static PdfDocument Reopen(PdfDocument document) => PdfDocument.Open(document.ToArray());

    /// <summary>
    ///     Gets the outline root of a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The root dictionary.</returns>
    private static PdfDictionary OutlineRoot(PdfDocument document) =>
        Assert.IsType<PdfDictionary>(document.Resolve(document.Catalog["Outlines"]));

    /// <summary>
    ///     Gets the title of an outline item.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The title.</returns>
    private static string ItemTitle(PdfDictionary item) => Assert.IsType<PdfString>(item["Title"]).ToText();

    /// <summary>
    ///     Gets the top-level fields of a document's form.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The field dictionaries.</returns>
    private static List<PdfDictionary> Fields(PdfDocument document) =>
        [.. Assert.IsType<PdfArray>(document.Resolve(Assert.IsType<PdfDictionary>(document.Resolve(document.Catalog["AcroForm"]))["Fields"]))
            .Select(field => Assert.IsType<PdfDictionary>(document.Resolve(field)))];

    /// <summary>
    ///     Gets the partial name of a field.
    /// </summary>
    /// <param name="field">The field.</param>
    /// <returns>The name.</returns>
    private static string FieldName(PdfDictionary field) => Assert.IsType<PdfString>(field["T"]).ToText();

    /// <summary>
    ///     Reads the structure tree of a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The tree.</returns>
    private static PdfStructureTree PdfStructureTreeOf(PdfDocument document) => PdfStructureTree.Read(document);

    /// <summary>
    ///     Links outline items as the children of a parent, for the fixtures.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="parentReference">The parent's reference.</param>
    /// <param name="parent">The parent.</param>
    /// <param name="items">The children's references.</param>
    private static void Link(PdfDocument document, PdfReference parentReference, PdfDictionary parent, List<PdfReference> items)
    {
        for (var index = 0; index < items.Count; index++)
        {
            var item = (PdfDictionary)document.GetObject(items[index].Id);
            item["Parent"] = parentReference;
            if (index > 0)
            {
                item["Prev"] = items[index - 1];
            }

            if (index < items.Count - 1)
            {
                item["Next"] = items[index + 1];
            }
        }

        parent["First"] = items[0];
        parent["Last"] = items[^1];
    }

    /// <summary>
    ///     Builds a document of blank pages with an outline.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="items">The top-level outline items.</param>
    /// <returns>The document.</returns>
    private static PdfDocument BuildOutlinedDocument(int pageCount, params Item[] items)
    {
        var document = PdfDocument.Create();
        for (var index = 0; index < pageCount; index++)
        {
            document.AddPage(PdfPageSize.A4);
        }

        if (items.Length == 0)
        {
            return document;
        }

        var root = new PdfDictionary { ["Type"] = new PdfName("Outlines") };
        var rootReference = document.AddObject(root);
        Fill(document, rootReference, root, items);
        document.Catalog["Outlines"] = rootReference;
        return document;
    }

    /// <summary>
    ///     Creates the outline items below a parent, recursively, with their destinations and counts.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="parentReference">The parent's reference.</param>
    /// <param name="parent">The parent.</param>
    /// <param name="items">The items to create.</param>
    /// <returns>The number of visible items created, with descendants.</returns>
    private static int Fill(PdfDocument document, PdfReference parentReference, PdfDictionary parent, Item[] items)
    {
        var references = new List<PdfReference>();
        var total = 0;
        foreach (var item in items)
        {
            var dictionary = new PdfDictionary { ["Title"] = PdfString.FromText(item.Title) };
            if (item.Page is { } page)
            {
                dictionary["Dest"] = new PdfArray([new PdfReference(document.Pages[page].ObjectId!.Value), new PdfName("Fit")]);
            }

            var reference = document.AddObject(dictionary);
            references.Add(reference);
            total++;
            if (item.Kids.Length > 0)
            {
                var visible = Fill(document, reference, dictionary, item.Kids);
                dictionary["Count"] = new PdfInteger(visible);
                total += visible;
            }
        }

        Link(document, parentReference, parent, references);
        parent["Count"] = new PdfInteger(total);
        return total;
    }

    /// <summary>
    ///     Builds a two-page form document: Name (a field and widget in one) and Group (a radio group with a widget on
    ///     each page) on page 0, and Other (or a signature field when signed) on page 1.
    /// </summary>
    /// <param name="defaultAppearance">The form's default appearance.</param>
    /// <param name="signed">Whether page 1 holds a signed signature field Sign as well as Other.</param>
    /// <returns>The document.</returns>
    private static PdfDocument BuildFormDocument(string defaultAppearance = "/Helv 10 Tf 0 g", bool signed = false)
    {
        var document = PdfDocument.Create();
        var page0 = document.AddPage(PdfPageSize.A4);
        var page1 = document.AddPage(PdfPageSize.A4);
        var page0Reference = new PdfReference(page0.ObjectId!.Value);
        var page1Reference = new PdfReference(page1.ObjectId!.Value);
        var font = document.AddObject(new PdfDictionary
        {
            ["Type"] = new PdfName("Font"),
            ["Subtype"] = new PdfName("Type1"),
            ["BaseFont"] = new PdfName("Helvetica"),
        });

        static PdfDictionary Widget(PdfReference page, double y, params (string Key, PdfObject Value)[] entries)
        {
            var widget = new PdfDictionary
            {
                ["Type"] = new PdfName("Annot"),
                ["Subtype"] = new PdfName("Widget"),
                ["Rect"] = new PdfArray([new PdfInteger(50), new PdfInteger((long)y), new PdfInteger(150), new PdfInteger((long)y + 20)]),
                ["P"] = page,
            };
            foreach (var (key, value) in entries)
            {
                widget[key] = value;
            }

            return widget;
        }

        var name = Widget(page0Reference, 700, ("FT", new PdfName("Tx")), ("T", PdfString.FromText("Name")), ("V", PdfString.FromText("Ada")));
        var nameReference = document.AddObject(name);
        var group = new PdfDictionary { ["FT"] = new PdfName("Btn"), ["T"] = PdfString.FromText("Group") };
        var groupReference = document.AddObject(group);
        var radio0 = Widget(page0Reference, 650, ("Parent", groupReference), ("AS", new PdfName("Off")));
        var radio1 = Widget(page1Reference, 650, ("Parent", groupReference), ("AS", new PdfName("Off")));
        var radio0Reference = document.AddObject(radio0);
        var radio1Reference = document.AddObject(radio1);
        group["Kids"] = new PdfArray([radio0Reference, radio1Reference]);

        var page1Widgets = new List<PdfObject> { radio1Reference };
        var fields = new List<PdfObject> { nameReference, groupReference };
        if (signed)
        {
            var appearance = document.AddObject(PdfStream.Create("signed"u8, null, new PdfDictionary { ["Type"] = new PdfName("XObject"), ["Subtype"] = new PdfName("Form"), ["BBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(100), new PdfInteger(20)]) }));
            var signature = Widget(
                page1Reference,
                600,
                ("FT", new PdfName("Sig")),
                ("T", PdfString.FromText("Sign")),
                ("V", new PdfDictionary { ["Type"] = new PdfName("Sig"), ["Filter"] = new PdfName("Adobe.PPKLite"), ["Contents"] = PdfString.FromText("sig") }),
                ("AP", new PdfDictionary { ["N"] = appearance }));
            var signatureReference = document.AddObject(signature);
            page1Widgets.Add(signatureReference);
            fields.Add(signatureReference);
        }
        else
        {
            var other = document.AddObject(Widget(page1Reference, 600, ("FT", new PdfName("Tx")), ("T", PdfString.FromText("Other"))));
            page1Widgets.Add(other);
            fields.Add(other);
        }

        page0.Dictionary["Annots"] = new PdfArray([nameReference, radio0Reference]);
        page1.Dictionary["Annots"] = new PdfArray(page1Widgets);
        document.Catalog["AcroForm"] = new PdfDictionary
        {
            ["Fields"] = new PdfArray(fields),
            ["DA"] = PdfString.FromText(defaultAppearance),
            ["DR"] = new PdfDictionary { ["Font"] = new PdfDictionary { ["Helv"] = font } },
        };
        return document;
    }

    /// <summary>
    ///     Builds a tagged document: a Document element with one P per page that shows the text "Page N".
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="withLink">Whether the first page also has a link annotation in a Link element.</param>
    /// <param name="customType">A custom type with its standard role used for the first paragraph, or null.</param>
    /// <param name="className">A class defined and used by the first paragraph, or null.</param>
    /// <param name="extraType">A second custom type, mapped to P, used by an extra element on the first page, or null.</param>
    /// <returns>The document.</returns>
    private static PdfDocument BuildTaggedDocument(
        int pageCount,
        bool withLink = false,
        (string Name, PdfStandardStructureType Role)? customType = null,
        string? className = null,
        string? extraType = null)
    {
        var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        if (className is not null)
        {
            builder.DefineClass(className, new PdfName("Layout"), [KeyValuePair.Create(new PdfName("Placement"), (PdfObject)new PdfName("Block"))]);
        }

        using var root = builder.BeginElement(PdfStandardStructureType.Document);
        for (var index = 0; index < pageCount; index++)
        {
            var page = document.AddPage(PdfPageSize.A4);
            var content = page.BeginContent();
            using var paragraph = index == 0 && customType is { } custom
                ? builder.BeginElement(custom.Name, custom.Role, root)
                : builder.BeginElement(PdfStandardStructureType.P, root);
            if (index == 0 && className is not null)
            {
                paragraph.AddClass(className);
            }

            using (content.Tag(paragraph))
            {
                content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText($"Page {index + 1}").EndText();
            }

            if (index == 0 && extraType is not null)
            {
                using var extra = builder.BeginElement(extraType, PdfStandardStructureType.P, root);
                using (content.Tag(extra))
                {
                    content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 650).ShowText("Extra").EndText();
                }
            }

            if (index == 0 && withLink)
            {
                var annotation = page.AddLinkAnnotation(new PdfRectangle(72, 600, 172, 620), new Uri("https://example.com"));
                using var link = builder.BeginElement(PdfStandardStructureType.Link, root);
                link.AddAnnotation(page, annotation);
            }

            content.Finish();
        }

        return document;
    }
}

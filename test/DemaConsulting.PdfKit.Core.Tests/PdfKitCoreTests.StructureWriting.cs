using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of writing tagged PDF: documents built with the structure builder and the tagging members of
///     the content builder, saved, reopened, and read back with the structure reader.
/// </summary>
/// <remarks>
///     Like the other system tests, each test uses only the public API on whole PDF files. The round trip is the
///     verification: what the caller says about structure is what the step-7a reader returns.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     The embedded font the structure tests draw with: PDF/UA requires embedded fonts, so a document drawn with a
    ///     standard font is not clean for the checker.
    /// </summary>
    private static readonly PdfEmbeddedFont StructureFont = PdfEmbeddedFont.Load(FontFixtures.OpenSans());

    /// <summary>
    ///     Draws a line of text at a position, inside whatever tag or artifact is open.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="x">The horizontal position.</param>
    /// <param name="y">The vertical position.</param>
    /// <param name="text">The text.</param>
    private static void DrawLine(PdfContentBuilder content, double x, double y, string text) =>
        content.BeginText().SetFont(StructureFont, 12).MoveText(x, y).ShowText(text).EndText();

    /// <summary>
    ///     Proves that a table that continues on a second page, with its header row repeated as an artifact and running
    ///     headers and footers as artifacts, reads back as one table without duplicated header text and without the
    ///     artifacts, and that the structure is usable.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureWriting_TableAcrossPages_ReadsBackAsOneTable()
    {
        // Arrange: a heading and the table header and first row on page 1; on page 2 the header repeated as an artifact
        // and the second row; running header and footer on both pages
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        built.Language = "en-US";
        structure.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var first = built.AddPage(PdfPageSize.A4);
        var second = built.AddPage(PdfPageSize.A4);
        using (var document = structure.BeginElement(PdfStandardStructureType.Document))
        {
            using var heading = document.BeginChild(PdfStandardStructureType.H1);
            using var table = document.BeginChild(PdfStandardStructureType.Table);
            using var headerRow = table.BeginChild(PdfStandardStructureType.TR);
            using var nameHeader = headerRow.BeginChild(PdfStandardStructureType.TH);
            using var valueHeader = headerRow.BeginChild(PdfStandardStructureType.TH);
            nameHeader.TableScope = PdfStructureTableScope.Column;
            var content = first.BeginContent();
            using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Header))
            {
                DrawLine(content, 72, 810, "Quarterly report");
            }

            using (content.Tag(heading))
            {
                DrawLine(content, 72, 760, "Results");
            }

            using (content.Tag(nameHeader))
            {
                DrawLine(content, 72, 700, "Name");
            }

            using (content.Tag(valueHeader))
            {
                DrawLine(content, 200, 700, "Value");
            }

            AddRow(table, content, 680, "Alice", "1");
            using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Footer))
            {
                DrawLine(content, 72, 30, "Page 1");
            }

            content.Finish();

            // Page 2: the repeated header row is an artifact; the second row continues the same table element
            content = second.BeginContent();
            using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Header))
            {
                DrawLine(content, 72, 810, "Quarterly report");
            }

            using (content.Artifact(PdfArtifactType.Layout))
            {
                DrawLine(content, 72, 760, "Name");
                DrawLine(content, 200, 760, "Value");
            }

            AddRow(table, content, 740, "Bob", "2");
            using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Footer))
            {
                DrawLine(content, 72, 30, "Page 2");
            }

            content.Finish();
        }

        using var reopened = PdfDocument.Open(built.ToArray());

        // Act: read the tree and the logical structure
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var logical = PdfLogicalStructure.Read(reopened, new PdfLogicalReadingOptions { IncludeArtifacts = true }, TestContext.Current.CancellationToken);
        var table1 = Assert.Single(tree.EnumerateElements(), element => element.StandardType?.Value == "Table");
        var logicalTable = Assert.Single(logical.EnumerateElements(), element => element.StandardType?.Value == "Table");
        var text = logical.Elements[0].GetText();

        // Assert: one table with its rows, usable structure, the table's text spans both pages, no artifact text
        Assert.True(tree.IsTagged);
        Assert.True(tree.IsUsable);
        Assert.Empty(tree.Issues);
        Assert.Equal(["TR", "TR", "TR"], table1.EnumerateElements().Select(row => row.StandardType?.Value));
        Assert.Equal([0, 1], logicalTable.Children.SelectMany(row => row.Children).SelectMany(cell => cell.PageIndexes).Distinct().Order());
        Assert.True(logical.IsUsable);
        Assert.Equal(0, logical.Coverage.UnreferencedLetterCount);
        Assert.Equal(1, CountOccurrences(text, "Name"));
        Assert.Contains("Bob", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Quarterly report", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Page 1", text, StringComparison.Ordinal);
        Assert.Equal(
            [("Pagination", "Header"), ("Layout", null), ("Pagination", "Footer")],
            logical.Pages[1].Artifacts.Select(artifact => (artifact.Type?.Value, artifact.Subtype?.Value)));
        Assert.Contains(logical.Pages[1].Artifacts, artifact => artifact.Text.Contains("Name", StringComparison.Ordinal));
        Assert.Equal("Column", logicalTable.Element.EnumerateElements().First().EnumerateElements().First().TableScope?.Value);
    }

    /// <summary>
    ///     Proves that headings, a list, a figure with an alternate description, and a link with an object reference
    ///     round-trip: types, attributes, identifiers, classes, the way back from the annotation to its element, and a
    ///     checker with nothing to report.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureWriting_HeadingsListFigureLink_RoundTrip()
    {
        // Arrange: a one-page document with every kind of element, written as PDF/UA-identified
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        built.Language = "en-US";
        structure.EnablePdfUa("Guide");
        structure.DefineClass("Wide", new PdfName("Layout"), [KeyValuePair.Create(new PdfName("Placement"), (PdfObject)new PdfName("Block"))]);
        var page = built.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        using (var document = structure.BeginElement(PdfStandardStructureType.Document))
        {
            using var title = document.BeginChild(PdfStandardStructureType.H1);
            title.Id = "title";
            title.AddClass("Wide");
            using (content.Tag(title))
            {
                DrawLine(content, 72, 760, "Guide");
            }

            using var list = document.BeginChild(PdfStandardStructureType.L);
            list.ListNumbering = PdfStructureListNumbering.Decimal;
            using var item = list.BeginChild(PdfStandardStructureType.LI);
            using var label = item.BeginChild(PdfStandardStructureType.Lbl);
            using var body = item.BeginChild(PdfStandardStructureType.LBody);
            using (content.Tag(label))
            {
                DrawLine(content, 72, 720, "1.");
            }

            using (content.Tag(body))
            {
                DrawLine(content, 90, 720, "First step");
            }

            using var figure = document.BeginChild(PdfStandardStructureType.Figure);
            figure.AlternateDescription = "A blue square";
            figure.BoundingBox = new PdfRectangle(72, 600, 152, 680);
            using (content.Tag(figure))
            {
                content.Rectangle(72, 600, 80, 80).Fill();
            }

            using var paragraph = document.BeginChild(PdfStandardStructureType.P);
            using var link = paragraph.BeginChild(PdfStandardStructureType.Link);
            var annotation = page.AddLinkAnnotation(new PdfRectangle(72, 560, 140, 574), new Uri("https://example.com/"), "Example site");
            using (content.Tag(link))
            {
                DrawLine(content, 72, 562, "Example");
            }

            link.AddAnnotation(page, annotation);
        }

        content.Finish();
        using var reopened = PdfDocument.Open(built.ToArray());

        // Act: read back
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var elements = tree.EnumerateElements().ToList();
        var linked = PdfStructureContent.Link(tree, reopened.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var linkElement = Assert.Single(elements, element => element.StandardType?.Value == "Link");
        var annotationRead = Assert.Single(reopened.Pages[0].GetAnnotations());

        // Assert: types in order, attributes, identifiers, links in both directions, usable, nothing for the checker
        Assert.Equal(["Document", "H1", "L", "LI", "Lbl", "LBody", "Figure", "P", "Link"], elements.Select(element => element.StandardType?.Value));
        Assert.Equal("A blue square", elements[6].AlternateDescription);
        Assert.Equal(new PdfRectangle(72, 600, 152, 680), elements[6].BoundingBox);
        Assert.Equal("Decimal", elements[2].ListNumbering.Value);
        Assert.Equal("Block", elements[1].Placement.Value);
        Assert.Equal(["Wide"], elements[1].Classes.Select(name => name.Value));
        Assert.Same(elements[1], tree.FindById("title"));
        Assert.Equal("en-US", elements[4].EffectiveLanguage);
        Assert.Equal(2, linkElement.Kids.Count);
        Assert.IsType<PdfMarkedContentReference>(linkElement.Kids[0]);
        Assert.IsType<PdfObjectReference>(linkElement.Kids[1]);
        Assert.Same(linkElement, tree.FindElement(annotationRead));
        Assert.Same(annotationRead.Dictionary, Assert.Single(linked.GetAnnotations(linkElement)).Dictionary);
        Assert.Equal("Example", linked.GetText(linkElement).Trim());
        Assert.True(tree.IsUsable);
        Assert.Empty(tree.Issues);
        Assert.Equal(0, linked.Coverage.UnreferencedLetterCount);
        Assert.Equal(0, linked.Coverage.UnreferencedImageCount);
        Assert.Equal("S", Assert.IsType<PdfName>(reopened.Pages[0].Dictionary["Tabs"]).Value);
        Assert.Empty(PdfUaChecker.Check(reopened));
    }

    /// <summary>
    ///     Proves that content of a form XObject tagged in the form's own content builder is linked through a
    ///     marked-content reference with the form's stream, found again through the form's own parent tree key.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureWriting_FormXObjectContent_LinkedThroughStream()
    {
        // Arrange: a form with a tagged paragraph, painted on a page whose guard demands tags
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        structure.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var page = built.AddPage(PdfPageSize.A4);
        var form = built.CreateFormXObject(new PdfRectangle(0, 0, 200, 40));
        using var document = structure.BeginElement(PdfStandardStructureType.Document);
        using var paragraph = document.BeginChild(PdfStandardStructureType.P);
        var formContent = form.BeginContent();
        using (formContent.Tag(paragraph))
        {
            DrawLine(formContent, 4, 10, "From a form");
        }

        formContent.Finish();
        var content = page.BeginContent();
        content.DrawForm(form, 72, 700);
        content.Finish();
        paragraph.End();
        document.End();
        using var reopened = PdfDocument.Open(built.ToArray());

        // Act: read back
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var element = Assert.Single(tree.EnumerateElements(), item => item.StandardType?.Value == "P");
        var reference = Assert.IsType<PdfMarkedContentReference>(Assert.Single(element.Kids));
        var linked = PdfStructureContent.Link(tree, reopened.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the reference names the form and the page, and the letters of the form belong to the paragraph
        Assert.False(reference.IsInPageContent);
        Assert.NotNull(reference.StreamId);
        Assert.Equal(0, reference.Page?.Index);
        Assert.Same(element, tree.FindElement(Assert.IsType<PdfStream>(reopened.GetObject(reference.StreamId.Value)), 0));
        Assert.Equal("From a form", linked.GetText(element).Trim());
        Assert.Equal(0, linked.Coverage.UnreferencedLetterCount);
        Assert.True(tree.IsUsable);
    }

    /// <summary>
    ///     Proves that a type of your own is written under its own name, mapped to a standard type in the role map, and
    ///     read back with the standard type and the marked-content tag of its own name.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureWriting_CustomTypeWithRoleMap_ReadsBackAsStandardType()
    {
        // Arrange: a Callout mapped to Div, holding a paragraph
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        var structure = built.StructureBuilder;
        var content = page.BeginContent();
        using (var callout = structure.BeginElement("Callout", PdfStandardStructureType.Div))
        {
            using var inner = callout.BeginChild("Callout", PdfStandardStructureType.Div);
            using (content.Tag(inner))
            {
                DrawLine(content, 72, 700, "Careful");
            }
        }

        content.Finish();
        using var reopened = PdfDocument.Open(built.ToArray());

        // Act
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var elements = tree.EnumerateElements().ToList();

        // Assert: the role map and the elements read back, and the content carries the custom tag
        Assert.Equal("Div", tree.RoleMap[new PdfName("Callout")].Value);
        Assert.Equal([("Callout", "Div"), ("Callout", "Div")], elements.Select(element => (element.Type.Value, element.StandardType?.Value ?? string.Empty)));
        Assert.Contains("/Callout <</MCID 0>> BDC", System.Text.Encoding.Latin1.GetString(reopened.Pages[0].GetContentData()), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that tagged pages are appended to an opened document in an incremental update: the original bytes are
    ///     unchanged, the tree has the old and the new elements, and the new keys continue after the old ones.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureWriting_IncrementalAppend_KeepsOriginalAndAddsPage()
    {
        // Arrange: a saved tagged one-page document, opened again and given a second tagged page
        byte[] original;
        using (var built = PdfDocument.Create())
        {
            var page = built.AddPage(PdfPageSize.A4);
            var content = page.BeginContent();
            using (var document = built.StructureBuilder.BeginElement(PdfStandardStructureType.Document))
            {
                using var paragraph = document.BeginChild(PdfStandardStructureType.P);
                using (content.Tag(paragraph))
                {
                    DrawLine(content, 72, 700, "Original");
                }
            }

            content.Finish();
            original = built.ToArray();
        }

        using var opened = PdfDocument.Open(original);
        var second = opened.AddPage(PdfPageSize.A4);
        var secondContent = second.BeginContent();
        using (var section = opened.StructureBuilder.BeginElement(PdfStandardStructureType.Sect))
        {
            using var paragraph = section.BeginChild(PdfStandardStructureType.P);
            using (secondContent.Tag(paragraph))
            {
                DrawLine(secondContent, 72, 700, "Added");
            }
        }

        secondContent.Finish();

        // Act: save incrementally and read back
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(updated);
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var firstLinked = PdfStructureContent.Link(tree, reopened.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var secondLinked = PdfStructureContent.Link(tree, reopened.Pages[1], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the original is a prefix, two revisions, both pages linked, keys after the original's
        Assert.True(updated.AsSpan().StartsWith(original));
        Assert.Equal(2, reopened.Revisions.Count);
        Assert.Equal(["Document", "P", "Sect", "P"], tree.EnumerateElements().Select(element => element.StandardType?.Value));
        Assert.Equal(2, tree.ParentTreeNextKey);
        Assert.Equal("Original", firstLinked.GetText(tree.Children[0]).Trim());
        Assert.Equal("Added", secondLinked.GetText(tree.Children[1]).Trim());
        Assert.True(tree.IsUsable);
        Assert.Empty(tree.Issues);
    }

    /// <summary>
    ///     Proves that a second save of the same document, and a document with many tagged pages whose parent tree needs
    ///     intermediate nodes, both read back completely: every page's content finds its element.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureWriting_ManyPagesSavedTwice_ParentTreeComplete()
    {
        // Arrange: 70 pages, one tagged paragraph each, under one document element
        using var built = PdfDocument.Create();
        using (var document = built.StructureBuilder.BeginElement(PdfStandardStructureType.Document))
        {
            for (var index = 0; index < 70; index++)
            {
                var page = built.AddPage(PdfPageSize.A4);
                var content = page.BeginContent();
                using var paragraph = document.BeginChild(PdfStandardStructureType.P);
                using (content.Tag(paragraph))
                {
                    DrawLine(content, 72, 700, "Paragraph " + index);
                }

                content.Finish();
            }
        }

        // Act: save twice (the second save reuses the parent tree objects) and read the second back
        _ = built.ToArray();
        using var reopened = PdfDocument.Open(built.ToArray());
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var found = reopened.Pages.Select(page => tree.FindElement(page, 0)).ToList();

        // Assert: every page's first marked content leads to its own paragraph
        Assert.Equal(70, tree.ParentTreeNextKey);
        Assert.All(found, element => Assert.Equal("P", element?.StandardType?.Value));
        Assert.Equal(70, found.Distinct().Count());
        Assert.Empty(tree.Issues);
    }

    /// <summary>
    ///     Proves that the checker reports the common structural problems of a poorly tagged document: untagged content,
    ///     a figure without a description, a cell outside a row, a missing language, title, and identification.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureWriting_PdfUaChecker_ReportsCommonProblems()
    {
        // Arrange: a tagged page with untagged text, a figure without Alt, and a cell directly under the document
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        using (var document = built.StructureBuilder.BeginElement(PdfStandardStructureType.Document))
        {
            using var figure = document.BeginChild(PdfStandardStructureType.Figure);
            using var cell = document.BeginChild(PdfStandardStructureType.TD);
            using (content.Tag(figure))
            {
                content.Rectangle(72, 600, 80, 80).Fill();
            }

            using (content.Tag(cell))
            {
                DrawLine(content, 72, 500, "Cell");
            }

            DrawLine(content, 72, 400, "Untagged");
        }

        content.Finish();
        using var reopened = PdfDocument.Open(built.ToArray());

        // Act
        var kinds = PdfUaChecker.Check(reopened).Select(issue => issue.Kind).ToList();

        // Assert
        Assert.Contains(PdfUaIssueKind.UntaggedContent, kinds);
        Assert.Contains(PdfUaIssueKind.MissingAlternateDescription, kinds);
        Assert.Contains(PdfUaIssueKind.TableStructure, kinds);
        Assert.Contains(PdfUaIssueKind.MissingLanguage, kinds);
        Assert.Contains(PdfUaIssueKind.MissingTitle, kinds);
        Assert.Contains(PdfUaIssueKind.MissingPdfUaIdentification, kinds);
        Assert.DoesNotContain(PdfUaIssueKind.NotTagged, kinds);
    }
    /// <summary>
    ///     Adds a table row of two cells that is tagged on a page.
    /// </summary>
    /// <param name="table">The table element.</param>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="y">The vertical position.</param>
    /// <param name="name">The text of the first cell.</param>
    /// <param name="value">The text of the second cell.</param>
    private static void AddRow(PdfStructureElementBuilder table, PdfContentBuilder content, double y, string name, string value)
    {
        using var row = table.BeginChild(PdfStandardStructureType.TR);
        using var nameCell = row.BeginChild(PdfStandardStructureType.TD);
        using var valueCell = row.BeginChild(PdfStandardStructureType.TD);
        using (content.Tag(nameCell))
        {
            DrawLine(content, 72, y, name);
        }

        using (content.Tag(valueCell))
        {
            DrawLine(content, 200, y, value);
        }
    }

    /// <summary>
    ///     Counts the non-overlapping occurrences of a text.
    /// </summary>
    /// <param name="text">The text to search.</param>
    /// <param name="value">The text to find.</param>
    /// <returns>The number of occurrences.</returns>
    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    /// <summary>
    ///     Proves through the public API that the caller chooses what happens to content drawn outside any tag or
    ///     artifact: allowed, reported as an issue, or refused, with tagged content and artifacts accepted under every handling.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureWriting_UntaggedContent_AllowReportThrow_HandledAsChosen()
    {
        // Arrange: a page, a paragraph element, and the default handling
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        built.Language = "en";
        var page = built.AddPage(PdfPageSize.A4);
        using var paragraph = structure.BeginElement(PdfStandardStructureType.P);
        Assert.Equal(PdfUntaggedContentHandling.Allow, structure.UntaggedContent);

        // Act and assert: allow draws without a record
        var allowed = page.BeginContent();
        DrawLine(allowed, 72, 700, "Allowed");
        allowed.Finish();
        Assert.Empty(structure.UntaggedContentIssues);

        // Report records the drawing, with the kind and the page, and still draws
        structure.UntaggedContent = PdfUntaggedContentHandling.Report;
        var reported = page.BeginContent();
        DrawLine(reported, 72, 680, "Reported");
        reported.Finish();
        var issue = Assert.Single(structure.UntaggedContentIssues);
        Assert.Equal((PdfUaIssueKind.UntaggedContent, 0), (issue.Kind, issue.PageIndex));

        // Throw refuses drawing outside a tag or artifact, and accepts content inside either
        structure.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var refused = page.BeginContent();
        using (refused.Tag(paragraph))
        {
            DrawLine(refused, 72, 660, "Tagged");
        }

        using (refused.Artifact())
        {
            DrawLine(refused, 72, 640, "Artifact");
        }

        refused.BeginText().SetFont(PdfStandardFont.Helvetica, 12);
        Assert.Throws<InvalidOperationException>(() => refused.ShowText("Untagged"));
    }
}

using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.StructureWriting;

/// <summary>
///     Subsystem tests for the StructureWriting subsystem: writing the logical structure of a tagged PDF, the
///     bookkeeping that completes it at save, and the PDF/UA helpers.
/// </summary>
/// <remarks>
///     Documents are built with the structure builder together with the content builder, pages, annotations, forms, and
///     writers of the Content, Document, and Writing subsystems, and read back with the Structure subsystem's reader.
///     These are the subsystem's documented dependencies; nothing is mocked.
/// </remarks>
public class StructureWritingSubsystemTests
{
    /// <summary>
    ///     The embedded font the tests draw with: PDF/UA requires embedded fonts, so a document drawn with a standard font
    ///     is not clean for the checker.
    /// </summary>
    private static readonly PdfEmbeddedFont TestFont = PdfEmbeddedFont.Load(FontFixtures.OpenSans());

    /// <summary>
    ///     Draws a line of text.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="text">The text.</param>
    private static void Line(PdfContentBuilder content, string text) =>
        content.BeginText().SetFont(TestFont, 12).MoveText(72, 700).ShowText(text).EndText();

    /// <summary>
    ///     Proves that a document built with elements, pages, links, and a tagged form is complete after a save: the
    ///     reader finds every element, every content reference, and the way back from content to element, with a clean
    ///     checker.
    /// </summary>
    [Fact]
    public void StructureWritingSubsystem_BuiltDocument_ReaderFindsElementsContentAndLinks()
    {
        // Arrange: a paragraph on a page, a link, and a figure label that is a tagged form
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        structure.Language = "en";
        structure.EnablePdfUa("Subsystem test");
        var page = built.AddPage(PdfPageSize.A4);
        var form = built.CreateFormXObject(new PdfRectangle(0, 0, 100, 20));
        using (var document = structure.BeginElement(PdfStandardStructureType.Document))
        {
            using var paragraph = document.BeginChild(PdfStandardStructureType.P);
            using var link = paragraph.BeginChild(PdfStandardStructureType.Link);
            using var note = document.BeginChild(PdfStandardStructureType.Note);
            var formContent = form.BeginContent();
            using (formContent.Tag(note))
            {
                formContent.BeginText().SetFont(TestFont, 10).MoveText(2, 5).ShowText("Form note").EndText();
            }

            formContent.Finish();
            var content = page.BeginContent();
            using (content.Tag(link))
            {
                Line(content, "Link text");
            }

            link.AddAnnotation(page, page.AddLinkAnnotation(new PdfRectangle(72, 695, 140, 712), new Uri("https://example.com/"), "Example"));
            content.DrawForm(form, 72, 600);
            content.Finish();
        }

        using var reopened = PdfDocument.Open(built.ToArray());

        // Act
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var linked = PdfStructureContent.Link(tree, reopened.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var noteElement = Assert.Single(tree.EnumerateElements(), element => element.StandardType?.Value == "Note");

        // Assert: both content references resolve to letters of their elements, nothing is unreferenced or reported
        Assert.True(tree.IsUsable);
        Assert.Equal(3, tree.ContentReferenceCount);
        Assert.Equal("Form note", linked.GetText(noteElement).Trim());
        Assert.Equal(0, linked.Coverage.UnreferencedLetterCount);
        Assert.Empty(linked.UnreferencedAnnotations);
        Assert.Empty(PdfUaChecker.Check(reopened));
    }

    /// <summary>
    ///     Proves that the structure of pages imported into a document that is already tagged is appended to its tree
    ///     with keys that do not collide with its own, that the builder keeps tagging afterwards, and that the reader
    ///     finds every element and every page usable after a save.
    /// </summary>
    [Fact]
    public void StructureWritingSubsystem_ImportedStructure_AppendedToTaggedTarget_ReaderFindsElements()
    {
        // Arrange: a tagged target page, and a saved tagged source page
        using var target = TaggedDocument("Own text");
        using var source = PdfDocument.Open(TaggedDocument("Imported text").ToArray());

        // Act: import the source page, then tag a third page with the builder of the target
        target.ImportPages(source, [0]);
        var page = target.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        using (var paragraph = target.StructureBuilder.BeginElement(PdfStandardStructureType.P))
        {
            using (content.Tag(paragraph))
            {
                Line(content, "Added text");
            }

            content.Finish();
        }

        using var reopened = PdfDocument.Open(target.ToArray());

        // Assert: three pages, each with its own parent tree key, and their text found through the elements
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(tree.IsUsable);
        Assert.Equal(3, reopened.PageCount);
        var keys = reopened.Pages.Select(item => Assert.IsType<PdfInteger>(item.Dictionary["StructParents"]).Value).ToList();
        Assert.Equal(3, keys.Distinct().Count());
        string[] expected = ["Own text", "Imported text", "Added text"];
        var paragraphs = tree.EnumerateElements().Where(element => element.StandardType?.Value == "P").ToList();
        Assert.Equal(3, paragraphs.Count);
        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(expected[index], PdfStructureContent.Link(tree, reopened.Pages[index], null, cancellationToken: TestContext.Current.CancellationToken).GetText(paragraphs[index]).Trim());
        }

        Assert.All(reopened.Pages, item => Assert.Equal(0, PdfStructureContent.Link(tree, item, null, cancellationToken: TestContext.Current.CancellationToken).Coverage.UnreferencedLetterCount));
    }

    /// <summary>
    ///     Builds a one-page tagged document that shows a paragraph of the given text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The document.</returns>
    private static PdfDocument TaggedDocument(string text)
    {
        var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        using var paragraph = document.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (content.Tag(paragraph))
        {
            Line(content, text);
        }

        content.Finish();
        return document;
    }

    /// <summary>
    ///     Proves that an identifier removed between two saves leaves no stale node in the ID tree, and that the objects of the tree are
    ///     reused, the ones no longer needed emptied.
    /// </summary>
    [Fact]
    public void StructureWritingSubsystem_IdsRemovedBetweenSaves_IdTreeShrinksInPlace()
    {
        // Arrange: 100 identified elements, saved
        using var document = PdfDocument.Create();
        var root = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        var elements = Enumerable.Range(0, 100).Select(index =>
        {
            var element = root.BeginChild(PdfStandardStructureType.P);
            element.Id = $"id-{index:D3}";
            element.End();
            return element;
        }).ToList();
        root.End();
        _ = document.ToArray();
        var treeRoot = Assert.IsType<PdfDictionary>(document.Resolve(document.Catalog["StructTreeRoot"]));
        var before = treeRoot["IDTree"];

        // Act: remove all but ten identifiers and save again, then read
        foreach (var element in elements.Skip(10))
        {
            element.Id = null;
        }

        using var reopened = PdfDocument.Open(document.ToArray());
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the remaining ids are found, a removed one is not, and the first root object, no longer needed, is emptied
        Assert.NotEqual(before, treeRoot["IDTree"]);
        Assert.IsType<PdfNull>(document.GetObject(Assert.IsType<PdfReference>(before).Id));
        Assert.NotNull(tree.FindById("id-009"));
        Assert.Null(tree.FindById("id-010"));
        Assert.Null(tree.FindById("id-099"));
    }

    /// <summary>
    ///     Proves that an incremental update of a signed-style original keeps the original bytes and that the appended
    ///     structure reads back together with the original.
    /// </summary>
    [Fact]
    public void StructureWritingSubsystem_IncrementalSave_KeepsOriginalBytes()
    {
        // Arrange: a tagged original, and an update that adds a paragraph to a new page
        byte[] original;
        using (var built = PdfDocument.Create())
        {
            var content = built.AddPage(PdfPageSize.A4).BeginContent();
            var element = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);
            using (content.Tag(element))
            {
                Line(content, "One");
            }

            content.Finish();
            element.End();
            original = built.ToArray();
        }

        using var opened = PdfDocument.Open(original);
        var page = opened.AddPage(PdfPageSize.A4);
        var next = page.BeginContent();
        var added = opened.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (next.Tag(added))
        {
            Line(next, "Two");
        }

        next.Finish();
        added.End();

        // Act
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(updated);
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(updated.AsSpan().StartsWith(original));
        Assert.Equal(2, reopened.PageCount);
        Assert.Equal(2, tree.Children.Count);
        Assert.Equal(2, tree.ParentTreeNextKey);
        Assert.Equal("P", tree.FindElement(reopened.Pages[1], 0)?.StandardType?.Value);
    }

    /// <summary>
    ///     Proves that the handling of content drawn outside any tag or artifact is the caller's choice: allowed
    ///     without a record, recorded as an issue, or refused, with tagged content and artifacts unaffected.
    /// </summary>
    [Fact]
    public void StructureWritingSubsystem_UntaggedContent_AllowReportThrow_HandledAsChosen()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        var page = document.AddPage(PdfPageSize.A4);
        var element = structure.BeginElement(PdfStandardStructureType.P);
        Assert.Equal(PdfUntaggedContentHandling.Allow, structure.UntaggedContent);

        // Act and assert: allowed without a record
        var allowed = page.BeginContent();
        Line(allowed, "Allowed");
        allowed.Finish();
        Assert.Empty(structure.UntaggedContentIssues);

        // Reported: one issue for the content builder, with the page
        structure.UntaggedContent = PdfUntaggedContentHandling.Report;
        var reported = page.BeginContent();
        Line(reported, "Reported");
        Line(reported, "Again");
        reported.Finish();
        var issue = Assert.Single(structure.UntaggedContentIssues);
        Assert.Equal((PdfUaIssueKind.UntaggedContent, 0), (issue.Kind, issue.PageIndex));

        // Refused: untagged drawing throws, tagged content and artifacts are accepted
        structure.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var refused = page.BeginContent();
        using (refused.Tag(element))
        {
            Line(refused, "Tagged");
        }

        using (refused.Artifact())
        {
            Line(refused, "Artifact");
        }

        refused.BeginText().SetFont(PdfStandardFont.Helvetica, 12);
        Assert.Throws<InvalidOperationException>(() => refused.ShowText("Untagged"));
    }

    /// <summary>
    ///     Proves that enabling PDF/UA writes the identification and title so that the checker accepts a complete
    ///     document, and that the checker reports a document without the identification and a document with an
    ///     element it can see is wrong.
    /// </summary>
    [Fact]
    public void StructureWritingSubsystem_PdfUa_IdentificationWrittenAndCheckerReportsProblems()
    {
        // Arrange: a complete PDF/UA document, and the same document without the identification
        byte[] Build(bool enable)
        {
            using var built = PdfDocument.Create();
            built.StructureBuilder.Language = "en";
            if (enable)
            {
                built.StructureBuilder.EnablePdfUa("Subsystem test");
            }
            else
            {
                built.Info.Title = "Subsystem test";
            }

            var content = built.AddPage(PdfPageSize.A4).BeginContent();
            using var element = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);
            using (content.Tag(element))
            {
                Line(content, "Text");
            }

            content.Finish();
            element.End();
            return built.ToArray();
        }

        using var complete = PdfDocument.Open(Build(true));
        using var unidentified = PdfDocument.Open(Build(false));

        // Act
        var completeIssues = PdfUaChecker.Check(complete);
        var unidentifiedKinds = PdfUaChecker.Check(unidentified).Select(issue => issue.Kind).ToList();

        // Assert: the identification and title are in the metadata, and only the document without them is reported
        var xmp = complete.GetXmpMetadata();
        Assert.Contains("pdfuaid:part", xmp, StringComparison.Ordinal);
        Assert.Contains("Subsystem test", xmp, StringComparison.Ordinal);
        Assert.Equal("Subsystem test", complete.Info.Title);
        Assert.Empty(completeIssues);
        Assert.Contains(PdfUaIssueKind.MissingPdfUaIdentification, unidentifiedKinds);
    }
}

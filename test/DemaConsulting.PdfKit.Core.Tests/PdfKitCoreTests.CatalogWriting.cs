using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the catalog write API: outlines, named destinations and links to them, page labels, and
///     embedded file attachments.
/// </summary>
/// <remarks>
///     Like the other system tests, the tests use only the public API: documents are created and modified with
///     <see cref="PdfDocument"/>, saved, and read back with the public readers of a reopened document.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that a document written with an outline of nested bookmarks is read back as the same table of
    ///     contents, and that a bookmark added to the saved file by an incremental update keeps the original bytes.
    /// </summary>
    [Fact]
    public void PdfKitCore_OutlineWriting_NestedBookmarks_ReadBackAfterFullAndIncrementalSave()
    {
        // Arrange: three pages and a table of contents with a chapter that is open and a section nested under it
        using var built = PdfDocument.Create();
        var pages = new[] { built.AddPage(PdfPageSize.A4), built.AddPage(PdfPageSize.A4), built.AddPage(PdfPageSize.A4) };
        var chapter = built.OutlineBuilder.Add("Chapter 1", PdfDestinationTarget.Fit(pages[0]), isOpen: true);
        chapter.Add("Section 1.1", PdfDestinationTarget.Position(pages[1], 72, 720));
        built.OutlineBuilder.Add("Chapter 2", PdfDestinationTarget.Fit(pages[2]), style: PdfOutlineItemStyles.Bold);
        var original = built.ToArray();

        // Act: read it back, then append a bookmark to the saved file in an incremental update
        using var reopened = PdfDocument.Open(original);
        var items = reopened.Outline.Descendants().ToArray();
        reopened.OutlineBuilder.Add("Appendix", PdfDestinationTarget.Fit(reopened.Pages[2]));
        var updated = reopened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var again = PdfDocument.Open(updated);

        // Assert: the titles, levels, and pages, the open state and style, and the appended bookmark
        Assert.Equal(["Chapter 1", "Section 1.1", "Chapter 2"], items.Select(item => item.Title));
        Assert.Equal([0, 1, 0], items.Select(item => item.Level));
        Assert.Equal([0, 1, 2], items.Select(item => item.PageIndex));
        Assert.True(items[0].IsOpen);
        Assert.True(items[2].IsBold);
        Assert.Equal(["Chapter 1", "Chapter 2", "Appendix"], again.Outline.Select(item => item.Title));
        Assert.True(updated.AsSpan(0, original.Length).SequenceEqual(original));
        Assert.Empty(again.Outline.Issues);
    }

    /// <summary>
    ///     Proves that the logical page labels of a book are written and read back: lowercase Roman front matter, a
    ///     decimal body from 1, and a lettered appendix with a prefix, with the label of each page and the page of each
    ///     label, and that the labels of the saved file can be replaced by an incremental update that keeps the original
    ///     bytes.
    /// </summary>
    [Fact]
    public void PdfKitCore_PageLabelsWriting_FrontMatterBodyAppendix_ReadBackAndReplacedIncrementally()
    {
        // Arrange: eight pages, two of front matter, five of body, and an appendix page
        using var built = PdfDocument.Create();
        for (var index = 0; index < 8; index++)
        {
            built.AddPage(PdfPageSize.A4);
        }

        built.SetPageLabels(
        [
            new(0, PdfPageLabelStyle.LowerRoman, null, 1),
            new(2, PdfPageLabelStyle.DecimalArabic, null, 1),
            new(7, PdfPageLabelStyle.UpperLetters, "Appendix ", 1),
        ]);
        var original = built.ToArray();

        // Act: read the labels, then number the whole document in decimal in an incremental update
        using var reopened = PdfDocument.Open(original);
        var labels = reopened.Pages.Select(page => page.Label).ToArray();
        var found = reopened.TryGetPageIndex("5", out var bodyIndex);
        reopened.SetPageLabels([new(0, PdfPageLabelStyle.DecimalArabic, null, 1)]);
        var updated = reopened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var again = PdfDocument.Open(updated);

        // Assert: the labels both ways, and the replacement that keeps the original bytes
        Assert.Equal(["i", "ii", "1", "2", "3", "4", "5", "Appendix A"], labels);
        Assert.True(found);
        Assert.Equal(6, bodyIndex);
        Assert.Equal(["1", "2", "3", "4", "5", "6", "7", "8"], again.Pages.Select(page => page.Label));
        Assert.True(updated.AsSpan(0, original.Length).SequenceEqual(original));
        Assert.Empty(again.PageLabels!.Issues);
    }

    /// <summary>
    ///     Proves that the Markdown source of a document embedded as an associated file (PDF/A-3 style) is read back
    ///     with its media type, description, size, dates, relationship, data, and verified checksum, listed as an
    ///     attachment and in the catalog's associated files, and that a further attachment can be added to the saved
    ///     file in an incremental update that keeps the original bytes.
    /// </summary>
    [Fact]
    public void PdfKitCore_EmbeddedFileWriting_MarkdownSourceAssociatedFile_ReadBackAndAddedIncrementally()
    {
        // Arrange: a document that embeds its Markdown source as an associated file
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        var markdown = "# Guide\n\nWritten in **Markdown**.\n"u8.ToArray();
        var modified = new DateTimeOffset(2026, 5, 6, 7, 8, 9, TimeSpan.Zero);
        built.EmbeddedFileBuilder.Add("guide.md", markdown, new PdfEmbeddedFileOptions
        {
            MediaType = "text/markdown",
            Description = "Markdown source of this document",
            Modified = modified,
            Relationship = PdfAssociatedFileRelationship.Source,
        });
        var original = built.ToArray();

        // Act: read it back, then attach a data file to the saved file in an incremental update
        using var reopened = PdfDocument.Open(original);
        var file = Assert.Single(reopened.EmbeddedFiles);
        var associatedBefore = Assert.IsType<PdfArray>(reopened.Resolve(reopened.Catalog["AF"])).Count;
        reopened.EmbeddedFileBuilder.Add("data.csv", "a,b\n1,2\n"u8.ToArray(), new PdfEmbeddedFileOptions
        {
            MediaType = "text/csv",
            Relationship = PdfAssociatedFileRelationship.Data,
        });
        var updated = reopened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var again = PdfDocument.Open(updated);

        // Assert: every entry of the first file, the associated files, and the update
        Assert.Equal(("guide.md", "text/markdown", "Source"), (file.Name, file.MediaType, file.Relationship));
        Assert.Equal("Markdown source of this document", file.Description);
        Assert.Equal(modified, file.Modified);
        Assert.Equal((long)markdown.Length, file.Size);
        Assert.Equal(markdown, file.GetBytes());
        Assert.True(file.VerifyCheckSum());
        Assert.Equal(1, associatedBefore);
        Assert.Equal(["data.csv", "guide.md"], again.EmbeddedFiles.Select(item => item.Name).Order(StringComparer.Ordinal));
        Assert.All(again.EmbeddedFiles, item => Assert.True(item.VerifyCheckSum()));
        Assert.Equal(2, Assert.IsType<PdfArray>(again.Resolve(again.Catalog["AF"])).Count);
        Assert.True(updated.AsSpan(0, original.Length).SequenceEqual(original));
        Assert.Empty(again.EmbeddedFiles.Issues);
    }

    /// <summary>
    ///     Proves that a tagged, PDF/UA-identified document with a table of contents that links to named destinations
    ///     round-trips: the names resolve to their pages, the link annotations are tagged as links with their object
    ///     references, the outline leads to the same names, and the PDF/UA checker has nothing to report.
    /// </summary>
    [Fact]
    public void PdfKitCore_NamedDestinations_TaggedLinks_ResolveAndPassPdfUaChecker()
    {
        // Arrange: a contents page with a tagged link to the name "chapter-1", and the chapter page it names
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        structure.Language = "en-US";
        structure.EnablePdfUa("Linked guide");
        var contents = built.AddPage(PdfPageSize.A4);
        var chapter = built.AddPage(PdfPageSize.A4);
        built.NamedDestinationBuilder.Add("chapter-1", PdfDestinationTarget.Position(chapter, 72, 760));
        built.OutlineBuilder.Add("Chapter 1", PdfDestinationTarget.Named("chapter-1"));
        var first = contents.BeginContent();
        var second = chapter.BeginContent();
        using (var document = structure.BeginElement(PdfStandardStructureType.Document))
        {
            using var paragraph = document.BeginChild(PdfStandardStructureType.P);
            using var link = paragraph.BeginChild(PdfStandardStructureType.Link);
            var annotation = contents.AddLinkAnnotation(new PdfRectangle(72, 700, 160, 714), PdfDestinationTarget.Named("chapter-1"), "Chapter 1");
            using (first.Tag(link))
            {
                DrawLine(first, 72, 702, "Chapter 1");
            }

            link.AddAnnotation(contents, annotation);
            using var heading = document.BeginChild(PdfStandardStructureType.H1);
            using (second.Tag(heading))
            {
                DrawLine(second, 72, 760, "Chapter 1");
            }
        }

        first.Finish();
        second.Finish();
        using var reopened = PdfDocument.Open(built.ToArray());

        // Act: read the link, the outline, and the checker's report
        var read = Assert.IsType<PdfLinkAnnotation>(Assert.Single(reopened.Pages[0].GetAnnotations()));
        var destination = Assert.IsType<PdfGoToAction>(read.Action).Destination!;
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var linkElement = Assert.Single(tree.EnumerateElements(), element => element.StandardType?.Value == "Link");

        // Assert: the name resolves to the chapter page and position, the link is tagged, and the checker is silent
        Assert.Equal(("chapter-1", 1), (destination.Name, destination.PageIndex!.Value));
        Assert.Equal((72.0, 760.0), (destination.Left!.Value, destination.Top!.Value));
        Assert.Equal(1, reopened.Outline[0].PageIndex);
        Assert.Same(linkElement, tree.FindElement(read));
        Assert.Empty(PdfUaChecker.Check(reopened));
    }

    /// <summary>
    ///     Proves through the public API that a tagged report with its source embedded is written as PDF/A-3a and
    ///     PDF/UA-1: the identification of both standards, the sRGB output intent, and the associated source file are read
    ///     back, and the PDF/A and PDF/UA checkers find no problem.
    /// </summary>
    [Fact]
    public void PdfKitCore_PdfAOutput_TaggedReportWithSource_IdentifiedAndChecked()
    {
        // Arrange: a tagged report with a title, a language, an author, and its Markdown source
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        var paragraph = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (content.Tag(paragraph))
        {
            content.BeginText().SetFont(PdfEmbeddedFont.Load(FontFixtures.OpenSans()), 12).MoveText(72, 700).ShowText("Archived report").EndText();
        }

        content.Finish();
        paragraph.End();
        built.StructureBuilder.Language = "en-US";
        built.Info.Author = "Jane Doe";
        built.StructureBuilder.EnablePdfUa("Archived report");
        built.EnablePdfA(PdfAConformance.A3a);
        built.EmbeddedFileBuilder.Add("report.md", "# Archived report\n"u8.ToArray(), new PdfEmbeddedFileOptions
        {
            MediaType = "text/markdown",
            Relationship = PdfAssociatedFileRelationship.Source,
        });

        // Act: save and reopen
        using var document = PdfDocument.Open(built.ToArray());
        var xmp = document.GetXmpInfo();
        var intent = Assert.IsType<PdfDictionary>(document.Resolve(Assert.Single(Assert.IsType<PdfArray>(document.Resolve(document.Catalog["OutputIntents"])))));

        // Assert
        Assert.Equal(("A", 1), (xmp!.PdfA!.Conformance, xmp.PdfUaPart));
        Assert.Equal(3, xmp.PdfA.Part);
        Assert.Equal("GTS_PDFA1", ((PdfName)intent["S"]).Value);
        Assert.Equal("Source", Assert.Single(document.EmbeddedFiles).Relationship);
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Empty(PdfUaChecker.Check(document));
    }
}

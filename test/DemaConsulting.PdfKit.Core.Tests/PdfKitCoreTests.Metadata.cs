using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the page labels, outline, language, and typed XMP metadata read API.
/// </summary>
/// <remarks>
///     Like the other system tests, the tests use only the public API on whole PDF files written by the independent
///     <see cref="PdfTestFileBuilder"/> in PDF syntax and opened with <see cref="PdfDocument"/>: a book with front
///     matter, a document with bookmarks, and a PDF/A-2b file with metadata.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that the labels of a book with Roman front matter and a decimal body are read, that a label gives its
    ///     page and a page gives its label, and that a document without labels falls back to page numbers.
    /// </summary>
    [Fact]
    public void PdfKitCore_PageLabels_RomanThenDecimal_ResolvedBothWays()
    {
        // Arrange: six pages, two of front matter in lowercase Roman numerals, then the body from 1
        using var book = PageLabelTestFile.Open(6, PageLabelTestFile.Labels("0 << /S /r >> 2 << /S /D >>"));
        using var plain = PageLabelTestFile.Open(2, string.Empty);

        // Act: label the pages and look labels up
        var labels = book.Pages.Select(page => page.Label).ToArray();
        var found = book.TryGetPageIndex("2", out var bodyIndex);
        var romanFound = book.TryGetPageIndex("ii", out var romanIndex);

        // Assert: the labels, and the lookups the other way
        Assert.Equal(["i", "ii", "1", "2", "3", "4"], labels);
        Assert.True(found);
        Assert.Equal(3, bodyIndex);
        Assert.True(romanFound);
        Assert.Equal(1, romanIndex);
        Assert.Equal(["1", "2"], plain.Pages.Select(page => page.Label).ToArray());
        Assert.False(plain.PageLabels.IsPresent);
        Assert.Empty(plain.PageLabels);
    }

    /// <summary>
    ///     Proves that the bookmarks of a document are read as the author's table of contents: the titles in document
    ///     order, their levels, their style and color, and the pages they lead to through an explicit destination, a
    ///     go-to action, and a named destination.
    /// </summary>
    [Fact]
    public void PdfKitCore_Outline_Bookmarks_TitlesLevelsAndPages()
    {
        // Arrange: three pages; a chapter (open, bold, red) with a section under it, and a chapter that uses a named destination
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Outlines 6 0 R /Dests << /chapter2 [5 0 R /Fit] >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R 5 0 R] /Count 3 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R >>")
            .Object(5, "<< /Type /Page /Parent 2 0 R >>")
            .Object(6, "<< /Type /Outlines /First 7 0 R /Last 9 0 R /Count 3 >>")
            .Object(7, "<< /Title (Introduction) /Parent 6 0 R /Next 9 0 R /First 8 0 R /Last 8 0 R /Count 1 /F 2 /C [1 0 0] /Dest [3 0 R /Fit] >>")
            .Object(8, "<< /Title (Background) /Parent 7 0 R /A << /S /GoTo /D [4 0 R /XYZ 72 700 0] >> >>")
            .Object(9, "<< /Title (Findings) /Parent 6 0 R /Prev 7 0 R /Dest /chapter2 >>");
        using var document = PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());

        // Act: read the outline
        var outline = document.Outline;
        var items = outline.Descendants().ToArray();

        // Assert: the table of contents in order, with levels and target pages
        Assert.Equal(["Introduction", "Background", "Findings"], items.Select(item => item.Title));
        Assert.Equal([0, 1, 0], items.Select(item => item.Level));
        Assert.Equal([0, 1, 2], items.Select(item => item.PageIndex));
        Assert.Equal((2, 3), (outline.Count, outline.TotalCount));

        // Assert: the first chapter is open, bold, and red, and nothing was reported
        Assert.True(items[0].IsOpen);
        Assert.True(items[0].IsBold);
        Assert.Equal(new[] { 1.0, 0.0, 0.0 }, items[0].Color!);
        Assert.Empty(outline.Issues);
    }

    /// <summary>
    ///     Proves that the metadata of a PDF/A-2b file is read through typed accessors: the identification, the Dublin
    ///     Core properties, the dates, the producer, and the catalog language, and that damaged metadata is reported
    ///     instead of thrown.
    /// </summary>
    [Fact]
    public void PdfKitCore_XmpInfo_PdfAFile_TypedAccessors()
    {
        // Arrange: a PDF/A-2b file with element-form metadata and a language, and one with damaged metadata
        using var document = XmpTestPackets.Open(XmpTestPackets.ElementForm.Replace("<pdfaid:part>3</pdfaid:part>", "<pdfaid:part>2</pdfaid:part>", StringComparison.Ordinal), "/Lang (en-US)");
        using var damaged = XmpTestPackets.Open(XmpTestPackets.Malformed);

        // Act: read the typed metadata
        var info = document.GetXmpInfo()!;
        var broken = damaged.GetXmpInfo()!;

        // Assert: the identification and the properties
        Assert.Equal("PDF/A-2u", info.PdfA!.ToString());
        Assert.Equal(("Title", "Writer 9", "Engine 3"), (info.Title, info.CreatorTool, info.Producer));
        Assert.Equal(["Ada", "Grace"], info.Creators);
        Assert.Equal(new DateTimeOffset(2023, 12, 31, 23, 59, 59, TimeSpan.Zero), info.Date);
        Assert.Equal("en-US", document.Language);
        Assert.Empty(info.Issues);

        // Assert: damaged metadata is reported, not thrown
        Assert.False(broken.IsWellFormed);
        Assert.NotEmpty(broken.Issues);
    }

    /// <summary>
    ///     Proves, through the public API alone, that a PDF/A-3b document keeps a custom Info entry and custom XMP
    ///     properties in a namespace of the caller's choice: they survive a save and an incremental update, the Info
    ///     entry is not copied into XMP, and the PDF/A checker finds the extension schema declarations in order.
    /// </summary>
    [Fact]
    public void PdfKitCore_CustomProperties_PdfA3bDocument_InfoAndXmpRoundTripAndChecked()
    {
        // Arrange: a PDF/A-3b document with an Info entry and two XMP properties of a private namespace
        const string Namespace = "https://example.com/ns/report/1.0/";
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(PdfEmbeddedFont.Load(FontFixtures.OpenSans()), 12).MoveText(72, 700).ShowText("Report").EndText().Finish();
        built.Info.Title = "Report";
        built.EnablePdfA(PdfAConformance.A3b);
        built.Info.SetCustomEntry("SourceId", "A-42");
        built.SetXmpProperty(Namespace, "rep", "Digest", "sha256:9f2c", "The digest of the source text");
        built.SetXmpProperty(Namespace, "rep", "Anchor", "section-7");

        // Act: save, reopen, change one property by an incremental update, and check both files
        var saved = built.ToArray();
        using var reread = PdfDocument.Open(saved);
        using var first = PdfDocument.Open(saved);
        first.SetXmpProperty(Namespace, "rep", "Anchor", null);
        var updated = first.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var second = PdfDocument.Open(updated);

        // Assert: the first file has everything and passes the checker
        Assert.Equal("A-42", first.Info.FindText("SourceId"));
        Assert.Equal(new Dictionary<string, string> { ["Digest"] = "sha256:9f2c", ["Anchor"] = "section-7" }, reread.GetXmpProperties(Namespace));
        Assert.Empty(PdfAChecker.Check(reread));

        // Assert: the update keeps the original bytes, removes the property and its declaration, and still passes
        Assert.True(updated.AsSpan().StartsWith(saved));
        Assert.Equal("A-42", second.Info.FindText("SourceId"));
        Assert.Equal("sha256:9f2c", second.FindXmpProperty(Namespace, "Digest"));
        Assert.Null(second.FindXmpProperty(Namespace, "Anchor"));
        Assert.Equal("PDF/A-3b", second.GetXmpInfo()!.PdfA!.ToString());
        Assert.Empty(PdfAChecker.Check(second));
    }
}

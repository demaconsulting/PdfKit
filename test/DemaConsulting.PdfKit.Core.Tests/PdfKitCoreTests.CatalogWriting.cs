using DemaConsulting.PdfKit.Core.Tests.TestSupport;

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
}

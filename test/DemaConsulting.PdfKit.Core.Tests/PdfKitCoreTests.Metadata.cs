using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the page labels, language, and typed XMP metadata read API.
/// </summary>
/// <remarks>
///     Like the other system tests, the tests use only the public API on whole PDF files written by the independent
///     <see cref="PdfTestFileBuilder"/> in PDF syntax and opened with <see cref="PdfDocument"/>: a book with front
///     matter and a PDF/A-2b file with metadata.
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
        Assert.Null(plain.PageLabels);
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
}

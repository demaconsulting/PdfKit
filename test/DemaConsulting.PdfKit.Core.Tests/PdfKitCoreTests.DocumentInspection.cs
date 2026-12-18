using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the document inspection read API: the font inventory.
/// </summary>
/// <remarks>
///     Like the other system tests, the tests use only the public API: a document built with PdfKit and saved, and a
///     whole PDF file written by the independent <see cref="PdfTestFileBuilder"/> in PDF syntax and opened with
///     <see cref="PdfDocument"/>.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves the release-pipeline assertion "all fonts are embedded": a document drawn with an embedded font passes
    ///     it, a document that also uses a standard font fails it and names the font and its pages, and a Type 3 font does
    ///     not fail it.
    /// </summary>
    [Fact]
    public void PdfKitCore_FontInventory_StandardAndEmbeddedFonts_AllEmbeddedAssertion()
    {
        // Arrange: a document drawn with an embedded font only, one that adds Helvetica on its second page, and a file whose only font is Type 3
        using var embeddedOnly = PdfDocument.Create();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        embeddedOnly.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(font, 12).MoveText(72, 700).ShowText("AV").EndText().Finish();
        using var mixed = PdfDocument.Create();
        mixed.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(font, 12).MoveText(72, 700).ShowText("AV").EndText().Finish();
        mixed.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Plain").EndText().Finish();
        using var type3 = new FontInventoryTestFile()
            .Page("/Resources << /Font << /T3 10 0 R >> >>")
            .Object(10, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1 1] /FontMatrix [1 0 0 1 0 0] /CharProcs << >> /Encoding << >> /FirstChar 0 /LastChar 0 /Widths [0] >>")
            .Open();

        // Act: save and reopen the two created documents, as a release pipeline sees them, and read the inventories
        using var embeddedOnlyFile = PdfDocument.Open(embeddedOnly.ToArray());
        using var mixedFile = PdfDocument.Open(mixed.ToArray());
        var passing = PdfFontInventory.Read(embeddedOnlyFile, null, TestContext.Current.CancellationToken);
        var failing = PdfFontInventory.Read(mixedFile, null, TestContext.Current.CancellationToken);
        var typeThree = PdfFontInventory.Read(type3, null, TestContext.Current.CancellationToken);

        // Assert: the embedded-only document and the Type 3 file pass the assertion
        Assert.True(passing.AllEmbedded && !passing.IsTruncated);
        Assert.Single(passing);
        Assert.True(typeThree.AllEmbedded && !typeThree.IsTruncated);

        // Assert: the mixed document fails it, and the font that is not embedded is Helvetica on the second page
        Assert.False(failing.AllEmbedded);
        var missing = Assert.Single(failing, item => !item.IsEmbedded);
        Assert.Equal("Helvetica", missing.Name);
        Assert.True(missing.IsStandard14);
        Assert.Equal([1], missing.PageIndexes);
        Assert.Empty(failing.Issues);
    }
}

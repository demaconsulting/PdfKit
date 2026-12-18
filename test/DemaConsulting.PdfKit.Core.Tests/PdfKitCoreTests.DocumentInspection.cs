using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the document inspection read API: the font inventory, the JavaScript inventory, and the
///     linearization.
/// </summary>
/// <remarks>
///     Like the other system tests, the tests use only the public API: a document built with PdfKit and saved, and a
///     whole PDF file written by the independent <see cref="PdfTestFileBuilder"/> or <see cref="LinearizedTestFile"/> in
///     PDF syntax and opened with
///     <see cref="PdfDocument"/>.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves the release-pipeline assertion "the document is a fast web view": a linearized file passes it, the same
    ///     file passes it no longer once an update is appended, a copy rewritten in full is not linearized, and a document
    ///     built with PdfKit is not linearized.
    /// </summary>
    [Fact]
    public void PdfKitCore_Linearization_FastWebViewDocument_ValidUntilUpdated()
    {
        // Arrange: a linearized file as another producer wrote it, with and without cross-reference streams, and a built document
        var plain = new LinearizedTestFile().ToBytes();
        var streams = new LinearizedTestFile { UseXrefStreams = true }.ToBytes();
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        using var builtFile = PdfDocument.Open(built.ToArray());
        using var original = PdfDocument.Open(plain);
        using var originalStreams = PdfDocument.Open(streams);

        // Act: update the first file and save an incremental update and a full copy
        original.Info.Title = "Updated";
        using var updated = PdfDocument.Open(original.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        using var rewritten = PdfDocument.Open(original.ToArray());

        // Assert: both linearized files pass the assertion, and the page count recorded is the real one
        Assert.True(original.Linearization is { IsValid: true });
        Assert.True(originalStreams.Linearization is { IsValid: true });
        Assert.Equal(original.PageCount, original.Linearization.PageCount);

        // Assert: the updated file no longer passes it, and says why
        Assert.False(updated.Linearization is { IsValid: true });
        Assert.True(updated.Linearization is { HasLaterRevisions: true, HasMatchingFileLength: false });

        // Assert: the rewritten copy and the built document are not linearized at all
        Assert.Null(rewritten.Linearization);
        Assert.Null(builtFile.Linearization);
    }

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

    /// <summary>
    ///     Proves the release-pipeline assertion "no JavaScript": a document built with PdfKit passes it, a file with an
    ///     open action script and a form field script fails it and shows where each script is, and the scan of a file
    ///     with a hostile chain of actions ends.
    /// </summary>
    [Fact]
    public void PdfKitCore_JavaScriptInventory_DocumentWithScripts_NotEmptyAndCleanDocumentEmpty()
    {
        // Arrange: a document built with PdfKit and saved, a file with scripts, and a file whose actions follow each other in a ring
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Plain").EndText().Finish();
        using var clean = PdfDocument.Open(built.ToArray());
        using var scripted = new JavaScriptTestFile()
            .Catalog("/OpenAction 10 0 R /AcroForm << /Fields [20 0 R] >>")
            .Page("/Annots [20 0 R]")
            .Object(10, JavaScriptTestFile.Script("app.alert('hello');"))
            .Object(11, JavaScriptTestFile.Script("AFNumber_Keystroke(2);"))
            .Object(20, JavaScriptTestFile.TextField("amount", "/AA << /K 11 0 R >>"))
            .Open();
        using var ring = new JavaScriptTestFile()
            .Catalog("/OpenAction 10 0 R")
            .Page()
            .Object(10, JavaScriptTestFile.Script("one();", "/Next 11 0 R"))
            .Object(11, JavaScriptTestFile.Script("two();", "/Next [10 0 R 11 0 R]"))
            .Open();

        // Act
        var cleanScripts = PdfJavaScriptInventory.Read(clean, null, TestContext.Current.CancellationToken);
        var foundScripts = PdfJavaScriptInventory.Read(scripted, null, TestContext.Current.CancellationToken);
        var ringScripts = PdfJavaScriptInventory.Read(ring, null, TestContext.Current.CancellationToken);

        // Assert: the built document passes the assertion
        Assert.True(cleanScripts.IsEmpty && !cleanScripts.IsTruncated);

        // Assert: the other fails it, with the location, trigger, field, and source of each script
        Assert.False(foundScripts.IsEmpty);
        Assert.Equal(
            [
                (PdfJavaScriptLocation.DocumentOpenAction, (string?)null, (string?)null, "app.alert('hello');"),
                (PdfJavaScriptLocation.AnnotationAdditionalAction, "K", "amount", "AFNumber_Keystroke(2);"),
            ],
            foundScripts.Select(script => (script.Location, script.Trigger, script.FieldName, script.Source)));

        // Assert: the ring of actions is read to its end, each script once
        Assert.Equal(["one();", "two();"], ringScripts.Select(script => script.Source));
        Assert.False(ringScripts.IsTruncated);
    }
}

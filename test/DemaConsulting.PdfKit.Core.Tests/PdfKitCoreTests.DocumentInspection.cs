using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the document inspection read API: the font inventory, the JavaScript inventory, the
///     linearization, and the viewer settings (viewer preferences, page layout, and page mode).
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

    /// <summary>
    ///     Proves the release-pipeline assertions "the title is shown" and "the bookmarks open" without a PDF/UA check: a
    ///     document built with PdfKit and given the settings passes them after a save, a document without settings does
    ///     not, a document that the PDF/UA builder completed shows its title, and a hand-written file with unusable
    ///     entries reads without failing and reports them.
    /// </summary>
    [Fact]
    public void PdfKitCore_ViewerPreferences_TitleAndBookmarks_ReadAndWritten()
    {
        // Arrange: a document with an outline that asks for the title and the bookmarks, one without settings, one tagged
        // for PDF/UA, and a file whose entries are damaged
        using var configured = PdfDocument.Create();
        var page = configured.AddPage(PdfPageSize.A4);
        configured.OutlineBuilder.Add("Chapter 1", PdfDestinationTarget.Fit(page));
        configured.Info.Title = "Annual report";
        configured.ViewerPreferences.DisplayDocTitle = true;
        configured.ViewerPreferences.HideToolbar = false;
        configured.PageMode = PdfPageMode.UseOutlines;
        configured.PageLayout = PdfPageLayout.OneColumn;
        using var plain = PdfDocument.Create();
        plain.AddPage(PdfPageSize.A4);
        using var tagged = PdfDocument.Create();
        var taggedPage = tagged.AddPage(PdfPageSize.A4);
        var content = taggedPage.BeginContent();
        using (var element = tagged.StructureBuilder.BeginElement(PdfStandardStructureType.P))
        {
            using (content.Tag(element))
            {
                content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Text").EndText();
            }

            content.Finish();
        }

        using var damaged = ViewerPreferencesTestFile.Open(
            "/PageMode /Bogus /PageLayout 7 /ViewerPreferences << /DisplayDocTitle (yes) /Direction /R2L >>");

        // Act: save and reopen the three built documents, as a release pipeline sees them
        using var configuredFile = PdfDocument.Open(configured.ToArray());
        using var plainFile = PdfDocument.Open(plain.ToArray());
        using var taggedFile = PdfDocument.Open(tagged.ToArray());

        // Assert: the configured document passes both assertions, with the other settings read back
        Assert.True(configuredFile.ViewerPreferences.DisplayDocTitle == true);
        Assert.True(configuredFile.PageMode == PdfPageMode.UseOutlines);
        Assert.False(configuredFile.ViewerPreferences.HideToolbar);
        Assert.Equal(PdfPageLayout.OneColumn, configuredFile.PageLayout);
        Assert.Empty(configuredFile.ViewerPreferences.Issues);

        // Assert: the plain document fails both, without being treated as damaged
        Assert.False(plainFile.ViewerPreferences.DisplayDocTitle == true);
        Assert.False(plainFile.ViewerPreferences.IsPresent);
        Assert.Equal(PdfPageMode.UseNone, plainFile.PageMode);
        Assert.Empty(plainFile.ViewerPreferences.Issues);

        // Assert: the PDF/UA builder's title preference is seen through the API, and the PDF/UA check agrees
        Assert.True(taggedFile.ViewerPreferences.DisplayDocTitle == true);
        Assert.DoesNotContain(PdfUaIssueKind.DisplayTitleNotSet, PdfUaChecker.Check(taggedFile).Select(issue => issue.Kind));
        Assert.Contains(PdfUaIssueKind.DisplayTitleNotSet, PdfUaChecker.Check(plainFile).Select(issue => issue.Kind));

        // Assert: the damaged file reads the defaults and null where it must, keeps the good entry, and reports the bad one
        Assert.Equal(PdfPageMode.UseNone, damaged.PageMode);
        Assert.Equal(PdfPageLayout.SinglePage, damaged.PageLayout);
        Assert.Null(damaged.ViewerPreferences.DisplayDocTitle);
        Assert.Equal(PdfReadingDirection.RightToLeft, damaged.ViewerPreferences.Direction);
        var issue = Assert.Single(damaged.ViewerPreferences.Issues);
        Assert.Equal(PdfIssueKind.MetadataDefect, issue.Kind);
    }
}

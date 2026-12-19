using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of checking a document against the PDF/A level it claims or a level the caller names: the
///     levels of PDF/A-1, PDF/A-2, PDF/A-3, and PDF/A-4, the contract that a document that was not checked never gives an empty result, and
///     the verdicts on the documents that the build validates with veraPDF.
/// </summary>
/// <remarks>
///     Like the other system tests, the tests use only the public API: documents are created with
///     <see cref="PdfDocument"/>, saved, and read back. PdfKit writes PDF/A-3 only, so a document of PDF/A-1 or PDF/A-2 is the
///     saved PDF/A-3 document with the identification in its XMP metadata changed (see <see cref="PdfATestDocuments"/>).
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that a realistic document of each level of PDF/A-1, PDF/A-2, and PDF/A-3 (text in an embedded font, a
    ///     review annotation with transparency, which PDF/A-1 does not have, an outline, a link, and a tagged structure
    ///     for level A) is checked against the
    ///     level its metadata claims, that the claim maps to that level, and that an explicit check of the same level
    ///     agrees: nothing is reported, and a different part is reported as a mismatch.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="letter">The conformance letter.</param>
    /// <param name="level">The level.</param>
    [Theory]
    [InlineData(1, "A", PdfAConformance.A1a)]
    [InlineData(1, "B", PdfAConformance.A1b)]
    [InlineData(2, "A", PdfAConformance.A2a)]
    [InlineData(2, "B", PdfAConformance.A2b)]
    [InlineData(2, "U", PdfAConformance.A2u)]
    [InlineData(3, "A", PdfAConformance.A3a)]
    [InlineData(3, "B", PdfAConformance.A3b)]
    [InlineData(3, "U", PdfAConformance.A3u)]
    public void PdfKitCore_PdfAChecker_ClaimedLevels_ValidatedPerPart(int part, string letter, PdfAConformance level)
    {
        // Arrange: a report document that claims the level (PDF/A-1 forbids the transparency of a review annotation)
        using var document = PdfATestDocuments.Claiming(part, letter, tagged: letter == "A", configure: part == 1 ? AddOpaqueReportContent : AddReportContent);

        // Act: read the claim, and check the document as claimed and as the level
        var claim = document.GetXmpInfo()!.PdfA!;
        var mapped = claim.TryGetConformance(out var claimed);
        var asClaimed = PdfAChecker.Check(document);
        var asLevel = PdfAChecker.Check(document, level);
        var asOtherPart = PdfAChecker.Check(document, part == 2 ? PdfAConformance.A3b : PdfAConformance.A2b);

        // Assert
        Assert.True(mapped);
        Assert.Equal(level, claimed);
        Assert.Empty(asClaimed);
        Assert.Empty(asLevel);
        Assert.Equal(PdfAIssueKind.IdentificationMismatch, asOtherPart[0].Kind);
    }

    /// <summary>
    ///     Proves that a realistic document of each level of PDF/A-4 (PDF 2.0, no information dictionary, <c>pdfaid:rev</c>
    ///     2020, text in an embedded font, a review annotation, an outline, and a link; level F with the attached Markdown
    ///     source) is checked against the level its metadata claims, that the claim maps to that level, and that an
    ///     explicit check of the same level agrees, while the other levels of the part are reported as a mismatch (the
    ///     letter of part 4 must match exactly).
    /// </summary>
    /// <param name="letter">The conformance letter.</param>
    /// <param name="level">The level.</param>
    /// <param name="other">Another level of part 4.</param>
    [Theory]
    [InlineData(null, PdfAConformance.A4, PdfAConformance.A4e)]
    [InlineData("E", PdfAConformance.A4e, PdfAConformance.A4f)]
    [InlineData("F", PdfAConformance.A4f, PdfAConformance.A4)]
    public void PdfKitCore_PdfAChecker_ClaimedPart4Levels_ValidatedPerLevel(string? letter, PdfAConformance level, PdfAConformance other)
    {
        // Arrange: a report document that claims the level
        using var document = PdfATestDocuments.ClaimingPart4(letter, letter == "F" ? AddReportContentWithSource : AddReportContent);

        // Act
        var claimed = document.GetXmpInfo()!.PdfA!.TryGetConformance(out var mapped);
        var asClaimed = PdfAChecker.Check(document);
        var asLevel = PdfAChecker.Check(document, level);
        var asOther = PdfAChecker.Check(document, other);

        // Assert
        Assert.True(claimed);
        Assert.Equal(level, mapped);
        Assert.Empty(asClaimed);
        Assert.Empty(asLevel);
        Assert.Equal(PdfAIssueKind.IdentificationMismatch, asOther[0].Kind);
    }

    /// <summary>
    ///     Proves the contract that a document whose level cannot be checked never gives an empty result: a file without
    ///     metadata, with metadata that lacks the identification, and with a claim of a part that does not exist or that
    ///     this version does not check, each give an issue that says why, and the issue of a claim that is not checked is
    ///     the only one.
    /// </summary>
    [Fact]
    public void PdfKitCore_PdfAChecker_UnsupportedOrMissingClaim_NeverEmpty()
    {
        // Arrange: a file without XMP metadata, one with metadata but no identification, and files that claim parts 5 and 9
        using var noMetadata = PdfDocument.Open(CreatePlain());
        using var noClaim = PdfATestDocuments.Claiming(0, null);
        using var part5 = PdfATestDocuments.Claiming(5, null, 2025);
        using var part9 = PdfATestDocuments.Claiming(9, "B");
        using var clean = PdfATestDocuments.Claiming(3, "B");

        // Act and assert: a missing claim is reported (and the file checked as PDF/A-3b)
        Assert.Contains(PdfAChecker.Check(noMetadata), issue => issue.Kind == PdfAIssueKind.MissingIdentification);
        Assert.Contains(PdfAChecker.Check(noClaim), issue => issue.Kind == PdfAIssueKind.MissingIdentification);

        // Assert: a claim that is not checked is the only issue, with its code
        foreach (var document in new[] { part5, part9 })
        {
            var issue = Assert.Single(PdfAChecker.Check(document));
            Assert.Equal(PdfAIssueKind.UnsupportedConformance, issue.Kind);
            Assert.Equal(PdfErrorCodes.PdfAUnsupportedConformance, issue.Code);
        }

        // Assert: every level of the enumeration can be requested, so none is reported as not checked
        Assert.Empty(PdfAChecker.Check(clean));
        foreach (var level in Enum.GetValues<PdfAConformance>())
        {
            Assert.DoesNotContain(PdfAChecker.Check(clean, level), issue => issue.Kind == PdfAIssueKind.UnsupportedConformance);
        }
    }

    /// <summary>
    ///     Proves that the checker reports for the documents of the build the verdict that matches the rule veraPDF
    ///     reports for the sample of the same name (the build validates the samples of the generator tool, which are made
    ///     the same way): the clean documents report nothing, and each negative control reports the issues of the
    ///     rules it breaks.
    /// </summary>
    /// <param name="sample">The sample the document mirrors.</param>
    /// <param name="expected">The kind of the issues the checker reports, or null for a clean document.</param>
    /// <param name="count">The number of issues the checker reports.</param>
    /// <param name="veraPdfRule">The rules veraPDF reports for the sample, or an empty text for a compliant one.</param>
    [Theory]
    [InlineData("pdfa-1b", null, 0, "")]
    [InlineData("pdfa-1a", null, 0, "")]
    [InlineData("pdfa-1a-untagged", PdfAIssueKind.NotTagged, 1, "6.8.2.2-1, 6.8.3.3-1")]
    [InlineData("pdfa-1b-soft-mask", PdfAIssueKind.ForbiddenFeature, 1, "6.4-2")]
    [InlineData("pdfa-1b-alpha", PdfAIssueKind.ForbiddenFeature, 3, "6.4-4, 6.4-5, 6.4-6")]
    [InlineData("pdfa-1b-group", PdfAIssueKind.ForbiddenFeature, 1, "6.4-3")]
    [InlineData("pdfa-1b-ocg", PdfAIssueKind.ForbiddenFeature, 1, "6.1.13-1")]
    [InlineData("pdfa-1b-attachment", PdfAIssueKind.ForbiddenFeature, 1, "6.1.11-1, 6.1.11-2")]
    [InlineData("pdfa-1b-info", PdfAIssueKind.InformationMismatch, 1, "6.7.3-2")]
    [InlineData("pdfa-1b-cross-reference-stream", PdfAIssueKind.ForbiddenFeature, 1, "6.1.4-3")]
    [InlineData("pdfa-1b-lzw", PdfAIssueKind.ForbiddenFilter, 1, "6.1.10-1")]
    [InlineData("pdfa-2b", null, 0, "")]
    [InlineData("pdfa-2u", null, 0, "")]
    [InlineData("pdfa-2a", null, 0, "")]
    [InlineData("pdfa-2b-attachment-pdfa", null, 0, "")]
    [InlineData("pdfa-2b-attachment-pdfa1", null, 0, "")]
    [InlineData("pdfa-2b-attachment", PdfAIssueKind.EmbeddedFileNotPdfA, 1, "6.8-5")]
    [InlineData("pdfa-2b-javascript", PdfAIssueKind.ForbiddenAction, 1, "6.5.1-1")]
    [InlineData("pdfa-2b-pdf20", PdfAIssueKind.VersionNotSupported, 1, "6.1.2-1")]
    [InlineData("pdfa-3b", null, 0, "")]
    [InlineData("pdfa-3u", null, 0, "")]
    [InlineData("pdfa-3a-ua1", null, 0, "")]
    [InlineData("pdfa-3b-paint", null, 0, "")]
    [InlineData("pdfa-3b-paint-cmyk-shading", PdfAIssueKind.DeviceColorSpace, 1, "6.2.4.3-3")]
    [InlineData("pdfa-2b-paint", null, 0, "")]
    [InlineData("pdfa-1b-paint", null, 0, "")]
    [InlineData("pdfa-1b-paint-soft-mask", PdfAIssueKind.ForbiddenFeature, 2, "6.4-1")]
    [InlineData("pdfa-3b-broken", PdfAIssueKind.FontNotEmbedded, 1, "6.2.11.4.1-1")]
    [InlineData("pdfa-4", null, 0, "")]
    [InlineData("pdfa-4e", null, 0, "")]
    [InlineData("pdfa-4f", null, 0, "")]
    [InlineData("pdfa-4-javascript", null, 0, "")]
    [InlineData("pdfa-4-attachment-pdfa", null, 0, "")]
    [InlineData("pdfa-4-info", PdfAIssueKind.ForbiddenFeature, 2, "6.1.3-4, 6.1.3-5")]
    [InlineData("pdfa-4-rev-missing", PdfAIssueKind.IdentificationMismatch, 1, "6.7.3-5")]
    [InlineData("pdfa-4-header-17", PdfAIssueKind.VersionNotSupported, 1, "6.1.2-1")]
    [InlineData("pdfa-4-attachment", PdfAIssueKind.EmbeddedFileNotPdfA, 1, "6.9-3")]
    [InlineData("pdfa-4f-attachment-missing", PdfAIssueKind.EmbeddedFileNotAssociated, 1, "6.9-5")]
    [InlineData("pdfa-4-additional-actions", PdfAIssueKind.ForbiddenFeature, 1, "6.6.3-1")]
    [InlineData("pdfa-4f-empty-tree", null, 0, "")]
    [InlineData("pdfa-4f-associated-only", PdfAIssueKind.EmbeddedFileNotAssociated, 1, "6.9-5")]
    [InlineData("pdfa-4f-uf-null", PdfAIssueKind.EmbeddedFileNotAssociated, 1, "6.9-2")]
    [InlineData("pdfa-4-action-unknown", PdfAIssueKind.ForbiddenAction, 1, "6.6.1-1")]
    [InlineData("pdfa-2b-action-unknown", PdfAIssueKind.ForbiddenAction, 1, "6.5.1-1")]
    public void PdfKitCore_PdfAChecker_SampleVerdicts_MatchVeraPdfRules(string sample, PdfAIssueKind? expected, int count, string veraPdfRule)
    {
        // Arrange: the document of the sample
        using var document = SampleDocument(sample);

        // Act
        var issues = PdfAChecker.Check(document);

        // Assert: nothing for a compliant sample, and the issues of the rules veraPDF reports for a negative control
        Assert.Equal(expected is null, string.IsNullOrEmpty(veraPdfRule));
        Assert.Equal(count, issues.Count);
        Assert.All(issues, issue => Assert.Equal(expected, issue.Kind));
    }

    /// <summary>
    ///     Proves the two rules of PDF/A-1 that only PdfKit applies, because they follow from the PDF 1.4 basis of the
    ///     part and veraPDF 1.30 reports neither on its own: a JPEG 2000 image (the <c>JPXDecode</c> filter) and object
    ///     streams (reported together with the cross-reference stream that a file with object streams must have). PDF/A-2
    ///     allows both.
    /// </summary>
    [Fact]
    public void PdfKitCore_PdfAChecker_Part1Basis_RejectsJpxAndObjectStreamsThatVeraPdfDoesNot()
    {
        // Arrange: a document with a JPEG 2000 image, and one saved with a cross-reference stream and object streams
        static void DrawJpeg2000(PdfDocument built) =>
            built.Pages[0].BeginContent().DrawImage(PdfImage.FromJpeg2000(TestJpeg2000Builder.Jp2(16, 8, 3)), 72, 500, 32, 16).Finish();
        var packed = new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream, UseObjectStreams = true };
        using var jpxPart1 = PdfATestDocuments.Claiming(1, "B", configure: DrawJpeg2000);
        using var jpxPart2 = PdfATestDocuments.Claiming(2, "B", configure: DrawJpeg2000);
        using var packedPart1 = PdfATestDocuments.Claiming(1, "B", options: packed);
        using var packedPart2 = PdfATestDocuments.Claiming(2, "B", options: packed);

        // Act
        var jpx = PdfAChecker.Check(jpxPart1);
        var objectStreams = PdfAChecker.Check(packedPart1);

        // Assert
        var jpxIssue = Assert.Single(jpx);
        Assert.Equal(PdfAIssueKind.ForbiddenFilter, jpxIssue.Kind);
        Assert.Contains("JPXDecode", jpxIssue.Message);
        Assert.Equal([PdfAIssueKind.ForbiddenFeature, PdfAIssueKind.ForbiddenFeature], objectStreams.Select(issue => issue.Kind));
        Assert.Contains("cross-reference stream", objectStreams[0].Message);
        Assert.Contains("object streams", objectStreams[1].Message);
        Assert.Empty(PdfAChecker.Check(jpxPart2));
        Assert.Empty(PdfAChecker.Check(packedPart2));
    }

    /// <summary>
    ///     Builds the document that mirrors a sample of the build.
    /// </summary>
    /// <param name="sample">The name of the sample.</param>
    /// <returns>The reopened document.</returns>
    internal static PdfDocument SampleDocument(string sample) => sample switch
    {
        "pdfa-1b" => PdfATestDocuments.Claiming(1, "B", configure: AddOpaqueReportContent),
        "pdfa-1a" => PdfATestDocuments.Claiming(1, "A", tagged: true, configure: AddOpaqueReportContent),
        "pdfa-1a-untagged" => PdfATestDocuments.Claiming(1, "A", configure: AddOpaqueReportContent),
        "pdfa-1b-soft-mask" => PdfATestDocuments.Claiming(1, "B", configure: built => built.Pages[0].BeginContent().DrawImage(PdfImage.FromPixels(new byte[16], 2, 2, PdfPixelFormat.Rgba32), 420, 620, 64, 64).Finish()),
        "pdfa-1b-alpha" => PdfATestDocuments.Claiming(1, "B", configure: built => built.Pages[0].BeginContent().SetGraphicsState(new PdfExtGState { FillAlpha = 0.5, StrokeAlpha = 0.5, BlendMode = PdfBlendMode.Multiply }).Finish()),
        "pdfa-1b-group" => PdfATestDocuments.Claiming(1, "B", configure: AddOpaqueReportContent, reopened: built => built.Pages[0].Dictionary["Group"] = new PdfDictionary { ["S"] = new PdfName("Transparency") }),
        "pdfa-1b-ocg" => PdfATestDocuments.Claiming(1, "B", configure: AddOpaqueReportContent, reopened: built => built.Catalog["OCProperties"] = new PdfDictionary { ["OCGs"] = new PdfArray() }),
        "pdfa-1b-attachment" => PdfATestDocuments.Claiming(1, "B", configure: built => AttachBytes(built, "sample.md", "text/markdown", "# Sample\n"u8.ToArray())),
        "pdfa-1b-info" => PdfATestDocuments.Claiming(1, "B", configure: AddOpaqueReportContent, reopened: built => built.Info.Title = "A title that the XMP metadata does not have"),
        "pdfa-1b-cross-reference-stream" => PdfATestDocuments.Claiming(1, "B", configure: AddOpaqueReportContent, options: new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream }),
        "pdfa-1b-lzw" => PdfATestDocuments.Claiming(1, "B", configure: AddOpaqueReportContent, reopened: AddLzwImage),
        "pdfa-2b" => PdfATestDocuments.Claiming(2, "B", configure: AddReportContent),
        "pdfa-2u" => PdfATestDocuments.Claiming(2, "U", configure: AddReportContent),
        "pdfa-2a" => PdfATestDocuments.Claiming(2, "A", tagged: true, configure: AddReportContent),
        "pdfa-2b-attachment-pdfa" => PdfATestDocuments.Claiming(2, "B", configure: built => AttachBytes(built, "attached-pdfa-2b.pdf", "application/pdf", PdfATestDocuments.Bytes(2, "B", configure: AddReportContent))),
        "pdfa-2b-attachment-pdfa1" => PdfATestDocuments.Claiming(2, "B", configure: built => AttachBytes(built, "attached-pdfa-1b.pdf", "application/pdf", PdfATestDocuments.Bytes(1, "B", configure: AddOpaqueReportContent))),
        "pdfa-2b-attachment" => PdfATestDocuments.Claiming(2, "B", configure: built => AttachBytes(built, "sample.md", "text/markdown", "# Sample\n"u8.ToArray())),
        "pdfa-2b-javascript" => PdfATestDocuments.Claiming(2, "B", configure: AddReportContent, reopened: built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("JavaScript"), ["JS"] = PdfString.FromText("app.alert('PdfKit');") }),
        "pdfa-2b-pdf20" => PdfATestDocuments.Claiming(2, "B", configure: built => built.Version = new Version(2, 0)),
        "pdfa-3b" => PdfATestDocuments.Claiming(3, "B", configure: AddReportContent),
        "pdfa-3u" => PdfATestDocuments.Claiming(3, "U", configure: AddReportContent),
        "pdfa-3a-ua1" => PdfATestDocuments.Claiming(3, "A", tagged: true, configure: AddReportContent),
        "pdfa-3b-paint" => PdfATestDocuments.Claiming(3, "B", configure: built => DrawPaintSample(built, true)),
        "pdfa-3b-paint-cmyk-shading" => PdfATestDocuments.Claiming(3, "B", configure: DrawCmykShadingSample),
        "pdfa-2b-paint" => PdfATestDocuments.Claiming(2, "B", configure: built => DrawPaintSample(built, true)),
        "pdfa-1b-paint" => PdfATestDocuments.Claiming(1, "B", configure: built => DrawPaintSample(built, false)),
        "pdfa-1b-paint-soft-mask" => PdfATestDocuments.Claiming(1, "B", configure: built => DrawPaintSample(built, true)),
        "pdfa-3b-broken" => PdfATestDocuments.Claiming(3, "B", configure: built => built.Pages[0].BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 580).ShowText("Helvetica is not embedded.").EndText().Finish()),
        "pdfa-4" => PdfATestDocuments.ClaimingPart4(null, AddReportContent),
        "pdfa-4e" => PdfATestDocuments.ClaimingPart4("E", AddReportContent),
        "pdfa-4f" => PdfATestDocuments.ClaimingPart4("F", AddReportContentWithSource),
        "pdfa-4-javascript" => PdfATestDocuments.ClaimingPart4(null, AddReportContent, reopened: built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("JavaScript"), ["JS"] = PdfString.FromText("app.alert('PdfKit');") }),
        "pdfa-4-attachment-pdfa" => PdfATestDocuments.ClaimingPart4(null, built => AttachBytes(built, "attached-pdfa-4.pdf", "application/pdf", PdfATestDocuments.Part4Bytes(null, AddReportContent))),
        "pdfa-4-info" => PdfATestDocuments.ClaimingPart4(null, AddReportContent, reopened: built => built.Info.Title = "PdfKit PDF/A-4 negative control: information dictionary"),
        "pdfa-4-rev-missing" => PdfATestDocuments.ClaimingPart4(null, AddReportContent, revision: null),
        "pdfa-4-header-17" => PdfATestDocuments.ClaimingPart4(null, built =>
        {
            AddReportContent(built);
            built.Version = new Version(1, 7);
        }),
        "pdfa-4-attachment" => PdfATestDocuments.ClaimingPart4(null, built => AttachBytes(built, "sample.md", "text/markdown", "# Sample\n"u8.ToArray())),
        "pdfa-4f-attachment-missing" => PdfATestDocuments.ClaimingPart4("F", AddReportContent),
        "pdfa-4-additional-actions" => PdfATestDocuments.ClaimingPart4(null, AddReportContent, reopened: built => built.Pages[0].Dictionary["AA"] = new PdfDictionary
        {
            ["O"] = new PdfDictionary { ["S"] = new PdfName("Named"), ["N"] = new PdfName("NextPage") },
        }),
        "pdfa-4f-empty-tree" => PdfATestDocuments.ClaimingPart4("F", AddReportContent, reopened: built => built.Catalog["Names"] = new PdfDictionary { ["EmbeddedFiles"] = new PdfDictionary { ["Names"] = new PdfArray() } }),
        "pdfa-4f-associated-only" => PdfATestDocuments.ClaimingPart4("F", AddReportContentWithSource, reopened: built => Assert.IsType<PdfDictionary>(built.Resolve(built.Catalog.Get("Names"))).Remove("EmbeddedFiles")),
        "pdfa-4f-uf-null" => PdfATestDocuments.ClaimingPart4("F", AddReportContentWithSource, reopened: built => built.EmbeddedFiles[0].FileSpecification["UF"] = PdfNull.Instance),
        "pdfa-4-action-unknown" => PdfATestDocuments.ClaimingPart4(null, AddReportContent, reopened: built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("Bogus") }),
        "pdfa-2b-action-unknown" => PdfATestDocuments.Claiming(2, "B", configure: AddReportContent, reopened: built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("Bogus") }),
        _ => throw new ArgumentOutOfRangeException(nameof(sample), sample, "Unknown sample."),
    };

    /// <summary>
    ///     Adds to the first page what a report for PDF/A-1 has: a link, an outline, and page labels (no review annotation,
    ///     because its appearance uses transparency, which PDF/A-1 forbids).
    /// </summary>
    /// <param name="document">The created document.</param>
    private static void AddOpaqueReportContent(PdfDocument document)
    {
        var page = document.Pages[0];
        page.AddLinkAnnotation(new PdfRectangle(72, 560, 200, 574), new Uri("https://example.com/report"), "The report");
        document.OutlineBuilder.Add("First page", PdfDestinationTarget.Fit(page));
        document.SetPageLabels([new PdfPageLabelRange(0, PdfPageLabelStyle.DecimalArabic, null, 1)]);
    }

    /// <summary>
    ///     Adds an image that uses the LZWDecode filter to the resources of the first page.
    /// </summary>
    /// <param name="document">The document.</param>
    private static void AddLzwImage(PdfDocument document)
    {
        var image = new PdfStream(
            new PdfDictionary
            {
                ["Type"] = new PdfName("XObject"),
                ["Subtype"] = new PdfName("Image"),
                ["Width"] = new PdfInteger(1),
                ["Height"] = new PdfInteger(1),
                ["ColorSpace"] = new PdfName("DeviceGray"),
                ["BitsPerComponent"] = new PdfInteger(8),
                ["Filter"] = new PdfName("LZWDecode"),
            },
            new byte[] { 0x80, 0x0B, 0x60, 0x50, 0x22, 0x0C, 0x0C, 0x85, 0x01 });
        var resources = document.Pages[0].Resources;
        var images = document.Resolve(resources.Get("XObject")) as PdfDictionary ?? [];
        images["Lzw"] = document.AddObject(image);
        resources["XObject"] = images;
    }

    /// <summary>
    ///     Adds to the first page what a report has: a review annotation (which uses transparency), a link, an outline,
    ///     and page labels.
    /// </summary>
    /// <param name="document">The created document.</param>
    private static void AddReportContent(PdfDocument document)
    {
        var page = document.Pages[0];
        page.AddHighlightAnnotation(
            [new PdfQuadrilateral((72, 697), (150, 697), (150, 711), (72, 711))],
            "Highlighted for review.",
            new PdfMarkupAnnotationOptions { Author = "Reviewer", Subject = "Review", Color = PdfColor.FromRgb(1, 1, 0) });
        page.AddLinkAnnotation(new PdfRectangle(72, 560, 200, 574), new Uri("https://example.com/report"), "The report");
        document.OutlineBuilder.Add("First page", PdfDestinationTarget.Fit(page));
        document.SetPageLabels([new PdfPageLabelRange(0, PdfPageLabelStyle.DecimalArabic, null, 1)]);
    }

    /// <summary>
    ///     Adds the report content and attaches the Markdown source, as the PDF/A-4f sample has.
    /// </summary>
    /// <param name="document">The created document.</param>
    private static void AddReportContentWithSource(PdfDocument document)
    {
        AddReportContent(document);
        AttachBytes(document, "sample.md", "text/markdown", "# Sample\n"u8.ToArray());
    }

    /// <summary>
    ///     Attaches a file to a created document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="name">The file name.</param>
    /// <param name="mediaType">The media type.</param>
    /// <param name="bytes">The data.</param>
    private static void AttachBytes(PdfDocument document, string name, string mediaType, byte[] bytes) =>
        document.EmbeddedFileBuilder.Add(name, bytes, new PdfEmbeddedFileOptions { MediaType = mediaType, Relationship = PdfAssociatedFileRelationship.Alternative });

    /// <summary>
    ///     Creates the bytes of a one-page document without metadata.
    /// </summary>
    /// <returns>The bytes.</returns>
    private static byte[] CreatePlain()
    {
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        return built.ToArray();
    }
}

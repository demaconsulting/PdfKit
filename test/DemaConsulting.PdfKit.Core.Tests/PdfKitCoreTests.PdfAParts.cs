using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of checking a document against the PDF/A level it claims or a level the caller names: the
///     levels of PDF/A-2 and PDF/A-3, the contract that a document that was not checked never gives an empty result, and
///     the verdicts on the documents that the build validates with veraPDF.
/// </summary>
/// <remarks>
///     Like the other system tests, the tests use only the public API: documents are created with
///     <see cref="PdfDocument"/>, saved, and read back. PdfKit writes PDF/A-3 only, so a document of PDF/A-2 is the
///     saved PDF/A-3 document with the identification in its XMP metadata changed (see <see cref="PdfATestDocuments"/>).
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that a realistic document of each level of PDF/A-2 and PDF/A-3 (text in an embedded font, a review
    ///     annotation with transparency, an outline, a link, and a tagged structure for level A) is checked against the
    ///     level its metadata claims, that the claim maps to that level, and that an explicit check of the same level
    ///     agrees: nothing is reported, and a different part is reported as a mismatch.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="letter">The conformance letter.</param>
    /// <param name="level">The level.</param>
    [Theory]
    [InlineData(2, "A", PdfAConformance.A2a)]
    [InlineData(2, "B", PdfAConformance.A2b)]
    [InlineData(2, "U", PdfAConformance.A2u)]
    [InlineData(3, "A", PdfAConformance.A3a)]
    [InlineData(3, "B", PdfAConformance.A3b)]
    [InlineData(3, "U", PdfAConformance.A3u)]
    public void PdfKitCore_PdfAChecker_ClaimedLevels_ValidatedPerPart(int part, string letter, PdfAConformance level)
    {
        // Arrange: a report document that claims the level
        using var document = PdfATestDocuments.Claiming(part, letter, tagged: letter == "A", configure: AddReportContent);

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
    ///     Proves the contract that a document whose level cannot be checked never gives an empty result: a file without
    ///     metadata, with metadata that lacks the identification, and with a claim of a part that does not exist or that
    ///     this version does not check, and a request for a level this version does not check, each give an issue that
    ///     says why, and the issue of a claim or level that is not checked is the only one.
    /// </summary>
    [Fact]
    public void PdfKitCore_PdfAChecker_UnsupportedOrMissingClaim_NeverEmpty()
    {
        // Arrange: a file without XMP metadata, one with metadata but no identification, and files that claim parts 1, 4, and 5
        using var noMetadata = PdfDocument.Open(CreatePlain());
        using var noClaim = PdfATestDocuments.Claiming(0, null);
        using var part1 = PdfATestDocuments.Claiming(1, "B");
        using var part4 = PdfATestDocuments.Claiming(4, null, 2020);
        using var part5 = PdfATestDocuments.Claiming(5, "B");
        using var clean = PdfATestDocuments.Claiming(3, "B");

        // Act and assert: a missing claim is reported (and the file checked as PDF/A-3b)
        Assert.Contains(PdfAChecker.Check(noMetadata), issue => issue.Kind == PdfAIssueKind.MissingIdentification);
        Assert.Contains(PdfAChecker.Check(noClaim), issue => issue.Kind == PdfAIssueKind.MissingIdentification);

        // Assert: a claim that is not checked is the only issue, with its code
        foreach (var document in new[] { part1, part4, part5 })
        {
            var issue = Assert.Single(PdfAChecker.Check(document));
            Assert.Equal(PdfAIssueKind.UnsupportedConformance, issue.Kind);
            Assert.Equal(PdfErrorCodes.PdfAUnsupportedConformance, issue.Code);
        }

        // Assert: so is a level that is requested and not checked, for a document that would otherwise be clean
        Assert.Empty(PdfAChecker.Check(clean));
        foreach (var level in new[] { PdfAConformance.A1a, PdfAConformance.A1b, PdfAConformance.A4, PdfAConformance.A4e, PdfAConformance.A4f })
        {
            Assert.Equal(PdfAIssueKind.UnsupportedConformance, Assert.Single(PdfAChecker.Check(clean, level)).Kind);
        }
    }

    /// <summary>
    ///     Proves that the checker reports for the documents of the build the verdict that matches the rule veraPDF
    ///     reports for the sample of the same name (the build validates the samples of the generator tool, which are made
    ///     the same way): the clean documents report nothing, and each negative control reports the one issue of the
    ///     rule it breaks.
    /// </summary>
    /// <param name="sample">The sample the document mirrors.</param>
    /// <param name="expected">The kind of the only issue the checker reports, or null for a clean document.</param>
    /// <param name="veraPdfRule">The rule veraPDF reports for the sample, or an empty text for a compliant one.</param>
    [Theory]
    [InlineData("pdfa-2b", null, "")]
    [InlineData("pdfa-2u", null, "")]
    [InlineData("pdfa-2a", null, "")]
    [InlineData("pdfa-2b-attachment-pdfa", null, "")]
    [InlineData("pdfa-2b-attachment", PdfAIssueKind.EmbeddedFileNotPdfA, "6.8-5")]
    [InlineData("pdfa-2b-javascript", PdfAIssueKind.ForbiddenAction, "6.5.1-1")]
    [InlineData("pdfa-2b-pdf20", PdfAIssueKind.VersionNotSupported, "6.1.2-1")]
    [InlineData("pdfa-3b", null, "")]
    [InlineData("pdfa-3b-broken", PdfAIssueKind.FontNotEmbedded, "6.2.11.4.1-1")]
    public void PdfKitCore_PdfAChecker_SampleVerdicts_MatchVeraPdfRules(string sample, PdfAIssueKind? expected, string veraPdfRule)
    {
        // Arrange: the document of the sample
        using var document = SampleDocument(sample);

        // Act
        var issues = PdfAChecker.Check(document);

        // Assert: nothing for a compliant sample, and the one issue of the rule veraPDF reports for a negative control
        Assert.Equal(expected is null, string.IsNullOrEmpty(veraPdfRule));
        if (expected is null)
        {
            Assert.Empty(issues);
        }
        else
        {
            Assert.Equal(expected, Assert.Single(issues).Kind);
        }
    }

    /// <summary>
    ///     Builds the document that mirrors a sample of the build.
    /// </summary>
    /// <param name="sample">The name of the sample.</param>
    /// <returns>The reopened document.</returns>
    private static PdfDocument SampleDocument(string sample) => sample switch
    {
        "pdfa-2b" => PdfATestDocuments.Claiming(2, "B", configure: AddReportContent),
        "pdfa-2u" => PdfATestDocuments.Claiming(2, "U", configure: AddReportContent),
        "pdfa-2a" => PdfATestDocuments.Claiming(2, "A", tagged: true, configure: AddReportContent),
        "pdfa-2b-attachment-pdfa" => PdfATestDocuments.Claiming(2, "B", configure: built => AttachBytes(built, "attached-pdfa-2b.pdf", "application/pdf", PdfATestDocuments.Bytes(2, "B", configure: AddReportContent))),
        "pdfa-2b-attachment" => PdfATestDocuments.Claiming(2, "B", configure: built => AttachBytes(built, "sample.md", "text/markdown", "# Sample\n"u8.ToArray())),
        "pdfa-2b-javascript" => PdfATestDocuments.Claiming(2, "B", configure: AddReportContent, reopened: built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("JavaScript"), ["JS"] = PdfString.FromText("app.alert('PdfKit');") }),
        "pdfa-2b-pdf20" => PdfATestDocuments.Claiming(2, "B", configure: built => built.Version = new Version(2, 0)),
        "pdfa-3b" => PdfATestDocuments.Claiming(3, "B", configure: AddReportContent),
        "pdfa-3b-broken" => PdfATestDocuments.Claiming(3, "B", configure: built => built.Pages[0].BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 580).ShowText("Helvetica is not embedded.").EndText().Finish()),
        _ => throw new ArgumentOutOfRangeException(nameof(sample), sample, "Unknown sample."),
    };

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

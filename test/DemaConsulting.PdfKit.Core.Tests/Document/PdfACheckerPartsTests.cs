using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAChecker unit that concern the levels of the parts: the level model, the identification
///     resolution, the PDF/A-2 rules, and the rules that PDF/A-2 and PDF/A-3 apply by profile.
/// </summary>
/// <remarks>
///     PdfKit writes PDF/A-3 only, so a document of another part is the saved PDF/A-3 document with its XMP identification
///     changed (see <see cref="PdfATestDocuments"/>); defects are introduced through the public object model before
///     saving or on the reopened document, one rule at a time.
/// </remarks>
public class PdfACheckerPartsTests
{
    /// <summary>
    ///     Gets the kinds of the problems found in a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="level">The level to check against, or null for the claimed one.</param>
    /// <returns>The kinds in report order.</returns>
    private static List<PdfAIssueKind> Kinds(PdfDocument document, PdfAConformance? level = null) =>
        PdfAChecker.Check(document, level).Select(issue => issue.Kind).ToList();

    /// <summary>
    ///     Adds an object that the writer reaches from the catalog.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="key">The catalog key.</param>
    /// <param name="value">The object.</param>
    private static void AddToCatalog(PdfDocument document, string key, PdfObject value) => document.Catalog[key] = document.AddObject(value);

    /// <summary>
    ///     Adds a PDF attachment to a created document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="bytes">The attachment.</param>
    private static void AttachPdf(PdfDocument document, byte[] bytes) =>
        document.EmbeddedFileBuilder.Add("attachment.pdf", bytes, new PdfEmbeddedFileOptions { MediaType = "application/pdf", Relationship = PdfAssociatedFileRelationship.Source });

    /// <summary>
    ///     Proves that a document that claims a level of parts 1 to 3 and was built for it reports nothing, both against the
    ///     level it claims and against the level named explicitly.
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
    public void PdfAChecker_Check_CleanDocumentOfSupportedLevel_ReportsNothing(int part, string letter, PdfAConformance level)
    {
        // Arrange
        using var document = PdfATestDocuments.Claiming(part, letter, tagged: letter == "A");

        // Act and assert
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Empty(PdfAChecker.Check(document, level));
    }

    /// <summary>
    ///     Proves that the soft masks that <see cref="PdfContentBuilder"/> writes are allowed by PDF/A-2 and PDF/A-3,
    ///     whether the level is the claimed or an explicit one, and that the document needs no transparency group on the
    ///     page for them (it has the output intent that PDF/A output adds).
    /// </summary>
    /// <param name="part">The part.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void PdfAChecker_Check_BuilderSoftMaskInPart2And3_Passes(int part)
    {
        // Arrange: a document whose page applies an alpha mask and a luminosity mask in DeviceRGB
        var box = PdfRectangle.FromSize(0, 0, 100, 100);
        var alpha = PdfSoftMaskDefinition.Alpha(box, group => group.Rectangle(0, 0, 50, 50).Fill());
        var luminosity = PdfSoftMaskDefinition.Luminosity(
            box,
            group => group.SetFillColor(PdfColor.FromRgb(1, 1, 1)).Rectangle(0, 0, 50, 50).Fill(),
            new PdfSoftMaskOptions { ColorSpace = PdfDeviceColorSpace.DeviceRgb, Backdrop = PdfColor.FromRgb(0, 0, 0) });
        using var document = PdfATestDocuments.Claiming(part, "B", configure: built => built.Pages[0].BeginContent()
            .SaveState().SetGraphicsState(new PdfExtGState { SoftMask = alpha }).Rectangle(0, 0, 10, 10).Fill().RestoreState()
            .SaveState().SetGraphicsState(new PdfExtGState { SoftMask = luminosity }).Rectangle(0, 0, 10, 10).Fill().RestoreState()
            .Finish());

        // Act and assert
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Empty(PdfAChecker.Check(document, part == 2 ? PdfAConformance.A2b : PdfAConformance.A3b));
        Assert.False(document.Pages[0].Dictionary.ContainsKey("Group"));
    }

    /// <summary>
    ///     Proves that the level is resolved from the claim: the same document is clean as PDF/A-2b and reported as PDF/A-3b
    ///     when the rules of the level it claims differ (an attachment of any format is allowed only by PDF/A-3).
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_ClaimedLevel_SelectsTheRulesOfThePart()
    {
        // Arrange: the same document with a text attachment, claiming part 2 and part 3
        static void Attach(PdfDocument built) => built.EmbeddedFileBuilder.Add("notes.txt", "notes"u8.ToArray(), new PdfEmbeddedFileOptions { MediaType = "text/plain", Relationship = PdfAssociatedFileRelationship.Data });
        using var part2 = PdfATestDocuments.Claiming(2, "B", configure: Attach);
        using var part3 = PdfATestDocuments.Claiming(3, "B", configure: Attach);

        // Act
        var issues = PdfAChecker.Check(part2);

        // Assert
        var issue = Assert.Single(issues);
        Assert.Equal(PdfAIssueKind.EmbeddedFileNotPdfA, issue.Kind);
        Assert.Equal("pdfa.embedded-file-not-pdfa", issue.Code);
        Assert.Contains("'notes.txt' is not a PDF file", issue.Message);
        Assert.Contains("PDF/A-2 allows only PDF/A-1 or PDF/A-2 files as attachments", issue.Message);
        Assert.Empty(PdfAChecker.Check(part3));
    }

    /// <summary>
    ///     Proves why a PDF/A-2 attachment is rejected: not a PDF file, another part, no claim, a damaged file, a claim of
    ///     a part that is not allowed, a claim that this version cannot check, and a nested document that fails its check;
    ///     and that a PDF/A-2 attachment that passes its check is accepted.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part2Attachments_AcceptedOnlyWhenPdfA()
    {
        // Arrange: attachments that differ in one respect each
        var attachments = new (string Name, byte[] Bytes, string? Reason)[]
        {
            ("good", PdfATestDocuments.Bytes(2, "B"), null),
            ("good-u", PdfATestDocuments.Bytes(2, "U"), null),
            ("not-a-pdf", "plain text"u8.ToArray(), "is not a PDF file"),
            ("part3", PdfATestDocuments.Bytes(3, "B"), "claims PDF/A-3b;"),
            ("no-claim", PdfATestDocuments.Bytes(0, null), "does not claim a PDF/A level in its XMP metadata"),
            ("damaged", "%PDF-1.7 this is not a document"u8.ToArray(), "cannot be verified because it cannot be opened as a PDF file"),
            ("part1", PdfATestDocuments.Bytes(1, "B"), null),
            ("part1-a", PdfATestDocuments.Bytes(1, "A", tagged: true), null),
            ("part1-failing", PdfATestDocuments.Bytes(1, "B", reopened: built => built.Catalog.Remove("OutputIntents")), "claims PDF/A-1b but fails its check (1 issue; the first: The catalog has no output intent"),
            ("part1-transparent", PdfATestDocuments.Bytes(1, "B", configure: built => built.Pages[0].BeginContent().SetGraphicsState(new PdfExtGState { FillAlpha = 0.5 }).Finish()), "claims PDF/A-1b but fails its check (1 issue; the first: The document uses transparency"),
            ("part4", PdfATestDocuments.Bytes(4, null, 2020), "claims PDF/A-4;"),
            ("part5", PdfATestDocuments.Bytes(5, "B"), "claims PDF/A-5b, which is not a PDF/A level"),
            ("bad-letter", PdfATestDocuments.Bytes(2, "X"), "claims PDF/A-2x, which is not a PDF/A level"),
            ("failing", PdfATestDocuments.Bytes(2, "B", reopened: built => built.Catalog.Remove("OutputIntents")), "claims PDF/A-2b but fails its check (1 issue; the first: The catalog has no output intent"),
        };
        using var document = PdfATestDocuments.Claiming(2, "B", configure: built =>
        {
            foreach (var (name, bytes, _) in attachments)
            {
                built.EmbeddedFileBuilder.Add(name + ".pdf", bytes, new PdfEmbeddedFileOptions { MediaType = "application/pdf", Relationship = PdfAssociatedFileRelationship.Alternative });
            }
        });

        // Act
        var messages = PdfAChecker.Check(document).Where(issue => issue.Kind == PdfAIssueKind.EmbeddedFileNotPdfA).Select(issue => issue.Message).ToList();

        // Assert: one issue per rejected attachment, naming the reason
        Assert.Equal(attachments.Count(attachment => attachment.Reason is not null), messages.Count);
        foreach (var (name, _, reason) in attachments)
        {
            var message = messages.SingleOrDefault(text => text.Contains($"'{name}.pdf' ", StringComparison.Ordinal));
            if (reason is null)
            {
                Assert.Null(message);
            }
            else
            {
                Assert.NotNull(message);
                Assert.Contains(reason, message);
            }
        }
    }

    /// <summary>
    ///     Proves that attachments inside attachments are checked to a depth of 2 and that a deeper one is reported as one
    ///     that cannot be verified.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_NestedAttachments_CheckedToDepthTwo()
    {
        // Arrange: a leaf, a document that holds it, and one more document around that
        var leaf = PdfATestDocuments.Bytes(2, "B");
        var middle = PdfATestDocuments.Bytes(2, "B", configure: built => AttachPdf(built, leaf));
        var outer = PdfATestDocuments.Bytes(2, "B", configure: built => AttachPdf(built, middle));
        using var shallow = PdfATestDocuments.Claiming(2, "B", configure: built => AttachPdf(built, middle));
        using var deep = PdfATestDocuments.Claiming(2, "B", configure: built => AttachPdf(built, outer));

        // Act
        var issues = PdfAChecker.Check(deep);

        // Assert: the document, its attachment, and that one's attachment are checked; the next level is not
        Assert.Empty(PdfAChecker.Check(shallow));
        var issue = Assert.Single(issues);
        Assert.Equal(PdfAIssueKind.EmbeddedFileNotPdfA, issue.Kind);
        Assert.Contains("nested more than 2 levels deep and cannot be verified", issue.Message);
    }

    /// <summary>
    ///     Proves that PDF/A-2 and PDF/A-3 need <c>/F</c> and <c>/UF</c> in the file specification of an embedded file and
    ///     say what the part needs.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="need">What the message says the part needs.</param>
    [Theory]
    [InlineData(2, "PDF/A-2 needs file specifications with /F and /UF.")]
    [InlineData(3, "PDF/A-3 needs associated files.")]
    public void PdfAChecker_Check_FileSpecificationWithoutNames_Reported(int part, string need)
    {
        // Arrange: a document whose attachment lost its /UF
        using var document = PdfATestDocuments.Claiming(part, "B", configure: built => AttachPdf(built, PdfATestDocuments.Bytes(part, "B")));
        Assert.Empty(PdfAChecker.Check(document));
        foreach (var file in document.EmbeddedFiles)
        {
            file.FileSpecification.Remove("UF");
        }

        // Act
        var issue = Assert.Single(PdfAChecker.Check(document), item => item.Kind == PdfAIssueKind.EmbeddedFileNotAssociated);

        // Assert
        Assert.Contains("has no /F and /UF in its file specification", issue.Message);
        Assert.EndsWith(need, issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that only PDF/A-3 needs an associated file: an attachment without a relationship and an <c>/AF</c> entry
    ///     is accepted by PDF/A-2 and reported against PDF/A-3.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_AttachmentWithoutAssociation_ReportedOnlyForPart3()
    {
        // Arrange: a PDF/A-2 document with a PDF/A-2 attachment that is not an associated file
        using var document = PdfATestDocuments.Claiming(2, "B", configure: built => AttachPdf(built, PdfATestDocuments.Bytes(2, "B")));
        document.Catalog.Remove("AF");
        foreach (var file in document.EmbeddedFiles)
        {
            file.FileSpecification.Remove("AFRelationship");
        }

        // Act
        var asPart2 = Kinds(document);
        var asPart3 = Kinds(document, PdfAConformance.A3b);

        // Assert
        Assert.Empty(asPart2);
        Assert.Equal([PdfAIssueKind.IdentificationMismatch, PdfAIssueKind.EmbeddedFileNotAssociated], asPart3);
    }

    /// <summary>
    ///     Proves that the header version range is the same in parts 1 to 3: 1.0 to 1.7 (veraPDF only checks that the
    ///     header of a PDF/A-1 file is well formed, PdfKit applies the range of the other parts), and that PDF 2.0 is reported.
    /// </summary>
    /// <param name="part">The part.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void PdfAChecker_Check_HeaderVersion_RangeOfThePart(int part)
    {
        // Arrange
        using var current = PdfATestDocuments.Claiming(part, "B", configure: built => built.Version = new Version(1, 4));
        using var future = PdfATestDocuments.Claiming(part, "B", configure: built => built.Version = new Version(2, 0));

        // Act
        var issue = Assert.Single(PdfAChecker.Check(future));

        // Assert
        Assert.Empty(PdfAChecker.Check(current));
        Assert.Equal(PdfAIssueKind.VersionNotSupported, issue.Kind);
        Assert.Contains($"The file header names PDF 2.0; PDF/A-{part} needs PDF 1.0 to 1.7.", issue.Message);
    }

    /// <summary>
    ///     Proves that additional actions of a page are reported for PDF/A-2 and PDF/A-3, once with a count.
    /// </summary>
    /// <param name="part">The part.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void PdfAChecker_Check_PageAdditionalActions_Reported(int part)
    {
        // Arrange
        using var document = PdfATestDocuments.Claiming(part, "B", configure: built =>
        {
            built.AddPage(PdfPageSize.A4);
            foreach (var page in built.Pages)
            {
                page.Dictionary["AA"] = new PdfDictionary();
            }
        });

        // Act
        var issue = Assert.Single(PdfAChecker.Check(document));

        // Assert
        Assert.Equal(PdfAIssueKind.ForbiddenFeature, issue.Kind);
        Assert.Equal($"2 page(s) have additional actions (/AA), which PDF/A-{part} forbids.", issue.Message);
    }

    /// <summary>
    ///     Proves that annotation types are an allow-list: the types of ISO 32000-1 that PDF/A allows pass, other types and
    ///     the forbidden ones are reported by name, and a dictionary that only has a similar subtype (an image) is not
    ///     taken for an annotation.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_AnnotationTypes_AllowListEnforced()
    {
        // Arrange: annotations of allowed, undefined, and forbidden types, listed by a page and found by their type entry
        using var document = PdfATestDocuments.Claiming(2, "B", configure: built =>
        {
            static PdfDictionary Annotation(string subtype, bool typed = true)
            {
                var annotation = new PdfDictionary { [PdfNames.Subtype] = new PdfName(subtype) };
                if (typed)
                {
                    annotation[PdfNames.Type] = new PdfName("Annot");
                }

                return annotation;
            }

            built.Pages[0].Dictionary["Annots"] = new PdfArray
            {
                Annotation("Link"),
                Annotation("Polygon", typed: false),
                Annotation("FileAttachment"),
                Annotation("Mystery", typed: false),
                Annotation("3D", typed: false),
            };
            AddToCatalog(built, "Probe", new PdfArray
            {
                Annotation("Sound"),
                Annotation("Image", typed: false),
                new PdfDictionary { [PdfNames.Type] = new PdfName("Annot") },
            });
        });

        // Act
        var messages = PdfAChecker.Check(document).Where(issue => issue.Kind == PdfAIssueKind.ForbiddenFeature).Select(issue => issue.Message).ToList();

        // Assert
        Assert.Equal(3, messages.Count);
        Assert.Contains("The document has 3D annotations, which PDF/A-2 does not allow.", messages);
        Assert.Contains("The document has Mystery annotations, which PDF/A-2 does not allow.", messages);
        Assert.Contains("The document has Sound annotations, which PDF/A-2 does not allow.", messages);
    }

    /// <summary>
    ///     Proves that the output intent profile must be an output or display profile (not a scanner profile) and that
    ///     version 4 profiles are accepted, for PDF/A-2 and PDF/A-3.
    /// </summary>
    /// <param name="part">The part.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void PdfAChecker_Check_OutputIntentProfile_ClassAndVersion(int part)
    {
        // Arrange: the generated profile with its class changed to scanner, and with its version changed to 4
        List<PdfAIssue> Issues(Action<byte[]> change)
        {
            var profile = PdfIccProfiles.SRgb.ToArray();
            change(profile);
            using var document = PdfATestDocuments.Claiming(part, "B", configure: built =>
            {
                var intents = (PdfArray)built.Resolve(built.Catalog["OutputIntents"]);
                var intent = (PdfDictionary)built.Resolve(intents[0]);
                intent["DestOutputProfile"] = built.AddObject(PdfStream.Create(profile, null, new PdfDictionary { ["N"] = new PdfInteger(3) }));
            });
            return [.. PdfAChecker.Check(document)];
        }

        // Act
        var scanner = Issues(profile => "scnr"u8.CopyTo(profile.AsSpan(12)));
        var version4 = Issues(profile => profile[8] = 4);

        // Assert
        Assert.Contains("the profile class 'scnr' is not mntr or prtr", Assert.Single(scanner).Message);
        Assert.Empty(version4);
    }

    /// <summary>
    ///     Proves that the language is required by PDF/A-3a only: PDF/A-1a and PDF/A-2a, which veraPDF does not hold to it,
    ///     and the other letters do not need one.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_LanguageOfLevelA_RequiredByPart3Only()
    {
        // Arrange: tagged documents without a language
        static void RemoveLanguage(PdfDocument document) => document.Catalog.Remove("Lang");
        using var part1 = PdfATestDocuments.Claiming(1, "A", tagged: true, reopened: RemoveLanguage);
        using var part2 = PdfATestDocuments.Claiming(2, "A", tagged: true, reopened: RemoveLanguage);
        using var part3 = PdfATestDocuments.Claiming(3, "A", tagged: true, reopened: RemoveLanguage);

        // Act and assert
        Assert.Empty(PdfAChecker.Check(part1));
        Assert.Empty(PdfAChecker.Check(part2));
        Assert.Equal([PdfAIssueKind.MissingLanguage], Kinds(part3));
    }

    /// <summary>
    ///     Proves that tags and Unicode mapping follow the letter in PDF/A-1 and PDF/A-2 as in PDF/A-3: level A needs tags
    ///     and Unicode, level U (PDF/A-2 only) needs Unicode, and level B needs neither.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="letter">The conformance letter.</param>
    /// <param name="notTagged">Whether an untagged document is reported.</param>
    /// <param name="unicode">Whether a font without a Unicode mapping is reported.</param>
    [Theory]
    [InlineData(1, "A", true, true)]
    [InlineData(1, "B", false, false)]
    [InlineData(2, "A", true, true)]
    [InlineData(2, "U", false, true)]
    [InlineData(2, "B", false, false)]
    public void PdfAChecker_Check_Letters_TagsAndUnicode(int part, string letter, bool notTagged, bool unicode)
    {
        // Arrange: an untagged document with a font that has neither an embedded program nor a Unicode mapping
        using var document = PdfATestDocuments.Claiming(part, letter, configure: built =>
        {
            AddToCatalog(built, "Probe", new PdfDictionary
            {
                [PdfNames.Type] = new PdfName("Font"),
                [PdfNames.Subtype] = new PdfName("Type1"),
                ["BaseFont"] = new PdfName("Probe"),
            });
        });

        // Act
        var kinds = Kinds(document);

        // Assert
        Assert.Equal(notTagged, kinds.Contains(PdfAIssueKind.NotTagged));
        Assert.Equal(unicode, kinds.Contains(PdfAIssueKind.MissingUnicodeMapping));
        Assert.Contains(PdfAIssueKind.FontNotEmbedded, kinds);
    }

    /// <summary>
    ///     Proves that a requested level is checked against the claim: a stronger letter of the same part satisfies it, a
    ///     weaker letter or another part does not (and the mismatch names both), and a document without a claim is told so.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_ExplicitLevel_ComparedWithTheClaim()
    {
        // Arrange
        using var level3b = PdfATestDocuments.Claiming(3, "B");
        using var level2u = PdfATestDocuments.Claiming(2, "U");
        using var level2a = PdfATestDocuments.Claiming(2, "A", tagged: true);
        using var level2b = PdfATestDocuments.Claiming(2, "B");
        using var noClaim = PdfATestDocuments.Claiming(0, null);
        using var part5 = PdfATestDocuments.Claiming(5, "B");

        // Act
        var otherPart = PdfAChecker.Check(level3b, PdfAConformance.A2b);

        // Assert
        var mismatch = Assert.Single(otherPart);
        Assert.Equal(PdfAIssueKind.IdentificationMismatch, mismatch.Kind);
        Assert.Equal("The XMP metadata claims PDF/A-3b; the document is checked as PDF/A-2b.", mismatch.Message);
        Assert.Empty(PdfAChecker.Check(level2u, PdfAConformance.A2b));
        Assert.Empty(PdfAChecker.Check(level2a, PdfAConformance.A2u));
        Assert.Empty(PdfAChecker.Check(level2a, PdfAConformance.A2b));
        Assert.Equal([PdfAIssueKind.IdentificationMismatch], Kinds(level2b, PdfAConformance.A2u));
        Assert.Equal([PdfAIssueKind.IdentificationMismatch], Kinds(level2b, PdfAConformance.A2a).Take(1));
        Assert.Equal(PdfAIssueKind.MissingIdentification, PdfAChecker.Check(noClaim, PdfAConformance.A2b)[0].Kind);
        Assert.Equal("The XMP metadata claims PDF/A-5b; the document is checked as PDF/A-3b.", Assert.Single(PdfAChecker.Check(part5, PdfAConformance.A3b)).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfAChecker.Check(level2b, (PdfAConformance)99));
    }

    /// <summary>
    ///     Proves that a claim that is not a valid level of a part this version checks is reported as a mismatch and the
    ///     rules of the base level of the part still run.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_InvalidLetterOfPart2_MismatchAndBaseLevelRules()
    {
        // Arrange: a claim of PDF/A-2 with the letter X, and without a letter, on documents with no output intent
        using var letter = PdfATestDocuments.Claiming(2, "X", reopened: document => document.Catalog.Remove("OutputIntents"));
        using var none = PdfATestDocuments.Claiming(2, null, reopened: document => document.Catalog.Remove("OutputIntents"));

        // Act and assert
        Assert.Equal([PdfAIssueKind.IdentificationMismatch, PdfAIssueKind.MissingOutputIntent], Kinds(letter));
        Assert.Equal("The XMP metadata states the conformance 'X'; PDF/A-2 allows A, B, U.", PdfAChecker.Check(letter)[0].Message);
        Assert.Equal("The XMP metadata states no conformance; PDF/A-2 allows A, B, U.", PdfAChecker.Check(none)[0].Message);
    }

    /// <summary>
    ///     Proves that a claim of a part that has no level is reported as unsupported, alone, never as a clean document,
    ///     and that the message names the parts this version checks.
    /// </summary>
    /// <param name="part">The claimed part.</param>
    /// <param name="letter">The claimed letter.</param>
    /// <param name="revision">The claimed revision.</param>
    /// <param name="name">The name of the level in the message.</param>
    [Theory]
    [InlineData(5, "B", null, "PDF/A-5b")]
    [InlineData(5, null, 2025, "PDF/A-5")]
    [InlineData(9, "U", null, "PDF/A-9u")]
    public void PdfAChecker_Check_UnsupportedPart_ReportedAloneNeverEmpty(int part, string? letter, int? revision, string name)
    {
        // Arrange: a document that claims the part
        using var document = PdfATestDocuments.Claiming(part, letter, revision);

        // Act
        var claimed = PdfAChecker.Check(document);

        // Assert
        var issue = Assert.Single(claimed);
        Assert.Equal(PdfAIssueKind.UnsupportedConformance, issue.Kind);
        Assert.Equal("pdfa.unsupported-conformance", issue.Code);
        Assert.Contains($"The XMP metadata claims {name};", issue.Message);
        Assert.Contains("this version checks only PDF/A-1, PDF/A-2, PDF/A-3 and PDF/A-4, so no rule was applied and the document was not checked.", issue.Message);
    }

    /// <summary>
    ///     Proves that every level of the enumeration can be requested: none gives the unsupported issue, whatever the
    ///     document is (the mismatch with the claim of the document is what is reported).
    /// </summary>
    /// <param name="level">The level.</param>
    [Theory]
    [MemberData(nameof(Levels))]
    public void PdfAChecker_Check_EveryLevelRequested_NeverUnsupported(PdfAConformance level)
    {
        // Arrange: a clean PDF/A-3b document, and one without any claim
        using var clean = PdfATestDocuments.Claiming(3, "B");
        using var plain = PdfDocument.Open(PdfATestDocuments.Bytes(0, null));

        // Act
        var cleanKinds = Kinds(clean, level);
        var plainKinds = Kinds(plain, level);

        // Assert
        Assert.DoesNotContain(PdfAIssueKind.UnsupportedConformance, cleanKinds);
        Assert.DoesNotContain(PdfAIssueKind.UnsupportedConformance, plainKinds);
        Assert.Contains(PdfAIssueKind.MissingIdentification, plainKinds);
    }

    /// <summary>
    ///     Gets every level of the enumeration, for the theories that run over all of them.
    /// </summary>
    /// <returns>The levels, one per test case.</returns>
    public static TheoryData<PdfAConformance> Levels() => [.. Enum.GetValues<PdfAConformance>()];

    /// <summary>
    ///     Proves that a claim of part 1 with a letter that part does not have reports the claim and applies the rules of
    ///     the base level of the part, and that a claim of part 5 reports only that it is not checked.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_InvalidClaim_ReportsClaimAndChecksBaseLevel()
    {
        // Arrange
        using var part1 = PdfATestDocuments.Claiming(1, "U");
        using var part5 = PdfATestDocuments.Claiming(5, "X");

        // Act and assert
        var mismatch = Assert.Single(PdfAChecker.Check(part1));
        Assert.Equal(PdfAIssueKind.IdentificationMismatch, mismatch.Kind);
        Assert.Equal("The XMP metadata states the conformance 'U'; PDF/A-1 allows A, B.", mismatch.Message);
        Assert.Equal([PdfAIssueKind.UnsupportedConformance], Kinds(part5));
    }

    /// <summary>
    ///     Proves that a document without a PDF/A claim is reported as such and is also checked as PDF/A-3b, so the result
    ///     is not empty.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_NoClaim_ReportsMissingIdentificationAndChecksAsPart3()
    {
        // Arrange: a document without a claim and a missing output intent
        using var document = PdfATestDocuments.Claiming(0, null, reopened: reopened => reopened.Catalog.Remove("OutputIntents"));

        // Act and assert
        Assert.Equal([PdfAIssueKind.MissingIdentification, PdfAIssueKind.MissingOutputIntent], Kinds(document));
    }
}

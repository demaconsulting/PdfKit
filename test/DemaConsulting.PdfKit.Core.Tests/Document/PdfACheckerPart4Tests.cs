using System.Xml.Linq;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAChecker unit that concern the rules of PDF/A-4 (ISO 19005-4, based on PDF 2.0): the header,
///     the revision and the conformance letters, the information dictionary, the absence of extension schemas, the actions
///     and additional actions, the annotation types, and the embedded file rules of the base level and of levels E and F.
/// </summary>
/// <remarks>
///     PdfKit writes PDF/A-3 only, so a document of PDF/A-4 is the saved PDF/A-3 document with its header version set to
///     2.0, its XMP identification changed (<c>pdfaid:rev</c> 2020), and its information dictionary removed (see
///     <see cref="PdfATestDocuments.ClaimingPart4"/>); each test adds one construct through the public object model and
///     shows what PDF/A-4 reports and what the other parts report for the same construct.
/// </remarks>
public class PdfACheckerPart4Tests
{
    /// <summary>
    ///     The XMP namespace of RDF.
    /// </summary>
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";

    /// <summary>
    ///     The XMP namespace of a private schema that has no extension schema description.
    /// </summary>
    private static readonly XNamespace PrivateSchema = "urn:example:pdfkit-test";

    /// <summary>
    ///     Gets the issues of a PDF/A-4 document that was changed before it was saved or after it was reopened.
    /// </summary>
    /// <param name="letter">The conformance letter to claim, or null for the base level.</param>
    /// <param name="configure">Changes the created document, or null.</param>
    /// <param name="reopened">Changes the reopened document, or null.</param>
    /// <param name="level">The level to check against, or null for the claimed one.</param>
    /// <returns>The issues.</returns>
    private static IReadOnlyList<PdfAIssue> Issues(string? letter = null, Action<PdfDocument>? configure = null, Action<PdfDocument>? reopened = null, PdfAConformance? level = null)
    {
        using var document = PdfATestDocuments.ClaimingPart4(letter, configure, reopened);
        return PdfAChecker.Check(document, level);
    }

    /// <summary>
    ///     Gets the issues of a document of another part that was changed after it was reopened.
    /// </summary>
    /// <param name="part">The part to claim.</param>
    /// <param name="reopened">Changes the reopened document.</param>
    /// <returns>The issues.</returns>
    private static IReadOnlyList<PdfAIssue> OtherPartIssues(int part, Action<PdfDocument> reopened)
    {
        using var document = PdfATestDocuments.Claiming(part, "B", reopened: reopened);
        return PdfAChecker.Check(document);
    }

    /// <summary>
    ///     Gets the kinds of a list of issues.
    /// </summary>
    /// <param name="issues">The issues.</param>
    /// <returns>The kinds in report order.</returns>
    private static List<PdfAIssueKind> Kinds(IReadOnlyList<PdfAIssue> issues) => [.. issues.Select(issue => issue.Kind)];

    /// <summary>
    ///     Attaches a file to a created document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="name">The file name.</param>
    /// <param name="mediaType">The media type.</param>
    /// <param name="bytes">The data.</param>
    private static void Attach(PdfDocument document, string name, string mediaType, byte[] bytes) =>
        document.EmbeddedFileBuilder.Add(name, bytes, new PdfEmbeddedFileOptions { MediaType = mediaType, Relationship = PdfAssociatedFileRelationship.Source });

    /// <summary>
    ///     Attaches a text file to a created document.
    /// </summary>
    /// <param name="document">The document.</param>
    private static void AttachText(PdfDocument document) => Attach(document, "notes.txt", "text/plain", "notes"u8.ToArray());

    /// <summary>
    ///     Makes an annotation dictionary.
    /// </summary>
    /// <param name="subtype">The annotation subtype.</param>
    /// <param name="actions">The additional actions, or null.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary Annotation(string subtype, PdfDictionary? actions = null)
    {
        var annotation = new PdfDictionary { ["Type"] = new PdfName("Annot"), ["Subtype"] = new PdfName(subtype) };
        if (actions is not null)
        {
            annotation["AA"] = actions;
        }

        return annotation;
    }

    /// <summary>
    ///     Makes a named action that goes to the next page, which every part allows.
    /// </summary>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary Navigation() => new() { ["S"] = new PdfName("Named"), ["N"] = new PdfName("NextPage") };

    /// <summary>
    ///     Makes an action dictionary of a type with no other entries.
    /// </summary>
    /// <param name="type">The action type.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary ActionOf(string type) => new() { ["S"] = new PdfName(type) };

    /// <summary>
    ///     Puts an information dictionary with the given entries in the trailer.
    /// </summary>
    /// <param name="document">The reopened document.</param>
    /// <param name="entries">The entries.</param>
    private static void SetInformation(PdfDocument document, params (string Key, PdfObject Value)[] entries)
    {
        var information = new PdfDictionary();
        foreach (var (key, value) in entries)
        {
            information[key] = value;
        }

        document.Trailer["Info"] = document.AddObject(information);
    }

    /// <summary>
    ///     Adds a property of a schema that PDF/A does not predefine to the XMP metadata.
    /// </summary>
    /// <param name="document">The reopened document.</param>
    private static void AddPrivateSchema(PdfDocument document)
    {
        var xmp = document.GetXmpMetadataDocument()!;
        xmp.Descendants(Rdf + "Description").First().Add(new XElement(PrivateSchema + "Value", "1"));
        document.SetXmpMetadata(xmp);
    }

    /// <summary>
    ///     Proves that a document that was built for each level of PDF/A-4 reports nothing, as claimed and as the level
    ///     named, and that level F needs only one embedded file of any format.
    /// </summary>
    /// <param name="letter">The conformance letter.</param>
    /// <param name="level">The level.</param>
    [Theory]
    [InlineData(null, PdfAConformance.A4)]
    [InlineData("E", PdfAConformance.A4e)]
    [InlineData("F", PdfAConformance.A4f)]
    public void PdfAChecker_Check_CleanDocumentOfPart4_ReportsNothing(string? letter, PdfAConformance level)
    {
        // Arrange
        using var document = PdfATestDocuments.ClaimingPart4(letter, letter == "F" ? AttachText : null);

        // Act and assert
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Empty(PdfAChecker.Check(document, level));
    }

    /// <summary>
    ///     Proves that the header must name PDF 2.0 (<c>%PDF-2.n</c>) for PDF/A-4, and that a header of PDF 1.7 is reported
    ///     with the range the part needs.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4HeaderVersion_MustBePdf20()
    {
        // Arrange and act
        var issues = Issues(configure: built => built.Version = new Version(1, 7));

        // Assert
        var issue = Assert.Single(issues);
        Assert.Equal(PdfAIssueKind.VersionNotSupported, issue.Kind);
        Assert.Equal("The file header names PDF 1.7; PDF/A-4 needs PDF 2.0 (%PDF-2.n).", issue.Message);
    }

    /// <summary>
    ///     Proves that the revision and the letters are an identification of their own: a missing or other revision, and
    ///     a letter that part 4 does not have, are reported as a mismatch while the rules of the base level still run.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4Identification_RevisionAndLetter()
    {
        // Arrange and act
        using var noRevision = PdfATestDocuments.ClaimingPart4(revision: null);
        using var oldRevision = PdfATestDocuments.ClaimingPart4(revision: 2017);
        using var badLetter = PdfATestDocuments.ClaimingPart4("B");
        using var noOutputIntent = PdfATestDocuments.ClaimingPart4(reopened: built => built.Catalog.Remove("OutputIntents"), revision: 2017);

        // Assert
        Assert.Equal("The XMP metadata states no pdfaid:rev; PDF/A-4 needs pdfaid:rev 2020.", Assert.Single(PdfAChecker.Check(noRevision)).Message);
        Assert.Equal("The XMP metadata states pdfaid:rev 2017; PDF/A-4 needs pdfaid:rev 2020.", Assert.Single(PdfAChecker.Check(oldRevision)).Message);
        var letter = Assert.Single(PdfAChecker.Check(badLetter));
        Assert.Equal(PdfAIssueKind.IdentificationMismatch, letter.Kind);
        Assert.Equal("The XMP metadata states the conformance 'B'; PDF/A-4 allows no letter, E, F.", letter.Message);
        Assert.Equal([PdfAIssueKind.IdentificationMismatch, PdfAIssueKind.MissingOutputIntent], Kinds(PdfAChecker.Check(noOutputIntent)));
    }

    /// <summary>
    ///     Proves that the letter of part 4 must match exactly when a level is named: a document that claims level F is a
    ///     mismatch as PDF/A-4 and as PDF/A-4e, and a PDF/A-3 document is a mismatch as PDF/A-4.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4ExplicitLevel_LetterMustMatchExactly()
    {
        // Arrange
        using var levelF = PdfATestDocuments.ClaimingPart4("F", AttachText);
        using var part3 = PdfATestDocuments.Claiming(3, "B");

        // Act and assert
        Assert.Equal("The XMP metadata claims PDF/A-4f; the document is checked as PDF/A-4.", PdfAChecker.Check(levelF, PdfAConformance.A4)[0].Message);
        Assert.Equal(PdfAIssueKind.IdentificationMismatch, PdfAChecker.Check(levelF, PdfAConformance.A4e)[0].Kind);
        Assert.Equal(PdfAIssueKind.IdentificationMismatch, PdfAChecker.Check(part3, PdfAConformance.A4)[0].Kind);
    }

    /// <summary>
    ///     Proves the information dictionary rules of PDF/A-4: the trailer has none unless the catalog has
    ///     <c>/PieceInfo</c> (6.1.3-4), and a dictionary that is there holds only <c>/ModDate</c> (6.1.3-5); parts 1 to 3
    ///     put no such limit on it.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4InformationDictionary_AbsentUnlessPieceInfoAndOnlyModDate()
    {
        // Arrange: a modification date only, the usual entries, and the same two with a /PieceInfo in the catalog
        var modified = ("ModDate", (PdfObject)PdfString.FromText("D:20260115093000Z"));
        var title = ("Title", (PdfObject)PdfString.FromText("Report"));
        static void PieceInfo(PdfDocument document) => document.Catalog["PieceInfo"] = new PdfDictionary();

        // Act
        var dateOnly = Issues(reopened: built => SetInformation(built, modified));
        var withTitle = Issues(reopened: built => SetInformation(built, modified, title));
        var dateOnlyWithPieceInfo = Issues(reopened: built =>
        {
            SetInformation(built, modified);
            PieceInfo(built);
        });
        var withTitleAndPieceInfo = Issues(reopened: built =>
        {
            SetInformation(built, modified, title);
            PieceInfo(built);
        });

        // Assert: the date alone is still an information dictionary without /PieceInfo
        Assert.Equal(PdfAIssueKind.ForbiddenFeature, Assert.Single(dateOnly).Kind);
        Assert.Equal("The trailer has an information dictionary (/Info), which PDF/A-4 forbids unless the catalog has /PieceInfo (use XMP metadata instead).", dateOnly[0].Message);
        Assert.Equal(2, withTitle.Count);
        Assert.Equal("The information dictionary has the entries /Title; PDF/A-4 allows only /ModDate.", withTitle[1].Message);
        Assert.Empty(dateOnlyWithPieceInfo);
        Assert.Equal("The information dictionary has the entries /Title; PDF/A-4 allows only /ModDate.", Assert.Single(withTitleAndPieceInfo).Message);
        Assert.Empty(OtherPartIssues(2, built => SetInformation(built, modified, title)));
    }

    /// <summary>
    ///     Proves that PDF/A-4 needs no extension schema descriptions (its profile has no such rule), while PDF/A-2 and
    ///     PDF/A-3 report a schema that PDF/A does not predefine.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4PrivateSchema_NeedsNoExtensionSchema()
    {
        // Arrange and act
        var part4 = Issues(reopened: AddPrivateSchema);
        var part2 = OtherPartIssues(2, AddPrivateSchema);
        var part3 = OtherPartIssues(3, AddPrivateSchema);

        // Assert
        Assert.Empty(part4);
        Assert.Equal([PdfAIssueKind.MissingExtensionSchema], Kinds(part2));
        Assert.Equal([PdfAIssueKind.MissingExtensionSchema], Kinds(part3));
    }

    /// <summary>
    ///     Proves that JavaScript is allowed in PDF/A-4 (an open action, an action of a link annotation, and an action with
    ///     only a <c>/JS</c> entry) and still forbidden in PDF/A-2 and PDF/A-3, and that the other forbidden actions are
    ///     reported by name in PDF/A-4.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4Actions_JavaScriptAllowedOthersForbidden()
    {
        // Arrange
        static void OpenWithScript(PdfDocument document) =>
            document.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("JavaScript"), ["JS"] = PdfString.FromText("app.alert('PdfKit');") };
        static void LinkWithScript(PdfDocument document) =>
            document.Pages[0].Dictionary["Annots"] = new PdfArray
            {
                new PdfDictionary
                {
                    ["Type"] = new PdfName("Annot"),
                    ["Subtype"] = new PdfName("Link"),
                    ["A"] = new PdfDictionary { ["S"] = new PdfName("JavaScript"), ["JS"] = PdfString.FromText("1;") },
                },
            };

        // Act
        var open = Issues(reopened: OpenWithScript);
        var link = Issues(reopened: LinkWithScript);
        var launch = Issues(reopened: built => built.Catalog["OpenAction"] = ActionOf("Launch"));
        var richMedia = Issues(reopened: built => built.Catalog["OpenAction"] = ActionOf("RichMediaExecute"));
        var navigation = Issues(reopened: built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("Named"), ["N"] = new PdfName("NextPage") });
        var named = Issues(reopened: built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("Named"), ["N"] = new PdfName("Print") });

        // Assert
        Assert.Empty(open);
        Assert.Empty(link);
        Assert.Empty(richMedia);
        Assert.Empty(navigation);
        Assert.Equal("The document uses the Launch action, which PDF/A forbids.", Assert.Single(launch).Message);
        Assert.Equal("The document uses the Named Print action, which PDF/A forbids.", Assert.Single(named).Message);
        Assert.Equal([PdfAIssueKind.ForbiddenAction], Kinds(OtherPartIssues(2, OpenWithScript)));
        Assert.Equal([PdfAIssueKind.ForbiddenAction], Kinds(OtherPartIssues(3, OpenWithScript)));
    }

    /// <summary>
    ///     Proves that the SetOCGState and GoTo3DView actions are allowed in PDF/A-4e only.
    /// </summary>
    /// <param name="letter">The conformance letter.</param>
    /// <param name="allowed">Whether the level allows the actions.</param>
    [Theory]
    [InlineData(null, false)]
    [InlineData("E", true)]
    [InlineData("F", false)]
    public void PdfAChecker_Check_Part4Actions_SetOcgStateAndGoTo3DViewOnlyInLevelE(string? letter, bool allowed)
    {
        // Arrange
        static void Act(PdfDocument built)
        {
            built.Catalog["OpenAction"] = ActionOf("SetOCGState");
            built.Catalog["Probe"] = built.AddObject(ActionOf("GoTo3DView"));
        }

        // Act
        var issues = Issues(letter, reopened: Act, configure: letter == "F" ? AttachText : null);

        // Assert
        if (allowed)
        {
            Assert.Empty(issues);
        }
        else
        {
            Assert.Equal(["The document uses the GoTo3DView action, which PDF/A forbids.", "The document uses the SetOCGState action, which PDF/A forbids."], issues.Select(issue => issue.Message));
        }
    }

    /// <summary>
    ///     Proves that only the keys E, X, D, U, Fo, and Bl are allowed in the additional actions of the catalog, a page,
    ///     and an annotation that is not a widget, that the keys are reported once by name, that a widget is not held to
    ///     the limit, and that PDF/A-2 and PDF/A-3 forbid the entry itself.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4AdditionalActions_OnlyTheAllowedKeys()
    {
        // Arrange: an allowed key on the page, then forbidden keys on the catalog, the page, and an annotation
        static PdfDictionary Allowed() => new() { ["E"] = Navigation(), ["Fo"] = Navigation(), ["Bl"] = Navigation() };
        static PdfDictionary Forbidden(string key) => new() { [key] = Navigation() };

        // Act
        var allowed = Issues(reopened: built => built.Pages[0].Dictionary["AA"] = Allowed());
        var catalog = Issues(reopened: built => built.Catalog["AA"] = Forbidden("WC"));
        var page = Issues(reopened: built => built.Pages[0].Dictionary["AA"] = new PdfDictionary { ["O"] = Navigation(), ["C"] = Navigation() });
        var annotation = Issues(reopened: built => built.Pages[0].Dictionary["Annots"] = new PdfArray { Annotation("Link", Forbidden("PO")) });
        var indirect = Issues(reopened: built => built.Pages[0].Dictionary["AA"] = built.AddObject(Forbidden("PV")));
        var widget = Issues(reopened: built => built.Pages[0].Dictionary["Annots"] = new PdfArray { Annotation("Widget", Forbidden("K")) });

        // Assert
        Assert.Empty(allowed);
        Assert.Equal("The additional actions (/AA) of the catalog, a page, or an annotation have the keys WC; PDF/A-4 allows only E, X, D, U, Fo, Bl.", Assert.Single(catalog).Message);
        Assert.Equal(PdfAIssueKind.ForbiddenFeature, Assert.Single(page).Kind);
        Assert.Contains("the keys C, O;", page[0].Message);
        Assert.Contains("the keys PO;", Assert.Single(annotation).Message);
        Assert.Contains("the keys PV;", Assert.Single(indirect).Message);
        Assert.Empty(widget);
        Assert.Equal([PdfAIssueKind.ForbiddenFeature], Kinds(OtherPartIssues(2, built => built.Pages[0].Dictionary["AA"] = Allowed())));
        Assert.Equal([PdfAIssueKind.ForbiddenFeature], Kinds(OtherPartIssues(3, built => built.Catalog["AA"] = Allowed())));
    }

    /// <summary>
    ///     Proves the annotation allow-list of PDF/A-4: a file attachment only in level F, 3D and rich media only in level
    ///     E, a projection annotation in every level, and sound, movie, and screen annotations in none.
    /// </summary>
    /// <param name="letter">The conformance letter.</param>
    /// <param name="subtype">The annotation subtype.</param>
    /// <param name="allowed">Whether the level allows it.</param>
    [Theory]
    [InlineData(null, "FileAttachment", false)]
    [InlineData("E", "FileAttachment", false)]
    [InlineData("F", "FileAttachment", true)]
    [InlineData(null, "3D", false)]
    [InlineData("E", "3D", true)]
    [InlineData("F", "3D", false)]
    [InlineData(null, "RichMedia", false)]
    [InlineData("E", "RichMedia", true)]
    [InlineData("F", "RichMedia", false)]
    [InlineData(null, "Projection", true)]
    [InlineData("E", "Projection", true)]
    [InlineData("F", "Projection", true)]
    [InlineData(null, "Sound", false)]
    [InlineData("E", "Movie", false)]
    [InlineData("F", "Screen", false)]
    public void PdfAChecker_Check_Part4AnnotationTypes_ByLevel(string? letter, string subtype, bool allowed)
    {
        // Arrange and act
        var issues = Issues(letter, letter == "F" ? AttachText : null, built => built.Pages[0].Dictionary["Annots"] = new PdfArray { Annotation(subtype) });

        // Assert
        if (allowed)
        {
            Assert.Empty(issues);
        }
        else
        {
            var issue = Assert.Single(issues);
            Assert.Equal(PdfAIssueKind.ForbiddenFeature, issue.Kind);
            Assert.Equal($"The document has {subtype} annotations, which PDF/A-4 does not allow.", issue.Message);
        }
    }

    /// <summary>
    ///     Proves that the base level of PDF/A-4 allows only PDF/A-1, PDF/A-2, and PDF/A-4 files as attachments, and why a
    ///     file is rejected: a file that is not a PDF, a PDF/A-3 file, a PDF/A-4 file that fails its own check, and a file
    ///     with no claim.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4Attachments_BaseLevelAllowsOnlyPdfA124()
    {
        // Arrange: attachments that differ in one respect each
        var attachments = new (string Name, byte[] Bytes, string? Reason)[]
        {
            ("part1", PdfATestDocuments.Bytes(1, "B"), null),
            ("part2", PdfATestDocuments.Bytes(2, "U"), null),
            ("part4", PdfATestDocuments.Part4Bytes(), null),
            ("part3", PdfATestDocuments.Bytes(3, "B"), "claims PDF/A-3b;"),
            ("not-a-pdf", "plain text"u8.ToArray(), "is not a PDF file"),
            ("no-claim", PdfATestDocuments.Bytes(0, null), "does not claim a PDF/A level in its XMP metadata"),
            ("part4-failing", PdfATestDocuments.Part4Bytes(reopened: built => built.Catalog.Remove("OutputIntents")), "claims PDF/A-4 but fails its check (1 issue; the first: The catalog has no output intent"),
        };
        using var document = PdfATestDocuments.ClaimingPart4(configure: built =>
        {
            foreach (var (name, bytes, _) in attachments)
            {
                built.EmbeddedFileBuilder.Add(name + ".pdf", bytes, new PdfEmbeddedFileOptions { MediaType = "application/pdf", Relationship = PdfAssociatedFileRelationship.Alternative });
            }
        });

        // Act
        var messages = PdfAChecker.Check(document).Where(issue => issue.Kind == PdfAIssueKind.EmbeddedFileNotPdfA).Select(issue => issue.Message).ToList();

        // Assert: one issue per rejected attachment, naming the reason and what PDF/A-4 allows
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
                Assert.Contains("PDF/A-4 allows only PDF/A-1, PDF/A-2, or PDF/A-4 files as attachments", message);
            }
        }
    }

    /// <summary>
    ///     Proves that levels E and F of PDF/A-4 allow an attachment of any format, and that the base level and PDF/A-3
    ///     differ: the base level rejects it, and PDF/A-3 allows any format as an associated file.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4Attachments_LevelsEAndFAllowAnyFormat()
    {
        // Arrange
        using var baseLevel = PdfATestDocuments.ClaimingPart4(configure: AttachText);
        using var levelE = PdfATestDocuments.ClaimingPart4("E", AttachText);
        using var levelF = PdfATestDocuments.ClaimingPart4("F", AttachText);

        // Act and assert
        Assert.Equal([PdfAIssueKind.EmbeddedFileNotPdfA], Kinds(PdfAChecker.Check(baseLevel)));
        Assert.Empty(PdfAChecker.Check(levelE));
        Assert.Empty(PdfAChecker.Check(levelF));
    }

    /// <summary>
    ///     Proves that PDF/A-4f needs an <c>/EmbeddedFiles</c> name tree (veraPDF 6.9-5) and the other levels do not, that
    ///     the message names the level, and that an embedded file in PDF/A-4 needs the file names, a relationship, and a
    ///     media type but not an <c>/AF</c> listing (PDF/A-3 needs it).
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4EmbeddedFiles_LevelFNeedsOneAndDetailsFollowThePart()
    {
        // Arrange
        static void WithoutRelationship(PdfDocument built)
        {
            foreach (var file in built.EmbeddedFiles)
            {
                file.FileSpecification.Remove("AFRelationship");
            }
        }

        static void WithoutNames(PdfDocument built)
        {
            foreach (var file in built.EmbeddedFiles)
            {
                file.FileSpecification.Remove("UF");
            }
        }

        // Act
        var noFile = Issues("F");
        var levelEWithoutFile = Issues("E");
        var notListed = Issues("F", AttachText, built => built.Catalog.Remove("AF"));
        var noRelationship = Issues("F", AttachText, WithoutRelationship);
        var noNames = Issues("F", AttachText, WithoutNames);

        // Assert
        var missing = Assert.Single(noFile);
        Assert.Equal(PdfAIssueKind.EmbeddedFileNotAssociated, missing.Kind);
        Assert.Equal("The catalog has no /EmbeddedFiles name tree in its name dictionary; PDF/A-4f needs one.", missing.Message);
        Assert.Empty(levelEWithoutFile);
        Assert.Empty(notListed);
        Assert.Contains("has no /AFRelationship", Assert.Single(noRelationship).Message);
        Assert.Contains("has no /F and /UF in its file specification", Assert.Single(noNames).Message);
        Assert.Contains("PDF/A-4 needs file specifications with /F and /UF", noNames[0].Message);
    }

    /// <summary>
    ///     Proves that what PDF/A-4 keeps from the earlier parts is still checked and what it drops is not: a font program
    ///     that is not embedded is reported, while a document that is not tagged and a font without a Unicode mapping are
    ///     not (no level of part 4 has the requirement), and transparency and optional content are allowed.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4SharedRules_KeptAndDropped()
    {
        // Arrange: an untagged document with a non-embedded font without a mapping, an alpha, and optional content
        var probe = new PdfDictionary
        {
            ["Type"] = new PdfName("Font"),
            ["Subtype"] = new PdfName("Type1"),
            ["BaseFont"] = new PdfName("Probe"),
        };

        // Act
        var issues = Issues(reopened: built =>
        {
            built.Catalog["Probe"] = built.AddObject(probe);
            built.Catalog["Alpha"] = built.AddObject(new PdfDictionary { ["Type"] = new PdfName("ExtGState"), ["ca"] = new PdfReal(0.5), ["BM"] = new PdfName("Multiply") });
            built.Catalog["OCProperties"] = new PdfDictionary { ["OCGs"] = new PdfArray(), ["D"] = new PdfDictionary() };
        });

        // Assert
        Assert.Equal([PdfAIssueKind.FontNotEmbedded], Kinds(issues));
    }

    /// <summary>
    ///     Proves that an automatic optional content state is still reported in PDF/A-4, as in the earlier parts.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4OptionalContentAutomaticState_Reported()
    {
        // Arrange and act
        var issues = Issues(reopened: built => built.Catalog["OCProperties"] = new PdfDictionary
        {
            ["OCGs"] = new PdfArray(),
            ["D"] = new PdfDictionary { ["AS"] = new PdfArray() },
        });

        // Assert
        var issue = Assert.Single(issues);
        Assert.Equal(PdfAIssueKind.ForbiddenFeature, issue.Kind);
        Assert.Contains("/AS", issue.Message);
    }
}

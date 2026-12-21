using System.Xml.Linq;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAChecker unit that concern the rules of PDF/A-1 (ISO 19005-1): what PDF 1.4 does not have
///     (transparency, optional content, embedded files, cross-reference and object streams, JPEG 2000), the action,
///     annotation, and ICC profile limits, and the equivalence of the information dictionary and the XMP metadata.
/// </summary>
/// <remarks>
///     PdfKit writes PDF/A-3 only, so a document of PDF/A-1 is the saved PDF/A-3 document with its XMP identification
///     changed (see <see cref="PdfATestDocuments"/>); each test adds one construct through the public object model and
///     shows that PDF/A-1 reports it and PDF/A-2, which allows it (or checks it differently), does not.
/// </remarks>
public class PdfACheckerPart1Tests
{
    /// <summary>
    ///     The XMP namespace of the Dublin Core schema.
    /// </summary>
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";

    /// <summary>
    ///     The XMP namespace of RDF.
    /// </summary>
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";

    /// <summary>
    ///     Gets the issues of a document that claims a part and was changed after it was reopened.
    /// </summary>
    /// <param name="part">The part to claim.</param>
    /// <param name="reopened">Changes the reopened document.</param>
    /// <returns>The issues.</returns>
    private static IReadOnlyList<PdfAIssue> Issues(int part, Action<PdfDocument> reopened)
    {
        using var document = PdfATestDocuments.Claiming(part, "B", reopened: reopened);
        return PdfAChecker.Check(document);
    }

    /// <summary>
    ///     Adds an object that the checker reaches from the catalog.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="key">The catalog key.</param>
    /// <param name="value">The object.</param>
    private static void AddToCatalog(PdfDocument document, string key, PdfObject value) => document.Catalog[key] = document.AddObject(value);

    /// <summary>
    ///     Creates a graphics state dictionary.
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary GraphicsState(params (string Key, PdfObject Value)[] entries)
    {
        var state = new PdfDictionary { ["Type"] = new PdfName("ExtGState") };
        foreach (var (key, value) in entries)
        {
            state[key] = value;
        }

        return state;
    }

    /// <summary>
    ///     Adds the construct of a transparency scenario to a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="scenario">The name of the scenario.</param>
    private static void AddTransparency(PdfDocument document, string scenario)
    {
        var group = new PdfDictionary { ["S"] = new PdfName("Transparency") };
        switch (scenario)
        {
            case "image-soft-mask":
                var mask = document.AddObject(PdfStream.Create(new byte[] { 255 }, null, new PdfDictionary { ["Subtype"] = new PdfName("Image") }));
                AddToCatalog(document, "Probe", PdfStream.Create(new byte[] { 0 }, null, new PdfDictionary { ["Subtype"] = new PdfName("Image"), ["SMask"] = mask }));
                break;
            case "graphics-state-soft-mask":
                AddToCatalog(document, "Probe", GraphicsState(("SMask", new PdfDictionary { ["S"] = new PdfName("Alpha") })));
                break;
            case "blend-mode":
                AddToCatalog(document, "Probe", GraphicsState(("BM", new PdfName("Multiply"))));
                break;
            case "blend-mode-array":
                AddToCatalog(document, "Probe", GraphicsState(("BM", new PdfArray { new PdfName("Screen"), new PdfName("Normal") })));
                break;
            case "stroking-alpha":
                AddToCatalog(document, "Probe", GraphicsState(("CA", new PdfReal(0.5))));
                break;
            case "nonstroking-alpha":
                AddToCatalog(document, "Probe", GraphicsState(("ca", new PdfReal(0.25))));
                break;
            case "annotation-opacity":
                document.Pages[0].Dictionary["Annots"] = new PdfArray
                {
                    new PdfDictionary { ["Type"] = new PdfName("Annot"), ["Subtype"] = new PdfName("Link"), ["CA"] = new PdfReal(0.5) },
                };
                break;
            case "page-group":
                document.Pages[0].Dictionary["Group"] = group;
                break;
            case "form-group":
                AddToCatalog(document, "Probe", PdfStream.Create(new byte[] { 0 }, null, new PdfDictionary { ["Subtype"] = new PdfName("Form"), ["Group"] = group }));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown scenario.");
        }
    }

    /// <summary>
    ///     Proves that PDF/A-1 reports each kind of transparency once, naming it, and that PDF/A-2, which allows
    ///     transparency, reports none: an image soft mask, a graphics state soft mask, a blend mode (also the first of an
    ///     array), a stroking and a nonstroking alpha, the opacity of an annotation, and a transparency group on a page and
    ///     on a form.
    /// </summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="kind">What the message names.</param>
    [Theory]
    [InlineData("image-soft-mask", "an image soft mask (/SMask)")]
    [InlineData("graphics-state-soft-mask", "a graphics state soft mask (/SMask)")]
    [InlineData("blend-mode", "the blend mode Multiply (/BM)")]
    [InlineData("blend-mode-array", "the blend mode Screen (/BM)")]
    [InlineData("stroking-alpha", "a stroking alpha or annotation opacity other than 1.0 (/CA)")]
    [InlineData("nonstroking-alpha", "a nonstroking alpha other than 1.0 (/ca)")]
    [InlineData("annotation-opacity", "a stroking alpha or annotation opacity other than 1.0 (/CA)")]
    [InlineData("page-group", "a transparency group (/Group)")]
    [InlineData("form-group", "a transparency group (/Group)")]
    public void PdfAChecker_Check_Part1Transparency_ReportedByKind(string scenario, string kind)
    {
        // Act
        var part1 = Issues(1, document => AddTransparency(document, scenario));
        var part2 = Issues(2, document => AddTransparency(document, scenario));

        // Assert
        var issue = Assert.Single(part1);
        Assert.Equal(PdfAIssueKind.ForbiddenFeature, issue.Kind);
        Assert.Equal($"The document uses transparency ({kind}), which PDF/A-1 forbids.", issue.Message);
        Assert.Empty(part2);
    }

    /// <summary>
    ///     Proves that the soft masks that <see cref="PdfContentBuilder"/> writes are reported for PDF/A-1 as the graphics
    ///     state soft mask and as the transparency group of the mask group form (one issue for each kind, although the
    ///     document has three masks), and that the clearing mask the builder writes, <c>/SMask /None</c>, is not.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_BuilderSoftMaskInPart1_ReportsSoftMaskAndGroup()
    {
        // Arrange: documents whose first page applies luminosity and alpha masks, or only the clearing mask
        var box = PdfRectangle.FromSize(0, 0, 100, 100);
        var luminosity = PdfSoftMaskDefinition.Luminosity(box, group => group.Rectangle(0, 0, 50, 50).Fill());
        var alpha = PdfSoftMaskDefinition.Alpha(box, group => group.Rectangle(0, 0, 50, 50).Fill());
        using var masked = PdfATestDocuments.Claiming(1, "B", configure: built => built.Pages[0].BeginContent()
            .SaveState().SetGraphicsState(new PdfExtGState { SoftMask = luminosity }).Rectangle(0, 0, 10, 10).Fill().RestoreState()
            .SaveState().SetGraphicsState(new PdfExtGState { SoftMask = alpha }).Rectangle(0, 0, 10, 10).Fill().RestoreState()
            .Finish());
        using var cleared = PdfATestDocuments.Claiming(1, "B", configure: built => built.Pages[0].BeginContent()
            .SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None })
            .Finish());

        // Act
        var maskedIssues = PdfAChecker.Check(masked);

        // Assert: the soft mask and the group, in the order of the kinds; nothing for the clearing mask
        Assert.Equal(
            [
                "The document uses transparency (a graphics state soft mask (/SMask)), which PDF/A-1 forbids.",
                "The document uses transparency (a transparency group (/Group)), which PDF/A-1 forbids.",
            ],
            maskedIssues.Select(issue => issue.Message));
        Assert.All(maskedIssues, issue => Assert.Equal(PdfAIssueKind.ForbiddenFeature, issue.Kind));
        Assert.Empty(PdfAChecker.Check(cleared));
    }

    /// <summary>
    ///     Proves that the values PDF/A-1 allows are not reported: the blend modes Normal and Compatible, the alpha 1.0
    ///     (as an integer too), no soft mask (<c>/SMask /None</c>), and a group that is not a transparency group.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1AllowedTransparencyValues_NotReported()
    {
        // Act
        var issues = Issues(1, document =>
        {
            AddToCatalog(document, "Normal", GraphicsState(("BM", new PdfName("Normal")), ("CA", new PdfReal(1.0)), ("ca", new PdfInteger(1)), ("SMask", new PdfName("None"))));
            AddToCatalog(document, "Compatible", GraphicsState(("BM", new PdfName("Compatible"))));
            document.Pages[0].Dictionary["Group"] = new PdfDictionary { ["S"] = new PdfName("Other") };
        });

        // Assert
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that a cross-reference stream is reported for PDF/A-1 (alone, when the objects are not packed) and that a
    ///     file with object streams is reported for both, and that PDF/A-2 and a classic table are not.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1CrossReferenceAndObjectStreams_Reported()
    {
        // Arrange
        var stream = new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream };
        var packed = new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream, UseObjectStreams = true };
        using var table = PdfATestDocuments.Claiming(1, "B");
        using var streamOnly = PdfATestDocuments.Claiming(1, "B", options: stream);
        using var objectStreams = PdfATestDocuments.Claiming(1, "B", options: packed);
        using var part2 = PdfATestDocuments.Claiming(2, "B", options: packed);

        // Act
        var streamIssues = PdfAChecker.Check(streamOnly);
        var packedIssues = PdfAChecker.Check(objectStreams);

        // Assert
        Assert.Empty(PdfAChecker.Check(table));
        Assert.Equal("The file uses a cross-reference stream, which PDF/A-1 forbids (it is based on PDF 1.4).", Assert.Single(streamIssues).Message);
        Assert.Equal(
            [
                "The file uses a cross-reference stream, which PDF/A-1 forbids (it is based on PDF 1.4).",
                "The file packs objects into object streams, which PDF/A-1 forbids (it is based on PDF 1.4).",
            ],
            packedIssues.Select(issue => issue.Message));
        Assert.Empty(PdfAChecker.Check(part2));
    }

    /// <summary>
    ///     Proves that streams with the JPXDecode filter, alone or in a filter array, are counted in one issue for PDF/A-1
    ///     (a rule veraPDF 1.30 does not report) and not reported for PDF/A-2.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1Jpx_ReportedOnceWithCount()
    {
        // Arrange
        static void AddJpx(PdfDocument document)
        {
            AddToCatalog(document, "Single", new PdfStream(new PdfDictionary { ["Filter"] = new PdfName("JPXDecode") }, new byte[] { 1 }));
            AddToCatalog(document, "Chained", new PdfStream(new PdfDictionary { ["Filter"] = new PdfArray { new PdfName("ASCIIHexDecode"), new PdfName("JPXDecode") } }, new byte[] { 1 }));
        }

        // Act
        var part1 = Issues(1, AddJpx);
        var part2 = Issues(2, AddJpx);

        // Assert
        var issue = Assert.Single(part1);
        Assert.Equal(PdfAIssueKind.ForbiddenFilter, issue.Kind);
        Assert.Equal("2 stream(s) use the JPXDecode filter, which PDF/A-1 forbids because PDF 1.4 has no JPEG 2000 compression.", issue.Message);
        Assert.Empty(part2);
    }

    /// <summary>
    ///     Proves that optional content is reported for PDF/A-1 once, without a second report for the automatic states
    ///     that the later parts check, and that PDF/A-2 allows optional content but not its automatic states.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1OptionalContent_ReportedInsteadOfAutomaticStates()
    {
        // Arrange
        static void Add(PdfDocument document, bool automatic)
        {
            var layer = document.AddObject(new PdfDictionary { ["Type"] = new PdfName("OCG"), ["Name"] = PdfString.FromText("Layer") });
            var configuration = new PdfDictionary { ["Order"] = new PdfArray { layer } };
            if (automatic)
            {
                configuration["AS"] = new PdfArray();
            }

            document.Catalog["OCProperties"] = new PdfDictionary { ["OCGs"] = new PdfArray { layer }, ["D"] = configuration };
        }

        // Act
        var plain1 = Issues(1, document => Add(document, false));
        var automatic1 = Issues(1, document => Add(document, true));
        var plain2 = Issues(2, document => Add(document, false));
        var automatic2 = Issues(2, document => Add(document, true));

        // Assert
        Assert.Equal("The catalog has optional content (/OCProperties), which PDF/A-1 forbids (it is based on PDF 1.4).", Assert.Single(plain1).Message);
        Assert.Equal(plain1[0].Message, Assert.Single(automatic1).Message);
        Assert.Empty(plain2);
        Assert.Contains("/AS", Assert.Single(automatic2).Message);
    }

    /// <summary>
    ///     Proves that PDF/A-1 reports embedded files once however they are embedded (an attachment, a name tree, or a
    ///     file specification with a stream), that PDF/A-2 judges an attachment by what it is, and that a document without
    ///     embedded files is clean.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1EmbeddedFiles_ReportedOnce()
    {
        // Arrange
        static void Attach(PdfDocument document) =>
            document.EmbeddedFileBuilder.Add("notes.txt", "notes"u8.ToArray(), new PdfEmbeddedFileOptions { MediaType = "text/plain", Relationship = PdfAssociatedFileRelationship.Data });
        using var attached = PdfATestDocuments.Claiming(1, "B", configure: Attach);
        using var part2 = PdfATestDocuments.Claiming(2, "B", configure: Attach);
        var tree = Issues(1, document => document.Catalog["Names"] = new PdfDictionary { ["EmbeddedFiles"] = new PdfDictionary { ["Names"] = new PdfArray() } });
        var specification = Issues(
            1,
            document => AddToCatalog(
                document,
                "Probe",
                new PdfDictionary { ["Type"] = new PdfName("Filespec"), ["F"] = PdfString.FromText("a.txt"), ["EF"] = new PdfDictionary { ["F"] = document.AddObject(PdfStream.Create(new byte[] { 1 })) } }));
        var plain = Issues(1, _ => { });

        // Act
        var attachedIssues = PdfAChecker.Check(attached);

        // Assert
        var issue = Assert.Single(attachedIssues);
        Assert.Equal(PdfAIssueKind.ForbiddenFeature, issue.Kind);
        Assert.Equal("The document has embedded files (an /EmbeddedFiles name tree or a file specification with /EF), which PDF/A-1 forbids.", issue.Message);
        Assert.Equal(issue.Message, Assert.Single(tree).Message);
        Assert.Equal(issue.Message, Assert.Single(specification).Message);
        Assert.Equal(PdfAIssueKind.EmbeddedFileNotPdfA, Assert.Single(PdfAChecker.Check(part2)).Kind);
        Assert.Empty(plain);
    }

    /// <summary>
    ///     Proves the action allow-lists of PDF/A-1 and PDF/A-2: the actions a part does not list are reported by name, and
    ///     the ones it lists are not. PDF/A-1 also forbids GoToE, which the later parts allow; PDF/A-2 forbids the
    ///     deprecated and newer actions (SetState, NoOp, RichMediaExecute, and GoToDp) like PDF/A-1.
    /// </summary>
    /// <param name="action">The action type.</param>
    /// <param name="forbidden">Whether PDF/A-1 forbids it.</param>
    /// <param name="forbiddenInPart2">Whether PDF/A-2 forbids it.</param>
    [Theory]
    [InlineData("GoTo", false, false)]
    [InlineData("GoToR", false, false)]
    [InlineData("Thread", false, false)]
    [InlineData("URI", false, false)]
    [InlineData("SubmitForm", false, false)]
    [InlineData("GoToE", true, false)]
    [InlineData("SetState", true, true)]
    [InlineData("NoOp", true, true)]
    [InlineData("RichMediaExecute", true, true)]
    [InlineData("GoToDp", true, true)]
    [InlineData("Hide", true, true)]
    [InlineData("JavaScript", true, true)]
    [InlineData("Launch", true, true)]
    [InlineData("Rendition", true, true)]
    public void PdfAChecker_Check_Part1Actions_AllowListEnforced(string action, bool forbidden, bool forbiddenInPart2)
    {
        // Arrange
        void Add(PdfDocument document) => AddToCatalog(document, "Probe", new PdfDictionary { ["Type"] = new PdfName("Action"), ["S"] = new PdfName(action) });

        // Act
        var part1 = Issues(1, Add);
        var part2 = Issues(2, Add);
        var part3 = Issues(3, Add);

        // Assert
        Assert.Equal(forbidden, part1.Count == 1);
        Assert.Equal(forbiddenInPart2, part2.Count == 1);
        Assert.Equal(forbiddenInPart2, part3.Count == 1);
        if (forbidden)
        {
            Assert.Equal($"The document uses the {action} action, which PDF/A forbids.", part1[0].Message);
        }
    }

    /// <summary>
    ///     Proves that PDF/A-1 allows the page navigation named actions only.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1NamedActions_PageNavigationOnly()
    {
        // Act
        var navigation = Issues(1, document => AddToCatalog(document, "Probe", new PdfDictionary { ["S"] = new PdfName("Named"), ["N"] = new PdfName("NextPage") }));
        var print = Issues(1, document => AddToCatalog(document, "Probe", new PdfDictionary { ["S"] = new PdfName("Named"), ["N"] = new PdfName("Print") }));

        // Assert
        Assert.Empty(navigation);
        Assert.Equal("The document uses the Named Print action, which PDF/A forbids.", Assert.Single(print).Message);
    }

    /// <summary>
    ///     Proves the additional actions of PDF/A-1: a page may have them (PDF/A-2 forbids it), the catalog may not, and a
    ///     widget annotation or a form field may not have actions of any kind.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1AdditionalActions_PageAllowedCatalogAndFieldsForbidden()
    {
        // Arrange
        static void PageActions(PdfDocument document) => document.Pages[0].Dictionary["AA"] = new PdfDictionary();
        static PdfDictionary Widget() => new() { ["Type"] = new PdfName("Annot"), ["Subtype"] = new PdfName("Widget") };
        var action = new PdfDictionary { ["S"] = new PdfName("URI") };

        // Act
        var page = Issues(1, PageActions);
        var pagePart2 = Issues(2, PageActions);
        var catalog = Issues(1, document => document.Catalog["AA"] = new PdfDictionary());
        var widgetAction = Issues(1, document => { var widget = Widget(); widget["A"] = action; AddToCatalog(document, "Probe", widget); });
        var widgetAdditional = Issues(1, document => { var widget = Widget(); widget["AA"] = new PdfDictionary(); AddToCatalog(document, "Probe", widget); });
        var fieldAdditional = Issues(1, document => AddToCatalog(document, "Probe", new PdfDictionary { ["FT"] = new PdfName("Tx"), ["AA"] = new PdfDictionary() }));
        var quiet = Issues(1, document => AddToCatalog(document, "Probe", Widget()));
        var widgetPart2 = Issues(2, document => { var widget = Widget(); widget["A"] = action; AddToCatalog(document, "Probe", widget); });

        // Assert
        Assert.Empty(page);
        Assert.Equal(PdfAIssueKind.ForbiddenFeature, Assert.Single(pagePart2).Kind);
        Assert.Equal("The catalog has additional actions (/AA), which PDF/A forbids.", Assert.Single(catalog).Message);
        Assert.All(new[] { widgetAction, widgetAdditional, fieldAdditional }, issues =>
            Assert.Equal("1 widget annotation(s) or form field(s) have actions (/A or /AA), which PDF/A-1 forbids.", Assert.Single(issues).Message));
        Assert.Empty(quiet);
        Assert.Empty(widgetPart2);
    }

    /// <summary>
    ///     Proves the annotation allow-list of PDF/A-1, which is the list of PDF 1.4 without file attachments, sound, and
    ///     movies: the types that PDF 1.5 and later added, and file attachments, are reported, and PDF/A-2 allows them.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1Annotations_PdfAnnotationTypesOfVersion14()
    {
        // Arrange
        static void Add(PdfDocument document)
        {
            static PdfDictionary Annotation(string subtype) => new() { ["Type"] = new PdfName("Annot"), ["Subtype"] = new PdfName(subtype) };
            document.Pages[0].Dictionary["Annots"] = new PdfArray
            {
                Annotation("Text"), Annotation("Link"), Annotation("FreeText"), Annotation("Stamp"), Annotation("Ink"), Annotation("Popup"),
                Annotation("Polygon"), Annotation("PolyLine"), Annotation("Caret"), Annotation("FileAttachment"), Annotation("Watermark"), Annotation("Redact"),
            };
        }

        // Act
        var part1 = Issues(1, Add);
        var part2 = Issues(2, Add);

        // Assert
        Assert.Equal(
            ["Caret", "FileAttachment", "PolyLine", "Polygon", "Redact", "Watermark"],
            part1.Select(issue => issue.Message.Split(' ')[3]));
        Assert.All(part1, issue => Assert.EndsWith("annotations, which PDF/A-1 does not allow.", issue.Message));
        Assert.Empty(part2);
    }

    /// <summary>
    ///     Proves that the ICC profile of the output intent may have the major version 2 only in PDF/A-1, while PDF/A-2
    ///     also allows version 4.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1OutputIntentProfile_Version2Only()
    {
        // Arrange: the generated profile (version 2) and the same with its version changed to 4
        static void UseProfile(PdfDocument document, byte version)
        {
            var profile = PdfIccProfiles.SRgb.ToArray();
            profile[8] = version;
            var intents = (PdfArray)document.Resolve(document.Catalog["OutputIntents"]);
            var intent = (PdfDictionary)document.Resolve(intents[0]);
            intent["DestOutputProfile"] = document.AddObject(PdfStream.Create(profile, null, new PdfDictionary { ["N"] = new PdfInteger(3) }));
        }

        // Act
        var version2 = Issues(1, document => UseProfile(document, 2));
        var version4 = Issues(1, document => UseProfile(document, 4));
        var version4Part2 = Issues(2, document => UseProfile(document, 4));

        // Assert
        Assert.Empty(version2);
        Assert.Equal(PdfAIssueKind.InvalidOutputIntent, Assert.Single(version4).Kind);
        Assert.Contains("the profile version 4 is not 2", version4[0].Message);
        Assert.Empty(version4Part2);
    }

    /// <summary>
    ///     Proves that the Info and XMP equivalence is checked for PDF/A-1 (it is not for PDF/A-2 and PDF/A-3): a changed
    ///     title is reported, and so is an author when the XMP metadata lists more than one creator.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part1InformationEquivalence_TitleAndSingleCreator()
    {
        // Arrange
        static void Author(PdfDocument document) => document.Info.Author = "An Author";
        static void Retitle(PdfDocument document) => document.Info.Title = "Another title";
        static void SecondCreator(PdfDocument document)
        {
            var xmp = document.GetXmpMetadataDocument()!;
            xmp.Descendants(Dc + "creator").First().Descendants(Rdf + "li").First().AddAfterSelf(new XElement(Rdf + "li", "A Second Author"));
            document.SetXmpMetadata(xmp);
        }

        using var synchronized = PdfATestDocuments.Claiming(1, "B", configure: Author);
        using var retitled = PdfATestDocuments.Claiming(1, "B", configure: Author, reopened: Retitle);
        using var twoCreators = PdfATestDocuments.Claiming(1, "B", configure: Author, reopened: SecondCreator);
        using var part2 = PdfATestDocuments.Claiming(2, "B", configure: Author, reopened: document => { Retitle(document); SecondCreator(document); });

        // Act
        var titleIssue = Assert.Single(PdfAChecker.Check(retitled));
        var creatorIssue = Assert.Single(PdfAChecker.Check(twoCreators));

        // Assert
        Assert.Empty(PdfAChecker.Check(synchronized));
        Assert.Equal(PdfAIssueKind.InformationMismatch, titleIssue.Kind);
        Assert.Equal("The information entry /Title is not the same as the XMP property dc:title.", titleIssue.Message);
        Assert.Equal(PdfAIssueKind.InformationMismatch, creatorIssue.Kind);
        Assert.Equal("The XMP property dc:creator has 2 entries; PDF/A-1 needs exactly one, the same as the information entry /Author.", creatorIssue.Message);
        Assert.Empty(PdfAChecker.Check(part2));
    }

    /// <summary>
    ///     Proves that a document of another part that is checked as PDF/A-1b is told about the claim and, for a clean
    ///     document, nothing else.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_ExplicitPart1_ComparedWithTheClaim()
    {
        // Arrange
        using var part3 = PdfATestDocuments.Claiming(3, "B");
        using var part1 = PdfATestDocuments.Claiming(1, "A", tagged: true);

        // Act
        var mismatch = PdfAChecker.Check(part3, PdfAConformance.A1b);

        // Assert
        var issue = Assert.Single(mismatch);
        Assert.Equal("The XMP metadata claims PDF/A-3b; the document is checked as PDF/A-1b.", issue.Message);
        Assert.Empty(PdfAChecker.Check(part1, PdfAConformance.A1b));
        Assert.Empty(PdfAChecker.Check(part1, PdfAConformance.A1a));
    }

    /// <summary>
    ///     Proves that the PDF 1.4 basis of PDF/A-1 is not a rule about the header: ISO 19005-1, 6.1.2 and veraPDF rule
    ///     6.1.2-1 ask for the form <c>%PDF-1.n</c>, so a file with any header from <c>%PDF-1.0</c> to <c>%PDF-1.7</c>
    ///     is accepted (veraPDF 1.30 accepts a PDF/A-1b file with <c>%PDF-1.0</c>, <c>%PDF-1.3</c>, <c>%PDF-1.5</c>, and
    ///     <c>%PDF-1.7</c>), and one outside that range is reported with the range.
    /// </summary>
    /// <param name="major">The major version of the header.</param>
    /// <param name="minor">The minor version of the header.</param>
    /// <param name="accepted">Whether the checker accepts the header.</param>
    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(1, 3, true)]
    [InlineData(1, 4, true)]
    [InlineData(1, 5, true)]
    [InlineData(1, 7, true)]
    [InlineData(2, 0, false)]
    public void PdfAChecker_Check_Part1Header_IsAnyPdf1xVersionNotOnlyPdf14(int major, int minor, bool accepted)
    {
        // Arrange
        using var document = PdfATestDocuments.Claiming(1, "B", configure: built => built.Version = new Version(major, minor));

        // Act
        var issues = PdfAChecker.Check(document);

        // Assert
        Assert.Equal(new Version(major, minor), document.HeaderVersion);
        if (accepted)
        {
            Assert.Empty(issues);
        }
        else
        {
            var issue = Assert.Single(issues);
            Assert.Equal(PdfAIssueKind.VersionNotSupported, issue.Kind);
            Assert.Contains("PDF 1.0 to 1.7", issue.Message);
        }
    }
}

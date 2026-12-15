using System.Text;
using System.Xml.Linq;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of document structure: XMP metadata, annotations, and links.
/// </summary>
/// <remarks>
///     Like the other system tests, each test uses only the public API on whole PDF files: files built and saved with
///     PdfKit (annotations added as low-level objects, since PdfKit writes none) and files from the independent
///     <see cref="PdfTestFileBuilder"/>, read back after saving.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that the compressed XMP metadata of a file from another producer, stored in a cross-reference stream
    ///     file, is read as text and as XML.
    /// </summary>
    [Fact]
    public void PdfKitCore_XmpMetadata_OtherProducerFile_ReadAsTextAndXml()
    {
        // Arrange: a file with a cross-reference stream whose catalog names a Flate-compressed XMP packet
        const string Xmp = "<?xpacket begin=\"\uFEFF\"?>" +
                           "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><t>Producer – Ü</t></x:xmpmeta><?xpacket end=\"r\"?>";
        var file = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Metadata 4 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Stream(4, "/Type /Metadata /Subtype /XML /Filter /FlateDecode", TestEncoders.ZlibCompress(Encoding.UTF8.GetBytes(Xmp)))
            .StreamXref(5, "/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(file);

        // Act: read the metadata
        var text = document.GetXmpMetadata();
        var xml = document.GetXmpMetadataDocument();

        // Assert: the packet text and its parsed element
        Assert.Equal(Xmp, text);
        Assert.Equal("Producer – Ü", xml!.Root!.Value);
    }

    /// <summary>
    ///     Proves that XMP metadata set on a built document is saved uncompressed and reopens, is replaced through an
    ///     incremental update, and is removed by a later save.
    /// </summary>
    [Fact]
    public void PdfKitCore_EditXmpMetadata_SetReplaceRemove_SavedAndReopened()
    {
        // Arrange: a built document with text and metadata, saved
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Metadata").EndText()
            .Finish();
        const string First = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><title>First \u00C9t\u00E9</title></x:xmpmeta>";
        built.SetXmpMetadata(First);
        var saved = built.ToArray();

        // Act: reopen and replace the metadata with an XML document through an incremental save, then remove it
        using var opened = PdfDocument.Open(saved);
        var firstRead = opened.GetXmpMetadata();
        opened.SetXmpMetadata(new XDocument(new XElement(XName.Get("xmpmeta", "adobe:ns:meta/"), new XElement("title", "Second"))));
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(updated);
        var secondRead = reopened.GetXmpMetadataDocument();
        reopened.RemoveXmpMetadata();
        using var removed = PdfDocument.Open(reopened.ToArray());

        // Assert: the first packet is plain UTF-8 in the file and reads back; the second replaces it; then none
        Assert.True(saved.AsSpan().IndexOf(Encoding.UTF8.GetBytes(First)) >= 0);
        Assert.Equal(First, firstRead);
        Assert.Equal(2, reopened.Revisions.Count);
        Assert.Equal("Second", secondRead!.Root!.Value);
        Assert.Null(removed.GetXmpMetadata());
        Assert.Equal("Metadata", PdfTextExtractor.Extract(removed.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Text);
    }

    /// <summary>
    ///     Proves that annotations added as low-level objects to a built document with text are read back by type
    ///     after saving and reopening: a highlight over extracted letters with its popup and reply, an unknown subtype,
    ///     and a malformed entry, all placed in display space like the letters on a rotated page.
    /// </summary>
    [Fact]
    public void PdfKitCore_Annotations_BuiltDocument_SavedAndReopened()
    {
        // Arrange: a rotated page with text, and the display-space bounds of its letters
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.Letter);
        page.Rotation = 90;
        page.BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 20).MoveText(100, 500).ShowText("Mark me").EndText()
            .Finish();
        var letters = PdfTextExtractor.Extract(built.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        var bounds = letters.Select(letter => letter.Bounds).Aggregate((a, b) =>
            new PdfRectangle(Math.Min(a.Left, b.Left), Math.Min(a.Bottom, b.Bottom), Math.Max(a.Right, b.Right), Math.Max(a.Top, b.Top)));

        // Arrange: a highlight over the text (QuadPoints in "Z" order), its popup, a reply, a vendor annotation, junk
        var highlight = AnnotationTestFile.Annotation("Highlight", bounds.Left, bounds.Bottom, bounds.Right, bounds.Top);
        highlight["QuadPoints"] = AnnotationTestFile.Numbers(bounds.Left, bounds.Top, bounds.Right, bounds.Top, bounds.Left, bounds.Bottom, bounds.Right, bounds.Bottom);
        highlight["T"] = PdfString.FromText("Reviewer");
        highlight["Contents"] = PdfString.FromText("Look here");
        highlight["M"] = PdfString.FromText(PdfDate.Format(new DateTimeOffset(2025, 3, 4, 5, 6, 7, TimeSpan.Zero)));
        var highlightReference = AnnotationTestFile.Add(built, built.Pages[0], highlight);
        var popup = AnnotationTestFile.Annotation("Popup", 300, 400, 450, 500);
        popup[PdfNames.Parent] = highlightReference;
        highlight["Popup"] = AnnotationTestFile.Add(built, built.Pages[0], popup);
        var reply = AnnotationTestFile.Annotation("Text", 80, 520, 100, 540);
        reply["IRT"] = highlightReference;
        AnnotationTestFile.Add(built, built.Pages[0], reply);
        AnnotationTestFile.Add(built, built.Pages[0], AnnotationTestFile.Annotation("VendorMark"));
        AnnotationTestFile.AddEntry(built.Pages[0], new PdfInteger(7));

        // Act: save, reopen, and read the annotations and letters
        using var document = PdfDocument.Open(built.ToArray());
        var (annotations, issues) = document.Pages[0].ReadAnnotations();
        var reopenedLetters = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Assert: four annotations by type and the junk entry reported
        Assert.Equal(4, annotations.Count);
        Assert.Equal("4", Assert.Single(issues).Context["annotationIndex"]);
        var readHighlight = Assert.IsType<PdfTextMarkupAnnotation>(annotations[0]);
        var readPopup = Assert.IsType<PdfPopupAnnotation>(annotations[1]);
        Assert.Equal(new PdfName("VendorMark"), annotations[3].Subtype);

        // Assert: the highlight covers the letters in display space and keeps its entries and relationships
        var area = readHighlight.DisplayRectangle;
        Assert.All(reopenedLetters, letter =>
        {
            Assert.InRange(letter.DisplayBounds.X, area.X - 0.001, area.Right + 0.001);
            Assert.InRange(letter.DisplayBounds.Bottom, area.Y - 0.001, area.Bottom + 0.001);
        });
        Assert.Equal(document.Pages[0].ToDisplay(Assert.Single(readHighlight.QuadPoints)), area);
        Assert.Equal(("Reviewer", "Look here"), (readHighlight.Title, readHighlight.Contents));
        Assert.Equal(new DateTimeOffset(2025, 3, 4, 5, 6, 7, TimeSpan.Zero), readHighlight.ModificationDate);
        Assert.Same(readPopup, readHighlight.Popup);
        Assert.Same(readHighlight, readPopup.Parent);
        Assert.Same(readHighlight, annotations[2].InReplyTo);
    }

    /// <summary>
    ///     Proves that the text under a highlight and a link is quoted from a built document after saving and reopening,
    ///     on a rotated page: the highlight over two words gives them, the link over the last word gives its label, and
    ///     a display-space region over the same place gives the same letters.
    /// </summary>
    [Fact]
    public void PdfKitCore_TextUnderRegion_HighlightAndLink_QuotedFromRotatedPage()
    {
        // Arrange: a rotated page with a sentence, and the page-space boxes of the letters of "this phrase" and "now"
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.Letter);
        page.Rotation = 90;
        page.BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 20).MoveText(100, 500).ShowText("Quote this phrase now").EndText()
            .Finish();
        var letters = PdfTextExtractor.Extract(built.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        static PdfRectangle Union(IEnumerable<PdfLetter> part) => part.Select(letter => letter.Bounds).Aggregate((a, b) =>
            new PdfRectangle(Math.Min(a.Left, b.Left), Math.Min(a.Bottom, b.Bottom), Math.Max(a.Right, b.Right), Math.Max(a.Top, b.Top)));
        var phrase = Union(letters.Skip(6).Take(11));
        var last = Union(letters.Skip(18));

        // Arrange: a highlight over "this phrase" and a link to a web address over "now"
        var highlight = AnnotationTestFile.Annotation("Highlight", phrase.Left, phrase.Bottom, phrase.Right, phrase.Top);
        highlight["QuadPoints"] = AnnotationTestFile.Numbers(phrase.Left, phrase.Top, phrase.Right, phrase.Top, phrase.Left, phrase.Bottom, phrase.Right, phrase.Bottom);
        AnnotationTestFile.Add(built, built.Pages[0], highlight);
        var action = AnnotationTestFile.Action("URI");
        action["URI"] = PdfString.FromText("https://example.com/now");
        var link = AnnotationTestFile.LinkWithAction(action);
        link["Rect"] = AnnotationTestFile.Numbers(last.Left, last.Bottom, last.Right, last.Top);
        AnnotationTestFile.Add(built, built.Pages[0], link);

        // Act: save, reopen, extract, and quote
        using var document = PdfDocument.Open(built.ToArray());
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var annotations = document.Pages[0].GetAnnotations();
        var marked = Assert.IsType<PdfTextMarkupAnnotation>(annotations[0]).GetMarkedText(text);
        var label = Assert.IsType<PdfLinkAnnotation>(annotations[1]);
        var markdown = $"[{label.GetLinkText(text)}]({((PdfUriAction)label.Action!).Uri})";
        var displayLetters = text.GetLettersIn(document.Pages[0].ToDisplay(phrase));

        // Assert: the quoted phrase, the link label, and the same letters from the display-space region
        Assert.Equal("this phrase", marked);
        Assert.Equal("[now](https://example.com/now)", markdown);
        Assert.Equal("this phrase", string.Concat(displayLetters.Select(letter => letter.Text)));
    }

    /// <summary>
    ///     Proves that links added as low-level objects to a built document are read back after saving and reopening:
    ///     URI, explicit go-to, and named destinations from the <c>/Dests</c> dictionary and from a name tree with kids
    ///     resolve to page indexes and positions, and remote and launch actions are reported as written.
    /// </summary>
    [Fact]
    public void PdfKitCore_Links_BuiltDocument_DestinationsResolvedAfterReopen()
    {
        // Arrange: a three-page built document
        using var built = AnnotationTestFile.CreateDocument(3);
        var third = AnnotationTestFile.PageReference(built, 2);
        var second = AnnotationTestFile.PageReference(built, 1);

        // Arrange: named destinations in /Dests and in a name tree with two kids
        built.Catalog["Dests"] = built.AddObject(new PdfDictionary { ["toc"] = new PdfArray([second, new PdfName("FitB")]) });
        var leftKid = built.AddObject(new PdfDictionary
        {
            ["Limits"] = new PdfArray([PdfString.FromText("a"), PdfString.FromText("f")]),
            ["Names"] = new PdfArray([PdfString.FromText("figure-1"), new PdfArray([second, new PdfName("FitV"), new PdfInteger(36)])]),
        });
        var rightKid = built.AddObject(new PdfDictionary
        {
            ["Limits"] = new PdfArray([PdfString.FromText("g"), PdfString.FromText("z")]),
            ["Names"] = new PdfArray([PdfString.FromText("table-2"), new PdfDictionary { [PdfNames.D] = new PdfArray([third, new PdfName("FitR"), new PdfInteger(10), new PdfInteger(20), new PdfInteger(300), new PdfInteger(400)]) }]),
        });
        built.Catalog["Names"] = new PdfDictionary { ["Dests"] = built.AddObject(new PdfDictionary { [PdfNames.Kids] = new PdfArray([leftKid, rightKid]) }) };

        // Arrange: links of every kind on the first page
        var uri = AnnotationTestFile.Action("URI");
        uri["URI"] = PdfString.FromText("https://www.example.org/docs");
        var goTo = AnnotationTestFile.Action("GoTo");
        goTo[PdfNames.D] = new PdfArray([third, new PdfName("XYZ"), new PdfInteger(50), new PdfInteger(750), new PdfReal(2)]);
        var remote = AnnotationTestFile.Action("GoToR");
        remote["F"] = PdfString.FromText("manual.pdf");
        remote[PdfNames.D] = PdfString.FromText("intro");
        var launch = AnnotationTestFile.Action("Launch");
        launch["F"] = PdfString.FromText("tool.exe");
        foreach (var link in new[]
                 {
                     AnnotationTestFile.LinkWithAction(uri),
                     AnnotationTestFile.LinkWithAction(goTo),
                     AnnotationTestFile.LinkWithDestination(new PdfName("toc")),
                     AnnotationTestFile.LinkWithDestination(PdfString.FromText("figure-1")),
                     AnnotationTestFile.LinkWithDestination(PdfString.FromText("table-2")),
                     AnnotationTestFile.LinkWithAction(remote),
                     AnnotationTestFile.LinkWithAction(launch),
                 })
        {
            AnnotationTestFile.Add(built, built.Pages[0], link);
        }

        // Act: save, reopen, and read the links
        using var document = PdfDocument.Open(built.ToArray());
        var links = document.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().ToList();

        // Assert: every target
        Assert.Equal("https://www.example.org/docs", Assert.IsType<PdfUriAction>(links[0].Action).Uri);
        var explicitDestination = Assert.IsType<PdfGoToAction>(links[1].Action).Destination!;
        Assert.Equal((2, PdfDestinationKind.XYZ, 50.0, 750.0, 2.0), (explicitDestination.PageIndex, explicitDestination.Kind, explicitDestination.Left, explicitDestination.Top, explicitDestination.Zoom));
        Assert.Equal((1, PdfDestinationKind.FitB), (links[2].Destination!.PageIndex, links[2].Destination!.Kind));
        Assert.Equal((1, PdfDestinationKind.FitV, 36.0), (links[3].Destination!.PageIndex, links[3].Destination!.Kind, links[3].Destination!.Left));
        var fitR = links[4].Destination!;
        Assert.Equal((2, 10.0, 20.0, 300.0, 400.0), (fitR.PageIndex, fitR.Left, fitR.Bottom, fitR.Right, fitR.Top));
        var readRemote = Assert.IsType<PdfRemoteGoToAction>(links[5].Action);
        Assert.Equal(("manual.pdf", "intro"), (readRemote.FileName, Assert.IsType<PdfString>(readRemote.Destination).ToText()));
        Assert.Equal("tool.exe", Assert.IsType<PdfLaunchAction>(links[6].Action).FileName);
    }
}

using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of optional content (layers), clip tracking, and hidden content detection.
/// </summary>
/// <remarks>
///     Like the other system tests, each test uses only the public API on whole PDF files written by the independent
///     <see cref="PdfTestFileBuilder"/> in PDF syntax (so every entry is visible in the test), opened with
///     <see cref="PdfDocument"/>: a layered file whose layers are the objects 10 (on), 11 (off by default), and 12 (never
///     prints), a scanned-page style file with an invisible text layer, and a page with clipped content.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     The optional content properties of the layered file: three layers, the second off by default, one alternate
    ///     configuration, and automatic states for printing.
    /// </summary>
    private const string LayeredProperties =
        "<< /OCGs [10 0 R 11 0 R 12 0 R] /D << /Name (Default) /OFF [11 0 R] /Order [10 0 R 11 0 R 12 0 R] " +
        "/AS [<< /Event /Print /Category [/Print] /OCGs [10 0 R 11 0 R 12 0 R] >>] >> " +
        "/Configs [<< /Name (All on) /BaseState /ON >>] >>";

    /// <summary>
    ///     The three layers of the layered file.
    /// </summary>
    private static readonly string[] LayeredGroups =
    [
        "<< /Type /OCG /Name (Base) >>",
        "<< /Type /OCG /Name (Notes) /Usage << /Print << /PrintState /ON >> >> >>",
        "<< /Type /OCG /Name (Screen only) /Usage << /Print << /PrintState /OFF >> >> >>",
    ];

    /// <summary>
    ///     The words of the hidden-text file that are searched for in the extracted text.
    /// </summary>
    private static readonly string[] HiddenTextWords = ["Heading", "white words", "covered", "tiny", "Band"];

    /// <summary>
    ///     Proves that the optional content of a layered file is read: the groups with their names and usage, the
    ///     default and alternate configurations, and the optional content entry of an annotation.
    /// </summary>
    [Fact]
    public void PdfKitCore_OptionalContent_LayeredFile_GroupsConfigurationsAndAnnotations()
    {
        // Arrange: the layered file with a note in the notes layer, and a file without layers
        using var layered = OptionalContentTestFile.Open(
            string.Empty,
            LayeredProperties,
            [.. LayeredGroups, "<< /Type /Annot /Subtype /Text /Rect [10 10 20 20] /OC 11 0 R >>"],
            pageEntries: "/Annots [13 0 R]");
        using var plain = OptionalContentTestFile.Open(string.Empty, ocProperties: null);

        // Act: read the optional content
        var optionalContent = layered.OptionalContent;
        var annotation = Assert.Single(layered.Pages[0].GetAnnotations());

        // Assert: the groups, their usage, and their default state
        Assert.Equal(["Base", "Notes", "Screen only"], optionalContent.Groups.Select(group => group.Name).ToArray());
        Assert.True(optionalContent.Groups[1].Usage.PrintState);
        Assert.False(optionalContent.Groups[2].Usage.PrintState);
        Assert.Equal([true, false, true], optionalContent.Groups.Select(group => group.IsOnByDefault).ToArray());

        // Assert: the configurations and the order, with no issue
        Assert.Equal(("Default", 3), (optionalContent.DefaultConfiguration.Name, optionalContent.DefaultConfiguration.Order.Count));
        Assert.Equal("All on", Assert.Single(optionalContent.AlternateConfigurations).Name);
        Assert.Empty(optionalContent.Issues);

        // Assert: the annotation keeps its entry, a file without layers has none
        Assert.Equal(new PdfReference(11, 0), annotation.OptionalContent);
        Assert.False(plain.OptionalContent.IsPresent);
        Assert.Empty(plain.OptionalContent.Groups);
    }

    /// <summary>
    ///     Proves that visibility is evaluated for a group, a membership dictionary with each policy, and a visibility
    ///     expression, for viewing, for printing, and in an alternate configuration, and that a malformed expression is
    ///     visible and reported.
    /// </summary>
    [Fact]
    public void PdfKitCore_OptionalContentEvaluation_LayeredFile_GroupsMembershipAndExpressions()
    {
        // Arrange: the layered file and the contexts
        using var document = OptionalContentTestFile.Open(string.Empty, LayeredProperties, LayeredGroups);
        var optionalContent = document.OptionalContent;
        var print = PdfOptionalContentContext.ForPrint;
        var allOn = new PdfOptionalContentContext { Configuration = optionalContent.AlternateConfigurations[0] };
        bool Visible(string oc, PdfOptionalContentContext? context = null) => optionalContent.IsVisible(ContentTestWorld.Parse(oc), context);

        string[] groupReferences = ["10 0 R", "11 0 R", "12 0 R"];
        string[] policies = ["AllOn", "AnyOn", "AnyOff", "AllOff"];

        // Assert: groups: viewing shows base and the screen layer; printing swaps the notes and the screen layer
        Assert.Equal([true, false, true], groupReferences.Select(oc => Visible(oc)).ToArray());
        Assert.Equal([true, true, false], groupReferences.Select(oc => Visible(oc, print)).ToArray());
        Assert.Equal([true, true, true], groupReferences.Select(oc => Visible(oc, allOn)).ToArray());

        // Assert: the four policies over the base and the notes layers (on and off by default)
        Assert.Equal(
            [false, true, true, false],
            policies.Select(policy => Visible($"<< /Type /OCMD /OCGs [10 0 R 11 0 R] /P /{policy} >>")).ToArray());

        // Assert: an expression, an expression that is not satisfied when printing, and a malformed one
        Assert.True(Visible("<< /Type /OCMD /VE [/And 10 0 R [/Not 11 0 R]] >>"));
        Assert.False(Visible("<< /Type /OCMD /VE [/And 10 0 R [/Not 11 0 R]] >>", print));
        Assert.Empty(optionalContent.Issues);
        Assert.True(Visible("<< /Type /OCMD /VE [/Xor 10 0 R 11 0 R] >>"));
        Assert.Equal(PdfIssueKind.OptionalContent, Assert.Single(optionalContent.Issues).Kind);
    }

    /// <summary>
    ///     Proves that the interpreter flags content in layers that are off — marked content, forms, images, paths, and
    ///     glyphs — in the context it is given, and that it skips such content when asked while keeping the clips.
    /// </summary>
    [Fact]
    public void PdfKitCore_InterpretOptionalContent_LayeredPage_FlaggedAndSkipped()
    {
        // Arrange: text and a path in the off layer and in the base layer, an image of the off layer, a clip in the off layer
        using var document = OptionalContentTestFile.Open(
            "/OC /Off BDC BT /F1 10 Tf 72 700 Td (a) Tj ET 0 0 5 5 re f 0 0 300 300 re W n EMC " +
            "/OC /On BDC BT /F1 10 Tf 72 700 Td (b) Tj ET EMC /Im0 Do",
            LayeredProperties,
            LayeredGroups,
            "/Font << /F1 5 0 R >> /Properties << /On 10 0 R /Off 11 0 R >> /XObject << /Im0 20 0 R >>",
            more: builder => builder.Stream(20, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8 /OC 11 0 R", [0]));
        var page = document.Pages[0];

        // Act: run for viewing, for printing, and for viewing with hidden content skipped
        RecordingContentDevice Run(PdfInterpreterOptions? options)
        {
            var device = new RecordingContentDevice();
            new PdfContentInterpreter(device, options).Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);
            return device;
        }

        var viewing = Run(null);
        var printing = Run(new PdfInterpreterOptions { OptionalContent = PdfOptionalContentContext.ForPrint });
        var skipped = Run(new PdfInterpreterOptions { SkipHiddenOptionalContent = true });

        // Assert: viewing flags the off layer's glyph, path, clip, and the image of the off layer
        Assert.Equal([true, false], viewing.Glyphs.Select(glyph => glyph.IsOptionalContentHidden).ToArray());
        Assert.True(Assert.Single(viewing.Paths).IsOptionalContentHidden);
        Assert.True(Assert.Single(viewing.Clips).IsOptionalContentHidden);
        Assert.True(Assert.Single(viewing.Images).IsOptionalContentHidden);

        // Assert: printing shows the notes layer; skipping delivers the visible glyph and the clip, and no path or image
        Assert.All(printing.Glyphs, glyph => Assert.False(glyph.IsOptionalContentHidden));
        Assert.Equal("b", skipped.Text);
        Assert.Empty(skipped.Paths);
        Assert.Empty(skipped.Images);
        Assert.Single(skipped.Clips);
    }

    /// <summary>
    ///     Proves that the interpreter tracks the bounds of the clip in the graphics state through nested clips, saved
    ///     states, a form's bounding box, and a text clip, and that glyphs and images know when they lie outside it.
    /// </summary>
    [Fact]
    public void PdfKitCore_ClipTracking_ClippedPage_BoundsInState()
    {
        // Arrange: nested clips, a saved clip, a form with a bounding box, an image outside the clip, and an empty clip
        using var document = OptionalContentTestFile.Open(
            "0 0 200 200 re W n 100 100 200 200 re W n 0 0 1 1 re f q 120 120 10 10 re W n 0 0 1 1 re f Q 0 0 1 1 re f /Fm Do " +
            "BT /F1 10 Tf 150 150 Td (a) Tj 1 0 0 1 500 500 Tm (b) Tj ET q 50 0 0 50 10 10 cm /Im Do Q q 0 0 0 0 re W n 0 0 1 1 re f Q",
            null,
            [],
            "/Font << /F1 5 0 R >> /XObject << /Fm 12 0 R /Im 13 0 R >>",
            more: builder => builder
                .Stream(12, "/Type /XObject /Subtype /Form /BBox [0 0 150 150]", PdfTestFileBuilder.Latin1("0 0 1 1 re f"))
                .Stream(13, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0]));
        var device = new RecordingContentDevice();

        // Act: run the page
        new PdfContentInterpreter(device).Run(document.Pages[0], PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the intersection, the saved clip, the clip restored by Q, the form's box inside the clip, and the empty clip
        Assert.Equal(
            [
                new PdfRectangle(100, 100, 200, 200),
                new PdfRectangle(120, 120, 130, 130),
                new PdfRectangle(100, 100, 200, 200),
                new PdfRectangle(100, 100, 150, 150),
            ],
            device.Paths.Take(4).Select(path => path.State.ClipBounds!.Value).ToArray());
        Assert.True(device.Paths[^1].State.IsClipEmpty);

        // Assert: the glyph inside the clip is not clipped out, the one far outside and the image at the origin are
        Assert.Equal([false, true], device.Glyphs.Select(glyph => glyph.IsClippedOut).ToArray());
        Assert.True(Assert.Single(device.Images).IsClippedOut);
    }

    /// <summary>
    ///     Proves that a page with the invisible text layer of a scan, text in a layer that is off, clipped text, and
    ///     visible text reports each hidden glyph with its reason and counts, and that the handling of hidden text
    ///     keeps, marks, or leaves out the hidden letters, with the default unchanged from <c>0.1.0-beta.1</c>.
    /// </summary>
    [Fact]
    public void PdfKitCore_HiddenContent_ScannedAndLayeredPage_FlaggedCountedAndExcluded()
    {
        // Arrange: a scan-like page: an image, its invisible text layer, visible text, off-layer text, and clipped text
        using var document = OptionalContentTestFile.Open(
            "q 600 0 0 700 0 0 cm /Im0 Do Q BT /F1 10 Tf 3 Tr 72 700 Td (scanned words) Tj 0 Tr 1 0 0 1 72 100 Tm (Visible ) Tj ET " +
            "BT /F1 10 Tf 72 300 Td /OC /Off BDC (layer ) Tj EMC ET q 0 0 1 1 re W n BT /F1 10 Tf 72 300 Td (clipped) Tj ET Q",
            LayeredProperties,
            LayeredGroups,
            "/Font << /F1 5 0 R >> /Properties << /On 10 0 R /Off 11 0 R >> /XObject << /Im0 20 0 R >>",
            more: builder => builder.Stream(20, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0]));
        var page = document.Pages[0];

        // Act: extract with each handling
        var included = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);
        var image = Assert.Single(PdfImageExtractor.Extract(page, null, TestContext.Current.CancellationToken));

        // Assert: by default everything is extracted and counted per reason (13 invisible glyphs of the scan, 'scanned
        // words' with its space; 6 in the off layer, 'layer ' with its space; 7 clipped), with no issue
        Assert.Equal("scanned wordsVisible layer clipped", included.Text);
        Assert.Equal(13 + 6 + 7, included.Statistics.HiddenGlyphCount);
        Assert.Equal(13, included.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.InvisibleRenderMode]);
        Assert.Equal(6, included.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.OptionalContentHidden]);
        Assert.Equal(7, included.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.ClippedOut]);
        Assert.Empty(included.Issues);

        // Assert: marking keeps the text and says the page has a text layer; excluding keeps only what is visible
        Assert.Equal(included.Text, marked.Text);
        var issue = Assert.Single(marked.Issues);
        Assert.Equal(PdfIssueKind.HiddenText, issue.Kind);
        Assert.Equal(26, issue.Count);
        Assert.Equal("Visible ", excluded.Text);
        Assert.Equal(26, excluded.Statistics.HiddenGlyphCount);

        // Assert: the scanned image itself is visible
        Assert.False(image.IsHidden);
    }

    /// <summary>
    ///     Proves, through the public API of the library, that text disguised by painting is found: white text on the
    ///     white page, text under a later white box, and text below a point are flagged with their heuristic reasons and
    ///     counted, kept by default, marked with an issue that names the reasons, and left out when excluded, while a
    ///     dark band with white text, which is visible, is left alone.
    /// </summary>
    [Fact]
    public void PdfKitCore_HiddenContent_PaintedDisguises_FlaggedCountedAndExcluded()
    {
        // Arrange: a heading, injected white text, text under a later white box, tiny text, and white text on a black band
        using var document = OptionalContentTestFile.Open(
            "BT /F1 12 Tf 72 700 Td (Heading) Tj 1 g 0 -40 Td (white words) Tj ET " +
            "0 g BT /F1 12 Tf 72 600 Td (covered) Tj ET 1 g 60 590 100 30 re f " +
            "0 g BT /F1 0.4 Tf 72 500 Td (tiny) Tj ET 0 g 50 390 200 30 re f BT /F1 12 Tf 1 g 72 400 Td (Band) Tj ET");
        var page = document.Pages[0];

        // Act: extract with each handling
        var included = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: by default everything is extracted and counted per reason, with no issue
        Assert.Equal(["Heading", "white words", "covered", "tiny", "Band"], HiddenTextWords.Where(word => included.Text.Contains(word, StringComparison.Ordinal)));
        Assert.Equal(33, included.Text.Length);
        Assert.Equal(11, included.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.SameColorAsBackground]);
        Assert.Equal(7, included.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.Occluded]);
        Assert.Equal(4, included.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.BelowMinimumSize]);
        Assert.Equal(22, included.Statistics.HiddenGlyphCount);
        Assert.Empty(included.Issues);

        // Assert: marking names the reasons; excluding keeps the visible text, the band text included
        Assert.Equal(
            "page 1 contains 22 hidden characters (same color as the background: 11, covered by later content: 7, below the minimum size: 4)",
            Assert.Single(marked.Issues).Message);
        Assert.Equal(["Heading", "Band"], HiddenTextWords.Where(word => excluded.Text.Contains(word, StringComparison.Ordinal)));
        Assert.Equal(11, excluded.Text.Length);
        Assert.Equal(22, excluded.Statistics.HiddenGlyphCount);
    }
}

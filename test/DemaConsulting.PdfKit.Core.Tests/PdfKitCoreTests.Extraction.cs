using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of reading and editing existing content: content operations.
/// </summary>
/// <remarks>
///     Like the other system tests, each test uses only the public API on whole PDF files: files built and saved
///     with PdfKit and files from the independent <see cref="PdfTestFileBuilder"/>, read back after saving.
///     Operations are compared value by value through <see cref="ContentOperationText"/>.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that the content of a saved page and of a form XObject it draws are read back as operations in
    ///     content order, with their operands.
    /// </summary>
    [Fact]
    public void PdfKitCore_ParseContent_BuiltPage_OperationsInContentOrder()
    {
        // Arrange: a saved document whose page draws a rectangle, text, and a form with a line
        using var built = PdfDocument.Create();
        var form = built.CreateFormXObject(new PdfRectangle(0, 0, 100, 10));
        form.BeginContent().MoveTo(0, 5).LineTo(100, 5).Stroke().Finish();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(10, 10, 50.5, 20).Fill()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Hi").EndText()
            .DrawForm(form, 10, 100)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var page = document.Pages[0];

        // Act: read the page's operations and those of the form it draws
        var (operations, issues) = page.ReadContentOperations();
        var formName = Assert.IsType<PdfName>(operations.Single(operation => operation.Operator == "Do").Operands[0]);
        var formResources = Assert.IsType<PdfDictionary>(document.Resolve(page.Resources["XObject"]));
        var formOperations = PdfContentParser.Parse(Assert.IsType<PdfStream>(document.Resolve(formResources[formName])), document);

        // Assert: the operations in content order with their operands, and the form's own operations
        Assert.Equal(
            ["rg", "re", "f", "BT", "Tf", "Td", "Tj", "ET", "q", "cm", "Do", "Q"],
            operations.Select(operation => operation.Operator));
        Assert.Equal("re int:10 int:10 real:50.5000000000 int:20", ContentOperationText.Describe(operations[1]));
        Assert.Equal("Tj lit:4869", ContentOperationText.Describe(operations[6]));
        Assert.Empty(issues);
        Assert.Equal(["m int:0 int:5", "l int:100 int:5", "S"], ContentOperationText.Describe(formOperations));
    }

    /// <summary>
    ///     Proves that malformed page content from another producer, with an unknown operator and an inline image
    ///     whose data holds <c>EI</c>, is read around its defects, which are reported.
    /// </summary>
    [Fact]
    public void PdfKitCore_ParseContent_MalformedContent_IssuesReportedAndRestParsed()
    {
        // Arrange: a file whose content has a stray parenthesis, an unknown operator, an inline image, and
        // trailing operands
        var content = PdfTestFileBuilder.Latin1("q 1 0 0 1 0 0 cm ) 5 w 1 2 xyz BI /W 4 /H 1 /CS /G /BPC 8 ID 1 EI\nEI Q 7 8");
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>")
            .Stream(4, string.Empty, content)
            .ClassicXref("/Root 1 0 R")
            .Build());

        // Act: read the operations
        var (operations, issues) = document.Pages[0].ReadContentOperations();

        // Assert: every valid operation, the unknown operator passed through, the image data, and the defects
        Assert.Equal(["q", "cm", "w", "xyz", "BI", "Q"], operations.Select(operation => operation.Operator));
        Assert.Equal("xyz int:1 int:2", ContentOperationText.Describe(operations[3]));
        Assert.Equal("1 EI"u8.ToArray(), operations[4].InlineImageData.ToArray());
        Assert.Equal(
            [PdfContentIssueKind.SyntaxError, PdfContentIssueKind.OperandsWithoutOperator],
            issues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that a page's content can be loaded as operations, edited by removing an operation, stored, saved,
    ///     and read back with the edit.
    /// </summary>
    [Fact]
    public void PdfKitCore_EditContentOperations_RemoveOperation_SavedAndReopened()
    {
        // Arrange: a saved document whose page fills two rectangles
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .Rectangle(10, 10, 20, 20).Fill()
            .Rectangle(50, 50, 20, 20).Fill()
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var operations = document.Pages[0].GetContentOperations().ToList();

        // Act: remove the second rectangle and its fill, store the list, save, and reopen
        var second = operations.FindIndex(operation => operation.Operator == "re" && operation.Operands[0] is PdfInteger { Value: 50 });
        operations.RemoveRange(second, 2);
        document.Pages[0].SetContent(operations);
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the saved page fills only the first rectangle
        Assert.Equal(
            ContentOperationText.Describe(operations),
            ContentOperationText.Describe(saved.Pages[0].GetContentOperations()));
        Assert.Single(saved.Pages[0].GetContentOperations(), operation => operation.Operator == "re");
        Assert.Contains("re int:10 int:10 int:20 int:20", ContentOperationText.Describe(operations));
    }

    /// <summary>
    ///     Proves that fonts embedding font programs decode through them: a symbolic TrueType font selects its glyph
    ///     through the program's (3, 0) character map and takes its text from the (3, 1) map, a Type 1 font takes its
    ///     codes' glyph names from the program's built-in encoding, and a CIDFontType0 font maps CIDs to glyphs
    ///     through its CID-keyed CFF charset.
    /// </summary>
    [Fact]
    public void PdfKitCore_DecodeFonts_EmbeddedPrograms_GlyphsAndBuiltInEncodings()
    {
        // Arrange: a file with the three fonts and their programs, and a page showing one code with each
        var trueType = SyntheticFontBuilder.Font().AddTable("cmap", SyntheticFontBuilder.Cmap(
            (3, 0, SyntheticFontBuilder.Format4Subtable([(0xF041, SyntheticFontBuilder.VGlyph)])),
            (3, 1, SyntheticFontBuilder.Format4Subtable([(0x56, SyntheticFontBuilder.VGlyph)])))).Build();
        var type1 = PdfTestFileBuilder.Latin1(
            "%!PS-AdobeFont-1.0: T\n/FontName /T def\n/Encoding 256 array\ndup 49 /H put\nreadonly def\n" + "currentfile eexec\n");
        var cff = SyntheticFontBuilder.CffProgram(4, charset: SyntheticFontBuilder.CffCharsetRanges(2, (100, 2)), cidKeyed: true);
        var content = PdfTestFileBuilder.Latin1("BT /F1 12 Tf <41> Tj /F2 12 Tf <31> Tj /F3 12 Tf <0065> Tj ET");
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F1 5 0 R /F2 7 0 R /F3 9 0 R >> >> >>")
            .Stream(4, string.Empty, content)
            .Object(5, "<< /Type /Font /Subtype /TrueType /BaseFont /ABCDEF+Sym /FontDescriptor << /Flags 4 /FontFile2 6 0 R >> >>")
            .Stream(6, string.Empty, trueType)
            .Object(7, "<< /Type /Font /Subtype /Type1 /BaseFont /ABCDEF+T /FontDescriptor << /Flags 4 /FontFile 8 0 R >> >>")
            .Stream(8, "/Length1 " + type1.Length, [.. type1, 0x80, 0x81])
            .Object(9, "<< /Type /Font /Subtype /Type0 /BaseFont /ABCDEF+C /Encoding /Identity-H /DescendantFonts [10 0 R] >>")
            .Object(10, "<< /Type /Font /Subtype /CIDFontType0 /BaseFont /ABCDEF+C /FontDescriptor << /Flags 4 /FontFile3 11 0 R >> >>")
            .Stream(11, "/Subtype /CIDFontType0C", cff)
            .ClassicXref("/Root 1 0 R")
            .Build());
        var fonts = Assert.IsType<PdfDictionary>(document.Resolve(document.Pages[0].Resources["Font"]));

        // Act: decode the text, and load the TrueType and composite fonts
        var text = DecodePageText(document, document.Pages[0]);
        var symbolic = PdfDocumentFont.Load(document.Resolve<PdfDictionary>(fonts["F1"])!, document);
        var composite = PdfDocumentFont.Load(document.Resolve<PdfDictionary>(fonts["F3"])!, document);

        // Assert: the text of the simple fonts (CIDs are not text), and the glyphs the programs select
        Assert.Equal("VH\uFFFD", text);
        Assert.Equal(SyntheticFontBuilder.VGlyph, symbolic.GetGlyphId(0x41));
        Assert.Equal((2, 0), (composite.GetGlyphId(0x65), composite.GetGlyphId(5)));
        Assert.Empty(symbolic.Issues);
        Assert.Empty(composite.Issues);
    }

    /// <summary>
    ///     Decodes the text a page shows, following its <c>Tf</c> operators and loading each font it selects.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <returns>The text of every <c>Tj</c> and <c>TJ</c> string in content order, U+FFFD for unknown codes.</returns>
    private static string DecodePageText(PdfDocument document, PdfPage page)
    {
        var fonts = Assert.IsType<PdfDictionary>(document.Resolve(page.Resources["Font"]));
        var text = new StringBuilder();
        PdfDocumentFont? font = null;
        foreach (var operation in page.GetContentOperations())
        {
            var strings = operation.Operator switch
            {
                "Tj" => operation.Operands.OfType<PdfString>(),
                "TJ" => Assert.IsType<PdfArray>(operation.Operands[0]).OfType<PdfString>(),
                _ => [],
            };
            if (operation.Operator == "Tf")
            {
                var dictionary = Assert.IsType<PdfDictionary>(document.Resolve(fonts[Assert.IsType<PdfName>(operation.Operands[0])]));
                font = PdfDocumentFont.Load(dictionary, document);
            }

            foreach (var shown in strings)
            {
                foreach (var code in font!.ReadCodes(shown.Bytes.Span))
                {
                    text.Append(font.GetUnicode(code.CharacterCode) ?? Rune.ReplacementChar.ToString());
                }
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Proves that text written with a standard text font, Symbol, and an embedded subset font decodes back to
    ///     the same text through the fonts of the saved and reopened page.
    /// </summary>
    [Fact]
    public void PdfKitCore_DecodeFonts_SavedDocument_TextDecodesThroughPageFonts()
    {
        // Arrange: a page showing Latin text with Helvetica, Greek with Symbol, and text with Open Sans
        var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Caf\u00E9 \u20AC5").EndText()
            .BeginText().SetFont(PdfStandardFont.Symbol, 12).MoveText(72, 680).ShowText("\u03B1\u2264\u03B2").EndText()
            .BeginText().SetFont(openSans, 12).MoveText(72, 660).ShowText("AVA fi \u00C4", kerning: true).EndText()
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: decode the page's text through its fonts
        var text = DecodePageText(document, document.Pages[0]);

        // Assert: the text written, in content order
        Assert.Equal("Caf\u00E9 \u20AC5\u03B1\u2264\u03B2AVA fi \u00C4", text);
    }

    /// <summary>
    ///     Proves that hand-written fonts decode: a Type0 font with an embedded mixed-length CMap and a ToUnicode
    ///     map with a destination array (ligature and surrogate pair), a Type 1 font with /Differences over
    ///     MacRomanEncoding, and a Type 3 font whose glyph names follow a producer convention.
    /// </summary>
    [Fact]
    public void PdfKitCore_DecodeFonts_HandWrittenFonts_CMapDifferencesAndType3()
    {
        // Arrange: a file with the three fonts and a page showing text with each
        var content = PdfTestFileBuilder.Latin1(
            "BT /F1 12 Tf <414280008001> Tj /F2 12 Tf <414280> Tj /F3 12 Tf <01> Tj ET");
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F1 5 0 R /F2 9 0 R /F3 10 0 R >> >> >>")
            .Stream(4, string.Empty, content)
            .Object(5, "<< /Type /Font /Subtype /Type0 /BaseFont /Test /Encoding 6 0 R /DescendantFonts [7 0 R] /ToUnicode 8 0 R >>")
            .Stream(6, "/Type /CMap /CMapName /Test", PdfTestFileBuilder.Latin1(
                "2 begincodespacerange <00> <7F> <8000> <FFFF> endcodespacerange\n" +
                "2 begincidrange <00> <7F> 0 <8000> <80FF> 1000 endcidrange"))
            .Object(7, "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /Test /CIDToGIDMap /Identity /DW 500 /W [1001 [700]] >>")
            .Stream(8, string.Empty, PdfTestFileBuilder.Latin1(
                "2 begincodespacerange <00> <7F> <8000> <FFFF> endcodespacerange\n" +
                "2 beginbfrange <41> <42> <0041> <8000> <8001> [<00660069> <D83DDE00>] endbfrange"))
            .Object(9, "<< /Type /Font /Subtype /Type1 /BaseFont /Times-Roman /Encoding << /BaseEncoding /MacRomanEncoding /Differences [65 /uni00C9 /f_f] >> >>")
            .Object(10, "<< /Type /Font /Subtype /Type3 /FontMatrix [0.01 0 0 0.01 0 0] /FontBBox [0 0 100 100] /CharProcs << /g41 11 0 R >> /Encoding << /Differences [1 /g41] >> /FirstChar 1 /LastChar 1 /Widths [100] >>")
            .Stream(11, string.Empty, PdfTestFileBuilder.Latin1("100 0 d0"))
            .ClassicXref("/Root 1 0 R")
            .Build());

        // Act: decode the text, and load the composite and Type 3 fonts
        var text = DecodePageText(document, document.Pages[0]);
        var fonts = Assert.IsType<PdfDictionary>(document.Resolve(document.Pages[0].Resources["Font"]));
        var composite = PdfDocumentFont.Load(document.Resolve<PdfDictionary>(fonts["F1"])!, document);
        var type3 = PdfDocumentFont.Load(document.Resolve<PdfDictionary>(fonts["F3"])!, document);

        // Assert: each font's text, the composite font's CIDs and widths, and the Type 3 glyph and width
        Assert.Equal("ABfi\U0001F600\u00C9ff\u00C4A", text);
        Assert.Equal((0x41, 1001), (composite.GetCid(0x41), composite.GetCid(0x8001)));
        Assert.Equal((0.5, 0.7), (composite.GetWidth(0x41), composite.GetWidth(0x8001)));
        Assert.NotNull(type3.GetType3CharProc(1));
        Assert.Equal(1.0, type3.GetWidth(1), 10);
    }

    /// <summary>
    ///     Proves that the details of a saved document's fonts are reported: the embedded font's kind, tagged name,
    ///     descriptor, program, glyph IDs, and widths, and the standard font's AFM widths.
    /// </summary>
    [Fact]
    public void PdfKitCore_FontDetails_SavedDocument_ReportsDescriptorProgramAndWidths()
    {
        // Arrange: a saved page showing text with Open Sans and Courier
        var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(openSans, 12).MoveText(72, 700).ShowText("Hi").EndText()
            .BeginText().SetFont(PdfStandardFont.Courier, 12).MoveText(72, 680).ShowText("Hi").EndText()
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var fonts = Assert.IsType<PdfDictionary>(document.Resolve(document.Pages[0].Resources["Font"]));
        var loaded = fonts.Values
            .Select(value => PdfDocumentFont.Load(document.Resolve<PdfDictionary>(value)!, document))
            .ToList();

        // Act: pick out the two fonts
        var embedded = loaded.Single(font => font.IsComposite);
        var courier = loaded.Single(font => !font.IsComposite);
        Assert.True(openSans.TryGetGlyphId('H', out var glyphH));

        // Assert: the embedded font's kind, name, descriptor, program, glyph ID, and width
        Assert.Equal(PdfDocumentFontKind.Type0CidFontType2, embedded.Kind);
        Assert.EndsWith("+" + FontFixtures.OpenSansName, embedded.BaseFontName, StringComparison.Ordinal);
        Assert.Equal(embedded.BaseFontName, embedded.Descriptor!.FontName);
        Assert.Equal(PdfFontProgramKind.TrueType, embedded.Program!.Kind);
        Assert.Equal(new byte[] { 0, 1, 0, 0 }, embedded.Program.GetData()[..4]);
        Assert.Equal(glyphH, embedded.GetGlyphId(glyphH));
        Assert.Equal(openSans.GetAdvanceWidth(glyphH) / 1000, embedded.GetWidth(glyphH), 3);

        // Assert: Courier's fixed AFM width, its name, and no program
        Assert.Equal((PdfStandardFontName.Courier, 0.6), (courier.StandardFont!.Value, courier.GetWidth('H')));
        Assert.Null(courier.Program);
        Assert.Empty(embedded.Issues);
        Assert.Empty(courier.Issues);
    }

    /// <summary>
    ///     Proves that a saved page from another producer is interpreted end to end: text in a form inside optional
    ///     content, a Type 3 glyph and its procedure, an inline image with transparency, and a filled path, each in page
    ///     space with its location.
    /// </summary>
    [Fact]
    public void PdfKitCore_InterpretContent_ForeignFile_EventsInPageSpace()
    {
        // Arrange: a file whose page draws a scaled form with Courier text inside optional content, a Type 3 glyph,
        // a half-transparent inline image, and a red square
        const string Content =
            "/OC /MC0 BDC q 2 0 0 2 0 0 cm /Fm Do Q EMC BT /T3 20 Tf 10 150 Td (a) Tj ET " +
            "/G1 gs BI /W 1 /H 1 /CS /RGB /BPC 8 ID abc\nEI 1 0 0 rg 0 0 10 10 re f";
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /T3 6 0 R /F1 9 0 R >> " +
                       "/XObject << /Fm 5 0 R >> /Properties << /MC0 8 0 R >> /ExtGState << /G1 << /ca 0.5 >> >> >> >>")
            .Stream(4, string.Empty, Encoding.Latin1.GetBytes(Content))
            .Stream(5, "/Type /XObject /Subtype /Form /BBox [0 0 50 50]", "BT /F1 10 Tf 5 5 Td (Hi) Tj ET"u8.ToArray())
            .Object(6, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1 1] /FontMatrix [1 0 0 1 0 0] /CharProcs << /a 7 0 R >> " +
                       "/Encoding << /Type /Encoding /Differences [97 /a] >> /FirstChar 97 /LastChar 97 /Widths [1] >>")
            .Stream(7, string.Empty, "1 0 d0 0 0 1 1 re f"u8.ToArray())
            .Object(8, "<< /Type /OCG /Name (Layer) >>")
            .Object(9, "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>")
            .ClassicXref("/Root 1 0 R")
            .Build());
        var device = new RecordingContentDevice();

        // Act: interpret the page
        new PdfContentInterpreter(device).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the form's text, doubled, inside the optional content group, located in the form drawn by operation 3
        Assert.Equal("Hia", device.Text);
        Assert.Equal([(10.0, 10.0), (22.0, 10.0)], device.Glyphs.Take(2).Select(glyph => glyph.Origin));
        Assert.Equal("Layer", device.Glyphs[0].MarkedContent?.Properties?.Get<PdfString>("Name")?.ToText());
        Assert.Equal([3, 3], device.Glyphs[0].Location.GetPath());

        // Assert: the Type 3 glyph and its procedure's square, 20 units at (10, 150)
        Assert.True(device.Glyphs[2].IsType3);
        Assert.Equal(new PdfRectangle(10, 150, 30, 170), device.Paths[0].Path.GetBounds());
        Assert.Equal(PdfContentScopeKind.Type3Glyph, device.Paths[0].Location.Scope.Kind);

        // Assert: the inline image with its expanded color space and alpha, and the red square
        var image = Assert.Single(device.Images);
        Assert.Equal(new PdfName("DeviceRGB"), image.Dictionary["ColorSpace"]);
        Assert.Equal("abc"u8.ToArray(), image.EncodedData.ToArray());
        Assert.Equal(0.5, image.State.FillAlpha);
        Assert.Equal("/DeviceRGB 1 0 0", device.Paths[1].State.FillColor.ToString());
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     A device that only collects the text of glyphs and the operators passed through.
    /// </summary>
    private sealed class TextAndOperatorDevice : PdfContentDevice
    {
        /// <summary>
        ///     Gets the text of the glyphs shown.
        /// </summary>
        public StringBuilder Text { get; } = new();

        /// <summary>
        ///     Gets the operators passed through, with their locations' paths.
        /// </summary>
        public List<string> Operators { get; } = [];

        /// <inheritdoc />
        public override void ShowGlyph(in PdfGlyphEvent e) => Text.Append(e.Unicode);

        /// <inheritdoc />
        public override void BeforeOperation(in PdfOperationEvent e) =>
            Operators.Add($"{e.Operation.Operator}@{string.Join('.', e.Location.GetPath())}");
    }

    /// <summary>
    ///     Proves that an application device overrides only the events it needs and receives every operation, known or
    ///     not, with its location, including the operations of a form.
    /// </summary>
    [Fact]
    public void PdfKitCore_ContentDevices_CustomDevice_ReceivesOnlyOverriddenEvents()
    {
        // Arrange: a saved page with text, a form with a line, and a custom operator added by editing
        using var built = PdfDocument.Create();
        var form = built.CreateFormXObject(new PdfRectangle(0, 0, 100, 10));
        form.BeginContent().MoveTo(0, 5).LineTo(100, 5).Stroke().Finish();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Hello").EndText()
            .DrawForm(form)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var page = document.Pages[0];
        var operations = page.GetContentOperations().ToList();
        operations.Add(new PdfContentOperation("myOp", new PdfInteger(1)));
        page.SetContent(operations);
        var device = new TextAndOperatorDevice();

        // Act: interpret the page
        new PdfContentInterpreter(device).Run(page, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the text, and every operation in order with its path (the form's under the Do)
        Assert.Equal("Hello", device.Text.ToString());
        var doIndex = operations.FindIndex(operation => operation.Operator == "Do");
        Assert.Equal(
            operations.Select((operation, index) => $"{operation.Operator}@{index}")
                .Take(doIndex + 1)
                .Concat([$"m@{doIndex}.0", $"l@{doIndex}.1", $"S@{doIndex}.2"])
                .Concat(operations.Select((operation, index) => $"{operation.Operator}@{index}").Skip(doIndex + 1)),
            device.Operators);
        Assert.EndsWith("myOp@" + (operations.Count - 1), device.Operators[^1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a page whose small Flate content stream inflates beyond the default content limit is skipped as
    ///     unreadable, naming <c>MaxContentBytes</c>, without running any operation.
    /// </summary>
    [Fact]
    public void PdfKitCore_InterpretationLimits_HostileFlateContent_SkippedWithinDefaultLimit()
    {
        // Arrange: a page whose content is 80 MiB of spaces compressed to about 80 KiB
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>")
            .Stream(4, "/Filter /FlateDecode", TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes(new string(' ', 80 * 1024 * 1024))))
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);
        var device = new RecordingContentDevice();

        // Act: interpret the page with the default options
        var exception = Record.Exception(() => new PdfContentInterpreter(device).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken));

        // Assert: no exception, no operation, and one unreadable-content issue
        Assert.Null(exception);
        Assert.Empty(device.Operations);
        Assert.Equal([PdfContentIssueKind.UnreadableContent], device.IssueKinds);
    }

    /// <summary>
    ///     Proves that hostile content — forms nested 40 deep, a fan-out of forms worth a million operations, states and
    ///     marked content nested 300 deep, a self-showing Type 3 glyph, a fan-out of forms that multiplies one long
    ///     string into 100,000 glyphs, and a fan-out of forms whose leaf paints images, shadings, and paths, shows text
    ///     whose code maps to 300 characters, repeats a long replacement text, and holds defects, and a fan-out of forms
    ///     whose leaf repeats an inline image of many parameters, long dash arrays, a long name, and nested compressed
    ///     forms and a decompression bomb beyond the content limits, and 50 fonts sharing a compressed ToUnicode CMap
    ///     whose block floods millions of operands with a font whose copy exceeds the font limit — is interpreted and
    ///     extracted within the limits, operand work done once per operation and shared font streams decoded once,
    ///     with each limit reported, and never throws.
    /// </summary>
    [Fact]
    public void PdfKitCore_InterpretationLimits_HostileFile_BoundedAndReported()
    {
        // Arrange: on the first page, forms D0 to D39 each drawing the next; forms W0 to W5 each drawing the next ten
        // times; a Type 3 font whose glyph shows itself; content that nests 300 states and 300 marked-content
        // sequences. On the second page, form G0 drawn ten times draws G1 ten times, which shows 1,000 glyphs
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 9 0 R 400 0 R 500 0 R 600 0 R] /Count 5 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources 5 0 R >>")
            .Object(9, "<< /Type /Page /Parent 2 0 R /Contents 10 0 R /Resources << /XObject << /G0 300 0 R /G1 301 0 R >> " +
                       "/Font << /F 11 0 R >> >> >>")
            .Stream(10, string.Empty, Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat("/G0 Do ", 10))))
            .Object(11, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>")
            .Stream(300, "/Type /XObject /Subtype /Form /BBox [0 0 1 1]", Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat("/G1 Do ", 10))))
            .Stream(301, "/Type /XObject /Subtype /Form /BBox [0 0 1 1]", Encoding.Latin1.GetBytes($"BT /F 1 Tf ({new string('A', 1000)}) Tj ET"));
        var forms = string.Join(' ', Enumerable.Range(0, 40).Select(index => $"/D{index} {100 + index} 0 R")) + " " +
                       string.Join(' ', Enumerable.Range(0, 6).Select(index => $"/W{index} {200 + index} 0 R"));
        builder.Object(5, $"<< /XObject << {forms} >> /Font << /T3 6 0 R >> >>")
            .Object(6, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1 1] /FontMatrix [1 0 0 1 0 0] /CharProcs << /a 7 0 R >> " +
                       "/Encoding << /Type /Encoding /Differences [97 /a] >> /FirstChar 97 /LastChar 97 /Widths [1] /Resources 5 0 R >>")
            .Stream(7, string.Empty, "1 0 d0 BT /T3 1 Tf (a) Tj ET"u8.ToArray());
        for (var index = 0; index < 40; index++)
        {
            var next = index < 39 ? $"/D{index + 1} Do" : "0 0 m S";
            builder.Stream(100 + index, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources 5 0 R", Encoding.Latin1.GetBytes(next));
        }

        for (var index = 0; index < 6; index++)
        {
            var next = index < 5 ? string.Concat(Enumerable.Repeat($"/W{index + 1} Do ", 10)) : "0 0 m S";
            builder.Stream(200 + index, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources 5 0 R", Encoding.Latin1.GetBytes(next));
        }

        var content = string.Concat(Enumerable.Repeat("q /A BMC ", 300)) + "/D0 Do BT /T3 10 Tf (a) Tj ET /W0 Do " +
                      string.Concat(Enumerable.Repeat("EMC Q ", 300));
        // On the third page, form H0 drawn ten times draws H1 ten times (100 leaf runs), which paints an image XObject,
        // an inline image, a shading, and a rectangle; shows ten glyphs whose code maps to 300 Bs; holds an empty
        // span with 300 Xs; and holds a stray parenthesis (a parser issue) and an unknown operator
        var leaf = "/Im Do BI /W 1 /H 1 /IM true ID \u0080 EI /Sh sh 0 0 1 1 re f BT /U 1 Tf (AAAAAAAAAA) Tj ET " +
                   "/Span /P0 BDC EMC ) foo";
        var cmap = "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> " +
                   $"endcodespacerange 1 beginbfchar <41> <{string.Concat(Enumerable.Repeat("0042", 300))}> endbfchar endcmap end end";
        builder.Object(400, "<< /Type /Page /Parent 2 0 R /Contents 401 0 R /Resources 402 0 R >>")
            .Stream(401, string.Empty, Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat("/H0 Do ", 10))))
            .Object(402, "<< /XObject << /H0 403 0 R /H1 404 0 R /Im 405 0 R >> /Font << /U 406 0 R >> " +
                         "/Shading << /Sh << /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 1 0] >> >> " +
                         $"/Properties << /P0 << /ActualText ({new string('X', 300)}) >> >> >>")
            .Stream(403, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources 402 0 R", Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat("/H1 Do ", 10))))
            .Stream(404, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources 402 0 R", Encoding.Latin1.GetBytes(leaf))
            .Stream(405, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ImageMask true", [0x80])
            .Object(406, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /ToUnicode 407 0 R >>")
            .Stream(407, string.Empty, Encoding.Latin1.GetBytes(cmap));

        // On the fourth page, form P0 drawn ten times draws P1 ten times (100 leaf runs), which paints an inline image
        // of 203 parameters, sets a dash array of 1,024 elements and one of 1,025, applies a graphics state whose dash
        // array has 1,025 elements, strokes a line, draws a form by a 256-character name, draws Flate form N1, which
        // draws Flate form N2 (each holding 3,000 moves), and draws a Flate form B that decodes to 200,000 spaces
        var parameters = string.Concat(Enumerable.Range(0, 200).Select(index => $"/K{index} {index} "));
        var moves = string.Concat(Enumerable.Repeat("0 0 m ", 3000));
        var longDash = string.Concat(Enumerable.Repeat("1 ", 1025));
        var operandLeaf = $"BI /W 1 /H 1 /IM true {parameters}ID \u0080 EI [{string.Concat(Enumerable.Repeat("2 ", 1024))}] 0 d " +
                          $"[{longDash}] 0 d /G gs 0 0 m 1 1 l S /{new string('A', 256)} Do /N1 Do /B Do";
        builder.Object(500, "<< /Type /Page /Parent 2 0 R /Contents 501 0 R /Resources 502 0 R >>")
            .Stream(501, string.Empty, Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat("/P0 Do ", 10))))
            .Object(502, $"<< /XObject << /P0 503 0 R /P1 504 0 R /N1 505 0 R /N2 506 0 R /B 507 0 R >> /ExtGState << /G << /D [[{longDash}] 0] /LW 2 >> >> >>")
            .Stream(503, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources 502 0 R", Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat("/P1 Do ", 10))))
            .Stream(504, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources 502 0 R", Encoding.Latin1.GetBytes(operandLeaf))
            .Stream(505, "/Type /XObject /Subtype /Form /Resources 502 0 R /Filter /FlateDecode", TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes("/N2 Do " + moves)))
            .Stream(506, "/Type /XObject /Subtype /Form /Resources 502 0 R /Filter /FlateDecode", TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes(moves)))
            .Stream(507, "/Type /XObject /Subtype /Form /Resources 502 0 R /Filter /FlateDecode", TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes(new string(' ', 200_000))));

        // On the fifth page, fonts F0 to F49 share a Flate ToUnicode CMap whose bfchar block maps A to X and B to Y
        // around 2,000,000 integer operands (about 4 MB decoded), and font G has a copy of its own; each shows AB
        var floodMap = TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes(
            "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> endcodespacerange " +
            $"2 beginbfchar <41> <0058> {string.Concat(Enumerable.Repeat("0 ", 2_000_000))}<42> <0059> endbfchar endcmap end end"));
        var floodFonts = string.Concat(Enumerable.Range(0, 50).Select(index => $"/F{index} {610 + index} 0 R ")) + "/G 609 0 R";
        var floodContent = string.Concat(Enumerable.Range(0, 50).Select(index => $"/F{index} 1 Tf (AB) Tj ")) + "/G 1 Tf (AB) Tj";
        builder.Object(600, $"<< /Type /Page /Parent 2 0 R /Contents 601 0 R /Resources << /Font << {floodFonts} >> >> >>")
            .Stream(601, string.Empty, Encoding.Latin1.GetBytes($"BT {floodContent} ET"))
            .Stream(602, "/Filter /FlateDecode", floodMap)
            .Stream(603, "/Filter /FlateDecode", floodMap)
            .Object(609, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /ToUnicode 603 0 R >>");
        for (var index = 0; index < 50; index++)
        {
            builder.Object(610 + index, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /ToUnicode 602 0 R >>");
        }

        using var document = PdfDocument.Open(builder.Stream(4, string.Empty, Encoding.Latin1.GetBytes(content)).ClassicXref("/Root 1 0 R").Build());
        var device = new RecordingContentDevice();
        var options = new PdfInterpreterOptions { MaxOperations = 100_000, MaxGlyphs = 10_000 };
        var fanOutDevice = new RecordingContentDevice();
        var extractor = new PdfTextExtractor(document.Pages[1]);

        // Act: interpret the first page with an operation limit of 100,000; interpret the second page, and extract its
        // text, with a glyph limit of 10,000
        var exception = Record.Exception(() =>
        {
            new PdfContentInterpreter(device, options).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
            new PdfContentInterpreter(fanOutDevice, options).Run(document.Pages[1], cancellationToken: TestContext.Current.CancellationToken);
            new PdfContentInterpreter(extractor, options).Run(document.Pages[1], cancellationToken: TestContext.Current.CancellationToken);
        });

        // Assert: no exception; 32 nested forms ran; the fan-out stopped at the limit; every limit was reported
        Assert.Null(exception);
        Assert.Equal(32, device.ContentBegun.Count(begun => begun.Scope.ResourceName?.Value.StartsWith('D') == true));
        Assert.Equal(100_000, device.Operations.Count);
        Assert.Equal(device.ContentBegun.Count, device.ContentEnded.Count);
        Assert.Equal(2, device.IssueKinds.Count(kind => kind == PdfContentIssueKind.StateDepthExceeded));
        Assert.Contains(PdfContentIssueKind.RecursionDepthExceeded, device.IssueKinds);
        Assert.Contains(PdfContentIssueKind.RecursiveForm, device.IssueKinds);
        Assert.Equal(PdfContentIssueKind.OperationLimitReached, device.IssueKinds.Last());

        // Assert: the glyph fan-out stopped at 10,000 glyphs, reported once, and the text holds just those letters
        Assert.Equal(10_000, fanOutDevice.Glyphs.Count);
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], fanOutDevice.IssueKinds);
        Assert.Equal(fanOutDevice.ContentBegun.Count, fanOutDevice.ContentEnded.Count);
        var text = extractor.GetResult();
        Assert.Equal(10_000, text.Letters.Count);
        Assert.Equal(new string('A', 10_000), text.Text);
        Assert.True(text.IsTruncated);

        // Act: on the third page, run each painting limit, the issue limit, and the defaults, and extract the text
        // with a text length limit of 10,000
        var page = document.Pages[2];
        var byImages = Run(page, new PdfInterpreterOptions { MaxImages = 50 });
        var byShadings = Run(page, new PdfInterpreterOptions { MaxShadings = 20 });
        var bySegments = Run(page, new PdfInterpreterOptions { MaxPathSegments = 30 });
        var byIssues = Run(page, new PdfInterpreterOptions { MaxIssues = 5 });
        var byDefaults = Run(page, PdfInterpreterOptions.Default);
        var limitedText = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { MaxTextLength = 10_000 }, TestContext.Current.CancellationToken);

        // Assert: each painting limit stopped its run once, naming the limit, with every begun run ended
        Assert.Equal(50, byImages.Images.Count);
        Assert.Contains("50 images", Assert.Single(byImages.Issues, IsStop).Message, StringComparison.Ordinal);
        Assert.Equal(20, byShadings.Shadings.Count);
        Assert.Contains("20 shadings", Assert.Single(byShadings.Issues, IsStop).Message, StringComparison.Ordinal);
        Assert.Equal(30, bySegments.Paths.Sum(path => path.Path.Segments.Count) + bySegments.Clips.Sum(clip => clip.Path.Segments.Count));
        Assert.Contains("30 path segments", Assert.Single(bySegments.Issues, IsStop).Message, StringComparison.Ordinal);
        Assert.All(new[] { byImages, byShadings, bySegments }, run => Assert.Equal(run.ContentBegun.Count, run.ContentEnded.Count));

        // Assert: by default, the run completes; the parser's issue is reported once and the font's long mapping once,
        // the unknown operator on each of the 100 leaf runs; the issue limit cuts them to 5 and reports itself once
        Assert.Equal((100, 100, 100), (byDefaults.Images.Count / 2, byDefaults.Shadings.Count, byDefaults.Paths.Count));
        Assert.Equal(1, byDefaults.IssueKinds.Count(kind => kind == PdfContentIssueKind.SyntaxError));
        Assert.Equal(1, byDefaults.IssueKinds.Count(kind => kind == PdfContentIssueKind.FontError));
        Assert.Equal(100, byDefaults.IssueKinds.Count(kind => kind == PdfContentIssueKind.UnknownOperator));
        Assert.Equal(6, byIssues.Issues.Count);
        Assert.Equal(PdfContentIssueKind.IssueLimitReached, byIssues.IssueKinds.Last());
        Assert.Equal(100, byIssues.Paths.Count);

        // Assert: every letter's text cut to 256 Bs; each leaf adds 2,860 characters, so three leaves fit the text
        // length limit and the fourth is cut short, the result marked truncated
        Assert.All(limitedText.Letters, letter => Assert.Equal(new string('B', 256), letter.Text));
        Assert.True(limitedText.IsTruncated);
        Assert.InRange(limitedText.Text.Length, 10_000 - 300, 10_000);

        // Act: on the fourth page, run with a parsed content limit of 20,000 value units and a decoded content limit
        // of 100,000 bytes, and list the images with the defaults
        var operandPage = document.Pages[3];
        var byContent = Run(operandPage, new PdfInterpreterOptions { MaxContentValues = 20_000, MaxContentBytes = 100_000 });
        var operandImages = PdfImageExtractor.Extract(operandPage, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the 100 inline images share one parameter dictionary, and the 100 lines one dash pattern of 1,024
        // lengths (the long dash arrays ignored) with the graphics state's line width
        Assert.Equal(100, byContent.Images.Count);
        Assert.Single(byContent.Images.Select(image => image.Dictionary).Distinct(ReferenceEqualityComparer.Instance));
        Assert.Equal(100, byContent.Paths.Count);
        Assert.Single(byContent.Paths.Select(path => path.State.Dash).Distinct(ReferenceEqualityComparer.Instance));
        Assert.All(byContent.Paths, path => Assert.Equal((1024, 2.0), (path.State.Dash.Lengths.Count, path.State.LineWidth)));

        // Assert: the long d array and the long name skipped on each run, the graphics state's long dash reported once
        // when first read; N1 ran on each run, N2 did not fit the parsed content limit nor B the decoded content
        // limit, each reported on each run; the run went to the end
        Assert.Equal(201, byContent.IssueKinds.Count(kind => kind == PdfContentIssueKind.OperandMismatch));
        var unreadable = byContent.Issues.Where(issue => issue.Kind == PdfContentIssueKind.UnreadableContent).ToList();
        Assert.Equal(100, unreadable.Count(issue => issue.Message.Contains("MaxContentValues", StringComparison.Ordinal)));
        Assert.Equal(100, unreadable.Count(issue => issue.Message.Contains("MaxContentBytes", StringComparison.Ordinal)));
        Assert.Equal(100, byContent.ContentBegun.Count(begun => begun.Scope.ResourceName?.Value == "N1"));
        Assert.DoesNotContain(byContent.ContentBegun, begun => begun.Scope.ResourceName?.Value is "N2" or "B");
        Assert.DoesNotContain(PdfContentIssueKind.OperationLimitReached, byContent.IssueKinds);

        // Assert: the image list shares the parameters of the one inline image operation among its 100 draws
        Assert.Equal(100, operandImages.Count);
        Assert.Single(operandImages.Select(image => image.Dictionary).Distinct(ReferenceEqualityComparer.Instance));

        // Act: on the fifth page, run with a font limit of 6 MiB, and extract the text and the images with the defaults
        var fontPage = document.Pages[4];
        var byFonts = Run(fontPage, new PdfInterpreterOptions { MaxFontBytes = 6 * 1024 * 1024 });
        var fontText = PdfTextExtractor.Extract(fontPage, null, cancellationToken: TestContext.Current.CancellationToken);
        var fontImages = PdfImageExtractor.Extract(fontPage, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the shared CMap is decoded once, so all 50 fonts map their codes around the flood within the limit
        // G's copy does not fit, is reported once naming the limit, and shows its codes through its encoding; with
        // the defaults every font maps; the image list completes, empty
        Assert.Equal(string.Concat(Enumerable.Repeat("XY", 50)) + "AB", byFonts.Text);
        Assert.Single(byFonts.Issues, issue => issue.Message.Contains("MaxFontBytes", StringComparison.Ordinal));
        Assert.Equal(string.Concat(Enumerable.Repeat("XY", 51)), fontText.Text);
        Assert.Empty(fontImages);

        static bool IsStop(PdfContentIssue issue) => issue.Kind == PdfContentIssueKind.OperationLimitReached;

        static RecordingContentDevice Run(PdfPage page, PdfInterpreterOptions options)
        {
            var recording = new RecordingContentDevice();
            new PdfContentInterpreter(recording, options).Run(page);
            return recording;
        }
    }

    /// <summary>
    ///     Proves that the text of a saved document is extracted from standard fonts, an embedded TrueType subset, and
    ///     an embedded CFF subset, as positioned letters and as plain text in content order.
    /// </summary>
    [Fact]
    public void PdfKitCore_ExtractText_BuiltDocument_StandardAndEmbeddedFonts()
    {
        // Arrange: Times "Total:", Open Sans "Gr\u00FC\u00DFe \u20AC5", and Source Sans 3 "fine" on one page, saved and reopened
        var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var sourceSans = PdfEmbeddedFont.Load(FontFixtures.SourceSans3());
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .BeginText().SetFont(PdfStandardFont.TimesRoman, 14).MoveText(72, 720).ShowText("Total:").EndText()
            .BeginText().SetFont(openSans, 12).MoveText(72, 700).ShowText("Gr\u00FC\u00DFe \u20AC5").EndText()
            .BeginText().SetFont(sourceSans, 10).MoveText(72, 680).ShowText("fine").EndText()
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: extract the text of the page
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the plain text joins the three strings in content order without inserting anything
        Assert.Equal("Total:Gr\u00FC\u00DFe \u20AC5fine", text.Text);
        Assert.Equal(text.Text.Length, text.Letters.Count);

        // Assert: each letter has its font, size, and a box on its baseline; display space has y downward
        Assert.Equal(("Times-Roman", 14.0), (text.Letters[0].FontName, text.Letters[0].FontSize));
        Assert.Contains("+OpenSans", text.Letters[6].FontName, StringComparison.Ordinal);
        Assert.Contains("+SourceSans3", text.Letters[^1].FontName, StringComparison.Ordinal);
        Assert.All(text.Letters, letter => Assert.InRange(letter.Origin.Y, letter.Bounds.Bottom, letter.Bounds.Top));
        Assert.Equal(792 - text.Letters[0].Bounds.Top, text.Letters[0].DisplayBounds.Y, 9);
        Assert.True(text.Letters[1].Origin.X > text.Letters[0].Origin.X);
    }

    /// <summary>
    ///     Proves that the text of PDF files written by another producer (the CanvasNet fixtures) is extracted: an
    ///     embedded Type 1 program, standard fonts without programs, embedded TrueType fonts (simple and Identity-H
    ///     with ToUnicode), and malformed content.
    /// </summary>
    /// <param name="fixture">The fixture file in <c>Fixtures/canvasnet/</c>.</param>
    /// <param name="expected">The expected plain text.</param>
    [Theory]
    [InlineData("text-embedded-type1-font.pdf", "A")]
    [InlineData("text-standard14-type1-no-fontfile.pdf", "A")]
    [InlineData("standard14-font-fallback.pdf", "A")]
    [InlineData("text-embedded-truetype-font.pdf", "HO")]
    [InlineData("text-composite-truetype-identity-h.pdf", "HO")]
    [InlineData("combined-vector-text-image.pdf", "HO")]
    [InlineData("malformed-content-stream.pdf", "")]
    public void PdfKitCore_ExtractText_OtherProducerFiles_TextExtracted(string fixture, string expected)
    {
        // Arrange: open the fixture
        using var document = PdfDocument.Open(FixtureLoader.Load("canvasnet." + fixture));

        // Act: extract the text of its page
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the text, one letter per character, each with a box of positive height (fonts without /Widths
        // give glyphs no width: widths are not read from font programs)
        Assert.Equal(expected, text.Text);
        Assert.Equal(expected.Length, text.Letters.Count);
        Assert.All(text.Letters, letter => Assert.True(letter.Bounds.Height > 0));
    }

    /// <summary>
    ///     Proves that the Identity-H fixture of another producer places its glyphs by its <c>/W</c> widths: "H" is
    ///     0.7 em wide at 60 points from (10, 20).
    /// </summary>
    [Fact]
    public void PdfKitCore_ExtractText_OtherProducerCompositeFont_PositionsFromWidths()
    {
        // Arrange: the Identity-H fixture, whose CID 1 ("H") has width 700
        using var document = PdfDocument.Open(FixtureLoader.Load("canvasnet.text-composite-truetype-identity-h.pdf"));

        // Act: extract the letters
        var letters = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Assert: "H" at (10, 20), "O" 42 points to the right, both with their CIDs
        Assert.Equal(new PdfPoint(10.0, 20.0), letters[0].Origin);
        Assert.Equal(52, letters[1].Origin.X, 9);
        Assert.Equal((1, 2), (letters[0].Cid!.Value, letters[1].Cid!.Value));
    }

    /// <summary>
    ///     Proves the edit round trip: the location of an extracted letter finds its text-showing operation, which is
    ///     removed from the page's operations; the edited page is stored, saved, and reopened, and extraction no longer
    ///     shows that text.
    /// </summary>
    [Fact]
    public void PdfKitCore_ExtractText_RemoveLetterOperation_SavedAndReopenedWithoutIt()
    {
        // Arrange: a saved page showing "Keep" and "Drop" with two text-showing operations
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Keep").EndText()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 680).ShowText("Drop").EndText()
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var page = document.Pages[0];
        var letter = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters.First(found => found.Text == "D");

        // Act: remove the letter's operation, store the operations, save, and reopen
        var operations = page.GetContentOperations().ToList();
        var removed = operations[letter.Location.OperationIndex];
        operations.RemoveAt(letter.Location.OperationIndex);
        page.SetContent(operations);
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the removed operation showed the letter; the saved page shows only "Keep"
        Assert.Equal(PdfContentScopeKind.Page, letter.Location.Scope.Kind);
        Assert.Equal("Tj", removed.Operator);
        Assert.Equal("Keep", PdfTextExtractor.Extract(saved.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Text);
    }

    /// <summary>
    ///     Proves that replacement text is applied: a shaped glyph run with a ligature and a combining mark, and a
    ///     hand-marked span around a hyphenated word, each give their replacement once, while every glyph keeps its own
    ///     letter, text, and position.
    /// </summary>
    [Fact]
    public void PdfKitCore_ActualText_GlyphRunAndMarkedSpan_ReplacementTextOnce()
    {
        // Arrange: "office Å" shaped with Open Sans (the fi ligature, a combining ring), then "hy-" in a span whose
        // replacement is "hy" (the hyphen is a line-break hyphen), saved and reopened
        var font = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        const string Shaped = "office A\u030A";
        char[] shapedCharacters = ['o', 'f', '\uFB01', 'c', 'e', ' ', 'A', '\u030A'];
        int[] glyphIds = [.. shapedCharacters.Select(character => GlyphId(font, character))];
        var run = new PdfGlyphRun(glyphIds, Shaped, [0, 1, 2, 4, 5, 6, 7, 7], glyphIds.Select(font.GetAdvanceWidth).ToArray(), new PdfPoint[glyphIds.Length]);
        var span = new PdfDictionary { ["ActualText"] = PdfString.FromText("hy") };
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(font, 12).MoveText(72, 700).ShowGlyphs(run).EndText()
            .BeginMarkedContent(new PdfName("Span"), span)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 680).ShowText("hy-").EndText()
            .EndMarkedContent()
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: extract the text, with and without applying replacement text
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var raw = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ApplyActualText = false }, TestContext.Current.CancellationToken);

        // Assert: each replacement once; one letter per glyph, in two spans, with the glyphs' own text kept
        Assert.Equal(Shaped + "hy", text.Text);
        Assert.Equal(glyphIds.Length + 3, text.Letters.Count);
        Assert.Equal(Enumerable.Repeat(0, glyphIds.Length).Concat([1, 1, 1]), text.Letters.Select(letter => letter.ActualTextSpan!.Value));
        Assert.Equal("fi", text.Letters[2].Text);
        Assert.Equal("-", text.Letters[^1].Text);
        Assert.EndsWith("hy-", raw.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the images of a saved document and of another producer's files are listed with their placement,
    ///     parameters, masks, and data: Flate-compressed samples decoded, a JPEG left as its JPEG bytes, and an undrawn
    ///     image listed on request.
    /// </summary>
    [Fact]
    public void PdfKitCore_ExtractImages_BuiltAndOtherProducerFiles_PlacementAndData()
    {
        // Arrange: a saved page with an RGB PNG, transparent pixels, and a JPEG, and the image fixtures of another
        // producer
        var jpeg = TestJpegBuilder.Create(8, 8, 3);
        var samples = TestPngWriter.CreatePattern(2, 2, 3, 8);
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .DrawImage(PdfImage.FromPng(TestPngWriter.Write(2, 2, 2, 8, samples)), 72, 600, 144, 144)
            .DrawImage(PdfImage.FromPixels([255, 0, 0, 128], 1, 1, PdfPixelFormat.Rgba32), 250, 600, 10, 10)
            .DrawImage(PdfImage.FromJpeg(jpeg), 300, 600, 80, 80)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        using var single = PdfDocument.Open(FixtureLoader.Load("canvasnet.image-xobject-devicergb-flate.pdf"));
        using var combined = PdfDocument.Open(FixtureLoader.Load("canvasnet.combined-vector-text-image.pdf"));

        // Act: list the images
        var builtImages = PdfImageExtractor.Extract(document.Pages[0], new PdfImageExtractionOptions { IncludeUndrawnImages = true }, TestContext.Current.CancellationToken);
        var singleImage = Assert.Single(PdfImageExtractor.Extract(single.Pages[0], null, TestContext.Current.CancellationToken));
        var combinedImage = Assert.Single(PdfImageExtractor.Extract(combined.Pages[0], null, TestContext.Current.CancellationToken));

        // Assert: the PNG's samples after its Flate filter and predictor, the soft mask of the transparent pixels,
        // and the JPEG's bytes; nothing undrawn
        Assert.Equal(3, builtImages.Count);
        Assert.Equal(new PdfRectangle(72, 600, 216, 744), builtImages[0].Bounds);
        Assert.Equal(samples, builtImages[0].Decode().Data.ToArray());
        Assert.NotNull(builtImages[1].SoftMask);
        Assert.Equal(jpeg, builtImages[2].Decode().Data.ToArray());
        Assert.All(builtImages, image => Assert.True(image.IsDrawn));

        // Assert: the fixtures' 2 by 2 RGB images where their content places them, decoded to 12 bytes of samples
        Assert.Equal(new PdfRectangle(10, 10, 70, 70), singleImage.Bounds);
        Assert.Equal(new PdfRectangle(100, 10, 160, 70), combinedImage.Bounds);
        Assert.Equal((2, 2, 8, "DeviceRGB"), (singleImage.Width, singleImage.Height, singleImage.BitsPerComponent, singleImage.ColorSpaceName!.Value));
        Assert.Equal(12, singleImage.Decode().Data.Length);
        Assert.Equal(new PdfDisplayRectangle(10, 30, 60, 60), singleImage.DisplayBounds);
    }

    /// <summary>
    ///     Proves that display space follows each page's crop box and rotation: the rotated fixture of another
    ///     producer, and a saved page rotated 180 degrees whose letter is mapped from the top-left of the displayed page.
    /// </summary>
    [Fact]
    public void PdfKitCore_DisplaySpace_RotatedPages_TopLeftOriginAfterRotation()
    {
        // Arrange: the 200 by 100 fixture rotated 90 degrees, and a saved page cropped and rotated 180 degrees
        using var rotated = PdfDocument.Open(FixtureLoader.Load("canvasnet.path-construction-rotated-page.pdf"));
        using var built = PdfDocument.Create();
        var builtPage = built.AddPage(PdfPageSize.Letter);
        builtPage.CropBox = new PdfRectangle(0, 0, 300, 400);
        builtPage.Rotation = 180;
        builtPage.BeginContent().BeginText().SetFont(PdfStandardFont.Courier, 10).MoveText(100, 300).ShowText("X").EndText().Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: read the display geometry and extract the letter
        var fixturePage = rotated.Pages[0];
        var letter = Assert.Single(PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters);

        // Assert: the fixture displays 100 wide and 200 tall, with the page-space origin at the top left
        Assert.Equal((100.0, 200.0), (fixturePage.DisplayWidth, fixturePage.DisplayHeight));
        Assert.Equal(new PdfPoint(0.0, 0.0), fixturePage.ToDisplay(0, 0));

        // Assert: upside down, the letter's display box is mirrored in both axes and its baseline runs leftward
        Assert.Equal(300 - letter.Bounds.Right, letter.DisplayBounds.X, 9);
        Assert.Equal(letter.Bounds.Bottom, letter.DisplayBounds.Y, 9);
        Assert.Equal(180, letter.Rotation, 9);
    }

    /// <summary>
    ///     Proves that a damaged page from another producer extracts what it can and tells the caller what it could not:
    ///     the content defects with their operations, the font that has no Unicode mapping with the number of its
    ///     glyphs, and a limit that cut the page short, with its name.
    /// </summary>
    [Fact]
    public void PdfKitCore_ExtractionDiagnostics_MalformedAndCidPage_IssuesReported()
    {
        // Arrange: a file whose page shows a known glyph, three glyphs of an Identity-H font without ToUnicode, and
        // an unknown operator
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf (a) Tj /F2 10 Tf <000700080009> Tj ET foo",
            "/Font << /F1 5 0 R /F2 6 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Object(6, "<< /Type /Font /Subtype /Type0 /BaseFont /CidFont /Encoding /Identity-H /DescendantFonts [7 0 R] >>")
                .Object(7, "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /CidFont /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>"));
        var page = document.Pages[0];
        var token = TestContext.Current.CancellationToken;

        // Act: extract the page, and again with a text limit that cuts it short
        var text = PdfTextExtractor.Extract(page, null, token);
        var cut = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { MaxTextLength = 2 }, token);

        // Assert: the unknown operator and the font's unmapped glyphs are reported, and the letters tell which glyphs
        Assert.Equal(3, text.Statistics.UnmappedGlyphCount);
        Assert.Equal([true, false, false, false], text.Letters.Select(letter => letter.HasUnicode));
        Assert.Contains(text.Issues, issue => issue.Kind == PdfIssueKind.ContentOperation && issue.Location!.Value.OperationIndex == 6);
        var unmapped = Assert.Single(text.Issues, issue => issue.Kind == PdfIssueKind.UnmappedGlyphs);
        Assert.Equal((3, "CidFont"), (unmapped.Count, unmapped.FontName));
        Assert.False(text.IsTruncated);

        // Assert: the cut page is truncated, and a limit issue names the limit that did it
        Assert.True(cut.IsTruncated);
        Assert.Contains(cut.Issues, issue => issue.Kind == PdfIssueKind.LimitReached && issue.LimitName == "MaxTextLength" && issue.LimitValue == 2);
    }

    /// <summary>
    ///     Proves that a page whose fonts map glyphs to a ligature, a private use character, and a decomposed letter is
    ///     extracted as the fonts map it by default, is normalized on request, and reports the private use glyphs.
    /// </summary>
    [Fact]
    public void PdfKitCore_TextQuality_LigaturePrivateUseAndNormalization_ReportedAndApplied()
    {
        // Arrange: a page that shows the ligature fi, a symbol font bullet, and an e with a combining accent
        using var document = ExtractionTestFile.OpenLigatureFont("BT /F 10 Tf (ABC) Tj ET");
        var page = document.Pages[0];
        var token = TestContext.Current.CancellationToken;

        // Act: extract with the defaults, and with the ligatures expanded and normalization form KC
        var text = PdfTextExtractor.Extract(page, null, token);
        var clean = PdfTextExtractor.Extract(
            page, new PdfTextExtractionOptions { ExpandLigatures = true, UnicodeNormalization = PdfUnicodeNormalization.NFKC }, token);

        // Assert: the default is what the font maps; the private use glyph is counted and reported
        Assert.Equal("\uFB01\uF0B7e\u0301", text.Text);
        Assert.Equal(1, text.Statistics.PrivateUseCount);
        Assert.Single(text.Issues, issue => issue.Kind == PdfIssueKind.PrivateUseCharacters);

        // Assert: the normalized text has the letters; the count does not change
        Assert.Equal("fi\uF0B7\u00E9", clean.Text);
        Assert.Equal(1, clean.Statistics.PrivateUseCount);
    }

    /// <summary>
    ///     Proves through the public API that a font written with a ToUnicode map to a private use character gives a
    ///     private use count, that a letter inside an applied replacement text is not counted, and that it is counted when
    ///     the replacement is not applied.
    /// </summary>
    [Fact]
    public void PdfKitCore_TextQuality_WrittenPrivateUseFont_CountedUnlessReplacementApplied()
    {
        // Arrange: Helvetica with a ToUnicode map that gives the code B the character U+E000, a plain B, and a B inside
        // a marked-content sequence whose /ActualText stands for it
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        const string Map = "/CIDInit /ProcSet findresource begin 12 dict begin begincmap " +
            "1 begincodespacerange <00> <FF> endcodespacerange " +
            "1 beginbfrange <61> <7A> <0061> endbfrange " +
            "2 beginbfchar <20> <0020> <42> <E000> endbfchar endcmap end end";
        var font = new PdfDictionary();
        font.Add("Type", PdfName.Of("Font"));
        font.Add("Subtype", PdfName.Of("Type1"));
        font.Add("BaseFont", PdfName.Of("Helvetica"));
        font.Add("ToUnicode", document.AddObject(new PdfStream(new PdfDictionary(), Encoding.ASCII.GetBytes(Map))));
        var fonts = new PdfDictionary();
        fonts.Add("Symbols", document.AddObject(font));
        page.Resources.Add("Font", fonts);
        page.AppendContent(Encoding.ASCII.GetBytes(
            "BT /Symbols 12 Tf 72 700 Td (B item) Tj ET\n" +
            "/Span << /ActualText (*) >> BDC BT /Symbols 12 Tf 72 680 Td (B) Tj ET EMC\n"));
        var token = TestContext.Current.CancellationToken;

        // Act: extract with the replacement text applied (the default) and not applied
        var applied = PdfTextExtractor.Extract(document.Pages[0], null, token);
        var raw = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ApplyActualText = false }, token);

        // Assert: only the plain letter counts when the replacement is applied; both count when it is not
        Assert.Equal(1, applied.Statistics.PrivateUseCount);
        Assert.Equal(2, raw.Statistics.PrivateUseCount);
        Assert.Equal(["\uE000", "\uE000"], applied.Letters.Where(letter => letter.IsPrivateUse).Select(letter => letter.Text));
        Assert.Contains('*', applied.Text);
    }

    /// <summary>
    ///     Proves that a caller can cancel extraction of a page and reading of the structure: a token that is already
    ///     cancelled stops each entry point with <see cref="OperationCanceledException"/>, while the same calls with a
    ///     live token succeed.
    /// </summary>
    [Fact]
    public void PdfKitCore_Cancellation_ExtractText_Honored()
    {
        // Arrange: a page with text and an image, a cancelled token, and a live one
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf (Hi) Tj ET /Im0 Do",
            "/Font << /F1 5 0 R >> /XObject << /Im0 6 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Stream(6, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0]));
        var page = document.Pages[0];
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var live = TestContext.Current.CancellationToken;

        // Act / Assert: every entry point throws the cancellation for the cancelled token
        Assert.Throws<OperationCanceledException>(() => PdfTextExtractor.Extract(page, null, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => PdfImageExtractor.Extract(page, null, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => PdfStructureTree.Read(document, null, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => PdfLogicalStructure.Read(document, null, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => PdfLogicalStructure.ReadPage(page, null, cancelled.Token));

        // Assert: the same calls with a live token give the page's content
        Assert.Equal("Hi", PdfTextExtractor.Extract(page, null, live).Text);
        Assert.Single(PdfImageExtractor.Extract(page, null, live));
        Assert.False(PdfStructureTree.Read(document, null, live).IsPresent);
    }

    /// <summary>
    ///     Proves that the cancellation overloads did not break any call that compiled without a token: each
    ///     method that gained a token overload still binds a <c>default</c> or <c>null</c> argument to its trailing
    ///     optional parameter, which would fail to compile if a token overload made the call ambiguous. The calls are
    ///     compiled; only those that are safe to run on a one-page document are run.
    /// </summary>
    [Fact]
    public void PdfKitCore_Cancellation_CallsWithoutToken_StillBind()
    {
        // Arrange: a one-page document and a text extractor to use as a device
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf (Hi) Tj ET",
            "/Font << /F1 5 0 R >>",
            objects: builder => builder.Object(5, ExtractionTestFile.TestFont()));
        var page = document.Pages[0];
        var interpreter = new PdfContentInterpreter(new PdfTextExtractor(page));
        IReadOnlyList<PdfContentOperation> operations = [];

        // Act: bind every signature without a token with default and null for the trailing optional parameter. The
        // analyzer that asks for a cancellation token is switched off because passing none is exactly what is being
        // proven.
#pragma warning disable xUnit1051 // Calls without a token are the point: they are the call shapes without a token
        var runnable = new Action[]
        {
            () => PdfTextExtractor.Extract(page),
            () => PdfTextExtractor.Extract(page, null),
            () => PdfTextExtractor.Extract(page, default),
            () => PdfImageExtractor.Extract(page),
            () => PdfImageExtractor.Extract(page, null),
            () => PdfImageExtractor.Extract(page, default),
            () => PdfStructureTree.Read(document),
            () => PdfStructureTree.Read(document, null),
            () => PdfStructureTree.Read(document, default),
            () => PdfLogicalStructure.Read(document),
            () => PdfLogicalStructure.Read(document, null),
            () => PdfLogicalStructure.Read(document, default),
            () => PdfLogicalStructure.ReadPage(page),
            () => PdfLogicalStructure.ReadPage(page, null),
            () => PdfLogicalStructure.ReadPage(page, default),
            () => PdfStructureContent.Link(PdfStructureTree.Read(document), page),
            () => PdfStructureContent.Link(PdfStructureTree.Read(document), page, null),
            () => PdfStructureContent.Link(PdfStructureTree.Read(document), page, default),
            () => interpreter.Run(page),
            () => interpreter.Run(page, PdfMatrix.Identity),
        };
        var compileOnly = new Action[]
        {
            () => interpreter.Run(page, default),
            () => interpreter.Run(operations, null, document, default),
            () => interpreter.RunForm(null!, document, default),
        };
#pragma warning restore xUnit1051

        // Assert: the calls that are safe to run do not throw, and the rest bound
        foreach (var call in runnable)
        {
            call();
        }

        Assert.Equal(3, compileOnly.Length);
    }

    /// <summary>
    ///     Proves through the public API on a whole file that a separation image's tint transform loads as a typed
    ///     function that maps a tint to the alternate space, and that a function array loads for a shading.
    /// </summary>
    [Fact]
    public void PdfKitCore_Functions_SeparationImage_TintTransformEvaluatedToAlternate()
    {
        // Arrange: a one-page file whose image has a separation color space with a PostScript calculator tint
        // transform (a 100 % tint is black in CMYK and a 0 % tint is white), and a shading-style function array
        using var document = ExtractionTestFile.Open(
            "/Im0 Do",
            "/XObject << /Im0 5 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace [/Separation /Black /DeviceCMYK 20 0 R]", [255])
                .Stream(20, "/FunctionType 4 /Domain [0 1] /Range [0 1 0 1 0 1 0 1]", PdfTestFileBuilder.Latin1("{ 0 0 0 4 -1 roll }"))
                .Object(21, "[22 0 R 22 0 R]")
                .Object(22, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >>"));

        // Act: list the image, convert a full and an empty tint, and load the function array
        var image = Assert.Single(PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken));
        var space = Assert.IsType<PdfSeparationColorSpace>(image.ColorSpace);
        var full = new double[4];
        var none = new double[4];
        var fullConverted = space.TryToAlternate([1.0], full);
        var noneConverted = space.TryToAlternate([0.0], none);
        var array = PdfFunction.LoadAll(document, new PdfReference(new PdfObjectId(21, 0)));

        // Assert: the tint becomes the K component, and the array holds two functions
        Assert.True(fullConverted);
        Assert.True(noneConverted);
        Assert.Equal([0.0, 0.0, 0.0, 1.0], full);
        Assert.Equal([0.0, 0.0, 0.0, 0.0], none);
        Assert.Equal(2, array.Count);
    }

    /// <summary>
    ///     Proves through the public API on a whole file from another producer that text is extracted by content
    ///     kind: a PDF compiled with PrintMark, whose pages have a running header, a footer with a page number, and a
    ///     watermark, gives the body alone, each kind alone, and everything by default, on every page, and the kinds
    ///     agree with the artifact type and subtype that the structure reading reports for the same file.
    /// </summary>
    [Fact]
    public void PdfKitCore_ExtractByContentKind_PrintMarkDocument_BodyHeaderFooterWatermarkSeparated()
    {
        // Arrange: the fixture (two pages; see Fixtures/README.md for its source and for what each piece is)
        using var document = PdfDocument.Open(FixtureLoader.Load("printmark.printmark-header-footer-watermark.pdf"));
        string[] bodies = ["First body paragraph on page one. Second body paragraph on page one.", "Body paragraph on page two."];

        for (var index = 0; index < document.PageCount; index++)
        {
            var page = document.Pages[index];

            // Act: extract everything, and the body alone
            var all = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
            var body = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);

            // Assert: the default text has everything, the body alone has only the paragraphs, and each kind is its string
            Assert.Contains("Fixture Header", all.Text, StringComparison.Ordinal);
            Assert.Contains("Fixture Footer", all.Text, StringComparison.Ordinal);
            Assert.Contains("DRAFT", all.Text, StringComparison.Ordinal);
            Assert.Contains("Side Decoration", all.Text, StringComparison.Ordinal);
            Assert.Equal(bodies[index], body.Text.Trim());
            Assert.Equal(bodies[index], all.GetText(PdfContentKinds.Body).Trim());
            Assert.Equal("Fixture Header", all.GetText(PdfContentKinds.Header));
            Assert.Equal($"Fixture Footer Sheet {index + 1}", all.GetText(PdfContentKinds.Footer));

            // PrintMark 0.1.10 writes its decoration text layer with the watermark subtype, so the watermark kind holds
            // both the decoration and the watermark
            Assert.Equal("Side Decoration DRAFT", all.GetText(PdfContentKinds.Watermark));
            Assert.Equal(string.Empty, all.GetText(PdfContentKinds.Layout | PdfContentKinds.Background | PdfContentKinds.OtherArtifact | PdfContentKinds.OtherPagination));
            Assert.Empty(all.Issues);
            Assert.Empty(body.Issues);
        }

        // Assert: the structure reading of the same file agrees, artifact by artifact, with the kind of each letter
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var artifacts = Enumerable.Range(0, document.PageCount)
            .SelectMany(index => PdfStructureContent.Link(tree, document.Pages[index], null, TestContext.Current.CancellationToken).Artifacts)
            .ToArray();
        Assert.NotEmpty(artifacts);
        Assert.All(
            artifacts,
            artifact => Assert.All(
                artifact.Letters,
                letter => Assert.Equal(KindOf(artifact.Type?.Value, artifact.Subtype?.Value), letter.ContentKind)));
    }

    /// <summary>
    ///     Gives the kind that the type and subtype of an artifact stand for, independent of the extractor.
    /// </summary>
    /// <param name="type">The artifact type, or null.</param>
    /// <param name="subtype">The artifact subtype, or null.</param>
    /// <returns>The content kind.</returns>
    private static PdfContentKinds KindOf(string? type, string? subtype) => (type, subtype) switch
    {
        ("Pagination", "Header") => PdfContentKinds.Header,
        ("Pagination", "Footer") => PdfContentKinds.Footer,
        ("Pagination", "Watermark") => PdfContentKinds.Watermark,
        ("Pagination", _) => PdfContentKinds.OtherPagination,
        ("Layout", _) => PdfContentKinds.Layout,
        ("Background", _) => PdfContentKinds.Background,
        _ => PdfContentKinds.OtherArtifact,
    };
}

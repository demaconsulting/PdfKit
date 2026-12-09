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
        var operations = page.GetContentOperations(out var issues);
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
        var operations = document.Pages[0].GetContentOperations(out var issues);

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
        var operations = document.Pages[0].GetContentOperations();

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
        Assert.Empty(symbolic.Warnings);
        Assert.Empty(composite.Warnings);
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
                    text.Append(font.GetUnicode(code.Code) ?? Rune.ReplacementChar.ToString());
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
        Assert.Empty(embedded.Warnings);
        Assert.Empty(courier.Warnings);
    }
}

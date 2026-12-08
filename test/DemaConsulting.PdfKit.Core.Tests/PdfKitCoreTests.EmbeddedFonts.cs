using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     The system-level tests of embedded TrueType and OpenType fonts.
/// </summary>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that TrueType and CFF fonts and a face of a collection load from bytes, streams, and files with
    ///     their names, outline formats, and metrics.
    /// </summary>
    [Fact]
    public void PdfKitCore_EmbeddedFonts_TrueTypeCffAndCollection_LoadNamesAndMetrics()
    {
        // Arrange: Open Sans as bytes, Source Sans 3 as a stream, and the two-face collection as a file
        var path = Path.GetTempFileName();
        File.WriteAllBytes(path, FontFixtures.Collection());
        using var stream = new MemoryStream(FontFixtures.SourceSans3());
        try
        {
            // Act: load the three fonts and count the faces of the collection
            var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
            var sourceSans = PdfEmbeddedFont.Load(stream);
            var faceCount = PdfEmbeddedFont.GetFaceCount(File.ReadAllBytes(path));
            var collectionFace = PdfEmbeddedFont.Load(path, 1);

            // Assert: the names, outline formats, and sizes of each font
            Assert.Equal((FontFixtures.OpenSansName, PdfFontOutlineFormat.TrueType, 1140, 2048), (openSans.BaseFontName, openSans.OutlineFormat, openSans.GlyphCount, openSans.UnitsPerEm));
            Assert.Equal((FontFixtures.SourceSans3Name, PdfFontOutlineFormat.Cff, 2478, 1000), (sourceSans.BaseFontName, sourceSans.OutlineFormat, sourceSans.GlyphCount, sourceSans.UnitsPerEm));
            Assert.Equal(2, faceCount);
            Assert.Equal((FontFixtures.SourceSans3Name, PdfFontOutlineFormat.Cff), (collectionFace.BaseFontName, collectionFace.OutlineFormat));

            // Assert: Open Sans's typographic metrics (it sets USE_TYPO_METRICS) in glyph space units
            var metrics = openSans.Metrics;
            Assert.Equal(2189 * 1000.0 / 2048, metrics.Ascent, 6);
            Assert.Equal(-600 * 1000.0 / 2048, metrics.Descent, 6);
            Assert.Equal(1462 * 1000.0 / 2048, metrics.CapHeight, 6);
            Assert.Equal(1096 * 1000.0 / 2048, metrics.XHeight, 6);
            Assert.Equal(400, openSans.Weight);
            Assert.True(metrics.BoundingBox.Width > 0);
            Assert.Equal(sourceSans.Metrics, collectionFace.Metrics);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that text is encoded through Open Sans's character map and measured with its rounded widths, that
    ///     missing characters become .notdef or are rejected, and that a font's kern table kerns drawn text.
    /// </summary>
    [Fact]
    public void PdfKitCore_EmbeddedFontText_OpenSans_EncodesMeasuresAndKerns()
    {
        // Arrange: Open Sans, and a synthetic font with a kern table and a character beyond the BMP
        var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var kerned = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());

        // Act: encode and measure text with Open Sans
        var codes = openSans.Encode("A\u00E9\u20AC", PdfUnmappableCharacterHandling.Throw);
        var width = openSans.MeasureWidth("A\u00E9\u20AC", 12);

        // Assert: two-byte glyph IDs (A 36, é 171, € 539), and the width of the rounded advances
        Assert.Equal([0, 36, 0, 171, 2, 27], codes);
        var advances = new[] { 36, 171, 539 }.Sum(openSans.GetAdvanceWidth);
        Assert.Equal(advances * 12 / 1000, width, 10);
        Assert.True(openSans.TryGetGlyphId('H', out var h) && h == 43);

        // Assert: a CJK character Open Sans lacks becomes .notdef, or is rejected naming it
        Assert.Equal([0, 36, 0, 0], openSans.Encode("A\u4E2D"));
        Assert.Contains("U+4E2D", Assert.Throws<ArgumentException>(() => openSans.Encode("\u4E2D", PdfUnmappableCharacterHandling.Throw)).Message, StringComparison.Ordinal);

        // Assert: kerning from the kern table, and the emoji as one two-byte code
        Assert.Equal((600 + 580 - 80) * 10 / 1000.0, kerned.MeasureWidth("AV", 10, kerning: true), 10);
        Assert.Equal([0, 6], kerned.Encode("\U0001F600"));

        // Act: draw kerned text with the synthetic font and save
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(kerned, 10).MoveText(72, 700).ShowText("AVA", kerning: true).EndText()
            .Finish();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the TJ array holds the glyph codes and the negated pair adjustments
        var content = Encoding.Latin1.GetString(saved.Pages[0].GetContentData());
        Assert.Contains("[(\0\u0001) 80 (\0\u0003) 70 (\0\u0001)] TJ", content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that one embedded font used on two pages is saved once as a Type0 font whose subset is a valid font
    ///     program holding exactly the glyphs shown, with matching widths and a tagged name.
    /// </summary>
    [Fact]
    public void PdfKitCore_FontSubsetting_TwoPagesOneFont_SharedSubsetValidAndReopened()
    {
        // Arrange: Open Sans and a document with two pages
        var font = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        using var document = PdfDocument.Create();
        var first = document.AddPage(PdfPageSize.A4);
        var second = document.AddPage(PdfPageSize.A4);

        // Act: show text on both pages, then save and reopen
        first.BeginContent().BeginText().SetFont(font, 12).MoveText(72, 700).ShowText("Hx").EndText().Finish();
        second.BeginContent().BeginText().SetFont(font, 12).MoveText(72, 700).ShowText("A\u00C4").EndText().Finish();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: both pages refer to the same Type0 font
        var firstFont = FontReference(saved, 0);
        Assert.Equal(firstFont, FontReference(saved, 1));
        var type0 = saved.Resolve<PdfDictionary>(firstFont)!;
        Assert.Equal(new PdfName("Type0"), type0["Subtype"]);
        Assert.Equal(new PdfName("Identity-H"), type0["Encoding"]);
        var name = Assert.IsType<PdfName>(type0["BaseFont"]).Value;
        Assert.Matches(TaggedOpenSans(), name);

        // Assert: the widths of .notdef and the four glyphs shown (H 43, x 91, A 36, Ä 134) match the font
        var cidFont = saved.Resolve<PdfDictionary>(saved.Resolve<PdfArray>(type0["DescendantFonts"])![0])!;
        Assert.Equal(new PdfName("CIDFontType2"), cidFont["Subtype"]);
        Assert.Equal(new PdfName("Identity"), cidFont["CIDToGIDMap"]);
        var widths = ReadWidths(saved, cidFont);
        int[] shown = [0, 36, 43, 91, 134];
        Assert.Equal(shown, widths.Keys.Order());
        Assert.All(shown, glyph => Assert.Equal(font.GetAdvanceWidth(glyph), widths[glyph]));

        // Assert: the font program is a valid sfnt holding the shown glyphs and Ä's components, and nothing else
        var descriptor = saved.Resolve<PdfDictionary>(cidFont["FontDescriptor"])!;
        Assert.Equal(new PdfName(name), descriptor["FontName"]);
        var fontFile = saved.Resolve<PdfStream>(descriptor["FontFile2"])!;
        var programData = fontFile.GetDecodedData(saved);
        Assert.Equal(programData.Length, ((PdfInteger)fontFile.Dictionary["Length1"]).Value);
        var program = SfntTestReader.Parse(programData);
        Assert.True(program.TableChecksumsValid() && program.FileChecksumValid() && program.TablesAlignedAndInRange());
        Assert.Equal(135, program.GlyphCount);
        var nonEmpty = program.GetGlyphLengths().Select((length, glyph) => (length, glyph)).Where(item => item.length > 0).Select(item => item.glyph);
        Assert.Equal([36, 43, 91, 106, 134], nonEmpty);
    }

    /// <summary>
    ///     Proves that an embedded font first used in an incremental update of an existing file is saved as a subset
    ///     in the new revision, after the original bytes.
    /// </summary>
    [Fact]
    public void PdfKitCore_FontSubsetting_IncrementalUpdate_FontAddedAsSubset()
    {
        // Arrange: an existing single-page file and Open Sans
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        using var document = PdfDocument.Open(original);
        var font = PdfEmbeddedFont.Load(FontFixtures.OpenSans());

        // Act: append text to the page and save incrementally
        document.Pages[0].BeginContent().BeginText().SetFont(font, 10).MoveText(10, 10).ShowText("H\u20AC").EndText().Finish();
        var updated = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(updated);

        // Assert: the original is unchanged, one revision was added, and the page uses the subset font
        Assert.Equal(original, updated[..original.Length]);
        Assert.Equal(document.Revisions.Count + 1, reopened.Revisions.Count);
        var type0 = reopened.Resolve<PdfDictionary>(FontReference(reopened, 0))!;
        Assert.Matches(TaggedOpenSans(), Assert.IsType<PdfName>(type0["BaseFont"]).Value);
        var cidFont = reopened.Resolve<PdfDictionary>(reopened.Resolve<PdfArray>(type0["DescendantFonts"])![0])!;
        var descriptor = reopened.Resolve<PdfDictionary>(cidFont["FontDescriptor"])!;
        var program = SfntTestReader.Parse(reopened.Resolve<PdfStream>(descriptor["FontFile2"])!.GetDecodedData(reopened));
        Assert.True(program.FileChecksumValid());
        Assert.Equal(540, program.GlyphCount);
        Assert.True(program.GetGlyph(539).Length > 0);
        Assert.Equal([0, 43, 539], ReadWidths(reopened, cidFont).Keys.Order());
        Assert.False(reopened.IsRepaired);
    }

    /// <summary>
    ///     Proves that a CFF font, a CFF face of a collection, and a TrueType font whose license forbids subsetting
    ///     are embedded whole, as standalone font programs the library reads back.
    /// </summary>
    [Fact]
    public void PdfKitCore_FontSubsetting_CffAndNoSubsetFlag_EmbeddedWhole()
    {
        // Arrange: Source Sans 3, its face of the collection, and a synthetic font with fsType bit 8
        var sourceSansData = FontFixtures.SourceSans3();
        PdfEmbeddedFont[] fonts =
        [
            PdfEmbeddedFont.Load(sourceSansData),
            PdfEmbeddedFont.Load(FontFixtures.Collection(), 1),
            PdfEmbeddedFont.Load(SyntheticFontBuilder.Font(fsType: 0x0100).Build()),
        ];
        Assert.All(fonts, font => Assert.False(font.IsSubsettable));

        // Act: show A with each font on its own page, then save and reopen
        using var document = PdfDocument.Create();
        foreach (var font in fonts)
        {
            document.AddPage(PdfPageSize.A5).BeginContent().BeginText().SetFont(font, 12).ShowText("A").EndText().Finish();
        }

        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the CFF fonts are CIDFontType0 with an OpenType program equal to the face, untagged
        var expectedCff = SfntTestReader.Parse(sourceSansData).GetTable("CFF ");
        for (var page = 0; page < 2; page++)
        {
            var (type0, cidFont, program) = ReadEmbeddedFont(saved, page, "FontFile3");
            Assert.Equal(new PdfName(FontFixtures.SourceSans3Name + "-Identity-H"), type0["BaseFont"]);
            Assert.Equal(new PdfName("CIDFontType0"), cidFont["Subtype"]);
            Assert.Equal(expectedCff, SfntTestReader.Parse(program).GetTable("CFF "));
            var reread = PdfEmbeddedFont.Load(program);
            Assert.Equal((FontFixtures.SourceSans3Name, 2478), (reread.BaseFontName, reread.GlyphCount));
        }

        // Assert: the TrueType font is a CIDFontType2 with every glyph of the face, untagged
        var (synthetic, syntheticCid, syntheticProgram) = ReadEmbeddedFont(saved, 2, "FontFile2");
        Assert.Equal(new PdfName("Synthetic-Regular"), synthetic["BaseFont"]);
        Assert.Equal(new PdfName("CIDFontType2"), syntheticCid["Subtype"]);
        var whole = PdfEmbeddedFont.Load(syntheticProgram);
        Assert.Equal((9, "Synthetic-Regular"), (whole.GlyphCount, whole.BaseFontName));
        Assert.Equal([0, 1], whole.Encode("A"));
    }

    /// <summary>
    ///     Proves that text drawn with embedded fonts maps back to the text it was drawn from through the saved
    ///     ToUnicode maps, including characters beyond the Basic Multilingual Plane.
    /// </summary>
    [Fact]
    public void PdfKitCore_ExtractableText_StringsAndGlyphRuns_ToUnicodeMapsBack()
    {
        // Arrange: Open Sans on one page and the synthetic font with an emoji on another
        var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var synthetic = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        const string Latin = "Gr\u00FC\u00DFe, \u20AC 5 (x)";
        const string Emoji = "A \U0001F600 \u00C4V";
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(openSans, 12).MoveText(72, 700).ShowText(Latin).EndText().Finish();
        document.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(synthetic, 12).MoveText(72, 700).ShowText(Emoji, kerning: true).EndText().Finish();

        // Act: save, reopen, and decode each page's shown strings through its font's ToUnicode map
        using var saved = PdfDocument.Open(document.ToArray());
        var texts = Enumerable.Range(0, 2).Select(page => ExtractText(saved, page)).ToArray();

        // Assert: the text of each page comes back unchanged
        Assert.Equal([Latin, Emoji], texts);
    }

    /// <summary>
    ///     Proves that fonts whose embedding permissions forbid embedding are refused when loaded, with the
    ///     permissions reported, while permitted fonts load.
    /// </summary>
    [Fact]
    public void PdfKitCore_FontLicensing_RestrictedOrBitmapOnly_ThrowsLicenseException()
    {
        // Act / Assert: restricted and bitmap-only fonts are refused, reporting their permissions
        foreach (var fsType in new[] { 0x0002, 0x0200 })
        {
            var exception = Assert.Throws<PdfFontLicenseException>(() => PdfEmbeddedFont.Load(SyntheticFontBuilder.Font(fsType: fsType).Build()));
            Assert.Equal(fsType, exception.EmbeddingPermissions);
            Assert.IsAssignableFrom<PdfException>(exception);
        }

        // Act / Assert: restricted fonts that also permit preview and print or editing load
        Assert.True(PdfEmbeddedFont.Load(SyntheticFontBuilder.Font(fsType: 0x0006).Build()).IsSubsettable);
        Assert.True(PdfEmbeddedFont.Load(SyntheticFontBuilder.Font(fsType: 0x000A).Build()).IsSubsettable);
    }

    /// <summary>
    ///     Proves that malformed fonts throw PdfFormatException and fonts in formats that cannot be embedded throw
    ///     PdfUnsupportedFeatureException when loaded.
    /// </summary>
    [Fact]
    public void PdfKitCore_InvalidFonts_MalformedOrUnsupported_ThrowDocumentedExceptions()
    {
        // Arrange: a truncated real font, text, a deeply nested composite glyph chain, CFF2, CID-keyed CFF, and WOFF
        var openSans = FontFixtures.OpenSans();
        var chain = new List<byte[]> { SyntheticFontBuilder.FillerGlyph(12), SyntheticFontBuilder.FillerGlyph(12) };
        for (var glyph = 2; glyph < 40; glyph++)
        {
            chain.Add(SyntheticFontBuilder.CompositeGlyph([new SyntheticFontBuilder.CompositeComponent(glyph - 1, 0, 0)]));
        }

        // Act / Assert: the malformed data throws PdfFormatException
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load(openSans.AsSpan(0, openSans.Length / 2)));
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load("not a font"u8));
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load(SyntheticFontBuilder.GlyphFont(chain).Build()));

        // Act / Assert: formats PdfKit cannot embed throw PdfUnsupportedFeatureException
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfEmbeddedFont.Load(
            SyntheticFontBuilder.CffFont().AddTable("CFF ", SyntheticFontBuilder.Cff(3, majorVersion: 2)).Build()));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfEmbeddedFont.Load(SyntheticFontBuilder.CffFont(includeRos: true).Build()));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().WithSfntVersion(0x774F4632).Build()));
    }

    /// <summary>
    ///     Gets the reference to the single font of a page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page index.</param>
    /// <returns>The reference to the font dictionary.</returns>
    private static PdfReference FontReference(PdfDocument document, int page)
    {
        var fonts = document.Resolve<PdfDictionary>(document.Pages[page].Resources["Font"])!;
        return Assert.IsType<PdfReference>(Assert.Single(fonts).Value);
    }

    /// <summary>
    ///     Reads the Type0 font of a page, its descendant, and its decoded font program.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page index.</param>
    /// <param name="fileKey">The descriptor key of the font program, <c>FontFile2</c> or <c>FontFile3</c>.</param>
    /// <returns>The Type0 font, the CIDFont, and the font program.</returns>
    private static (PdfDictionary Type0, PdfDictionary CidFont, byte[] Program) ReadEmbeddedFont(
        PdfDocument document, int page, string fileKey)
    {
        var type0 = document.Resolve<PdfDictionary>(FontReference(document, page))!;
        var cidFont = document.Resolve<PdfDictionary>(document.Resolve<PdfArray>(type0["DescendantFonts"])![0])!;
        var descriptor = document.Resolve<PdfDictionary>(cidFont["FontDescriptor"])!;
        var file = document.Resolve<PdfStream>(descriptor[fileKey])!;
        if (fileKey == "FontFile3")
        {
            Assert.Equal(new PdfName("OpenType"), file.Dictionary["Subtype"]);
        }

        return (type0, cidFont, file.GetDecodedData(document));
    }

    /// <summary>
    ///     Reads the <c>/W</c> array of a CIDFont into the width of each glyph ID.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="cidFont">The CIDFont dictionary.</param>
    /// <returns>The width of each glyph ID listed.</returns>
    private static Dictionary<int, double> ReadWidths(PdfDocument document, PdfDictionary cidFont)
    {
        // Entries are "first [w1 w2 …]" or "first last w"
        var array = document.Resolve<PdfArray>(cidFont["W"])!;
        var widths = new Dictionary<int, double>();
        for (var index = 0; index < array.Count;)
        {
            var first = (int)((PdfInteger)array[index]).Value;
            if (array[index + 1] is PdfArray list)
            {
                for (var offset = 0; offset < list.Count; offset++)
                {
                    widths[first + offset] = ((PdfNumber)list[offset]).ToDouble();
                }

                index += 2;
            }
            else
            {
                var last = (int)((PdfInteger)array[index + 1]).Value;
                for (var glyph = first; glyph <= last; glyph++)
                {
                    widths[glyph] = ((PdfNumber)array[index + 2]).ToDouble();
                }

                index += 3;
            }
        }

        return widths;
    }

    /// <summary>
    ///     Decodes the text a page shows with its single font: each string operand of its content stream is split
    ///     into two-byte codes, which the font's ToUnicode map turns back into text.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page index.</param>
    /// <returns>The text of every shown string, in order.</returns>
    private static string ExtractText(PdfDocument document, int page)
    {
        var type0 = document.Resolve<PdfDictionary>(FontReference(document, page))!;
        var map = ToUnicodeTestParser.Parse(document.Resolve<PdfStream>(type0["ToUnicode"])!.GetDecodedData(document));
        var text = new StringBuilder();
        foreach (var codes in ReadLiteralStrings(document.Pages[page].GetContentData()))
        {
            for (var index = 0; index + 1 < codes.Length; index += 2)
            {
                text.Append(map[(codes[index] << 8) | codes[index + 1]]);
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Reads the literal string operands of a content stream, undoing the escapes the library writes.
    /// </summary>
    /// <remarks>
    ///     Independent of the library's parser: the library escapes every parenthesis and backslash and writes
    ///     carriage return and line feed as <c>\r</c> and <c>\n</c>, so a string ends at the first unescaped closing
    ///     parenthesis.
    /// </remarks>
    /// <param name="content">The content stream data.</param>
    /// <returns>The bytes of each string, in order.</returns>
    private static List<byte[]> ReadLiteralStrings(byte[] content)
    {
        var strings = new List<byte[]>();
        var index = 0;
        while (index < content.Length)
        {
            // Skip everything outside strings
            if (content[index++] != '(')
            {
                continue;
            }

            // Collect the string's bytes up to its closing parenthesis, undoing each escape
            var bytes = new List<byte>();
            while (content[index] != ')')
            {
                var value = content[index++];
                if (value == '\\')
                {
                    value = content[index++] switch
                    {
                        (byte)'n' => (byte)'\n',
                        (byte)'r' => (byte)'\r',
                        var escaped => escaped,
                    };
                }

                bytes.Add(value);
            }

            index++;
            strings.Add([.. bytes]);
        }
        return strings;
    }

    /// <summary>
    ///     Matches the name of an Open Sans subset: six uppercase letters, a plus sign, and the PostScript name.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex("^[A-Z]{6}\\+OpenSans-Regular$")]
    private static partial Regex TaggedOpenSans();
}

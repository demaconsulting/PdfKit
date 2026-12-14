using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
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
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        workspace.Scope.WriteFile("collection.ttc", FontFixtures.Collection());
        var path = workspace.PathOf("collection.ttc");
        using var stream = new MemoryStream(FontFixtures.SourceSans3());

        // Act: load the three fonts and count the faces of the collection
        var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var sourceSans = PdfEmbeddedFont.Load(stream);
        var faceCount = PdfEmbeddedFont.GetFaceCount(workspace.Scope.ReadAllBytes("collection.ttc"));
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
        int[] shapedCharacters = [36, 171, 539];
        var advances = shapedCharacters.Sum(openSans.GetAdvanceWidth);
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
    ///     Proves that the public kerning lookups, the per-character advances, the measured width, and the drawn
    ///     positions of kerned text agree for the standard fonts, an embedded TrueType font, a CFF OpenType font kerned
    ///     through GPOS, and a font with a kern table, and that the extracted text is the original text.
    /// </summary>
    [Fact]
    public void PdfKitCore_KerningApi_AllFontKinds_AdvancesMeasuredAndDrawnAgree()
    {
        // Arrange: the fonts, a text whose pairs are kerned by several of them, and a page drawing it with each of
        // the fonts that cover Latin text (the synthetic font maps few characters, and Symbol is not Latin)
        const string text = "AVATAR To Wave Typography";
        const double size = 12;
        var helvetica = PdfStandardFont.Helvetica;
        var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var sourceSans = PdfEmbeddedFont.Load(FontFixtures.SourceSans3());
        PdfFont[] drawn = [helvetica, PdfStandardFont.TimesRoman, PdfStandardFont.Courier, openSans, sourceSans];
        PdfFont[] measured = [.. drawn, PdfStandardFont.Symbol, PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build())];
        using var built = PdfDocument.Create();
        var content = built.AddPage(PdfPageSize.Letter).BeginContent();
        foreach (var font in drawn)
        {
            content.BeginText().SetFont(font, size).MoveText(72, 700).ShowText(text, kerning: true).EndText();
        }

        content.Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var operations = document.Pages[0].GetContentOperations(out _).Where(operation => operation.Operator is "Tj" or "TJ").ToList();
        var extracted = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the advances sum to the measured width, with and without kerning, and the pair values sum to the
        // difference, for every font
        var codePoints = text.Select(character => (int)character).ToArray();
        foreach (var font in measured)
        {
            Assert.Equal(font.MeasureWidth(text, size, kerning: true), font.GetAdvances(text, size, kerning: true).Sum(), 9);
            Assert.Equal(font.MeasureWidth(text, size), font.GetAdvances(text, size).Sum(), 9);
            var pairTotal = Enumerable.Range(1, codePoints.Length - 1).Sum(index => font.GetKerning(codePoints[index - 1], codePoints[index], size));
            Assert.Equal(font.MeasureWidth(text, size, kerning: true) - font.MeasureWidth(text, size), pairTotal, 9);
        }

        // Assert: known pair values from the AFM and GPOS data, by character and by glyph ID, and no kerning for the
        // fonts whose AFM files state no pairs
        Assert.Equal(-70 * size / 1000.0, helvetica.GetKerning('A', 'V', size), 9);
        Assert.Equal(-66 * size / 1000.0, sourceSans.GetKerning('T', 'o', size), 9);
        Assert.True(sourceSans.TryGetGlyphId('T', out var glyphT));
        Assert.True(sourceSans.TryGetGlyphId('o', out var glyphO));
        Assert.Equal(sourceSans.GetKerning('T', 'o', size), sourceSans.GetGlyphKerning(glyphT, glyphO, size));
        Assert.Equal(0.0, openSans.GetKerning('A', 'V', size));
        Assert.Equal(0.0, PdfStandardFont.Courier.GetKerning('A', 'V', size));
        Assert.Equal(0.0, PdfStandardFont.Symbol.GetKerning('A', 'V', size));

        // Assert: Courier and Open Sans have no kerning and are drawn with Tj; the others with TJ, whose adjustments
        // put each letter exactly one advance after the previous one
        Assert.Equal(["TJ", "TJ", "Tj", "Tj", "TJ"], operations.Select(operation => operation.Operator));
        var letters = extracted.Letters;
        Assert.Equal(text.Length * drawn.Length, letters.Count);
        for (var fontIndex = 0; fontIndex < drawn.Length; fontIndex++)
        {
            var advances = drawn[fontIndex].GetAdvances(text, size, kerning: true);
            for (var index = 1; index < text.Length; index++)
            {
                var first = letters[(fontIndex * text.Length) + index - 1];
                var second = letters[(fontIndex * text.Length) + index];
                Assert.Equal(advances[index - 1], second.Origin.X - first.Origin.X, 6);
            }
        }

        // Assert: kerning adds no spaces to the text, which is the original text for each font
        Assert.Equal(string.Concat(Enumerable.Repeat(text, drawn.Length)), extracted.Text);
    }

    /// <summary>
    ///     Proves that a font that has a GPOS kern feature is kerned by it, with the kern table ignored, in both the
    ///     measured width and the saved content stream.
    /// </summary>
    [Fact]
    public void PdfKitCore_EmbeddedFontText_GposKerning_MeasuredAndDrawnConsistently()
    {
        // Arrange: a synthetic font with the kern table (A V -80, V A -70) and a GPOS kern of A V (-90) and V B (-40)
        var gpos = SyntheticFontBuilder.GposKern(
            SyntheticFontBuilder.PairPosFormat1([(SyntheticFontBuilder.AGlyph, [(SyntheticFontBuilder.VGlyph, -90)])]),
            SyntheticFontBuilder.PairPosFormat2(
                [SyntheticFontBuilder.VGlyph],
                [(SyntheticFontBuilder.VGlyph, 1)],
                [(SyntheticFontBuilder.BGlyph, 1)],
                [[0, 0], [0, -40]]));
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().AddTable("GPOS", gpos).Build());

        // Act: measure with and without kerning, then draw kerned text with it and save
        var plain = font.MeasureWidth("AVB", 10);
        var kerned = font.MeasureWidth("AVB", 10, kerning: true);
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(font, 10).MoveText(72, 700).ShowText("AVB", kerning: true).EndText()
            .Finish();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the measured width shrinks by the GPOS pairs, and the TJ array holds exactly those pairs
        Assert.Equal(plain - 1.30, kerned, 10);
        var content = Encoding.Latin1.GetString(saved.Pages[0].GetContentData());
        Assert.Contains("[(\0\u0001) 90 (\0\u0003) 40 (\0\u0002)] TJ", content, StringComparison.Ordinal);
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
    ///     Proves that a CFF font and a TrueType font whose license forbids subsetting are embedded whole, as
    ///     standalone font programs the library reads back.
    /// </summary>
    [Fact]
    public void PdfKitCore_FontSubsetting_NoSubsetFlag_EmbeddedWhole()
    {
        // Arrange: a synthetic CFF font and a synthetic TrueType font that set fsType bit 8
        var cffData = SyntheticFontBuilder.CffFont().AddTable("OS/2", SyntheticFontBuilder.Os2(fsType: 0x0100)).Build();
        PdfEmbeddedFont[] fonts =
        [
            PdfEmbeddedFont.Load(cffData),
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

        // Assert: the CFF font is a CIDFontType0 with an OpenType program equal to the face, untagged
        var (type0, cidFont, program) = ReadEmbeddedFont(saved, 0, "FontFile3", "OpenType");
        Assert.Equal(new PdfName("SyntheticCff-Regular-Identity-H"), type0["BaseFont"]);
        Assert.Equal(new PdfName("CIDFontType0"), cidFont["Subtype"]);
        Assert.Equal(SfntTestReader.Parse(cffData).GetTable("CFF "), SfntTestReader.Parse(program).GetTable("CFF "));
        Assert.Equal(("SyntheticCff-Regular", 3), (PdfEmbeddedFont.Load(program).BaseFontName, PdfEmbeddedFont.Load(program).GlyphCount));

        // Assert: the TrueType font is a CIDFontType2 with every glyph of the face, untagged
        var (synthetic, syntheticCid, syntheticProgram) = ReadEmbeddedFont(saved, 1, "FontFile2");
        Assert.Equal(new PdfName("Synthetic-Regular"), synthetic["BaseFont"]);
        Assert.Equal(new PdfName("CIDFontType2"), syntheticCid["Subtype"]);
        var whole = PdfEmbeddedFont.Load(syntheticProgram);
        Assert.Equal((9, "Synthetic-Regular"), (whole.GlyphCount, whole.BaseFontName));
        Assert.Equal([0, 1], whole.Encode("A"));
    }

    /// <summary>
    ///     Proves that a document with one line of Source Sans 3 (a font with CFF outlines) embeds a CID-keyed CFF
    ///     subset under 30 percent of the size of the font file, whose used glyphs have the charstrings and widths of
    ///     the font, and whose text maps back through ToUnicode.
    /// </summary>
    [Fact]
    public void PdfKitCore_FontSubsetting_CffFont_EmbedsSmallCidKeyedSubset()
    {
        // Arrange: Source Sans 3 and one line of text
        var sourceSansData = FontFixtures.SourceSans3();
        var font = PdfEmbeddedFont.Load(sourceSansData);
        Assert.True(font.IsSubsettable);
        const string text = "Hello, subset world";

        // Act: draw the line, save, and reopen
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A5).BeginContent().BeginText().SetFont(font, 12).MoveText(20, 300).ShowText(text).EndText().Finish();
        var bytes = document.ToArray();
        using var saved = PdfDocument.Open(bytes);

        // Assert: the whole document is far smaller than the font file
        Assert.True(bytes.Length * 10 < sourceSansData.Length * 3, $"The document is {bytes.Length} bytes, the font {sourceSansData.Length}.");

        // Assert: a tagged CIDFontType0 with a CIDFontType0C program, named with the subset tag
        var (type0, cidFont, program) = ReadEmbeddedFont(saved, 0, "FontFile3", "CIDFontType0C");
        var name = Assert.IsType<PdfName>(cidFont["BaseFont"]).Value;
        Assert.Matches(TaggedSourceSans3(), name);
        Assert.Equal(new PdfName(name + "-Identity-H"), type0["BaseFont"]);
        Assert.Equal(new PdfName("CIDFontType0"), cidFont["Subtype"]);
        Assert.False(cidFont.ContainsKey("CIDToGIDMap"));

        // Assert: the used glyphs have the charstrings of the font, CIDs are glyph IDs, and the others are empty
        var original = CffTestReader.Parse(SfntTestReader.Parse(sourceSansData).GetTable("CFF "));
        var subset = CffTestReader.Parse(program);
        var used = font.MapText(text, PdfUnmappableCharacterHandling.Substitute).Select(glyph => (int)glyph.Code).Distinct().Order().ToArray();
        Assert.True(subset.IsCidKeyed);
        Assert.Equal(name, subset.Name);
        Assert.Equal(subset.CharStrings.Length, subset.Charset.Length);
        Assert.Equal(Enumerable.Range(0, subset.CharStrings.Length), subset.Charset);
        Assert.All(used, glyph => Assert.Equal(original.CharStrings[glyph], subset.CharStrings[glyph]));

        // Assert: the widths of the used glyphs are those of the font, and the text maps back
        var widths = ReadWidths(saved, cidFont);
        Assert.All(used, glyph => Assert.Equal(font.GetAdvanceWidth(glyph), widths[glyph]));
        Assert.Equal(text, PdfTextExtractor.Extract(saved.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Text);
    }

    /// <summary>
    ///     Proves that a tagged PDF/A-3a and PDF/UA document that shows Source Sans 3 passes both checkers with the
    ///     CID-keyed CFF subset embedded.
    /// </summary>
    [Fact]
    public void PdfKitCore_FontSubsetting_CffFont_PdfAndPdfUaCheckersPass()
    {
        // Arrange: a tagged one-page document with a title and a language
        var font = PdfEmbeddedFont.Load(FontFixtures.SourceSans3());
        using var built = PdfDocument.Create();
        var content = built.AddPage(PdfPageSize.A4).BeginContent();
        var element = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (content.Tag(element))
        {
            content.BeginText().SetFont(font, 12).MoveText(72, 700).ShowText("PDF/A text").EndText();
        }

        content.Finish();
        element.End();
        built.StructureBuilder.Language = "en-US";
        built.Info.Author = "Jane Doe";
        built.StructureBuilder.EnablePdfUa("CFF subset report");
        built.EnablePdfA(PdfAConformance.A3a);

        // Act: save and reopen
        using var document = PdfDocument.Open(built.ToArray());

        // Assert: the font is the CFF subset, and the checkers find nothing
        var (_, _, program) = ReadEmbeddedFont(document, 0, "FontFile3", "CIDFontType0C");
        Assert.True(CffTestReader.Parse(program).IsCidKeyed);
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Empty(PdfUaChecker.Check(document));
    }

    /// <summary>
    ///     Proves that text drawn with embedded fonts maps back to the text it was drawn from through the saved
    ///     ToUnicode maps, including characters beyond the Basic Multilingual Plane and glyph runs with a ligature and
    ///     a cluster of several characters and glyphs.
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

        // Arrange: a glyph run on a third page, with a second instance of the synthetic font (a font of its own in
        // the document, so its glyphs are not already mapped to the second page's text): "AV" as the Z glyph (a
        // ligature), "A" with a combining dieresis as two glyphs of one cluster, and the emoji
        const string Shaped = "AVA\u0308\U0001F600";
        var shapedFont = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var run = new PdfGlyphRun(
            [SyntheticFontBuilder.ZGlyph, SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.DieresisGlyph, SyntheticFontBuilder.SmileGlyph],
            Shaped,
            [0, 2, 2, 4],
            [550, 600, 0, 900],
            [default, default, new PdfGlyphOffset(-450, 80), default]);
        document.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(shapedFont, 12).MoveText(72, 700).ShowGlyphs(run).EndText().Finish();

        // Act: save, reopen, and decode each page's shown strings through its font's ToUnicode map
        using var saved = PdfDocument.Open(document.ToArray());
        var texts = Enumerable.Range(0, 3).Select(page => ExtractText(saved, page)).ToArray();

        // Assert: the text of each page comes back unchanged
        Assert.Equal([Latin, Emoji, Shaped], texts);
    }

    /// <summary>
    ///     Proves that a shaped glyph run of a real font (a ligature, a custom advance, and a raised combining mark)
    ///     is saved with its glyph IDs at their positions, the widths of the glyphs it shows, each cluster's text on
    ///     the first glyph of the cluster, and no text on the cluster's other glyph, so its text extracts exactly.
    /// </summary>
    [Fact]
    public void PdfKitCore_GlyphRuns_ShapedRun_PositionsAndClustersSaved()
    {
        // Arrange: "office Å" shaped with Open Sans: o, f (kerned by -30), the fi ligature, c, e, space, and A with a
        // combining ring above that advances 0, moved left by 20 and raised by 60
        var font = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        const string Text = "office A\u030A";
        char[] shapedCharacters = ['o', 'f', '\uFB01', 'c', 'e', ' ', 'A', '\u030A'];
        int[] glyphIds = [.. shapedCharacters.Select(character => GlyphId(font, character))];
        var advances = glyphIds.Select(font.GetAdvanceWidth).ToArray();
        advances[1] -= 30;
        var offsets = new PdfGlyphOffset[glyphIds.Length];
        offsets[7] = new PdfGlyphOffset(-20, 60);
        var run = new PdfGlyphRun(glyphIds, Text, [0, 1, 2, 4, 5, 6, 7, 7], advances, offsets);

        // Act: show the run at 12 points, then save and reopen
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(font, 12).MoveText(72, 700).ShowGlyphs(run).EndText().Finish();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the glyph IDs as two-byte codes, 30 units closer after f, the ring 20 units left at a rise of
        // 60 × 12 / 1000 points, the text position back at the end of the advances, and the rise back at 0; the ring
        // has no text of its own, so the run is a span whose replacement text is the run's text in UTF-16BE
        var content = Encoding.Latin1.GetString(saved.Pages[0].GetContentData());
        var actualText = "FEFF" + string.Concat(Text.Select(character => ((int)character).ToString("X4", CultureInfo.InvariantCulture)));
        var expected =
            $"/Span <</ActualText <{actualText}>>> BDC\n" +
            $"[{Codes(glyphIds[..2])} 30 {Codes(glyphIds[2..7])}] TJ\n0.72 Ts\n[20 {Codes(glyphIds[7..])} -20] TJ\n0 Ts\nEMC\n";
        Assert.Contains(expected, content, StringComparison.Ordinal);

        // Assert: the widths of the glyphs shown, and the ToUnicode map with each cluster's text once and no text for
        // the ring, the cluster's second glyph, so the run extracts exactly
        var type0 = saved.Resolve<PdfDictionary>(FontReference(saved, 0))!;
        var cidFont = saved.Resolve<PdfDictionary>(saved.Resolve<PdfArray>(type0["DescendantFonts"])![0])!;
        var widths = ReadWidths(saved, cidFont);
        Assert.All(glyphIds, glyph => Assert.Equal(font.GetAdvanceWidth(glyph), widths[glyph]));
        var map = ToUnicodeTestParser.Parse(saved.Resolve<PdfStream>(type0["ToUnicode"])!.GetDecodedData(saved));
        Assert.Equal("fi", map[glyphIds[2]]);
        Assert.Equal("A\u030A", map[glyphIds[6]]);
        Assert.Equal(string.Empty, map[glyphIds[7]]);
        Assert.Equal(Text, ExtractText(saved, 0));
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
            Assert.IsType<PdfException>(exception, exactMatch: false);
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
    /// <param name="subtype">The expected <c>/Subtype</c> of a <c>FontFile3</c> program.</param>
    /// <returns>The Type0 font, the CIDFont, and the font program.</returns>
    private static (PdfDictionary Type0, PdfDictionary CidFont, byte[] Program) ReadEmbeddedFont(
        PdfDocument document, int page, string fileKey, string? subtype = null)
    {
        var type0 = document.Resolve<PdfDictionary>(FontReference(document, page))!;
        var cidFont = document.Resolve<PdfDictionary>(document.Resolve<PdfArray>(type0["DescendantFonts"])![0])!;
        var descriptor = document.Resolve<PdfDictionary>(cidFont["FontDescriptor"])!;
        var file = document.Resolve<PdfStream>(descriptor[fileKey])!;
        if (subtype is not null)
        {
            Assert.Equal(new PdfName(subtype), file.Dictionary["Subtype"]);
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
    /// <remarks>
    ///     Every code shown must be listed in the map, as readers that find no entry extract an arbitrary character;
    ///     in a glyph run only the first glyph of each cluster carries the cluster's text, and the other glyphs are
    ///     listed with no text, so they add nothing.
    /// </remarks>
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
                var code = (codes[index] << 8) | codes[index + 1];
                Assert.True(map.TryGetValue(code, out var codeText), $"The ToUnicode map lacks the code {code}.");
                text.Append(codeText);
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Gets the glyph ID a font maps a character to, failing the test when the font lacks it.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="character">The character.</param>
    /// <returns>The glyph ID.</returns>
    private static int GlyphId(PdfEmbeddedFont font, char character)
    {
        Assert.True(font.TryGetGlyphId(character, out var glyphId), $"The font lacks U+{(int)character:X4}.");
        return glyphId;
    }

    /// <summary>
    ///     Formats glyph IDs as the literal string of two-byte codes the library writes, with its escapes.
    /// </summary>
    /// <param name="glyphIds">The glyph IDs.</param>
    /// <returns>The string, with its parentheses.</returns>
    private static string Codes(int[] glyphIds)
    {
        var text = new StringBuilder("(");
        foreach (var value in glyphIds.SelectMany(glyph => new[] { (byte)(glyph >> 8), (byte)glyph }))
        {
            text.Append(value switch
            {
                (byte)'(' => "\\(",
                (byte)')' => "\\)",
                (byte)'\\' => "\\\\",
                (byte)'\n' => "\\n",
                (byte)'\r' => "\\r",
                _ => ((char)value).ToString(),
            });
        }

        return text.Append(')').ToString();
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

    /// <summary>
    ///     Matches the subset name of Source Sans 3: six uppercase letters, a plus sign, and the PostScript name.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex("^[A-Z]{6}\\+SourceSans3-Regular$")]
    private static partial Regex TaggedSourceSans3();
}

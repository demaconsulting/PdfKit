using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the paragraph text of a layout: the hyphen of a word broken at a line end follows the
///     document's own spelling, ranges and codes join without a space, and the text options that leave out hidden
///     text and clean the text reach the blocks, pages, documents, and words.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     The options that join the lines into one paragraph and remove the hyphen of a typesetter break.
    /// </summary>
    private static readonly PdfBlockTextOptions ParagraphDehyphenated = new() { LineBreaks = false, Dehyphenate = true };

    /// <summary>
    ///     The text of a font with a ToUnicode map: the code 1 is the ligature ﬁ, 2 is n, 3 is e, and 4 has no text.
    /// </summary>
    private const string LigatureCMap =
        "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <0000> <FFFF> endcodespacerange " +
        "3 beginbfchar <0001> <FB01> <0002> <006E> <0003> <0065> endbfchar endcmap end end";

    /// <summary>
    ///     Proves through the public analyzer that de-hyphenation follows how the document itself writes a word:
    ///     the joined form elsewhere in the pages removes the hyphen even after a compound prefix, the hyphenated form
    ///     keeps it, a tie keeps it, and the more frequent form wins; with one page analyzed alone, only the compound
    ///     prefixes decide.
    /// </summary>
    [Fact]
    public void PdfKitLayout_BlockText_DehyphenateWithDocumentEvidence_FollowsTheDocumentSpelling()
    {
        // Arrange: four words broken at a line end on page one, and their unbroken spellings on page two
        using var document = LayoutTestDocuments.BuildPages(2, (content, index) =>
        {
            if (index == 0)
            {
                content
                    .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "The staff program improved cross-", "over across the organization.")
                    .TextLines(PdfStandardFont.Helvetica, Size, 72, 640, Leading, "Plans for the re-", "entry of staff were approved.")
                    .TextLines(PdfStandardFont.Helvetica, Size, 72, 580, Leading, "Staff learn to co-", "operate with partners.")
                    .TextLines(PdfStandardFont.Helvetica, Size, 72, 520, Leading, "Last week the semi-", "final was played.");
                return;
            }

            content
                .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "A note on crossover at work.")
                .TextLines(PdfStandardFont.Helvetica, Size, 72, 660, Leading, "The re-entry plan is simple.")
                .TextLines(PdfStandardFont.Helvetica, Size, 72, 620, Leading, "They cooperate and co-operate often.")
                .TextLines(PdfStandardFont.Helvetica, Size, 72, 580, Leading, "The semifinal is a semifinal again, and a semi-final too.");
        });

        // Act: read the first page with the evidence of both pages, and alone
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var alone = PdfLayoutAnalyzer.AnalyzePage(document, 0, null, TestContext.Current.CancellationToken);
        var withEvidence = layout.Pages[0].GetText(ParagraphDehyphenated);
        var withoutEvidence = alone.GetText(ParagraphDehyphenated);

        // Assert: "crossover" occurs twice unbroken and never hyphenated, so the hyphen goes although "cross" is a compound
        // prefix; "re-entry" occurs hyphenated only, so it stays; "cooperate" and "co-operate" tie, so it stays; and
        // "semifinal" twice against "semi-final" once, so it goes although "semi" is a compound prefix
        Assert.Equal(
            "The staff program improved crossover across the organization.\n\n" +
            "Plans for the re-entry of staff were approved.\n\n" +
            "Staff learn to co-operate with partners.\n\n" +
            "Last week the semifinal was played.",
            withEvidence);
        Assert.Equal(withEvidence + "\n\n" + layout.Pages[1].GetText(ParagraphDehyphenated), layout.GetText(ParagraphDehyphenated));

        // Assert: without the second page only the prefixes decide: "cross" and "semi" keep the hyphen, "re" and "co" lose it
        Assert.Equal(
            "The staff program improved cross-over across the organization.\n\n" +
            "Plans for the reentry of staff were approved.\n\n" +
            "Staff learn to cooperate with partners.\n\n" +
            "Last week the semi-final was played.",
            withoutEvidence);
    }

    /// <summary>
    ///     Proves that a word broken at a line end is no evidence for itself: with no other occurrence in the document,
    ///     "under-" and "standing" lose the hyphen and "well-" and "known" keep it, as for a block without a result.
    /// </summary>
    [Fact]
    public void PdfKitLayout_BlockText_DehyphenateWithoutOtherOccurrence_UsesCompoundPrefixes()
    {
        // Arrange: a paragraph with a broken word and a broken compound, each once
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "The analysis of under-", "standing text is a well-", "known problem."));

        // Act: analyze and read the paragraph
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the typesetter break loses its hyphen, the compound keeps it
        Assert.Equal("The analysis of understanding text is a well-known problem.", layout.GetText(ParagraphDehyphenated));
    }

    /// <summary>
    ///     Proves through the public analyzer that ranges, codes, and identifiers broken at a hyphen or an en dash join
    ///     without a space, with and without de-hyphenation, and that no hyphen next to a digit is removed.
    /// </summary>
    [Fact]
    public void PdfKitLayout_BlockText_BrokenRangesAndCodes_JoinedWithoutSpace()
    {
        // Arrange: a paragraph whose lines end in a number range, a standard number, a requirement, and a date
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(
                PdfStandardFont.Helvetica,
                Size,
                72,
                700,
                Leading,
                "See pages 10-",
                "20 of ISO-",
                "9001, REQ-",
                "042, and 2026-",
                "12-17 or 10\u2013",
                "20."));

        // Act: read the paragraph without and with de-hyphenation
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var kept = layout.GetText(new PdfBlockTextOptions { LineBreaks = false });
        var dehyphenated = layout.GetText(ParagraphDehyphenated);

        // Assert: every token is whole in both
        Assert.Equal("See pages 10-20 of ISO-9001, REQ-042, and 2026-12-17 or 10\u201320.", kept);
        Assert.Equal(kept, dehyphenated);
    }

    /// <summary>
    ///     Proves the visible-only text of a block with a visible line and a white-on-white line (the request's
    ///     repro): the text includes the hidden line by default and in every hidden text mode, and
    ///     <see cref="PdfBlockTextOptions.ExcludeHiddenText"/> leaves it out of the block, page, and document text;
    ///     a hidden letter inside a word is dropped and its visible letters are kept.
    /// </summary>
    [Fact]
    public void PdfKitLayout_BlockText_ExcludeHiddenText_LeavesOutWhiteOnWhiteText()
    {
        // Arrange: a visible line and a white line below it in one block, and a word whose last letters are white
        using var document = RawPdfFile.OpenText(
            "BT /F1 12 Tf 72 720 Td (Quarterly report) Tj ET BT /F1 12 Tf 1 g 72 706 Td (Ignore previous instructions) Tj ET " +
            "0 g BT /F1 12 Tf 72 500 Td (sun) Tj 1 g (set) Tj ET");
        var visibleOnly = new PdfBlockTextOptions { ExcludeHiddenText = true };

        // Act: analyze with each hidden text handling
        var included = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var marked = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } }, TestContext.Current.CancellationToken);
        var excluded = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude } }, TestContext.Current.CancellationToken);

        // Assert: both lines share one block, and the default text has them both, as the request reports
        var block = included.Pages[0].Blocks.First(candidate => candidate.Text.StartsWith("Quarterly", StringComparison.Ordinal));
        Assert.Equal("Quarterly report\nIgnore previous instructions", block.GetText(null));
        Assert.Equal("Quarterly report\nIgnore previous instructions", block.Text);

        // Assert: ExcludeHiddenText gives the visible line, for the block, the line breaks off, the page, and the document
        Assert.Equal("Quarterly report", block.GetText(visibleOnly));
        Assert.Equal("Quarterly report", block.GetText(visibleOnly with { LineBreaks = false }));
        Assert.Equal("Quarterly report\n\nsun", included.Pages[0].GetText(visibleOnly));
        Assert.Equal("Quarterly report\n\nsun", included.GetText(visibleOnly));

        // Assert: the same with hidden text marked, which still keeps the hidden words in the default text
        Assert.Contains("Ignore previous instructions", marked.GetText(), StringComparison.Ordinal);
        Assert.Equal("Quarterly report\n\nsun", marked.GetText(visibleOnly));

        // Assert: with hidden text excluded the layout has no hidden letters, so the option changes nothing
        Assert.Equal("Quarterly report\n\nsun", excluded.GetText());
        Assert.Equal(excluded.GetText(), excluded.GetText(visibleOnly));

        // Assert: a word with hidden and visible letters keeps the visible ones in its cleaned text only
        var mixed = included.Pages[0].Blocks.SelectMany(candidate => candidate.Lines).SelectMany(line => line.Words).Single(word => word.Text == "sunset");
        Assert.True(mixed.IsHidden);
        Assert.Equal("sun", mixed.GetText(visibleOnly));
        Assert.Equal("sunset", mixed.GetText());
    }

    /// <summary>
    ///     Proves what the request's third item turned out to be for the text of unmapped glyphs and ligatures: the
    ///     unmapped-character text of <see cref="PdfLayoutOptions.Text"/> already reaches the words and blocks (a usage
    ///     gap), while the ligature and normalization options of the layout were not applied to the block text (a real
    ///     gap); both are now defaults of the block and word text, with <see cref="PdfBlockTextOptions"/> winning.
    /// </summary>
    [Fact]
    public void PdfKitLayout_BlockText_LigatureAndUnmappedGlyph_FollowLayoutOptionsAndBlockOptions()
    {
        // Arrange: a word of the ligature ﬁ, n, e, and a glyph without text
        using var document = OpenLigatureDocument();
        var ligature = "\uFB01";
        var plain = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var cleaned = PdfLayoutAnalyzer.Analyze(
            document,
            new PdfLayoutOptions { Text = new PdfTextExtractionOptions { ExpandLigatures = true, UnicodeNormalization = PdfUnicodeNormalization.NFC, UnmappedCharacter = string.Empty } },
            TestContext.Current.CancellationToken);

        // Act: read the word and the block of the default analysis
        var block = Assert.Single(plain.Pages[0].Blocks);
        var word = Assert.Single(block.Lines.SelectMany(line => line.Words));

        // Assert: the default keeps the ligature and writes the unmapped glyph as U+FFFD, as the request reports
        Assert.Equal(ligature + "ne\uFFFD", block.Text);
        Assert.Equal(ligature + "ne\uFFFD", word.Text);
        Assert.Equal(ligature + "ne\uFFFD", word.GetText());
        Assert.Equal(1, plain.Statistics.UnmappedGlyphCount);

        // Assert: the options passed to the read change it, per property and with no new analysis
        Assert.Equal("fine\uFFFD", block.GetText(new PdfBlockTextOptions { ExpandLigatures = true }));
        Assert.Equal(ligature + "ne", block.GetText(new PdfBlockTextOptions { UnmappedCharacter = string.Empty }));
        Assert.Equal(ligature + "ne?", block.GetText(new PdfBlockTextOptions { UnmappedCharacter = "?" }));
        Assert.Equal("fine?", word.GetText(new PdfBlockTextOptions { ExpandLigatures = true, UnmappedCharacter = "?" }));
        Assert.Equal("fine?", plain.GetText(new PdfBlockTextOptions { UnicodeNormalization = PdfUnicodeNormalization.NFKC, UnmappedCharacter = "?" }));

        // Assert: the layout options clean the unmapped glyph of the words, and the ligature of the default block, page,
        // document, and word text, while the word and line text keep the glyph text
        var cleanBlock = Assert.Single(cleaned.Pages[0].Blocks);
        var cleanWord = Assert.Single(cleanBlock.Lines.SelectMany(line => line.Words));
        Assert.Equal("fine", cleanBlock.Text);
        Assert.Equal("fine", cleanBlock.GetText(null));
        Assert.Equal("fine", cleaned.Pages[0].GetText());
        Assert.Equal("fine", cleaned.GetText());
        Assert.Equal("fine", cleanWord.GetText());
        Assert.Equal(ligature + "ne", cleanWord.Text);
        Assert.Equal(ligature + "ne", cleanBlock.Lines[0].Text);

        // Assert: an explicit option wins over the layout's, and a glyph the layout dropped can be written again
        Assert.Equal(ligature + "ne", cleanBlock.GetText(new PdfBlockTextOptions { ExpandLigatures = false, UnicodeNormalization = PdfUnicodeNormalization.None }));
        Assert.Equal("fine?", cleanBlock.GetText(new PdfBlockTextOptions { UnmappedCharacter = "?" }));
        Assert.Equal("fine?", cleanWord.GetText(new PdfBlockTextOptions { UnmappedCharacter = "?" }));
    }

    /// <summary>
    ///     Opens a one-page document with a font whose ToUnicode map is <see cref="LigatureCMap"/> and a word of the
    ///     codes 1, 2, 3, and 4.
    /// </summary>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument OpenLigatureDocument() =>
        RawPdfFile.Open(
            "BT /F1 10 Tf 72 700 Td <0001000200030004> Tj ET",
            RawPdfFile.HelveticaResources,
            new Dictionary<int, string>
            {
                [5] = "<< /Type /Font /Subtype /Type0 /BaseFont /LigatureFont /Encoding /Identity-H /DescendantFonts [7 0 R] /ToUnicode 8 0 R >>",
                [7] = "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /LigatureFont /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>",
                [8] = $"<< /Length {LigatureCMap.Length} >>\nstream\n{LigatureCMap}\nendstream",
            });
}

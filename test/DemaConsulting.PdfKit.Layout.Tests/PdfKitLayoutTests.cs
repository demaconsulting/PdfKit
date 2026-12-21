using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the PdfKitLayout library: words, lines, blocks, columns, reading order, rotated text, headers
///     and footers, artifacts, completeness, limits, and determinism, through the public analyzer.
/// </summary>
/// <remarks>
///     <para>
///         Every test builds a synthetic PDF with the public PdfKitCore document, content, font, and image API, saves
///         it, opens the saved bytes, and analyzes it with <see cref="PdfLayoutAnalyzer"/>, so the whole pipeline runs
///         on letters and images from a real file. Nothing is mocked.
///     </para>
///     <para>
///         The tests are grouped by path: this file holds the geometry path for text, <c>PdfKitLayoutTests.Figures.cs</c>
///         the figures, and <c>PdfKitLayoutTests.Structure.cs</c> the tagged-structure path and its fallback.
///     </para>
/// </remarks>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     The font size of the body text of the test pages.
    /// </summary>
    private const double Size = 10.0;

    /// <summary>
    ///     The distance between baselines of the body text of the test pages.
    /// </summary>
    private const double Leading = 12.0;

    /// <summary>
    ///     Proves that the letters of a single-column page are grouped into words, lines, and paragraph blocks with
    ///     their text, bounds, and font.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_SingleColumnPage_WordsLinesAndBlocks()
    {
        // Arrange: two paragraphs of two lines each
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "The quick brown fox", "jumps over the dog")
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 660, Leading, "A second paragraph", "ends here"));

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: one geometric page with two blocks, their lines, words, bounds, and font
        var page = Assert.Single(layout.Pages);
        Assert.Equal((0, PdfLayoutSource.Geometry), (page.PageIndex, page.Source));
        Assert.Equal((612.0, 792.0), (page.DisplayWidth, page.DisplayHeight));
        Assert.Equal(["The quick brown fox\njumps over the dog", "A second paragraph\nends here"], page.Blocks.Select(block => block.Text));
        var first = page.Blocks[0];
        Assert.Equal(2, first.Lines.Count);
        Assert.Equal(["The", "quick", "brown", "fox"], first.Lines[0].Words.Select(word => word.Text));
        Assert.Equal(72.0, first.DisplayBounds.X, 0);
        Assert.InRange(first.DisplayBounds.Y, 792.0 - 700.0 - Size, 792.0 - 700.0);
        Assert.Equal(("Helvetica", 10.0), (first.Font.FontName, first.Font.FontSize));
        Assert.Equal(Leading, first.LineSpacing!.Value, 3);
        Assert.Equal(Size, page.BodyFontSize);
        Assert.Equal([0, 1], page.Items.Select(item => item.ReadingIndex));
        Assert.Equal("The quick brown fox\njumps over the dog\n\nA second paragraph\nends here", layout.GetText());
        Assert.False(layout.IsTruncated);
    }

    /// <summary>
    ///     Proves that words positioned with gaps instead of space letters are split at the gaps, while loosely
    ///     tracked letters stay in their words.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_KernedAndTrackedText_WordsSplitAtGaps()
    {
        // Arrange: a line of words positioned by TJ gaps with kerning inside words, and a loosely tracked line
        using var document = LayoutTestDocuments.Build(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, Size).MoveText(72, 700)
            .ShowText("Hel", 40, "lo", -300, "wor", -100, "ld", -300, "again")
            .EndText()
            .BeginText().SetFont(PdfStandardFont.Helvetica, Size).SetCharacterSpacing(2.5).MoveText(72, 640)
            .ShowText("spaced out letters")
            .EndText());

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: words split at the gaps only
        var words = page.Blocks.SelectMany(block => block.Lines).Select(line => line.Words.Select(word => word.Text).ToArray()).ToList();
        Assert.Contains(["Hello", "world", "again"], words);
        Assert.Contains(["spaced", "out", "letters"], words);
    }

    /// <summary>
    ///     Proves that text drawn with kerning keeps its words: kerning adds no gap that splits a word and no space.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_KerningShowText_WordsStayIntact()
    {
        // Arrange: a line drawn with Helvetica and Times kerning, whose pairs (AV, To, Wa, Ty) are tightened
        using var document = LayoutTestDocuments.Build(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, Size).MoveText(72, 700)
            .ShowText("AVATAR To Wave Typography", kerning: true)
            .EndText()
            .BeginText().SetFont(PdfStandardFont.TimesRoman, Size).MoveText(72, 680)
            .ShowText("AVATAR To Wave Typography", kerning: true)
            .EndText());

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: each line holds the four words, intact
        var words = page.Blocks.SelectMany(block => block.Lines).Select(line => line.Words.Select(word => word.Text).ToArray()).ToList();
        Assert.Equal(2, words.Count);
        Assert.All(words, line => Assert.Equal(["AVATAR", "To", "Wave", "Typography"], line));
    }

    /// <summary>
    ///     Proves that rotated text is grouped by its own direction and never mixed with upright text.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_RotatedText_GroupedPerDirection()
    {
        // Arrange: an upright paragraph and a label rotated a quarter turn counterclockwise, crossing its lines
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Upright text runs", "across the page")
            .BeginText().SetFont(PdfStandardFont.Helvetica, Size)
            .SetTextMatrix(new PdfMatrix(0, 1, -1, 0, 120, 600)).ShowText("Sideways label")
            .EndText());

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: one block per direction, each read in its writing direction
        Assert.Equal(2, page.Blocks.Count);
        var upright = Assert.Single(page.Blocks, block => Math.Abs(block.Rotation) < 1e-9);
        var rotated = Assert.Single(page.Blocks, block => Math.Abs(block.Rotation) >= 1e-9);
        Assert.Equal("Upright text runs\nacross the page", upright.Text);
        Assert.Equal("Sideways label", rotated.Text);
        Assert.Equal(270.0, rotated.Rotation, 3);
        Assert.All(rotated.Lines.SelectMany(line => line.Words), word => Assert.Equal(270.0, word.Rotation, 3));
    }

    /// <summary>
    ///     Proves that a footer marked as an artifact is kept out of the body and reported as a decoration.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_ArtifactFooter_ReportedAsDecoration()
    {
        // Arrange: a paragraph and a footer artifact
        using var document = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 468, Leading, LayoutTestDocuments.Filler(1, 40))
            .Artifact("Footer", footer => footer.TextLines(PdfStandardFont.Helvetica, 9, 72, 30, 11, "Company Confidential")));

        // Act: analyze the document, honoring artifacts and not
        var honored = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var ignored = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { HonorArtifacts = false }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: a footer decoration when honored, body text otherwise
        var decoration = Assert.Single(honored.Decorations);
        Assert.Equal((PdfLayoutDecorationKind.Footer, true, "Company Confidential"), (decoration.Kind, decoration.IsArtifact, decoration.Text));
        Assert.DoesNotContain(honored.Blocks, block => block.Text.Contains("Confidential", StringComparison.Ordinal));
        Assert.Empty(ignored.Decorations);
        Assert.Contains(ignored.Blocks, block => block.Text == "Company Confidential");
    }

    /// <summary>
    ///     Proves that every letter of a page lands in exactly one block, figure, or decoration on both paths.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_AnyPage_EveryLetterAccountedOnce()
    {
        // Arrange: a busy page (heading, columns, rotated text, letters at one point, an artifact) and a tagged page
        // whose structure misses one line
        using var busy = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.HelveticaBold, 18, 72, 740, 20, "A Busy Page")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, LayoutTestDocuments.Filler(2, 60))
            .Paragraph(PdfStandardFont.TimesRoman, Size, 320, 700, 220, Leading, LayoutTestDocuments.Filler(3, 60))
            .BeginText().SetFont(PdfStandardFont.Helvetica, 8).SetTextMatrix(new PdfMatrix(0, 1, -1, 0, 40, 300)).ShowText("Margin note").EndText()
            .BeginText().SetFont(PdfStandardFont.Helvetica, Size).MoveText(300, 200).ShowText("ooo").MoveText(0, 0).ShowText("ooo").EndText()
            .Artifact(null, artifact => artifact.TextLines(PdfStandardFont.Helvetica, 9, 300, 30, 11, "7")));
        using var tagged = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 468, Leading, LayoutTestDocuments.Filler(4, 200)))
                .Tagged("Figure", 1, content => content.TextLines(PdfStandardFont.Helvetica, 8, 72, 400, 10, "Axis label"))
                .TextLines(PdfStandardFont.Helvetica, Size, 72, 300, Leading, "Untagged line")
                .Finish();
            var root = structure.Element(null, "Document", pages[0]);
            structure.Mcid(structure.Element(root, "P"), 0);
            structure.Mcid(structure.Element(root, "Figure"), 1);
        });

        foreach (var document in new[] { busy, tagged })
        {
            // Act: analyze the page, and extract its letters directly
            var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
            var extracted = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;

            // Assert: the letters of the result are the extracted letters, each exactly once
            var found = page.Blocks.SelectMany(block => block.Letters)
                .Concat(page.Figures.SelectMany(figure => figure.Letters))
                .Concat(page.Decorations.SelectMany(decoration => decoration.Block.Letters))
                .ToList();
            Assert.Equal(extracted.Count, found.Count);
            Assert.Equal(extracted.Count, found.Distinct(ReferenceEqualityComparer.Instance).Count());
            Assert.Equal(Keys(extracted), Keys(found));
        }

        Assert.Equal(PdfLayoutSource.Structure, PdfLayoutAnalyzer.Analyze(tagged, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0].Source);
    }

    /// <summary>
    ///     Proves that hostile pages complete with bounded work and that the limits are reported.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_HostilePages_BoundedAndFlagged()
    {
        // Arrange: 3000 letters at one point, extreme sizes and coordinates, and a page of many small blocks
        using var piled = LayoutTestDocuments.Build(content =>
        {
            content.BeginText().SetFont(PdfStandardFont.Helvetica, Size).MoveText(300, 400);
            for (var index = 0; index < 3000; index++)
            {
                content.MoveText(0, 0).ShowText("x");
            }

            content.EndText()
                .BeginText().SetFont(PdfStandardFont.Helvetica, 0.01).MoveText(100, 100).ShowText("tiny text").EndText()
                .BeginText().SetFont(PdfStandardFont.Helvetica, 2000).MoveText(-5000, 5000).ShowText("huge").EndText()
                .BeginText().SetFont(PdfStandardFont.Helvetica, Size).MoveText(1e7, -1e7).ShowText("far away").EndText();
        });
        using var crowded = LayoutTestDocuments.Build(content =>
        {
            for (var row = 0; row < 12; row++)
            {
                for (var column = 0; column < 4; column++)
                {
                    content.TextLines(PdfStandardFont.Helvetica, Size, 72 + (column * 130.0), 740 - (row * 50.0), Leading, $"cell {row} {column}");
                }
            }
        });

        // Act: analyze the piled page with the defaults and with a low letter limit, and the crowded page with a low
        // item limit
        var piledPage = PdfLayoutAnalyzer.Analyze(piled, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var cut = PdfLayoutAnalyzer.Analyze(piled, new PdfLayoutOptions { MaxLettersPerPage = 100 }, TestContext.Current.CancellationToken);
        var crowdedPage = PdfLayoutAnalyzer.Analyze(crowded, new PdfLayoutOptions { ReadingOrder = new PdfReadingOrderOptions { MaxGraphItems = 10 } }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: everything completes, every letter is kept within the limits, and cut-short analysis is flagged
        Assert.Equal(PdfTextExtractor.Extract(piled.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters.Count, piledPage.Blocks.Sum(block => block.Letters.Count));
        Assert.False(piledPage.IsTruncated);
        Assert.True(cut.IsTruncated);
        Assert.True(cut.Pages[0].IsTruncated);
        Assert.Equal(100, cut.Pages[0].Blocks.Sum(block => block.Letters.Count));
        Assert.True(crowdedPage.IsReadingOrderApproximate);
        Assert.Equal(48, crowdedPage.Blocks.Count);
        Assert.Equal("cell 0 0", crowdedPage.Blocks[0].Text);
    }

    /// <summary>
    ///     Proves that a table grid completes and gives the same result every time.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_TableGrid_CompletesDeterministically()
    {
        // Arrange: a grid of 15 rows and 6 columns of short cells
        using var document = LayoutTestDocuments.Build(content =>
        {
            for (var row = 0; row < 15; row++)
            {
                for (var column = 0; column < 6; column++)
                {
                    content.TextLines(PdfStandardFont.Helvetica, 9, 72 + (column * 80.0), 720 - (row * 14.0), 11, $"r{row}c{column}");
                }
            }
        });

        // Act: analyze the document twice
        var first = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var second = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: every cell's text is found once, in the same order both times
        var words = first.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).Select(word => word.Text).ToList();
        Assert.Equal(90, words.Count);
        Assert.Equal(90, words.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(first.Blocks.Select(block => block.Text), second.Blocks.Select(block => block.Text));
    }

    /// <summary>
    ///     Proves that analyzing the same document twice gives identical results.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_Twice_IdenticalResults()
    {
        // Arrange: the same three-page document with columns, a figure, and running headers, opened twice
        static PdfDocument Open() => LayoutTestDocuments.BuildPages(3, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Running Header")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, LayoutTestDocuments.Filler(10 + index, 80))
            .Picture(320, 500, 200, 150)
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 480, 220, Leading, LayoutTestDocuments.Filler(20 + index, 40))
            .TextLines(PdfStandardFont.Helvetica, 9, 300, 30, 11, $"{index + 1}"));
        using var first = Open();
        using var second = Open();

        // Act: analyze both
        var one = Describe(PdfLayoutAnalyzer.Analyze(first, null, TestContext.Current.CancellationToken));
        var two = Describe(PdfLayoutAnalyzer.Analyze(second, null, TestContext.Current.CancellationToken));

        // Assert: identical descriptions
        Assert.Equal(one, two);
        Assert.Contains("Figure", one, StringComparison.Ordinal);
        Assert.Contains("PageNumber", one, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a heading and the paragraphs below it are separate blocks whose font statistics tell them apart.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_HeadingAndParagraphs_SeparateBlocksWithFontStatistics()
    {
        // Arrange: a bold 18-point heading over two 10-point paragraphs set close together
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.HelveticaBold, 18, 72, 720, 20, "Introduction")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, LayoutTestDocuments.Filler(30, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 640, 400, Leading, LayoutTestDocuments.Filler(31, 40)));

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: the heading first, with its size and weight, then the paragraphs
        Assert.Equal(3, page.Blocks.Count);
        var heading = page.Blocks[0];
        Assert.Equal("Introduction", heading.Text);
        Assert.Equal((18.0, true), (heading.Font.FontSize, heading.Font.IsBold));
        Assert.Null(heading.LineSpacing);
        Assert.All(page.Blocks.Skip(1), block => Assert.Equal((10.0, false), (block.Font.FontSize, block.Font.IsBold)));
        Assert.Equal(Leading, page.Blocks[1].LineSpacing!.Value, 3);
        Assert.Equal(Size, page.BodyFontSize);
    }

    /// <summary>
    ///     Proves that a two-column page is read column by column, with each block assigned to its column.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_TwoColumnPage_ReadsColumnByColumn()
    {
        // Arrange: two paragraphs in each of two columns
        using var document = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "LEFT1 " + LayoutTestDocuments.Filler(40, 50))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 580, 220, Leading, "LEFT2 " + LayoutTestDocuments.Filler(41, 50))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "RIGHT1 " + LayoutTestDocuments.Filler(42, 50))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 580, 220, Leading, "RIGHT2 " + LayoutTestDocuments.Filler(43, 50)));

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: two columns, read left column first
        Assert.Equal(2, page.Columns.Count);
        Assert.Equal(["LEFT1", "LEFT2", "RIGHT1", "RIGHT2"], Starts(page));
        Assert.Equal([0, 0, 1, 1], page.Blocks.Select(block => block.Column ?? -1));
        Assert.True(page.Columns[0].DisplayBounds.Right < page.Columns[1].DisplayBounds.X);
    }

    /// <summary>
    ///     Proves that a three-column page is read column by column.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_ThreeColumnPage_ReadsColumnByColumn()
    {
        // Arrange: one paragraph in each of three narrow columns, drawn right to left
        using var document = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 412, 700, 140, Leading, "THIRD " + LayoutTestDocuments.Filler(50, 50))
            .Paragraph(PdfStandardFont.Helvetica, Size, 242, 700, 140, Leading, "SECOND " + LayoutTestDocuments.Filler(51, 50))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 140, Leading, "FIRST " + LayoutTestDocuments.Filler(52, 50)));

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: three columns read left to right
        Assert.Equal(3, page.Columns.Count);
        Assert.Equal(["FIRST", "SECOND", "THIRD"], Starts(page));
        Assert.Equal([0, 1, 2], page.Blocks.Select(block => block.Column ?? -1));
    }

    /// <summary>
    ///     Proves that a title, a band of columns, a full-width paragraph, and a second band of columns are read band
    ///     by band.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_TitleColumnsAndFullWidthMiddle_ReadsBandsInOrder()
    {
        // Arrange: the title, the first band, the full-width middle, and the second band
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.HelveticaBold, 18, 72, 740, 20, "TITLE of the Article")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "A1 " + LayoutTestDocuments.Filler(60, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "B1 " + LayoutTestDocuments.Filler(61, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 580, 468, Leading, "MIDDLE " + LayoutTestDocuments.Filler(62, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 520, 220, Leading, "A2 " + LayoutTestDocuments.Filler(63, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 520, 220, Leading, "B2 " + LayoutTestDocuments.Filler(64, 40)));

        // Act: analyze the document
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: band by band, the full-width middle in no column
        Assert.Equal(["TITLE", "A1", "B1", "MIDDLE", "A2", "B2"], Starts(page));
        Assert.Null(page.Blocks[3].Column);
    }

    /// <summary>
    ///     Proves that the same layout drawn in different content orders is read in the same order.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_SameLayoutDifferentContentOrder_SameReadingOrder()
    {
        // Arrange: the same two-column page drawn in reading order and in reverse
        (double X, double Y, string Text)[] paragraphs =
        [
            (72, 720, "HEAD " + LayoutTestDocuments.Filler(70, 70)),
            (72, 580, "TAIL " + LayoutTestDocuments.Filler(71, 30)),
            (320, 720, "NEXT " + LayoutTestDocuments.Filler(72, 70)),
            (320, 580, "LAST " + LayoutTestDocuments.Filler(73, 30)),
        ];
        static PdfDocument Draw(IEnumerable<(double X, double Y, string Text)> order) => LayoutTestDocuments.Build(content =>
        {
            foreach (var (x, y, text) in order)
            {
                content.Paragraph(PdfStandardFont.Helvetica, Size, x, y, 220, Leading, text);
            }
        });
        using var forward = Draw(paragraphs);
        using var backward = Draw(paragraphs.AsEnumerable().Reverse());

        // Act: analyze both
        var first = PdfLayoutAnalyzer.Analyze(forward, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var second = PdfLayoutAnalyzer.Analyze(backward, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Assert: the same reading order, by geometry, while the content order differs
        Assert.Equal(["HEAD", "TAIL", "NEXT", "LAST"], Starts(first));
        Assert.Equal(Starts(first), Starts(second));
        Assert.Equal([0, 1, 2, 3], first.Blocks.Select(block => block.ContentIndex));
        Assert.Equal([3, 2, 1, 0], second.Blocks.Select(block => block.ContentIndex));
    }

    /// <summary>
    ///     Proves that block text is given with line breaks or joined into a paragraph, with hyphenated words joined
    ///     and, on request, de-hyphenated.
    /// </summary>
    [Fact]
    public void PdfKitLayout_BlockText_HyphenatedParagraph_JoinedAndDehyphenated()
    {
        // Arrange: a paragraph whose lines end in hyphens
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "The analysis of under-", "standing text is a well-", "Known problem."));

        // Act: analyze the document and join the block's lines three ways
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var block = Assert.Single(layout.Pages[0].Blocks);
        var lines = block.GetText(null);
        var joined = block.GetText(new PdfBlockTextOptions { LineBreaks = false });
        var dehyphenated = layout.GetText(new PdfBlockTextOptions { LineBreaks = false, Dehyphenate = true });

        // Assert: line breaks as drawn, hyphenated words joined, and the lowercase continuation de-hyphenated
        Assert.Equal("The analysis of under-\nstanding text is a well-\nKnown problem.", lines);
        Assert.Equal("The analysis of under-standing text is a well-Known problem.", joined);
        Assert.Equal("The analysis of understanding text is a well-Known problem.", dehyphenated);
    }

    /// <summary>
    ///     Proves that running headers alternating between odd and even pages, footers, and page numbers repeating
    ///     across pages are reported as decorations apart from the reading order.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_RepeatingHeadersFootersPageNumbers_ReportedAsDecorations()
    {
        // Arrange: four pages with a header alternating sides, a footer, a page number, and different body text
        using var document = LayoutTestDocuments.BuildPages(4, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, 9, index % 2 == 0 ? 72 : 400, 760, 11, index % 2 == 0 ? "Annual Report" : "Chapter One Results")
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 468, Leading, LayoutTestDocuments.Filler(80 + index, 120))
            .TextLines(PdfStandardFont.Helvetica, 8, 72, 30, 10, "Copyright Example Company")
            .TextLines(PdfStandardFont.Helvetica, 9, 500, 30, 11, $"Page {index + 1}"));

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: on every page a header, a footer, and a page number, none of them in the body
        Assert.All(layout.Pages, page =>
        {
            Assert.Equal(
                [PdfLayoutDecorationKind.Header, PdfLayoutDecorationKind.Footer, PdfLayoutDecorationKind.PageNumber],
                page.Decorations.Select(decoration => decoration.Kind).Order());
            Assert.All(page.Decorations, decoration => Assert.False(decoration.IsArtifact));
            Assert.Contains(page.Decorations, decoration => decoration.Text == $"Page {page.PageIndex + 1}");
            var body = Assert.Single(page.Blocks);
            Assert.DoesNotContain("Copyright", body.Text, StringComparison.Ordinal);
        });
    }

    /// <summary>
    ///     Proves that all pages are analyzed in page order, requested pages in the requested order, and one page on
    ///     its own.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_PageSelection_RequestedPagesInOrder()
    {
        // Arrange: three pages with distinct texts
        string[] texts = ["Opening words", "Middle matter", "Closing remarks"];
        using var document = LayoutTestDocuments.BuildPages(3, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, texts[index]));

        // Act: analyze all pages, pages 2 and 0, and page 1 alone
        var all = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var chosen = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [2, 0] }, TestContext.Current.CancellationToken);
        var single = PdfLayoutAnalyzer.AnalyzePage(document, 1, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the pages in the order asked for, each with its own text
        Assert.Equal([0, 1, 2], all.Pages.Select(page => page.PageIndex));
        Assert.Equal(texts, all.Pages.Select(page => page.GetText()));
        Assert.Equal([2, 0], chosen.Pages.Select(page => page.PageIndex));
        Assert.Equal([texts[2], texts[0]], chosen.Pages.Select(page => page.GetText()));
        Assert.Equal((1, texts[1]), (single.PageIndex, single.GetText()));
    }

    /// <summary>
    ///     Proves that the default options give a layout and that unusable option values and arguments are rejected
    ///     naming the option or argument.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_InvalidOptions_RejectedNamingTheOption()
    {
        // Arrange: a one-page document
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Some text"));

        // Act: analyze with the defaults and with unusable values
        var layout = PdfLayoutAnalyzer.Analyze(document, PdfLayoutOptions.Default, TestContext.Current.CancellationToken);
        var ratio = Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Words = new PdfWordOptions { WordGapRatio = -1 } }, TestContext.Current.CancellationToken));
        var limit = Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { MaxLettersPerPage = 0 }, TestContext.Current.CancellationToken));
        var page = Assert.Throws<ArgumentOutOfRangeException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = [5] }, TestContext.Current.CancellationToken));
        var missing = Assert.Throws<ArgumentNullException>(() => PdfLayoutAnalyzer.Analyze(null!, null, cancellationToken: TestContext.Current.CancellationToken));

        // Assert: a layout with the defaults, and each rejection names its option or argument
        Assert.Equal("Some text", layout.GetText());
        Assert.Equal(
            ["WordGapRatio", "MaxLettersPerPage", "PageIndexes", "document"],
            new[] { ratio.ParamName, limit.ParamName, page.ParamName, missing.ParamName });
    }

    /// <summary>
    ///     Returns the first word of each block of a page in reading order.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The first words.</returns>
    private static List<string> Starts(PdfLayoutPage page) =>
        [.. page.Blocks.Select(block => block.Lines[0].Words[0].Text)];

    /// <summary>
    ///     Returns the text and origin of letters as sortable keys, to compare sets of letters with repeats.
    /// </summary>
    /// <param name="letters">The letters.</param>
    /// <returns>The sorted keys.</returns>
    private static List<string> Keys(IEnumerable<PdfLetter> letters) =>
        [.. letters.Select(letter => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{letter.Text}@{letter.Origin.X:0.###},{letter.Origin.Y:0.###}")).Order(StringComparer.Ordinal)];

    /// <summary>
    ///     Describes the layout of a document in full, to compare two results.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>One line per page, item, and decoration.</returns>
    private static string Describe(PdfLayoutDocument layout) =>
        string.Join('\n', layout.Pages.SelectMany(page =>
            new[] { $"{page}" }
                .Concat(page.Items.Select(item => string.Create(
                    System.Globalization.CultureInfo.InvariantCulture,
                    $"{item.ReadingIndex} {item.ContentIndex} {item.Kind} {item.DisplayBounds.X:0.###} {item.DisplayBounds.Y:0.###} {(item as PdfLayoutBlock)?.Text}")))
                .Concat(page.Decorations.Select(decoration => $"{decoration.Kind} {decoration.Text}"))));
}

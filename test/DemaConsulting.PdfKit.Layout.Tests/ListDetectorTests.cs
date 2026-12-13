using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the list detection of the GeometricRegions unit: <see cref="ListDetector"/>, through the
///     analyzer, on pages whose lists are untagged lines that start with bullets or enumerators.
/// </summary>
/// <remarks>
///     The pages are synthetic documents built with the PdfKitCore content builder. A list item is drawn as its label
///     and first line in one text run at the left margin (72 points) and its continuation lines at the hanging indent,
///     the width of the label and a space; the lines are 12 points apart.
/// </remarks>
public class ListDetectorTests
{
    /// <summary>
    ///     The font of the test lists.
    /// </summary>
    private static readonly PdfFont Font = PdfStandardFont.Helvetica;

    /// <summary>
    ///     Proves that numbered items with wrapped lines at the hanging indent are one list with a label block and a body
    ///     block per item, the numbering, a confidence below 1, and items that are consecutive in reading order.
    /// </summary>
    [Fact]
    public void ListDetector_Detect_NumberedItemsWithHangingIndent_List()
    {
        // Act: a paragraph, a list of three numbered items (the second wraps), and a paragraph
        var page = RegionTestPages.Analyze(content =>
        {
            content.TextLines(Font, RegionTestPages.Size, 72, 740, 12, "The steps are:");
            var y = 700.0;
            y = Item(content, 72, y, "1.", "Open the file", []);
            y = Item(content, 72, y, "2.", "Check the header and the footer", ["of every page in turn"]);
            _ = Item(content, 72, y, "3.", "Save the result", []);
            content.TextLines(Font, RegionTestPages.Size, 72, 600, 12, "Then continue with the next section.");
        });

        // Assert: one list of three items
        var list = Assert.IsType<PdfLayoutList>(Assert.Single(page.Regions));
        Assert.Equal(PdfLayoutRegionSource.Geometric, list.Source);
        Assert.InRange(list.Confidence, 0.5, ListDetector.MaxConfidence);
        Assert.Equal(("Decimal", 3, 3), (list.ListNumbering.Value, list.ItemCount, list.ListItems.Count));
        Assert.Equal(["1.", "2.", "3."], list.ListItems.Select(item => item.LabelText));
        Assert.Equal(["Open the file", "Check the header and the footer\nof every page in turn", "Save the result"], list.ListItems.Select(item => item.BodyText));
        Assert.Equal([0, 1, 2], list.ListItems.Select(item => item.Index));
        Assert.All(list.ListItems, item => Assert.Null(item.StructureElement));
        Assert.Equal("1. Open the file", list.ListItems[0].ToString());

        // Assert: the paragraphs stay ordinary blocks, and the label and body blocks of the items are consecutive
        Assert.Equal(8, page.Items.Count);
        Assert.Equal(Enumerable.Range(1, 6), list.ContentItems.Select(item => item.ReadingIndex));
        Assert.Equal("The steps are:", page.Blocks[0].Text);
        Assert.Equal("Then continue with the next section.", page.Blocks[^1].Text);
        Assert.Null(page.GetRegionOf(page.Blocks[0]));
        Assert.Equal(["1.", "Open the file"], page.Blocks.Skip(1).Take(2).Select(block => block.Text));
    }

    /// <summary>
    ///     Proves that lines that start with a day and a month name (dates) are not a list, while the same numbers before
    ///     other words are.
    /// </summary>
    [Fact]
    public void ListDetector_Detect_DateLines_NoList()
    {
        // Act: three lines of dates, and three numbered items that count up from 12
        var dates = RegionTestPages.Analyze(content => content.TextLines(Font, RegionTestPages.Size, 72, 700, 12, "12. March was sunny", "13. April was rainy", "14. May was windy"));
        var items = RegionTestPages.Analyze(content => content.TextLines(Font, RegionTestPages.Size, 72, 700, 12, "12. Open the file", "13. Check the header", "14. Save the result"));

        // Assert: the dates are ordinary lines; the items are a list
        Assert.Empty(dates.Regions);
        Assert.Equal(3, Assert.IsType<PdfLayoutList>(Assert.Single(items.Regions)).ItemCount);
    }

    /// <summary>
    ///     Proves that bullets are lists, whether the bullet and its text are one run or set apart, and that the
    ///     numbering names the bullet.
    /// </summary>
    /// <param name="bullet">The bullet glyph.</param>
    /// <param name="numbering">The expected numbering.</param>
    /// <param name="isApart">Whether the bullet is set apart from its text by a wide gap (a tab).</param>
    [Theory]
    [InlineData("\u2022", "Disc", false)]
    [InlineData("\u2022", "Disc", true)]
    [InlineData("\u2013", "Unordered", false)]
    public void ListDetector_Detect_Bullets_ListWithBulletNumbering(string bullet, string numbering, bool isApart)
    {
        // Act: three bulleted lines
        var page = RegionTestPages.Analyze(content =>
        {
            string[] texts = ["First point", "Second point", "Third point"];
            for (var index = 0; index < texts.Length; index++)
            {
                var y = 700.0 - (index * 12.0);
                if (isApart)
                {
                    content.TextLines(Font, RegionTestPages.Size, 72, y, 12, bullet).TextLines(Font, RegionTestPages.Size, 100, y, 12, texts[index]);
                }
                else
                {
                    content.TextLines(Font, RegionTestPages.Size, 72, y, 12, bullet + " " + texts[index]);
                }
            }
        });

        // Assert: one list of three items whose labels are the bullet
        var list = Assert.IsType<PdfLayoutList>(Assert.Single(page.Regions));
        Assert.Equal(numbering, list.ListNumbering.Value);
        Assert.Equal([bullet, bullet, bullet], list.ListItems.Select(item => item.LabelText));
        Assert.Equal(["First point", "Second point", "Third point"], list.ListItems.Select(item => item.BodyText));
        Assert.Equal(6, page.Items.Count);
    }

    /// <summary>
    ///     Proves that lettered and roman items are lists with the numbering read from the labels, including a list
    ///     whose first labels read as letters and numerals alike.
    /// </summary>
    /// <param name="first">The first label.</param>
    /// <param name="second">The second label.</param>
    /// <param name="third">The third label.</param>
    /// <param name="numbering">The expected numbering.</param>
    [Theory]
    [InlineData("a)", "b)", "c)", "LowerAlpha")]
    [InlineData("(A)", "(B)", "(C)", "UpperAlpha")]
    [InlineData("i.", "ii.", "iii.", "LowerRoman")]
    [InlineData("I.", "II.", "III.", "UpperRoman")]
    public void ListDetector_Detect_LettersAndNumerals_ListWithNumbering(string first, string second, string third, string numbering)
    {
        // Act
        var page = RegionTestPages.Analyze(content =>
        {
            var y = Item(content, 72, 700, first, "One", []);
            y = Item(content, 72, y, second, "Two", []);
            _ = Item(content, 72, y, third, "Three", []);
        });

        // Assert
        var list = Assert.IsType<PdfLayoutList>(Assert.Single(page.Regions));
        Assert.Equal(numbering, list.ListNumbering.Value);
        Assert.Equal([first, second, third], list.ListItems.Select(item => item.LabelText));
    }

    /// <summary>
    ///     Proves that a marker that also begins sentences (a hyphen) needs one more item than the minimum.
    /// </summary>
    [Fact]
    public void ListDetector_Detect_HyphenMarkers_NeedThreeItems()
    {
        // Act: two hyphen lines, and three
        var two = RegionTestPages.Analyze(content => content.TextLines(Font, RegionTestPages.Size, 72, 700, 12, "- First point", "- Second point"));
        var three = RegionTestPages.Analyze(content => content.TextLines(Font, RegionTestPages.Size, 72, 700, 12, "- First point", "- Second point", "- Third point"));

        // Assert: only three make a list
        Assert.Empty(two.Regions);
        var list = Assert.IsType<PdfLayoutList>(Assert.Single(three.Regions));
        Assert.Equal(("Unordered", 3), (list.ListNumbering.Value, list.ItemCount));
    }

    /// <summary>
    ///     Proves that a single labeled line, numbered headings with paragraphs between them, and labels with no text are
    ///     not lists.
    /// </summary>
    [Fact]
    public void ListDetector_Detect_SingleItemAndHeadings_NoList()
    {
        // Act: one bullet, two numbered headings each followed by a paragraph, and a lone number
        var page = RegionTestPages.Analyze(content =>
        {
            content.TextLines(Font, RegionTestPages.Size, 72, 740, 12, "\u2022 Only one point here");
            content.TextLines(PdfStandardFont.HelveticaBold, 12, 72, 700, 12, "1. Introduction");
            content.Paragraph(Font, RegionTestPages.Size, 72, 680, 400, 12, LayoutTestDocuments.Filler(1, 30));
            content.TextLines(PdfStandardFont.HelveticaBold, 12, 72, 600, 12, "2. Methods");
            content.Paragraph(Font, RegionTestPages.Size, 72, 580, 400, 12, LayoutTestDocuments.Filler(2, 30));
            content.TextLines(Font, RegionTestPages.Size, 72, 500, 12, "3.");
        });

        // Assert: no region
        Assert.Empty(page.Regions);
    }

    /// <summary>
    ///     Proves that a sub-list at a deeper indent ends the list and is a list of its own, and the items after it
    ///     start another list.
    /// </summary>
    [Fact]
    public void ListDetector_Detect_NestedIndent_SeparateLists()
    {
        // Act: two bullets, two deeper bullets, and two bullets again
        var page = RegionTestPages.Analyze(content =>
        {
            var y = Item(content, 72, 700, "\u2022", "Alpha", []);
            y = Item(content, 72, y, "\u2022", "Beta", []);
            y = Item(content, 100, y, "\u2022", "Beta one", []);
            y = Item(content, 100, y, "\u2022", "Beta two", []);
            y = Item(content, 72, y, "\u2022", "Gamma", []);
            _ = Item(content, 72, y, "\u2022", "Delta", []);
        });

        // Assert: three lists of two items; the reading order, not the detection, decides that the indented list is read
        // after the lists at the margin (it does the same for the blocks without region detection)
        Assert.Equal(3, page.Regions.Count);
        Assert.Equal([2, 2, 2], page.Regions.Select(region => Assert.IsType<PdfLayoutList>(region).ItemCount));
        Assert.Equal(["Alpha", "Beta one", "Gamma"], page.Regions.Select(region => Assert.IsType<PdfLayoutList>(region).ListItems[0].BodyText).Order());
    }

    /// <summary>
    ///     Proves that items far apart, and a continuation line that is not at the hanging indent, end the list.
    /// </summary>
    [Fact]
    public void ListDetector_Detect_FarApartOrMisalignedContinuation_EndsList()
    {
        // Act: two items with a wrapped line at the margin (not at the indent), and then a pair of items 60 points apart
        var page = RegionTestPages.Analyze(content =>
        {
            content.TextLines(Font, RegionTestPages.Size, 72, 700, 12, "1. First item text");
            content.TextLines(Font, RegionTestPages.Size, 72, 688, 12, "wrapped to the margin");
            content.TextLines(Font, RegionTestPages.Size, 72, 676, 12, "2. Second item text");
            content.TextLines(Font, RegionTestPages.Size, 72, 500, 12, "1. Far item");
            content.TextLines(Font, RegionTestPages.Size, 72, 440, 12, "2. Farther item");
        });

        // Assert: nothing is a list
        Assert.Empty(page.Regions);
    }

    /// <summary>
    ///     Proves that the detection can be switched off.
    /// </summary>
    [Fact]
    public void ListDetector_Detect_Disabled_NoList()
    {
        // Act
        var options = new PdfLayoutOptions
        {
            RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric,
            GeometricRegions = new PdfGeometricRegionOptions { DetectLists = false },
        };
        var page = RegionTestPages.Analyze(content => content.TextLines(Font, RegionTestPages.Size, 72, 700, 12, "\u2022 One", "\u2022 Two", "\u2022 Three"), options);

        // Assert
        Assert.Empty(page.Regions);
    }

    /// <summary>
    ///     Draws one list item and returns the baseline for the next.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="x">The left edge of the label.</param>
    /// <param name="y">The baseline of the first line.</param>
    /// <param name="label">The label.</param>
    /// <param name="first">The text after the label on the first line.</param>
    /// <param name="continuation">The continuation lines, set at the hanging indent.</param>
    /// <returns>The baseline of the line after the item.</returns>
    private static double Item(PdfContentBuilder content, double x, double y, string label, string first, string[] continuation)
    {
        content.TextLines(Font, RegionTestPages.Size, x, y, 12, label + " " + first);
        var indent = x + Font.MeasureWidth(label + " ", RegionTestPages.Size);
        for (var index = 0; index < continuation.Length; index++)
        {
            y -= 12;
            content.TextLines(Font, RegionTestPages.Size, indent, y, 12, continuation[index]);
        }

        return y - 12;
    }
}

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of geometric region detection: the thresholds that decide which ruling lines, whitespace columns,
///     and labeled lines become tables and lists on an untagged page (see
///     <see cref="PdfLayoutOptions.RegionDetection"/>).
/// </summary>
/// <remarks>
///     <para>
///         Distances are ratios of the page's body font size (the font size most letters of the page have), so the
///         same values work at any scale. The defaults are conservative: a missed table or list costs the reader
///         nothing the plain blocks did not already cost, while a body paragraph taken for a table does. The results
///         are heuristic; every region reports a confidence.
///     </para>
///     <para>
///         <b>Ruled tables.</b> Horizontal and vertical ruling lines (stroked lines and rectangle borders, and filled
///         rectangles no thicker than <see cref="MaxRulingThicknessRatio"/>) that cross each other form a grid; a
///         grid of at least <see cref="MinRuledRows"/> rows and <see cref="MinRuledColumns"/> columns in which at
///         least <see cref="MinRuledFraction"/> of the cell edges are drawn, with text in at least two cells, is a
///         table. <b>Whitespace tables.</b> At least <see cref="WhitespaceMinRows"/> consecutive rows of short texts
///         that share at least <see cref="WhitespaceMinColumns"/> - 1 vertical whitespace channels, with each column
///         aligned left, right, or centered for at least <see cref="MinAlignedFraction"/> of its cells, is a table.
///         <b>Lists.</b> At least <see cref="MinListItems"/> lines that start with a bullet or an enumerator at one
///         left edge, with continuation lines at the hanging indent, are a list.
///     </para>
///     <para>
///         <b>What a list must look like.</b> Each condition is checked, and a list that fails any of them is not
///         reported (the lines stay plain blocks):
///     </para>
///     <list type="bullet">
///         <item>
///             <description>
///                 <b>Label.</b> An item's first word is a label of its own, set apart from the text by a space (or a
///                 tab, or a line break): <c>1. Open</c> is a label and a text, but <c>1.Open</c> or <c>•Open</c> is one
///                 word and no label. A label is one bullet glyph (<c>•</c>, <c>◦</c>, <c>▪</c>, <c>■</c>, <c>●</c>,
///                 <c>○</c>, a private use glyph and others) or an enumerator: one to three digits, one letter, or a
///                 roman numeral, with a trailing <c>.</c> or <c>)</c> (<c>1.</c>, <c>2)</c>, <c>(a)</c>, <c>iv.</c>). A
///                 hyphen, dash, or asterisk also begins ordinary sentences, so such a list needs one more item. A
///                 multi-level number (<c>1.2</c>), a number before a month name (<c>12. March</c>), and a label with no
///                 text are not labels.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>One kind of label.</b> All bullets, all numbers, or letters of one case. A list that starts with
///                 <c>•</c> and goes on with <c>2.</c> and <c>3.</c> is not one list: the bullet is a list of one item
///                 and the numbers a separate list. The numbers need not count up (that only raises the confidence).
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Alignment.</b> The left edges of the labels differ by at most
///                 <see cref="AlignmentToleranceRatio"/> times the font size (a label at another indent starts a list of
///                 its own, so nested lists are separate regions), and a continuation line starts at the left edge of
///                 the item's text (the hanging indent) within the same tolerance.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Spacing.</b> The baseline of an item is at most <see cref="MaxListItemSpacingRatio"/> (default
///                 3.0) times the font size below the line before, and a continuation line at most
///                 <see cref="MaxListLineSpacingRatio"/> (default 2.0) times: with 12 point text, items up to 36 points
///                 apart and lines up to 24 points apart. Items spread further apart (40 points for 11 point text, for
///                 instance) read as separate paragraphs, not as a list.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Count and context.</b> At least <see cref="MinListItems"/> items; the page is laid out by
///                 geometry and <see cref="PdfLayoutOptions.RegionDetection"/> asks for geometric regions (a tagged
///                 page is never re-analyzed by geometry); <see cref="DetectLists"/> is true; and no table took the
///                 lines.
///             </description>
///         </item>
///     </list>
///     <para>
///         <b>Confidence.</b> A list's <see cref="PdfLayoutRegion.Confidence"/> is 0.5, plus 0.2 for regular labels (one
///         bullet glyph, or numbers counting up by one from the first), plus 0.15 when the texts start at one indent,
///         plus 0.1 for three or more items, minus 0.1 for a hyphen, dash, or asterisk, and at most 0.9. A regular list
///         of three or more items is 0.9; a list near 0.5 to 0.65 has irregular labels or ragged indents, so check it
///         before trusting it. A confidence is a measure of the fit of the shape, not a probability.
///     </para>
///     <para>
///         <b>When <see cref="PdfLayoutPage.Regions"/> of an untagged page has no list:</b> check, in this order, that
///         <see cref="PdfLayoutOptions.RegionDetection"/> is <see cref="PdfLayoutRegionDetection.TaggedThenGeometric"/>
///         or <see cref="PdfLayoutRegionDetection.Geometric"/>; that <see cref="PdfLayoutPage.Source"/> is
///         <see cref="PdfLayoutSource.Geometry"/>; that the lines are separate words as above (read the words of
///         <see cref="PdfLayoutPage.Blocks"/>); that all the labels are of one kind; that the baselines are at most
///         <see cref="MaxListItemSpacingRatio"/> times the font size apart, which a page with a large leading between
///         items needs a larger value for; and that there are at least <see cref="MinListItems"/> items.
///     </para>
///     <para>
///         An immutable record; use a <c>with</c> expression to change a value. Values are checked when the options
///         are used: ratios must be finite and greater than 0 (fractions at most 1), counts at least their documented
///         minimum. Safe to share between threads.
///     </para>
/// </remarks>
/// <example>
///     Draw a numbered list as three lines of text and detect it by geometry; the same text spread further apart is not
///     a list until the spacing threshold is raised:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Layout;
///
///     string[] steps = ["Open the file", "Read the pages", "Close the file"];
///
///     PdfDocument Draw(double spacing)
///     {
///         var document = PdfDocument.Create();
///         var content = document.AddPage(PdfPageSize.Letter).BeginContent();
///         for (var i = 0; i &lt; steps.Length; i++)
///         {
///             // The label and the text are separate words of one line, the labels share one left edge (72)
///             content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700 - (i * spacing)).ShowText($"{i + 1}. {steps[i]}").EndText();
///         }
///
///         content.Finish();
///         return document;
///     }
///
///     var options = new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric };
///
///     // 18 points between lines of 12 point text is 1.5 times the font size: within the 3 times an item may be below the one before
///     using var tight = Draw(18);
///     var page = PdfLayoutAnalyzer.AnalyzePage(tight, 0, options);
///     foreach (var list in page.Regions.OfType&lt;PdfLayoutList&gt;())
///     {
///         Console.WriteLine($"list ({list.ListNumbering}, confidence {list.Confidence:0.00}, {list.Source})");
///         foreach (var item in list.ListItems)
///         {
///             Console.WriteLine($"  {item.LabelText} {item.BodyText}");
///         }
///     }
///
///     // 40 points is 3.3 times the font size: the lines are separate paragraphs, so there is no region, until the limit is raised
///     using var spread = Draw(40);
///     Console.WriteLine($"spread: {PdfLayoutAnalyzer.AnalyzePage(spread, 0, options).Regions.Count} regions");
///     var loose = options with { GeometricRegions = PdfGeometricRegionOptions.Default with { MaxListItemSpacingRatio = 4.0 } };
///     Console.WriteLine($"spread, ratio 4: {PdfLayoutAnalyzer.AnalyzePage(spread, 0, loose).Regions.Count} regions");
///
///     // Prints:
///     //   list (/Decimal, confidence 0.90, Geometry)
///     //     1. Open the file
///     //     2. Read the pages
///     //     3. Close the file
///     //   spread: 0 regions
///     //   spread, ratio 4: 1 regions
///     </code>
/// </example>
public sealed record PdfGeometricRegionOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfGeometricRegionOptions Default { get; } = new();

    /// <summary>
    ///     Gets a value indicating whether tables are detected from ruling lines. Default true.
    /// </summary>
    public bool DetectRuledTables { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether tables are detected from aligned whitespace columns, on the text that no
    ///     ruled table took. Default true.
    /// </summary>
    public bool DetectWhitespaceTables { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether bullet and numbered lists are detected, on the text that no table took.
    ///     Default true.
    /// </summary>
    public bool DetectLists { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether a geometric table at the end of a page is joined with a geometric table of
    ///     the same column structure at the start of the next analyzed page, so that both parts report the same
    ///     <see cref="PdfLayoutRegion.StructurePath"/>, page range, and row numbering. Default true; it applies only
    ///     when the pages are analyzed together (<see cref="PdfLayoutAnalyzer.Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/>).
    /// </summary>
    public bool JoinTablesAcrossPages { get; init; } = true;

    /// <summary>
    ///     Gets the tolerance that snaps ruling lines together (coordinates and end points that differ by less are
    ///     one), as a ratio of the body font size. Default 0.2.
    /// </summary>
    public double RulingToleranceRatio { get; init; } = 0.2;

    /// <summary>
    ///     Gets the largest thickness of a filled rectangle that is taken for a ruling line, as a ratio of the body
    ///     font size; a stroked line of any width is a ruling. Default 0.3.
    /// </summary>
    public double MaxRulingThicknessRatio { get; init; } = 0.3;

    /// <summary>
    ///     Gets the smallest length of a ruling line, as a ratio of the body font size; shorter strokes (ticks,
    ///     underline fragments) are ignored. Default 1.0.
    /// </summary>
    public double MinRulingLengthRatio { get; init; } = 1.0;

    /// <summary>
    ///     Gets the largest number of ruling candidates read from one page; the page is flagged as having its ruled
    ///     tables truncated when it has more. Default 5 000; must be at least 1.
    /// </summary>
    public int MaxRulings { get; init; } = 5_000;

    /// <summary>
    ///     Gets the largest number of grid cells of one ruled table; a larger grid is skipped. Default 20 000; must be
    ///     at least 1.
    /// </summary>
    public int MaxGridCells { get; init; } = 20_000;

    /// <summary>
    ///     Gets the fewest rows a ruled table has. Default 2; must be at least 1.
    /// </summary>
    public int MinRuledRows { get; init; } = 2;

    /// <summary>
    ///     Gets the fewest columns a ruled table has. Default 2; must be at least 1.
    /// </summary>
    public int MinRuledColumns { get; init; } = 2;

    /// <summary>
    ///     Gets the smallest part of the edges between the cells of a ruled grid that must be drawn. Default 0.5; must
    ///     be in (0, 1].
    /// </summary>
    public double MinRuledFraction { get; init; } = 0.5;

    /// <summary>
    ///     Gets the fewest rows a whitespace table has. Default 3; must be at least 2.
    /// </summary>
    public int WhitespaceMinRows { get; init; } = 3;

    /// <summary>
    ///     Gets the fewest columns a whitespace table has (the columns are separated by at least this number minus one
    ///     whitespace channels). Default 3; must be at least 2.
    /// </summary>
    public int WhitespaceMinColumns { get; init; } = 3;

    /// <summary>
    ///     Gets the most words a cell of a whitespace table may have; a row with a longer cell is body text and ends
    ///     the table. Default 6; must be at least 1.
    /// </summary>
    public int MaxCellWords { get; init; } = 6;

    /// <summary>
    ///     Gets the largest mean number of words per cell of a whitespace table, which keeps multi-column body text
    ///     and justified paragraphs out. Default 3.0; must be finite and at least 1.
    /// </summary>
    public double MaxMeanCellWords { get; init; } = 3.0;

    /// <summary>
    ///     Gets the largest distance between the baselines of consecutive rows of a whitespace table, as a ratio of the
    ///     body font size. Default 2.5.
    /// </summary>
    public double MaxRowSpacingRatio { get; init; } = 2.5;

    /// <summary>
    ///     Gets the largest ratio of a row spacing to the median row spacing of a whitespace table; a larger gap ends
    ///     the table (the rows of a table are evenly spaced). Default 1.75; must be at least 1.
    /// </summary>
    public double MaxRowSpacingVariation { get; init; } = 1.75;

    /// <summary>
    ///     Gets the largest difference between the edges (left, right, or center) of the texts of a column or the left
    ///     edges of the labels of a list, as a ratio of the body font size. Default 0.5.
    /// </summary>
    public double AlignmentToleranceRatio { get; init; } = 0.5;

    /// <summary>
    ///     Gets the smallest part of the cells of a whitespace table column that must share one alignment. Default
    ///     0.75; must be in (0, 1].
    /// </summary>
    public double MinAlignedFraction { get; init; } = 0.75;

    /// <summary>
    ///     Gets the fewest items a list has. A list marked only by a hyphen, a dash, or an asterisk needs one more.
    ///     Default 2; must be at least 2.
    /// </summary>
    public int MinListItems { get; init; } = 2;

    /// <summary>
    ///     Gets the largest distance between the baselines of consecutive lines of one list item, as a ratio of the body
    ///     font size. Default 2.0.
    /// </summary>
    public double MaxListLineSpacingRatio { get; init; } = 2.0;

    /// <summary>
    ///     Gets the largest distance between the baselines of the last line of an item and the first line of the next
    ///     item, as a ratio of the body font size. Default 3.0.
    /// </summary>
    public double MaxListItemSpacingRatio { get; init; } = 3.0;

    /// <summary>
    ///     Checks that every value is usable.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is out of its documented range.</exception>
    internal void Validate()
    {
        LayoutGeometry.RequirePositive(RulingToleranceRatio, nameof(RulingToleranceRatio));
        LayoutGeometry.RequirePositive(MaxRulingThicknessRatio, nameof(MaxRulingThicknessRatio));
        LayoutGeometry.RequirePositive(MinRulingLengthRatio, nameof(MinRulingLengthRatio));
        LayoutGeometry.RequirePositive(MaxRowSpacingRatio, nameof(MaxRowSpacingRatio));
        LayoutGeometry.RequirePositive(AlignmentToleranceRatio, nameof(AlignmentToleranceRatio));
        LayoutGeometry.RequirePositive(MaxListLineSpacingRatio, nameof(MaxListLineSpacingRatio));
        LayoutGeometry.RequirePositive(MaxListItemSpacingRatio, nameof(MaxListItemSpacingRatio));
        RequireFraction(MinRuledFraction, nameof(MinRuledFraction));
        RequireFraction(MinAlignedFraction, nameof(MinAlignedFraction));
        LayoutGeometry.RequireOption(MaxRulings >= 1, MaxRulings, nameof(MaxRulings), "The ruling limit must be at least 1.");
        LayoutGeometry.RequireOption(MaxGridCells >= 1, MaxGridCells, nameof(MaxGridCells), "The grid cell limit must be at least 1.");
        LayoutGeometry.RequireOption(MinRuledRows >= 1, MinRuledRows, nameof(MinRuledRows), "A ruled table has at least 1 row.");
        LayoutGeometry.RequireOption(MinRuledColumns >= 1, MinRuledColumns, nameof(MinRuledColumns), "A ruled table has at least 1 column.");
        LayoutGeometry.RequireOption(WhitespaceMinRows >= 2, WhitespaceMinRows, nameof(WhitespaceMinRows), "A whitespace table has at least 2 rows.");
        LayoutGeometry.RequireOption(WhitespaceMinColumns >= 2, WhitespaceMinColumns, nameof(WhitespaceMinColumns), "A whitespace table has at least 2 columns.");
        LayoutGeometry.RequireOption(MaxCellWords >= 1, MaxCellWords, nameof(MaxCellWords), "A cell has at least 1 word.");
        LayoutGeometry.RequireOption(
            double.IsFinite(MaxMeanCellWords) && MaxMeanCellWords >= 1.0,
            MaxMeanCellWords,
            nameof(MaxMeanCellWords),
            "The mean cell word count must be finite and at least 1.");
        LayoutGeometry.RequireOption(
            double.IsFinite(MaxRowSpacingVariation) && MaxRowSpacingVariation >= 1.0,
            MaxRowSpacingVariation,
            nameof(MaxRowSpacingVariation),
            "The row spacing variation must be finite and at least 1.");
        LayoutGeometry.RequireOption(MinListItems >= 2, MinListItems, nameof(MinListItems), "A list has at least 2 items.");
    }

    /// <summary>
    ///     Checks that a value is a fraction in (0, 1].
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="name">The option name.</param>
    private static void RequireFraction(double value, string name) =>
        LayoutGeometry.RequireOption(double.IsFinite(value) && value is > 0.0 and <= 1.0, value, name, "The fraction must be finite and in (0, 1].");
}

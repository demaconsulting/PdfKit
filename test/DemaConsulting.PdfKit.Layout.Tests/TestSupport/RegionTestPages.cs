namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     Draws the ruled grids, table rows, and list items that the geometric region tests analyze, and analyzes pages
///     with geometric region detection on.
/// </summary>
/// <remarks>
///     Every page is a US Letter page (612 by 792 points) drawn with the PdfKitCore content builder, saved, and opened
///     again, so the paths and letters come from the same parsing and interpretation path as any PDF file.
/// </remarks>
internal static class RegionTestPages
{
    /// <summary>
    ///     The font size of the text of the test pages.
    /// </summary>
    public const double Size = 10.0;

    /// <summary>
    ///     The options that report tagged and geometric regions.
    /// </summary>
    public static PdfLayoutOptions Geometric { get; } = new() { RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric };

    /// <summary>
    ///     Analyzes the first page of a one-page document drawn by a callback.
    /// </summary>
    /// <param name="draw">Draws the page content.</param>
    /// <param name="options">The options, or null for <see cref="Geometric"/>.</param>
    /// <returns>The analyzed page.</returns>
    public static PdfLayoutPage Analyze(Action<PdfContentBuilder> draw, PdfLayoutOptions? options = null)
    {
        using var document = LayoutTestDocuments.Build(draw);
        return Assert.Single(PdfLayoutAnalyzer.Analyze(document, options ?? Geometric, TestContext.Current.CancellationToken).Pages);
    }

    /// <summary>
    ///     Draws the horizontal and vertical lines of a grid as stroked lines.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="left">The left edge of the grid.</param>
    /// <param name="top">The top edge of the grid, in page space (y up).</param>
    /// <param name="columnWidths">The width of each column.</param>
    /// <param name="rowHeights">The height of each row.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder Lines(this PdfContentBuilder content, double left, double top, double[] columnWidths, double[] rowHeights)
    {
        var right = left + columnWidths.Sum();
        var bottom = top - rowHeights.Sum();
        content.SetLineWidth(0.5);
        var y = top;
        for (var row = 0; row <= rowHeights.Length; row++)
        {
            content.MoveTo(left, y).LineTo(right, y).Stroke();
            y -= row < rowHeights.Length ? rowHeights[row] : 0.0;
        }

        var x = left;
        for (var column = 0; column <= columnWidths.Length; column++)
        {
            content.MoveTo(x, top).LineTo(x, bottom).Stroke();
            x += column < columnWidths.Length ? columnWidths[column] : 0.0;
        }

        return content;
    }

    /// <summary>
    ///     Draws the cells of a grid as stroked rectangles, so that every edge shared by two cells is drawn twice.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="left">The left edge of the grid.</param>
    /// <param name="top">The top edge of the grid, in page space (y up).</param>
    /// <param name="columnWidths">The width of each column.</param>
    /// <param name="rowHeights">The height of each row.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder Rectangles(this PdfContentBuilder content, double left, double top, double[] columnWidths, double[] rowHeights)
    {
        content.SetLineWidth(0.5);
        var y = top;
        foreach (var height in rowHeights)
        {
            var x = left;
            foreach (var width in columnWidths)
            {
                content.Rectangle(x, y - height, width, height).Stroke();
                x += width;
            }

            y -= height;
        }

        return content;
    }

    /// <summary>
    ///     Draws the lines of a grid as thin filled rectangles, the way some producers draw rules.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="left">The left edge of the grid.</param>
    /// <param name="top">The top edge of the grid, in page space (y up).</param>
    /// <param name="columnWidths">The width of each column.</param>
    /// <param name="rowHeights">The height of each row.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder Bars(this PdfContentBuilder content, double left, double top, double[] columnWidths, double[] rowHeights)
    {
        var right = left + columnWidths.Sum();
        var bottom = top - rowHeights.Sum();
        var y = top;
        for (var row = 0; row <= rowHeights.Length; row++)
        {
            content.Rectangle(left, y - 0.25, right - left, 0.5).Fill();
            y -= row < rowHeights.Length ? rowHeights[row] : 0.0;
        }

        var x = left;
        for (var column = 0; column <= columnWidths.Length; column++)
        {
            content.Rectangle(x - 0.25, bottom, 0.5, top - bottom).Fill();
            x += column < columnWidths.Length ? columnWidths[column] : 0.0;
        }

        return content;
    }

    /// <summary>
    ///     Writes the texts of a grid, one text per cell, each near the left edge of its cell and above its bottom.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="left">The left edge of the grid.</param>
    /// <param name="top">The top edge of the grid, in page space (y up).</param>
    /// <param name="columnWidths">The width of each column.</param>
    /// <param name="rowHeights">The height of each row.</param>
    /// <param name="rows">The texts by row and column; null or empty for an empty cell.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder CellTexts(this PdfContentBuilder content, double left, double top, double[] columnWidths, double[] rowHeights, string?[][] rows)
    {
        var y = top;
        for (var row = 0; row < rows.Length; row++)
        {
            var x = left;
            for (var column = 0; column < rows[row].Length; column++)
            {
                if (!string.IsNullOrEmpty(rows[row][column]))
                {
                    content.TextLines(PdfStandardFont.Helvetica, Size, x + 4, y - rowHeights[row] + 4, 12, rows[row][column]!);
                }

                x += columnWidths[column];
            }

            y -= rowHeights[row];
        }

        return content;
    }

    /// <summary>
    ///     Draws a ruled table of three columns and three rows (120, 80, and 80 points wide, 20 points high) whose texts
    ///     name the page, so that the tables of different pages differ.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="page">The index of the page.</param>
    /// <param name="top">The top edge of the table, in page space (y up).</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder RuledTable(this PdfContentBuilder content, int page, double top)
    {
        double[] columns = [120, 80, 80];
        double[] rows = [20, 20, 20];
        return content
            .Lines(72, top, columns, rows)
            .CellTexts(72, top, columns, rows, [[$"Name{page}", "Qty", "Price"], [$"Bolt{page}", "12", "0.40"], [$"Nut{page}", "30", "0.05"]]);
    }

    /// <summary>
    ///     Writes rows of short texts at column positions, one baseline per row, with no ruling lines.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="top">The baseline of the first row, in page space (y up).</param>
    /// <param name="spacing">The distance between baselines.</param>
    /// <param name="columnLefts">The left edge of each column.</param>
    /// <param name="rows">The texts by row and column; null for no text.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder Columns(this PdfContentBuilder content, double top, double spacing, double[] columnLefts, string?[][] rows)
    {
        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
            {
                if (rows[row][column] is { } text)
                {
                    content.TextLines(PdfStandardFont.Helvetica, Size, columnLefts[column], top - (row * spacing), 12, text);
                }
            }
        }

        return content;
    }
}

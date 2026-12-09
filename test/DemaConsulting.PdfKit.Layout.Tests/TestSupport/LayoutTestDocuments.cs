namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     Builds synthetic PDF pages with the public PdfKitCore document and content API and runs them through text
///     extraction, so layout tests work on real letters from a saved and reopened file.
/// </summary>
/// <remarks>
///     Every document is created, drawn on a US Letter page (612 by 792 points), saved to bytes, and opened again, so
///     the letters come from the same parsing and interpretation path as any PDF file. The caller disposes the
///     returned document.
/// </remarks>
internal static class LayoutTestDocuments
{
    /// <summary>
    ///     Builds a one-page document from a drawing callback and opens the saved bytes.
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <returns>The reopened document; the caller disposes it.</returns>
    public static PdfDocument Build(Action<PdfContentBuilder> draw)
    {
        // Create the page, draw it, and save the document
        byte[] bytes;
        using (var built = PdfDocument.Create())
        {
            var page = built.AddPage(PdfPageSize.Letter);
            var content = page.BeginContent();
            draw(content);
            content.Finish();
            bytes = built.ToArray();
        }

        // Open the saved bytes, as a reader of the file would
        return PdfDocument.Open(bytes);
    }

    /// <summary>
    ///     Extracts the letters of a document's first page and projects them into layout glyphs.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="directionTolerance">The direction bucket width in degrees.</param>
    /// <returns>The glyphs in content order.</returns>
    public static IReadOnlyList<LayoutGlyph> Glyphs(PdfDocument document, double directionTolerance = 1.0)
    {
        var page = document.Pages[0];
        return LayoutGlyph.Project(page, PdfTextExtractor.Extract(page).Letters, directionTolerance);
    }

    /// <summary>
    ///     Builds a one-page document from a drawing callback and returns its layout glyphs.
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <returns>The glyphs in content order.</returns>
    public static IReadOnlyList<LayoutGlyph> Glyphs(Action<PdfContentBuilder> draw)
    {
        using var document = Build(draw);
        return Glyphs(document);
    }

    /// <summary>
    ///     Builds a one-page document from a drawing callback and groups its letters into words.
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <param name="options">The word options, or null for the defaults.</param>
    /// <returns>The words.</returns>
    public static IReadOnlyList<PdfLayoutWord> Words(Action<PdfContentBuilder> draw, PdfWordOptions? options = null)
    {
        var effective = options ?? PdfWordOptions.Default;
        using var document = Build(draw);
        return WordGrouper.Group(Glyphs(document, effective.DirectionTolerance), effective);
    }

    /// <summary>
    ///     Builds a one-page document from a drawing callback and groups its letters into words and lines.
    /// </summary>
    /// <param name="draw">Draws the page content with the content builder.</param>
    /// <param name="options">The line options, or null for the defaults.</param>
    /// <returns>The lines.</returns>
    public static IReadOnlyList<PdfLayoutLine> Lines(Action<PdfContentBuilder> draw, PdfLineOptions? options = null) =>
        LineGrouper.Group(Words(draw), options ?? PdfLineOptions.Default);

    /// <summary>
    ///     Draws lines of text, one below the other, with a font and size.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="font">The font.</param>
    /// <param name="size">The font size.</param>
    /// <param name="x">The left edge of the text.</param>
    /// <param name="y">The baseline of the first line, in page space (y up).</param>
    /// <param name="leading">The distance between baselines.</param>
    /// <param name="lines">The lines of text.</param>
    /// <returns>The content builder.</returns>
    public static PdfContentBuilder TextLines(
        this PdfContentBuilder content,
        PdfFont font,
        double size,
        double x,
        double y,
        double leading,
        params string[] lines)
    {
        content.BeginText().SetFont(font, size).MoveText(x, y);
        for (var index = 0; index < lines.Length; index++)
        {
            if (index > 0)
            {
                content.MoveText(0, -leading);
            }

            content.ShowText(lines[index]);
        }

        return content.EndText();
    }
}

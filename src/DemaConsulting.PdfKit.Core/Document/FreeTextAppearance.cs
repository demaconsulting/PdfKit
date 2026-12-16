using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Draws the appearance stream of a free text annotation: the background, the border, and the text wrapped to the
///     width of the box.
/// </summary>
/// <remarks>
///     The appearance is a form XObject whose bounding box is the annotation rectangle. The text is laid out inside the
///     border with a two point margin: lines are broken at spaces and at line feeds, a word that is wider than the box is
///     broken between characters, and the lines are aligned as the justification says. Text that does not fit the height
///     of the box is clipped. Stateless and thread-safe.
/// </remarks>
internal static class FreeTextAppearance
{
    /// <summary>
    ///     The margin between the border and the text in points.
    /// </summary>
    private const double Margin = 2;

    /// <summary>
    ///     Creates the appearance of a free text annotation.
    /// </summary>
    /// <param name="document">The document that receives the form.</param>
    /// <param name="rectangle">The annotation rectangle.</param>
    /// <param name="contents">The text.</param>
    /// <param name="options">The options of the annotation.</param>
    /// <returns>The reference to the form.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public static PdfReference Create(PdfDocument document, PdfRectangle rectangle, string contents, PdfFreeTextAnnotationOptions options)
    {
        var form = document.CreateFormXObject(rectangle);
        var content = form.BeginContent();
        if (options.Markup.Opacity < 1)
        {
            content.SetGraphicsState(new PdfExtGState { FillAlpha = options.Markup.Opacity, StrokeAlpha = options.Markup.Opacity });
        }

        if (options.Markup.Color is { } background)
        {
            content.SetFillColor(background).Rectangle(rectangle.Left, rectangle.Bottom, rectangle.Width, rectangle.Height).Fill();
        }

        var border = options.BorderWidth;
        if (border > 0)
        {
            content.SetStrokeColor(options.TextColor).SetLineWidth(border)
                .Rectangle(rectangle.Left + (border / 2), rectangle.Bottom + (border / 2), rectangle.Width - border, rectangle.Height - border)
                .Stroke();
        }

        var inner = new PdfRectangle(rectangle.Left + border + Margin, rectangle.Bottom + border + Margin, rectangle.Right - border - Margin, rectangle.Top - border - Margin);
        if (rectangle.Width > 2 * (border + Margin) && rectangle.Height > 2 * (border + Margin) && contents.Length > 0)
        {
            DrawText(content, inner, contents, options);
        }

        content.Finish();
        return form.Reference!;
    }

    /// <summary>
    ///     Breaks a text into lines that fit a width.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="fontSize">The font size.</param>
    /// <param name="text">The text; line feeds and carriage returns end a line.</param>
    /// <param name="width">The width of a line in points.</param>
    /// <returns>The lines; an empty paragraph gives an empty line.</returns>
    internal static List<string> Wrap(PdfFont font, double fontSize, string text, double width)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            WrapParagraph(font, fontSize, paragraph, width, lines);
        }

        return lines;
    }

    /// <summary>
    ///     Draws the lines of the text, clipped to the area inside the border.
    /// </summary>
    /// <param name="content">The builder.</param>
    /// <param name="inner">The area inside the border and the margin.</param>
    /// <param name="contents">The text.</param>
    /// <param name="options">The options of the annotation.</param>
    private static void DrawText(PdfContentBuilder content, PdfRectangle inner, string contents, PdfFreeTextAnnotationOptions options)
    {
        var font = options.Font;
        var lineHeight = font.GetLineHeight(options.FontSize);
        var lines = Wrap(font, options.FontSize, contents, inner.Width);
        content.SaveState()
            .Rectangle(inner.Left, inner.Bottom, inner.Width, inner.Height)
            .Clip()
            .EndPath()
            .SetFillColor(options.TextColor)
            .BeginText()
            .SetFont(font, options.FontSize);

        // Each line moves relative to the start of the one before, beginning at the first baseline
        var previousX = 0.0;
        var dy = inner.Top - (font.Metrics.Ascent * options.FontSize / 1000);
        foreach (var line in lines)
        {
            var x = inner.Left + GetOffset(font.MeasureWidth(line, options.FontSize), inner.Width, options.Justification);
            content.MoveText(x - previousX, dy);
            if (line.Length > 0)
            {
                content.ShowText(line);
            }

            previousX = x;
            dy = -lineHeight;
        }

        content.EndText().RestoreState();
    }

    /// <summary>
    ///     Gets the distance from the left edge of the text area to the start of a line.
    /// </summary>
    /// <param name="lineWidth">The width of the line.</param>
    /// <param name="areaWidth">The width of the text area.</param>
    /// <param name="justification">The justification.</param>
    /// <returns>The offset, never negative.</returns>
    private static double GetOffset(double lineWidth, double areaWidth, PdfTextJustification justification) => justification switch
    {
        PdfTextJustification.Center => Math.Max(0, (areaWidth - lineWidth) / 2),
        PdfTextJustification.Right => Math.Max(0, areaWidth - lineWidth),
        _ => 0,
    };

    /// <summary>
    ///     Breaks one paragraph into lines at its spaces.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="fontSize">The font size.</param>
    /// <param name="paragraph">The paragraph, without line breaks.</param>
    /// <param name="width">The width of a line.</param>
    /// <param name="lines">Receives the lines.</param>
    private static void WrapParagraph(PdfFont font, double fontSize, string paragraph, double width, List<string> lines)
    {
        var current = string.Empty;
        foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (font.MeasureWidth(candidate, fontSize) <= width)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current);
            }

            current = BreakWord(font, fontSize, word, width, lines);
        }

        lines.Add(current);
    }

    /// <summary>
    ///     Breaks a word that starts a line between characters where it is wider than the line.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="fontSize">The font size.</param>
    /// <param name="word">The word.</param>
    /// <param name="width">The width of a line.</param>
    /// <param name="lines">Receives the full lines.</param>
    /// <returns>The rest of the word, which starts the next line.</returns>
    private static string BreakWord(PdfFont font, double fontSize, string word, double width, List<string> lines)
    {
        var current = new StringBuilder();
        foreach (var rune in word.EnumerateRunes())
        {
            var next = rune.ToString();
            if (current.Length > 0 && font.MeasureWidth(current + next, fontSize) > width)
            {
                lines.Add(current.ToString());
                current.Clear();
            }

            current.Append(next);
        }

        return current.ToString();
    }
}

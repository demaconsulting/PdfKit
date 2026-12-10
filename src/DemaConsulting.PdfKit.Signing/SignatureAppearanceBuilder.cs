using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     Draws the appearance stream of a signature widget: an empty form for an invisible signature, the default
///     signature manifestation, or a caller-drawn appearance.
/// </summary>
/// <remarks>
///     <para>
///         The appearance is a form XObject (ISO 32000-2 §12.5.5) created with <see cref="PdfDocument.CreateFormXObject"/>
///         and drawn with <see cref="PdfContentBuilder"/>. Its bounding box is the widget as displayed, and on a page
///         rotated by <c>/Rotate</c> its matrix turns the form back by the page rotation, so the content reads upright
///         in the viewer (viewers fit the transformed bounding box into the widget rectangle).
///     </para>
///     <para>
///         The default content lists "Signed by", "Date", "Meaning" (the reason), and "Location" lines at the largest
///         font size up to 12 points that fits, with a padding and an optional border; text the font cannot encode is
///         refused, so the manifestation never shows a substitute character. Stateless and thread-safe; the document
///         is not.
///     </para>
/// </remarks>
internal static class SignatureAppearanceBuilder
{
    /// <summary>
    ///     The largest automatic font size, in points.
    /// </summary>
    private const double MaxFontSize = 12;

    /// <summary>
    ///     The smallest automatic font size, in points; text that only fits smaller is refused.
    /// </summary>
    private const double MinFontSize = 4;

    /// <summary>
    ///     The distance between the border and the text, in points.
    /// </summary>
    private const double Padding = 3;

    /// <summary>
    ///     The width of the border line, in points.
    /// </summary>
    private const double BorderWidth = 0.75;

    /// <summary>
    ///     Creates the empty appearance of an invisible signature.
    /// </summary>
    /// <remarks>
    ///     PDF/A and many validators expect every widget to have a normal appearance, even a zero-size one.
    /// </remarks>
    /// <param name="document">The document.</param>
    /// <returns>A reference to the form XObject.</returns>
    public static PdfReference BuildInvisible(PdfDocument document)
    {
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 0, 0));
        form.BeginContent().Finish();
        return form.Reference!;
    }

    /// <summary>
    ///     Creates the visible appearance of a signature widget.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="rectangle">The widget rectangle in page space; positive width and height.</param>
    /// <param name="rotation">The page rotation: 0, 90, 180, or 270.</param>
    /// <param name="appearance">The appearance options.</param>
    /// <param name="context">The signature details; its size must be the displayed size of the rectangle.</param>
    /// <returns>A reference to the form XObject.</returns>
    /// <exception cref="PdfSigningException">
    ///     Thrown when the default text contains characters the font cannot encode or does not fit the rectangle at the
    ///     smallest font size.
    /// </exception>
    public static PdfReference Build(
        PdfDocument document,
        PdfRectangle rectangle,
        int rotation,
        PdfSignatureAppearance appearance,
        PdfSignatureAppearanceContext context)
    {
        // The form space is the widget as displayed; the matrix turns it back by the page rotation
        var form = document.CreateFormXObject(
            new PdfRectangle(0, 0, context.Width, context.Height),
            rotation == 0 ? null : PdfMatrix.Rotation(rotation));
        var builder = form.BeginContent();
        if (appearance.Draw is not null)
        {
            appearance.Draw(builder, context);
        }
        else
        {
            DrawDefault(builder, appearance, context);
        }

        builder.Finish();
        return form.Reference!;
    }

    /// <summary>
    ///     Gets the displayed width and height of a widget rectangle on a rotated page.
    /// </summary>
    /// <param name="rectangle">The rectangle in page space.</param>
    /// <param name="rotation">The page rotation.</param>
    /// <returns>The displayed size.</returns>
    public static (double Width, double Height) DisplayedSize(PdfRectangle rectangle, int rotation) =>
        rotation is 90 or 270
            ? (Math.Abs(rectangle.Height), Math.Abs(rectangle.Width))
            : (Math.Abs(rectangle.Width), Math.Abs(rectangle.Height));

    /// <summary>
    ///     Gets the lines of the default appearance.
    /// </summary>
    /// <param name="context">The signature details.</param>
    /// <returns>The lines, top to bottom.</returns>
    public static IReadOnlyList<string> DefaultLines(PdfSignatureAppearanceContext context)
    {
        var lines = new List<string>
        {
            "Signed by: " + context.SignerName,
            "Date: " + context.SigningTime.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
        };
        if (!string.IsNullOrEmpty(context.Reason))
        {
            lines.Add("Meaning: " + context.Reason);
        }

        if (!string.IsNullOrEmpty(context.Location))
        {
            lines.Add("Location: " + context.Location);
        }

        return lines;
    }

    /// <summary>
    ///     Chooses the font size of the default appearance: the largest up to 12 points at which every line fits.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="lines">The lines.</param>
    /// <param name="width">The displayed width.</param>
    /// <param name="height">The displayed height.</param>
    /// <returns>The size, or a value below the minimum when the lines do not fit.</returns>
    public static double FitFontSize(PdfFont font, IReadOnlyList<string> lines, double width, double height)
    {
        // Width and height both scale linearly with the font size, so measure at size 1
        var widest = lines.Max(line => font.MeasureWidth(line, 1));
        var byWidth = widest > 0 ? (width - (2 * Padding)) / widest : MaxFontSize;
        var byHeight = (height - (2 * Padding)) / (lines.Count * font.GetLineHeight(1));
        return Math.Min(MaxFontSize, Math.Min(byWidth, byHeight));
    }

    /// <summary>
    ///     Draws the default signature manifestation.
    /// </summary>
    /// <param name="builder">The form's builder.</param>
    /// <param name="appearance">The appearance options.</param>
    /// <param name="context">The signature details.</param>
    /// <exception cref="PdfSigningException">Thrown when the text cannot be encoded or does not fit.</exception>
    private static void DrawDefault(
        PdfContentBuilder builder,
        PdfSignatureAppearance appearance,
        PdfSignatureAppearanceContext context)
    {
        // Every line must be shown exactly, at a readable size
        var font = appearance.Font;
        var lines = DefaultLines(context);
        if (lines.FirstOrDefault(line => !font.CanEncode(line)) is { } unencodable)
        {
            throw new PdfSigningException(
                $"The font {font.BaseFontName} cannot show the appearance text \"{unencodable}\"; use an embedded font.");
        }

        var size = appearance.FontSize ?? FitFontSize(font, lines, context.Width, context.Height);
        if (size < MinFontSize && appearance.FontSize is null)
        {
            throw new PdfSigningException("The signature appearance text does not fit the widget rectangle.");
        }

        // The border, inside the bounding box so it is not clipped
        if (appearance.ShowBorder)
        {
            builder.SaveState()
                .SetLineWidth(BorderWidth)
                .SetStrokeColor(PdfColor.Black)
                .Rectangle(
                    BorderWidth / 2,
                    BorderWidth / 2,
                    Math.Max(0, context.Width - BorderWidth),
                    Math.Max(0, context.Height - BorderWidth))
                .Stroke()
                .RestoreState();
        }

        // The lines from the top, one line height apart
        var lineHeight = font.GetLineHeight(size);
        var firstBaseline = context.Height - Padding - (font.Metrics.Ascent * size / 1000);
        builder.SetFillColor(PdfColor.Black)
            .BeginText()
            .SetFont(font, size)
            .SetTextLeading(lineHeight)
            .MoveText(Padding, firstBaseline)
            .ShowText(lines[0]);
        foreach (var line in lines.Skip(1))
        {
            builder.NextLineShowText(line);
        }

        builder.EndText();
    }
}

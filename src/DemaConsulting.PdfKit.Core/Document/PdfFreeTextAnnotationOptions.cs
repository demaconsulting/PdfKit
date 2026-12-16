namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of a free text annotation added with <see cref="PdfPage.AddFreeTextAnnotation"/>: the font, size, and
///     color of its text, its alignment, and its border.
/// </summary>
/// <remarks>
///     <para>
///         The values are what <see cref="PdfFreeTextAnnotation"/> reads back through its
///         <see cref="PdfFreeTextAnnotation.DefaultAppearance"/> (font size and text color, written as a
///         <c>/DA</c> string such as <c>/F1 12 Tf 0 g</c>) and <see cref="PdfFreeTextAnnotation.Justification"/>
///         (<see cref="Justification"/>). The entries every markup annotation has are in <see cref="Markup"/>; its
///         <c>Color</c> is the background of the text box, and none gives a transparent one.
///     </para>
///     <para>
///         <b>Fonts.</b> The text of the generated appearance is drawn with <see cref="Font"/>: one of the standard 14
///         fonts, or an embedded font. A document that must conform to PDF/A or PDF/UA needs an embedded font
///         (<see cref="PdfEmbeddedFont"/>), because those standards require every font program to be embedded.
///         The font is named <c>F1</c> in the default appearance, as in the appearance stream; the document's
///         interactive form resources are not changed.
///     </para>
///     <para>
///         An immutable record, thread-safe to read; use <see langword="with"/> to change a copy.
///     </para>
/// </remarks>
public sealed record PdfFreeTextAnnotationOptions
{
    /// <summary>
    ///     The entries every markup annotation has.
    /// </summary>
    private PdfMarkupAnnotationOptions _markup = PdfMarkupAnnotationOptions.Default;

    /// <summary>
    ///     The font.
    /// </summary>
    private PdfFont _font = PdfStandardFont.Helvetica;

    /// <summary>
    ///     The font size.
    /// </summary>
    private double _fontSize = 12;

    /// <summary>
    ///     The border width.
    /// </summary>
    private double _borderWidth = 1;

    /// <summary>
    ///     The justification.
    /// </summary>
    private PdfTextJustification _justification;

    /// <summary>
    ///     Gets the default options: 12 point Helvetica in black, left-justified, with a one point border.
    /// </summary>
    public static PdfFreeTextAnnotationOptions Default { get; } = new();

    /// <summary>
    ///     Gets the entries every markup annotation has: author, dates, background color, reply, and popup.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown on init when the value is null.</exception>
    public PdfMarkupAnnotationOptions Markup
    {
        get => _markup;
        init => _markup = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    ///     Gets the font of the text; Helvetica by default.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown on init when the value is null.</exception>
    public PdfFont Font
    {
        get => _font;
        init => _font = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    ///     Gets the font size in points; 12 by default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is not a finite number above zero.</exception>
    public double FontSize
    {
        get => _fontSize;
        init => _fontSize = double.IsFinite(value) && value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The font size must be a finite number above zero.");
    }

    /// <summary>
    ///     Gets the color of the text and the border; black by default.
    /// </summary>
    public PdfColor TextColor { get; init; } = PdfColor.Black;

    /// <summary>
    ///     Gets the justification of the text (<c>/Q</c>); <see cref="PdfTextJustification.Left"/> by default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is not defined.</exception>
    public PdfTextJustification Justification
    {
        get => _justification;
        init => _justification = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The justification is not defined.");
    }

    /// <summary>
    ///     Gets the width of the border around the text box in points (<c>/BS</c>); 1 by default, 0 for no border.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is not a finite number of zero or more.</exception>
    public double BorderWidth
    {
        get => _borderWidth;
        init => _borderWidth = double.IsFinite(value) && value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The border width must be a finite number of zero or more.");
    }
}

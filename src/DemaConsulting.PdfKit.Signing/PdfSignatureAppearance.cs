namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The visible appearance of a signature: where the signature widget is drawn and what it shows.
/// </summary>
/// <remarks>
///     <para>
///         By default the widget shows the manifestation of an electronic signature that 21 CFR 11.50 asks for: the
///         printed name of the signer, the date and time of signing, and the meaning of the signature (the reason),
///         plus the location when given, in a thin border. The text is drawn with <see cref="Font"/> at the largest
///         size up to 12 points that fits (or <see cref="FontSize"/>). Use an embedded font
///         (<see cref="PdfEmbeddedFont"/>) when names contain characters the standard fonts cannot show; signing
///         refuses text the font cannot encode rather than showing a substitute, because a manifestation must show
///         the exact name. <see cref="Draw"/> replaces the default content with the caller's own drawing.
///     </para>
///     <para>
///         The appearance is drawn upright as the page is displayed, also on pages rotated by <c>/Rotate</c>.
///         Instances are immutable once initialized and may be shared between threads, provided the font and the
///         drawing callback are.
///     </para>
/// </remarks>
public sealed class PdfSignatureAppearance
{
    /// <summary>
    ///     Gets the widget rectangle in the page's default user space (unrotated page coordinates, points); required
    ///     for a new signature field and must be null when filling an existing field, whose own rectangle is used.
    ///     The type <see cref="PdfRectangle"/> is in the Core namespace <c>DemaConsulting.PdfKit</c>, so a program
    ///     that sets it needs <c>using DemaConsulting.PdfKit;</c> besides the signing namespace.
    /// </summary>
    public PdfRectangle? Rectangle { get; init; }

    /// <summary>
    ///     Gets the font of the default appearance; Helvetica by default. Ignored when <see cref="Draw"/> is set.
    /// </summary>
    public PdfFont Font { get; init; } = PdfStandardFont.Helvetica;

    /// <summary>
    ///     Gets the font size of the default appearance in points, or <see langword="null"/> (the default) for the
    ///     largest size up to 12 points at which every line fits. Must be between 1 and 72 when set.
    /// </summary>
    public double? FontSize { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the default appearance draws a border; <see langword="true"/> by default.
    /// </summary>
    public bool ShowBorder { get; init; } = true;

    /// <summary>
    ///     Gets a callback that draws a custom appearance instead of the default content, or <see langword="null"/>.
    /// </summary>
    /// <remarks>
    ///     The callback receives the builder of the appearance form, whose space runs from (0, 0) to
    ///     (<see cref="PdfSignatureAppearanceContext.Width"/>, <see cref="PdfSignatureAppearanceContext.Height"/>)
    ///     upright as displayed, and the signature details. It must leave the builder balanced (no open text object or
    ///     saved state); the library finishes the form. Exceptions it throws propagate to the caller of the signer.
    /// </remarks>
    public Action<PdfContentBuilder, PdfSignatureAppearanceContext>? Draw { get; init; }
}

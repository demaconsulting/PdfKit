namespace DemaConsulting.PdfKit;

/// <summary>
///     Why a glyph or image on a page is hidden: not visible to a person who looks at the page. A glyph or image can
///     be hidden for several reasons at once, so the values are flags.
/// </summary>
/// <remarks>
///     <para>
///         Hidden text matters because a text extractor returns text a reader never sees. The text layer of a scanned
///         page is hidden on purpose (<see cref="InvisibleRenderMode"/>), but so is text an attacker hides to mislead
///         a program that reads the text, such as a language model (prompt injection). The reasons are detected from
///         the content alone, conservatively: false positives on ordinary documents are worse than misses.
///     </para>
///     <para>
///         <b>Certain</b> (nothing of the glyph is drawn): <see cref="InvisibleRenderMode"/>, <see cref="Transparent"/>,
///         <see cref="ClippedOut"/>, <see cref="OutsideCropBox"/>, <see cref="OptionalContentHidden"/>, and
///         <see cref="ZeroSize"/>; <see cref="GlyphDrawsNothing"/> is certain too, but it rests on the structure of
///         the font's glyph (an empty outline, a Type 3 procedure that paints nothing). <b>Heuristic</b> (documented
///         thresholds, nothing is rasterized): the other reasons below. <see cref="SameColorAsBackground"/> compares
///         the text color with the opaque solid fill behind it (or the white page) within a tolerance of 0.03 per sRGB
///         channel, and <see cref="LowContrast"/> covers the band beyond it up to the WCAG contrast ratio
///         <see cref="PdfTextExtractionOptions.MinimumContrast"/>; <see cref="Occluded"/> needs one later opaque
///         rectangle or image whose bounds contain the glyph box; <see cref="SoftMasked"/> only notes that a soft mask
///         is in effect (the mask is not evaluated); <see cref="BelowMinimumSize"/> compares the rendered height and
///         width of the glyph with <see cref="PdfTextExtractionOptions.MinimumVisibleFontSize"/>. Text drawn over
///         images, shadings, patterns, curved or rotated shapes, or translucent paint is never reported as same
///         color, low contrast, or occluded, because what lies behind or in front of it is not known. Strokes never
///         count as a background or a cover. The details and limits are in the user guide.
///     </para>
///     <para>
///         <b>Not detected</b> (so a page without hidden glyphs is not proof that all its text is visible): text over
///         a background that is not an opaque solid rectangle, text covered by shapes other than opaque rectangles and
///         images, text whose contrast with its background is above the minimum, glyphs of fonts without a readable
///         program, and text that only a renderer's rasterization would show to be unreadable.
///         Partly clipped or partly off-page text is not hidden; <see cref="PdfLetter.VisibleFraction"/> reports how
///         much of it can be seen.
///     </para>
/// </remarks>
[Flags]
public enum PdfHiddenReasons
{
    /// <summary>
    ///     Not hidden.
    /// </summary>
    None = 0,

    /// <summary>
    ///     The text rendering mode paints nothing: invisible (<c>3 Tr</c>, the text layer of a scanned page) or clip
    ///     only (<c>7 Tr</c>).
    /// </summary>
    InvisibleRenderMode = 1,

    /// <summary>
    ///     The constant alpha of every channel the text or image paints is zero (<c>/ca</c> for fill, <c>/CA</c> for
    ///     stroke), so it is fully transparent.
    /// </summary>
    Transparent = 2,

    /// <summary>
    ///     The box lies entirely outside the clipping region (approximated by the bounds of the clip path; see
    ///     <see cref="PdfGraphicsState.ClipBounds"/>).
    /// </summary>
    ClippedOut = 4,

    /// <summary>
    ///     The box lies entirely outside the page's crop box, where no viewer shows it (compared in page space with the
    ///     identity initial transformation that extraction uses).
    /// </summary>
    OutsideCropBox = 8,

    /// <summary>
    ///     The content is in optional content (a layer) that is off in the evaluation context (see
    ///     <see cref="PdfOptionalContentContext"/>).
    /// </summary>
    OptionalContentHidden = 16,

    /// <summary>
    ///     The size is zero: a font size of zero or a degenerate matrix for text, a degenerate placement for an image.
    /// </summary>
    ZeroSize = 32,

    /// <summary>
    ///     Heuristic, text only: the color the glyph paints matches, within 0.03 in each sRGB channel, the color of the
    ///     opaque solid fill painted before it that is the newest paint over its box and covers the whole box, or the
    ///     white of the page when nothing was painted over the box (white on white). Both colors are first converted to
    ///     sRGB: from DeviceGray, DeviceRGB, DeviceCMYK, CalGray, CalRGB, Lab, ICC based (by its alternate space, or its
    ///     number of components), indexed, separation, and DeviceN spaces (the last two through their tint transform; no
    ///     ink, all tints 0, is the white of the paper when the transform cannot say, and the <c>None</c> colorant
    ///     paints nothing, so it always matches); a pattern or a color that cannot be converted is unknown and never
    ///     matches. Text that only strokes uses the stroke color; text that fills and strokes needs both to match; a
    ///     constant alpha below 1 is composited over the background first. Strokes (a hairline box, the rules of a
    ///     table cell) are never the background: text inside them is compared with what lies behind the box. A glyph
    ///     that matches is not also <see cref="LowContrast"/>.
    /// </summary>
    SameColorAsBackground = 64,

    /// <summary>
    ///     Heuristic: a later opaque paint covers the whole box of the glyph or image: a filled rectangle (alpha 1,
    ///     Normal blend mode, no soft mask, not in a translucent or soft-masked group, inside rectangular clips only)
    ///     or an image without a soft mask, mask, or alpha, painted after it, whose axis-aligned bounds contain the
    ///     box. Only the first 4,096 paints of a page are tracked, so on a page
    ///     with more, occlusion late in the content is missed. Annotation appearances are not tracked and their
    ///     glyphs are never occluded.
    /// </summary>
    Occluded = 128,

    /// <summary>
    ///     Heuristic, text only: a soft mask (<c>/SMask</c>) is in effect when the glyph is painted, directly or
    ///     through the group that contains it. The mask is not evaluated, so the glyph may still be visible; the
    ///     reason says "possibly hidden".
    /// </summary>
    SoftMasked = 256,

    /// <summary>
    ///     Heuristic, text only: the glyph as rendered is too small to read: its height (the font size scaled by the
    ///     text matrix and the graphics transformation, <see cref="PdfLetter.PointSize"/>) is above zero but below
    ///     <see cref="PdfTextExtractionOptions.MinimumVisibleFontSize"/> (1 point by default), or its advance width (the
    ///     glyph's width scaled by the font size, the horizontal scaling <c>Tz</c>, the text matrix, and the graphics
    ///     transformation; character and word spacing do not count) is below a quarter of that minimum, which catches
    ///     text squeezed to a sliver by a tiny horizontal scaling. Glyphs of width zero are not measured for width.
    /// </summary>
    BelowMinimumSize = 512,

    /// <summary>
    ///     Heuristic, text only: the color of the glyph is not the same as that of its background (see
    ///     <see cref="SameColorAsBackground"/>, which is reported instead when the colors match) but the WCAG 2.x
    ///     contrast ratio between them, from the relative luminance of the two sRGB colors, is below
    ///     <see cref="PdfTextExtractionOptions.MinimumContrast"/> (1.1 by default; a ratio runs from 1 to 21). The
    ///     background is determined and the colors are converted exactly as for <see cref="SameColorAsBackground"/>;
    ///     text that fills and strokes needs both channels below the minimum.
    /// </summary>
    LowContrast = 1024,

    /// <summary>
    ///     Text only: the glyph draws nothing although its text is not white space or a control character. For a
    ///     Type 3 font, the glyph procedure (the <c>CharProc</c>) was interpreted and paints nothing visible: no fill,
    ///     stroke, image, shading, or text, or only paint that cannot show (fully transparent, entirely clipped out,
    ///     in hidden optional content, a path without area that is not stroked). For an embedded TrueType or OpenType
    ///     font with TrueType outlines, the glyph has no outline data or no contours; for an embedded CFF font, the
    ///     charstring has no line or curve operator and no subroutine call or accent composition. The outlines are
    ///     never drawn: only their structure is read. Glyphs of other fonts (standard 14 fonts, Type 1 programs, fonts
    ///     without a program) are not examined.
    /// </summary>
    GlyphDrawsNothing = 2048,
}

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
///         the text color, composited over the background under the active blend mode and constant alpha, with the
///         background (the opaque solid fill that covers most of the glyph box, or the white page) within a tolerance
///         of 0.03 per sRGB channel, and <see cref="LowContrast"/> covers the band beyond it up to the WCAG contrast
///         ratio <see cref="PdfTextExtractionOptions.MinimumContrast"/>; <see cref="Occluded"/> needs one later opaque
///         rectangle or image whose bounds contain the glyph box; <see cref="SoftMasked"/> only notes that a soft mask
///         is in effect (the mask is not evaluated); <see cref="BlendModeUnevaluated"/> notes a blend mode that cannot
///         be evaluated; <see cref="BelowMinimumSize"/> compares the smaller of the rendered horizontal and vertical
///         em sizes of the glyph with <see cref="PdfTextExtractionOptions.MinimumVisibleFontSize"/>. Text drawn over
///         images, shadings, patterns, curved or rotated shapes, or translucent paint that covers more than a tenth of
///         its box is never reported as same color, low contrast, or occluded, because what lies behind or in front
///         of it is not known. Strokes count as a background only in that they are not ignored: a stroke that covers
///         more than half of the glyph box makes the background unknown, and a thinner one (a hairline) is ignored.
///         The details and limits are in the user guide.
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
    ///     Heuristic, text only: the color the glyph shows matches, within 0.03 in each sRGB channel, its background:
    ///     the opaque solid fill painted before it that covers the largest share of its box (more than half), or the
    ///     white of the page when nothing was painted over most of the box (white on white). The color shown is the
    ///     glyph color composited over the background under the blend mode in effect (all sixteen modes of
    ///     ISO 32000-2 §11.3.5, so white text under Multiply, or black text under Screen, on white matches) and the
    ///     constant alpha (<c>/ca</c> for fill, <c>/CA</c> for stroke). Both colors are first converted to
    ///     sRGB: from DeviceGray, DeviceRGB, DeviceCMYK, CalGray, CalRGB, Lab, ICC based (by its alternate space, or its
    ///     number of components), indexed, separation, and DeviceN spaces (the last two through their tint transform; no
    ///     ink, all tints 0, is the white of the paper when the transform cannot say, and the <c>None</c> colorant
    ///     paints nothing, so it always matches); a pattern or a color that cannot be converted is unknown and never
    ///     matches. Text that only strokes uses the stroke color; text that fills and strokes needs both to match.
    ///     Strokes that cross the box (a hairline, the rules of a table cell) do not change the background unless they
    ///     cover more than half of the box, when the background is unknown. A glyph that matches is not also
    ///     <see cref="LowContrast"/>.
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
    ///     Heuristic, text only: the glyph as rendered is too small to read: the smaller of its two em sizes is below
    ///     <see cref="PdfTextExtractionOptions.MinimumVisibleFontSize"/> (1 point by default). The vertical em size is
    ///     the font size scaled by the text matrix and the graphics transformation (<see cref="PdfLetter.PointSize"/>);
    ///     the horizontal em size is the font size times the horizontal scaling <c>Tz</c> (as a fraction of 100) scaled
    ///     by the same matrices, so text squeezed by a small <c>Tz</c> is measured too. The glyph's advance width and
    ///     character and word spacing do not count, so a condensed font at an ordinary size is not flagged. A size of
    ///     zero is <see cref="ZeroSize"/>, not this reason.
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

    /// <summary>
    ///     Heuristic, text only: a blend mode other than Normal is in effect that cannot be evaluated: its name is not
    ///     one of the sixteen modes of ISO 32000-2 §11.3.5 (an array of names uses its first recognized name), or the
    ///     background is not known (an image, a shading, or a curve lies behind the glyph), so the color that results
    ///     cannot be computed. The glyph may be visible, as it may be hidden; the reason says "possibly hidden", like
    ///     <see cref="SoftMasked"/>, and counts as hidden. It is not reported for a glyph that is hidden for a certain
    ///     reason. Soft masks and transparency groups drawn with a blend mode are not evaluated.
    /// </summary>
    BlendModeUnevaluated = 4096,
}

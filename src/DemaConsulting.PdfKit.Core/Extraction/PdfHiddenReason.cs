using System.Diagnostics.CodeAnalysis;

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
///         <see cref="ZeroSize"/>. <b>Heuristic</b> (documented thresholds, nothing is rasterized): the four reasons
///         below. <see cref="SameColorAsBackground"/> compares the text color with the opaque solid fill behind it (or
///         the white page) within a tolerance of 0.03 per RGB channel; <see cref="Occluded"/> needs one later opaque
///         rectangle or image whose bounds contain the glyph box; <see cref="SoftMasked"/> only notes that a soft mask
///         is in effect (the mask is not evaluated); <see cref="BelowMinimumSize"/> compares the size on the page with
///         <see cref="PdfTextExtractionOptions.MinimumVisibleFontSize"/>. Text drawn over images, shadings, patterns,
///         curved or rotated shapes, or translucent paint is never reported as same color or occluded, because
///         what lies behind or in front of it is not known. The details and limits are in the user guide.
///     </para>
///     <para>
///         <b>Not detected</b> (so a page without hidden glyphs is not proof that all its text is visible): text over
///         a background that is not an opaque solid rectangle, text covered by shapes other than opaque rectangles and
///         images, text whose color is almost but not within the tolerance of its background, and text of low contrast.
///         Partly clipped or partly off-page text is not hidden; <see cref="PdfLetter.VisibleFraction"/> reports how
///         much of it can be seen.
///     </para>
/// </remarks>
[Flags]
[SuppressMessage("Major Code Smell", "S2342:Enumeration types should comply with a naming convention",
    Justification = "A published public type name; renaming it to the plural would be a breaking API change.")]
public enum PdfHiddenReason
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
    ///     Heuristic, text only: the color the glyph paints matches, within 0.03 in each RGB channel, the color of the
    ///     opaque solid fill painted before it that is the newest paint over its box and covers the whole box, or the
    ///     white of the page when nothing was painted over the box (white on white). The color is reduced cheaply from
    ///     DeviceGray, DeviceRGB, DeviceCMYK, CalGray, CalRGB, ICC based (by its number of components), and indexed
    ///     spaces; any other color (Lab, separation, patterns) is unknown and never matches. Text that only strokes
    ///     uses the stroke color; text that fills and strokes needs both to match; a constant alpha below 1 is
    ///     composited over the background first.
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
    ///     Text only: the glyph's size on the page is above zero but below
    ///     <see cref="PdfTextExtractionOptions.MinimumVisibleFontSize"/> (1 point by default).
    /// </summary>
    BelowMinimumSize = 512,
}

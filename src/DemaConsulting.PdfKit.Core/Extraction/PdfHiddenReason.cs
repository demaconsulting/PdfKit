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
///         the content alone, conservatively: a glyph is flagged only when it is certain that nothing of it is drawn.
///     </para>
///     <para>
///         <b>Not detected</b> (so a page without hidden glyphs is not proof that all its text is visible): text with
///         the same color as its background, text covered by other content or opaque shapes, text hidden by a soft
///         mask, tiny but nonzero sizes, and text partly clipped or partly outside the crop box.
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
}

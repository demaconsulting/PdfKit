using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One glyph of a page found by text extraction: its decoded text, font, position, box, colors, marked content,
///     replacement text, and the operation that shows it.
/// </summary>
/// <remarks>
///     <para>
///         A letter is one character code shown by a text-showing operator — usually one character, but a ligature
///         glyph can show several and a combining mark may show none — positioned as the content places it. Letters
///         are reported one at a time in content order; extraction does not group them into words or lines.
///     </para>
///     <para>
///         <b>Coordinates.</b> <see cref="Origin"/>, <see cref="EndPoint"/>, <see cref="Quad"/>, and
///         <see cref="Bounds"/> are in page space: the page's default user space, y upward, crop box and rotation not
///         applied. <see cref="DisplayBounds"/> and <see cref="Rotation"/> are in display space: the page as a viewer
///         shows it, origin top-left, y downward, after the crop box and <c>/Rotate</c>
///         (<see cref="PdfPage.DisplayTransform"/>). The glyph box is estimated from the font's metrics: horizontally
///         from the origin to the glyph's width, vertically from the font's descent to its ascent.
///     </para>
///     <para>
///         <b>Replacement text.</b> When the glyph lies inside a marked-content sequence with an <c>/ActualText</c>
///         entry (ISO 32000-2 §14.9.4), <see cref="ActualText"/> holds the outermost such sequence's replacement text
///         and <see cref="ActualTextSpan"/> numbers that sequence; <see cref="Text"/> is still the glyph's own text.
///     </para>
///     <para>
///         Letters are created only by <see cref="PdfTextExtractor"/>. An immutable record, safe to keep after the
///         extraction; the font, colors, and marked content it refers to belong to the document.
///     </para>
/// </remarks>
public sealed record PdfLetter
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLetter"/> class.
    /// </summary>
    internal PdfLetter()
    {
    }

    /// <summary>
    ///     Gets the Unicode text the glyph shows, or null when the font does not say (no ToUnicode map, encoding, or
    ///     glyph name gives it). May hold several characters (a ligature) or be empty (a glyph mapped to no text).
    /// </summary>
    /// <remarks>
    ///     A null value means "unknown" (the glyph is unmapped, see <see cref="HasUnicode"/>); an empty string means
    ///     "known to be no text" and is not unmapped.
    /// </remarks>
    public string? Text { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the font gives the glyph's Unicode text, that is whether <see cref="Text"/>
    ///     is not null.
    /// </summary>
    /// <remarks>
    ///     False marks an unmapped glyph: the font has no ToUnicode entry, encoding, glyph name, or program map for its
    ///     code, so the text cannot be read from the file (the page's plain text holds
    ///     <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> for it). It exists so that consumers can find
    ///     unmapped glyphs without comparing against null; they are counted in
    ///     <see cref="PdfTextStatistics.UnmappedGlyphCount"/>.
    /// </remarks>
    public bool HasUnicode => Text is not null;

    /// <summary>
    ///     Gets a value indicating whether the glyph's <see cref="Text"/> holds a private use character (U+E000 to
    ///     U+F8FF, or a character of the supplementary private use planes): a code point that has no standard meaning,
    ///     so a reader without the font cannot tell what the glyph stands for (a symbol, an icon, or a glyph of a
    ///     symbol font such as a bullet).
    /// </summary>
    /// <remarks>
    ///     Such letters are counted in <see cref="PdfTextStatistics.PrivateUseCount"/> and summarized by an issue of kind
    ///     <see cref="PdfIssueKind.PrivateUseCharacters"/>. A letter whose text is null is unmapped, not
    ///     private use. Costs the length of <see cref="Text"/>.
    /// </remarks>
    public bool IsPrivateUse => Text is { } text && PdfTextNormalizer.ContainsPrivateUse(text);

    /// <summary>
    ///     Gets the character code shown.
    /// </summary>
    public int CharacterCode { get; internal init; }

    /// <summary>
    ///     Gets the CID of the code for composite fonts, or null.
    /// </summary>
    public int? Cid { get; internal init; }

    /// <summary>
    ///     Gets the glyph ID in the embedded font program, or null when it cannot be determined.
    /// </summary>
    public int? GlyphId { get; internal init; }

    /// <summary>
    ///     Gets the glyph name, or null.
    /// </summary>
    public string? GlyphName { get; internal init; }

    /// <summary>
    ///     Gets the font the glyph is shown in.
    /// </summary>
    public PdfDocumentFont Font { get; internal init; } = PdfDocumentFont.Fallback;

    /// <summary>
    ///     Gets the font's <c>/BaseFont</c> name, subset tag included (for example <c>ABCDEF+OpenSans-Regular</c>).
    /// </summary>
    public string FontName => Font.BaseFontName;

    /// <summary>
    ///     Gets the font size the text state sets (<c>Tf</c>), in unscaled text space units: the number passed to
    ///     <c>SetFont</c>, not the size on the page.
    /// </summary>
    /// <remarks>
    ///     A text matrix or graphics scale (<c>Tm</c>, <c>cm</c>) can make the glyphs larger or smaller than this
    ///     number, so it is not the size in points. For the size at which the glyph is drawn on the page, use
    ///     <see cref="PointSize"/>; the two are equal when no transformation scales the text.
    /// </remarks>
    public double FontSize { get; internal init; }

    /// <summary>
    ///     Gets the size of the glyph on the page: the font size scaled by the text and graphics transformations (the
    ///     length of the text rendering matrix's vertical axis), in page space units (points). Use this for "the font
    ///     size as the reader sees it"; <see cref="FontSize"/> is the unscaled number from the <c>Tf</c> operator.
    /// </summary>
    public double PointSize { get; internal init; }

    /// <summary>
    ///     Gets the glyph's origin in page space: where the text matrix places it, text rise included.
    /// </summary>
    public PdfPoint Origin { get; internal init; }

    /// <summary>
    ///     Gets the point in page space where the next glyph's origin would be without <c>TJ</c> adjustments: the
    ///     origin plus the glyph's displacement, character and word spacing and horizontal scaling included.
    /// </summary>
    public PdfPoint EndPoint { get; internal init; }

    /// <summary>
    ///     Gets the glyph box in page space, its corners in the glyph's own orientation.
    /// </summary>
    public PdfQuadrilateral Quad { get; internal init; }

    /// <summary>
    ///     Gets the axis-aligned bounds of <see cref="Quad"/> in page space.
    /// </summary>
    public PdfRectangle Bounds { get; internal init; }

    /// <summary>
    ///     Gets the axis-aligned bounds of <see cref="Quad"/> in display space (origin top-left, y downward).
    /// </summary>
    public PdfDisplayRectangle DisplayBounds { get; internal init; }

    /// <summary>
    ///     Gets the direction of the glyph's baseline in display space, in degrees clockwise from the display x axis,
    ///     from 0 (inclusive) to 360 (exclusive): 0 for upright text on an unrotated page, 90 for text running
    ///     downward.
    /// </summary>
    public double Rotation { get; internal init; }

    /// <summary>
    ///     Gets the text rendering mode the glyph is shown with.
    /// </summary>
    public PdfTextRenderingMode RenderingMode { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the glyph is invisible (rendering mode 3).
    /// </summary>
    public bool IsInvisible => RenderingMode == PdfTextRenderingMode.Invisible;

    /// <summary>
    ///     Gets the reasons the glyph is hidden from a reader or may be (see <see cref="PdfHiddenReasons"/>);
    ///     <see cref="PdfHiddenReasons.None"/> for a glyph with no reason.
    /// </summary>
    /// <remarks>
    ///     Computed for every letter, whatever <see cref="PdfTextExtractionOptions.HiddenText"/> says; the option only
    ///     decides whether hidden letters are kept. Detection is conservative and from the content alone; the
    ///     heuristic reasons (same color as the background, low contrast, occluded, soft masked, backdrop unknown,
    ///     blend mode not evaluated, below the minimum
    ///     size, glyph draws nothing) are described by <see cref="PdfHiddenReasons"/>, and text over content that is
    ///     not an opaque solid rectangle is not judged by color. The value holds every flag that applies, definite
    ///     and undetermined ones together; <see cref="IsHidden"/> and <see cref="IsVisibilityUndetermined"/> say which
    ///     category decides. <see cref="IsInvisible"/>
    ///     stays what it was (rendering mode 3); mode 7 also gives <see cref="PdfHiddenReasons.InvisibleRenderMode"/>.
    /// </remarks>
    public PdfHiddenReasons HiddenReasons { get; internal init; }

    /// <summary>
    ///     Gets the fraction of the glyph box that lies inside the clipping region and the page's crop box, from 0 to
    ///     1: 1 for text that is fully inside, a value between for partly clipped or partly off-page text, and 0 for text
    ///     that is entirely outside (and for a box that only touches the edge).
    /// </summary>
    /// <remarks>
    ///     The fraction is the area of the glyph's axis-aligned page-space box (<see cref="Bounds"/>) inside the
    ///     intersection of the crop box and the bounds of the clip (<see cref="PdfGraphicsState.ClipBounds"/>), divided
    ///     by the box's area. The clip is represented by its bounds, so a non-rectangular clip can make the fraction larger
    ///     than what is visible; the fraction is the most that can be seen. A box without area is 1 when it lies inside
    ///     both regions and 0 otherwise. It does not make a letter hidden (<see cref="IsHidden"/>): a letter is hidden
    ///     for being clipped or off the page only when nothing of it is inside (<see cref="PdfHiddenReasons.ClippedOut"/>,
    ///     <see cref="PdfHiddenReasons.OutsideCropBox"/>). Occlusion and soft masks are not part of it.
    /// </remarks>
    public double VisibleFraction { get; internal init; } = 1.0;

    /// <summary>
    ///     Gets a value indicating whether the glyph is hidden: some definite reason applies
    ///     (<see cref="HiddenReasons"/> has a flag of <see cref="PdfHiddenReasons.Definite"/>). A glyph that has only
    ///     undetermined reasons is not hidden; see <see cref="IsVisibilityUndetermined"/>.
    /// </summary>
    public bool IsHidden => (HiddenReasons & PdfHiddenReasons.Definite) != 0;

    /// <summary>
    ///     Gets a value indicating whether the visibility of the glyph is undetermined: no definite reason applies
    ///     (<see cref="IsHidden"/> is false) and at least one undetermined reason does
    ///     (<see cref="PdfHiddenReasons.Undetermined"/>). Undetermined means PdfKit cannot decide from the content
    ///     alone; render the page to check. A glyph that is hidden is never undetermined, even if it also has an
    ///     undetermined flag.
    /// </summary>
    public bool IsVisibilityUndetermined => !IsHidden && (HiddenReasons & PdfHiddenReasons.Undetermined) != 0;

    /// <summary>
    ///     Gets a value indicating whether the glyph box lies entirely outside the clipping region
    ///     (<see cref="PdfHiddenReasons.ClippedOut"/>).
    /// </summary>
    public bool IsClippedOut => (HiddenReasons & PdfHiddenReasons.ClippedOut) != 0;

    /// <summary>
    ///     Gets a value indicating whether the glyph box lies entirely outside the page's crop box
    ///     (<see cref="PdfHiddenReasons.OutsideCropBox"/>).
    /// </summary>
    public bool IsOutsideCropBox => (HiddenReasons & PdfHiddenReasons.OutsideCropBox) != 0;

    /// <summary>
    ///     Gets a value indicating whether the glyph is in optional content that is off
    ///     (<see cref="PdfHiddenReasons.OptionalContentHidden"/>).
    /// </summary>
    public bool IsOptionalContentHidden => (HiddenReasons & PdfHiddenReasons.OptionalContentHidden) != 0;

    /// <summary>
    ///     Gets a value indicating whether the font writes vertically.
    /// </summary>
    public bool IsVertical { get; internal init; }

    /// <summary>
    ///     Gets the fill color in effect, as the content states it.
    /// </summary>
    public PdfColorState FillColor { get; internal init; } = PdfColorState.Initial;

    /// <summary>
    ///     Gets the stroke color in effect, as the content states it.
    /// </summary>
    public PdfColorState StrokeColor { get; internal init; } = PdfColorState.Initial;

    /// <summary>
    ///     Gets the innermost marked-content sequence the glyph lies in, or null.
    /// </summary>
    public PdfMarkedContent? MarkedContent { get; internal init; }

    /// <summary>
    ///     Gets the kind of content the letter belongs to, taken from the innermost <c>/Artifact</c> marked-content
    ///     sequence that encloses the glyph: <see cref="PdfContentKinds.Body"/> when there is none.
    /// </summary>
    /// <remarks>
    ///     Always one single value of <see cref="PdfContentKinds"/>, never <see cref="PdfContentKinds.None"/>, whether or
    ///     not <see cref="PdfTextExtractionOptions.ContentKinds"/> restricted the extraction. A file without
    ///     <c>/Artifact</c> sequences (an untagged file) has only <see cref="PdfContentKinds.Body"/> letters.
    /// </remarks>
    public PdfContentKinds ContentKind { get; internal init; } = PdfContentKinds.Body;

    /// <summary>
    ///     Gets the marked-content identifier (<c>/MCID</c>) of the innermost enclosing sequence that has one, which
    ///     links the glyph to the structure tree; null when none has.
    /// </summary>
    public int? Mcid => MarkedContent?.NearestMcid;

    /// <summary>
    ///     Gets the tags of the marked-content sequences the glyph lies in, from the outermost to the innermost (for
    ///     example <c>/P</c>, <c>/Span</c>); empty when none.
    /// </summary>
    public IReadOnlyList<PdfName> MarkedContentTags
    {
        get
        {
            var tags = new PdfName[MarkedContent?.Depth ?? 0];
            for (var node = MarkedContent; node is not null; node = node.Parent)
            {
                tags[node.Depth - 1] = node.Tag;
            }

            return tags;
        }
    }

    /// <summary>
    ///     Gets the replacement text of the outermost enclosing marked-content sequence with an <c>/ActualText</c>
    ///     entry, or null when the glyph lies in none.
    /// </summary>
    public string? ActualText { get; internal init; }

    /// <summary>
    ///     Gets the zero-based number of that sequence among the replacement-text sequences of the extraction, so that
    ///     the letters of one span can be told apart from those of the next; null when <see cref="ActualText"/> is null.
    /// </summary>
    public int? ActualTextSpan { get; internal init; }

    /// <summary>
    ///     Gets where the text-showing operation is: for glyphs on the page itself, its index in
    ///     <see cref="PdfPage.GetContentOperations(long?)"/>; for glyphs in a form XObject, the form's scope and the index
    ///     in its operations.
    /// </summary>
    public PdfContentLocation Location { get; internal init; }

    /// <summary>
    ///     Gets the zero-based index of the glyph among the glyphs of its operation.
    /// </summary>
    public int IndexInOperation { get; internal init; }

    /// <summary>
    ///     Gets the annotation whose appearance stream drew the glyph, or null for a glyph of the page's own content.
    ///     Only set when <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> selected the annotation's kind.
    /// </summary>
    /// <remarks>
    ///     For such a letter <see cref="Location"/> is inside the appearance stream (a scope without a page), and the
    ///     marked content and <see cref="Mcid"/> belong to the appearance, not to the page's structure tree.
    /// </remarks>
    public PdfAnnotation? SourceAnnotation { get; internal init; }

    /// <summary>
    ///     Gets the zero-based position of <see cref="SourceAnnotation"/> in the page's <c>/Annots</c> array, or null
    ///     for a glyph of the page's own content.
    /// </summary>
    public int? SourceAnnotationIndex { get; internal init; }

    /// <summary>
    ///     Gets the full name of the form field of the widget whose appearance drew the glyph
    ///     (<see cref="PdfFormField.FullName"/>); null for other glyphs.
    /// </summary>
    public string? SourceFieldName { get; internal init; }

    /// <summary>
    ///     Decides whether the letter lies in a region of the page, by an overlap rule.
    /// </summary>
    /// <remarks>
    ///     The glyph box (<see cref="Quad"/>) and the region are both in page space and both may be rotated; the
    ///     region is treated as a convex polygon, and a region whose corners are twisted or dented is replaced by its
    ///     axis-aligned bounds. A region without area contains no letter. See <see cref="PdfOverlapRule"/> for the
    ///     rules and their edge cases (the boundary belongs to the region).
    /// </remarks>
    /// <param name="region">The region in page space, for example one of <see cref="PdfTextMarkupAnnotation.QuadPoints"/>.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns><see langword="true"/> when the rule selects the letter.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public bool IsIn(PdfQuadrilateral region, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        PdfRegionGeometry.RequireRule(rule);
        return PdfRegionGeometry.Matches(Quad, PdfRegionGeometry.Prepare(region), rule);
    }

    /// <summary>
    ///     Decides whether the letter lies in at least one of several regions of the page, by an overlap rule.
    /// </summary>
    /// <param name="regions">The regions in page space, for example the quadrilaterals of a highlight; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns><see langword="true"/> when the rule selects the letter for some region; false for an empty list.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="regions"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public bool IsIn(IReadOnlyList<PdfQuadrilateral> regions, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        PdfRegionGeometry.RequireRule(rule);
        return PdfRegionGeometry.MatchesAny(this, PdfRegionGeometry.PrepareAll(regions), rule);
    }

    /// <summary>
    ///     Describes the letter, for diagnostics.
    /// </summary>
    /// <returns>The text and the page-space bounds, for example <c>'A' [72 698.2 80.7 709.6]</c>.</returns>
    public override string ToString() => $"'{Text}' {Bounds}";
}

## Extraction

![Extraction Structure](ExtractionView.svg)

### Overview

The `Extraction` subsystem extracts what a page shows: its text as positioned letters and as plain text in content
order, and the images it draws. Both extractors are content devices (`PdfContentDevice` subclasses) that a
`PdfContentInterpreter` runs over a page; a static `Extract` does both steps, and an application that needs other
events in the same pass runs the page with its own interpreter and asks the extractor for its result. Both also tell
which of the glyphs and images they find a reader does not see (invisible text, text in layers that are off, clipped
or off-page content), because text extracted from such content can mislead whoever reads the text. On request, the text
extractor also reads the text of annotations from their appearance streams.

The subsystem lives in the `Extraction/` source folder; every type is public and in the root namespace
`DemaConsulting.PdfKit`. It contains three units:

- **PdfTextExtractor** — the text extraction device (`PdfTextExtractor`), its letters (`PdfLetter`), its result
  (`PdfPageText`), its options (`PdfTextExtractionOptions`), and the diagnostics types both extractors share
  (`PdfIssue` with `PdfIssueKind` and `PdfIssueSeverity`, in the `Foundation` folder; the internal
  `ExtractionIssueMapper`), the glyph counts (`PdfTextStatistics`), the hidden content types (`PdfHiddenReasons`,
  `PdfHiddenTextHandling`, and the internal
  `ExtractionVisibility`, which the image extractor shares), and the content kinds (`PdfContentKinds` and the internal
  `ExtractionContentKind`).
- **PdfImageExtractor** — the image listing device (`PdfImageExtractor`), its page images (`PdfPageImage` with
  `PdfPageImageSource`), and its options (`PdfImageExtractionOptions`).
- **ImageFileExporter** — `PdfPageImage.TryExportFile` and its result `PdfExportedImage`: a complete JPEG, JPEG 2000,
  PNG, or TIFF file made from an image whose compressed data needs no decoding, or a stable `export.*` reason code
  (the internal `ImageFileExporter` decides and assembles through the Images subsystem's `ImageContainerMap`).

**Coordinate spaces.** Every position is given in page space, the page's default user space (y upward, crop box and
rotation not applied, the space the interpreter reports when a page runs with the identity transformation), and the
bounds are also given in display space, the page as a viewer shows it: origin at the top-left corner of the cropped and
rotated page, x to the right, y downward (`PdfPage.DisplayTransform`, see *PdfPage*). `/UserUnit` is not applied (the
display stays in default user space units; `PdfPage.UserUnit` and `PdfPage.GetDisplayTransform(true)` give the scaled
variant).

**Boundary.** Pixels are never decoded and colors never converted: image data is given as stored and decoded only
through the general-purpose filters, so a JPEG comes back as the JPEG file. Letters are not grouped into words or
lines, no spaces or line breaks are inserted, and nothing is reordered: that is layout analysis, a later step. Glyph
boxes are estimated from the font's metrics (the interpreter's), not from glyph outlines. Replacement text from the
structure tree is not applied (marked-content `/ActualText` is).

### Interfaces

**PdfTextExtractor**: the text extraction device.

- *Type*: Public sealed class deriving from `PdfContentDevice`.
- *Role*: Provider, consumed by applications.
- *Contract*: `Extract(PdfPage, PdfTextExtractionOptions?)` returns a `PdfPageText`; the constructor
  `PdfTextExtractor(PdfPage, PdfTextExtractionOptions?)` and `GetResult()` let a caller run the page itself.
  `Extract(PdfPage, PdfTextExtractionOptions?, CancellationToken)` honors a cancellation token. `PdfPageText` has
  `Letters` (read-only list of `PdfLetter`), `Text`, `IsTruncated`, `Issues` (read-only list of `PdfIssue`), and
  `Statistics` (a `PdfTextStatistics`). `PdfLetter` is an immutable record of the letter's text, codes, font, sizes,
  geometry, rendering mode, colors, marked content, replacement text, and location, with `HasUnicode`.
  `PdfTextExtractionOptions` has `IncludeInvisibleText` (true), `UnmappedCharacter` (U+FFFD), `ApplyActualText` (true),
  `MaxTextLength` (16,000,000), `MaxIssues` (1,000), `HiddenText` (a `PdfHiddenTextHandling`: `Include` by default,
  `Mark`, `Exclude`), and `OptionalContent` (a `PdfOptionalContentContext`, null for viewing). `PdfLetter` also has
  `HiddenReasons` (a `PdfHiddenReasons` flags value), `IsHidden` (a definite reason), `IsVisibilityUndetermined`
  (only undetermined reasons), `IsClippedOut`, `IsOutsideCropBox`,
  `IsOptionalContentHidden`, and `VisibleFraction`, and `PdfTextExtractionOptions.MinimumVisibleFontSize` (1 point) sets
  the size below which text is `BelowMinimumSize` (measured on the rendered glyph: the smaller of its horizontal and
  vertical em sizes) and `MinimumContrast` (a WCAG contrast ratio, 1.1; 1 turns it off) the contrast with its background
  below which text is `LowContrast`; `PdfTextStatistics` has `HiddenGlyphCount` and `HiddenGlyphReasonCounts` (definite
  hidden text) and `UndeterminedGlyphCount` and `UndeterminedGlyphReasonCounts` (text of undetermined visibility).
  `PdfTextExtractionOptions.AnnotationAppearances` (a `PdfAnnotationAppearanceKinds` flags value, `None` by default)
  opts in to the text of annotations: `PdfLetter` has `SourceAnnotation`, `SourceAnnotationIndex`, and
  `SourceFieldName`, `PdfPageText.AnnotationTexts` lists a `PdfAnnotationText` per annotation, and
  `PdfTextExtractor.ExtractAnnotationAppearances` runs the annotation pass alone. Text under a region:
  `PdfPageText.GetLettersIn` and `GetTextIn` (a quadrilateral, several, or a display-space rectangle; a page-space
  `PdfRectangle` converts implicitly to a quadrilateral) and `PdfLetter.IsIn`, by a `PdfOverlapRule` (`Center` by
  default, `HalfArea`, `Any`, `Contained`). Content kinds: `PdfLetter.ContentKind` (a single `PdfContentKinds` value,
  `Body` or the kind of the innermost `/Artifact` sequence), `PdfTextExtractionOptions.ContentKinds` (a
  `PdfContentKinds` flags value, `All` by default), and the views `PdfPageText.GetLetters(PdfContentKinds)` and
  `GetText(PdfContentKinds)`.
- *Constraints*: Never throws for malformed content (what can be read is extracted and what went wrong is reported in
  `Issues`); `ArgumentNullException`, `ArgumentException`, and `ArgumentOutOfRangeException` for invalid arguments,
  `ObjectDisposedException` when the document is disposed, and `OperationCanceledException` (no result) when the token
  is cancelled. One extractor per page and run; not thread-safe (tokens are).

**PdfIssue**: one problem found while extracting.

- *Type*: Public sealed record with the non-exhaustive enumerations `PdfIssueKind` and
  `PdfIssueSeverity` (`Information`, `Warning`, `Error`).
- *Role*: Provider, consumed by applications and by the Structure subsystem.
- *Contract*: `Kind`, `Severity`, and `Message`, and the optional `Code` (a stable `PdfErrorCodes` constant, derived
  from the kind unless set), `PageIndex`, `Location`, `FontResourceName`,
  `FontName`, `ObjectId`, `LimitName`, `LimitValue`, `Count`, and the open-ended `Context` dictionary (the key `source`
  names the original content or structure issue kind). The kind values are explicit and never renumbered; consumers
  tolerate kinds they do not know.
- *Constraints*: Immutable; safe to keep after the run.

**PdfImageExtractor**: the image listing device.

- *Type*: Public sealed class deriving from `PdfContentDevice`.
- *Role*: Provider, consumed by applications.
- *Contract*: `Extract(PdfPage, PdfImageExtractionOptions? = null, CancellationToken = default)` returns a read-only
  list of `PdfPageImage`; the constructor and `GetResult()` let a caller run the page itself, after which `Issues` holds
  the extraction issues of the content. The trailing optional `CancellationToken` is honored. `PdfPageImage` gives the
  source, names, dictionary, parameters, masks, decode array, component count, rendering intent, data, placement,
  bounds, location, and marked content, and `Decode()`. `PdfImageExtractionOptions` has `IncludeUndrawnImages` (false)
  and `OptionalContent` (null, viewing). `PdfPageImage` also has `HiddenReasons`, `IsHidden`, `IsClippedOut`,
  `IsOutsideCropBox`, `IsOptionalContentHidden`, and `VisibleFraction` (0 to 1; the same axis-aligned approximation as
  `PdfLetter.VisibleFraction`, 1 for an undrawn image); images are always listed, hidden or not.
- *Constraints*: As for the text extractor; `PdfPageImage.Decode` throws `PdfFormatException` or
  `PdfUnsupportedFeatureException` for data that cannot be decoded (undecodable images are not reported as issues);
  an unusable `/Decode` array is an `ImageDefect` warning in `Issues` and `DecodeArray` is null.

**PdfPageImage.TryExportFile**: the lossless export of an extracted image to a file.

- *Type*: Public instance method `bool TryExportFile(out PdfExportedImage? file, out string? reason, CancellationToken
  cancellationToken = default)` of `PdfPageImage`
  (a partial class); `PdfExportedImage` is a public sealed record with `Data` (`ReadOnlyMemory<byte>`), `MediaType`,
  and `Extension`.
- *Role*: Provider, consumed by applications that write embedded images to files (for example DocDown).
- *Contract*: Returns a complete JPEG, JPEG 2000, PNG, or TIFF file when the image's compressed data needs no decoding,
  and otherwise false with the `PdfErrorCodes.Export*` constant of the reason. The container mapping is documented in
  *ImageContainerMap* (Images subsystem) and in the user guide.
- *Constraints*: Never throws for malformed data (`export.invalid-data`); `ObjectDisposedException` when the document is
  disposed and a reference must be resolved; `OperationCanceledException` when the token is canceled (a canceled call
  is never a refusal reason). Thread safety as `PdfPageImage` (immutable; not thread-safe while the
  document changes).

**Consumed interfaces**:

- `ImageContainerMap`, `JpegReader`, `PngReader`, and `RawImageEncoder` (Images subsystem), and `FilterPipeline`
  (Filters subsystem) for the export.
- `PdfContentInterpreter`, `PdfContentDevice`, and the events `PdfGlyphEvent`, `PdfImageEvent`,
  `PdfMarkedContentEvent`, and `PdfContentScopeEvent` with `PdfContentScope`, `PdfContentLocation`,
  `PdfMarkedContent`, `PdfGraphicsState`, and `PdfColorState` (Interpretation subsystem), and the issues they
  report (`PdfContentIssue`, `PdfContentIssueKind`, Content subsystem).
- `PdfPage` (`DisplayTransform`, `Resources`, the internal `Resolver`), `PdfRectangle`, `PdfQuadrilateral`, and
  `PdfDisplayRectangle` (Document subsystem), and the annotations of a page with `PdfAnnotation.GetAppearance`,
  `PdfAnnotation.IsOptionalContentVisible`, and the form (`PdfDocument.Form`) for annotation text.
- `PdfDocumentFont` (Fonts subsystem) — the font of a letter, and the resources of Type 3 glyph procedures.
- `PdfMatrix` (Content subsystem), and the object model with `PdfStream.Decode` (Objects subsystem, through Filters).

### Design

**Text.** For each glyph event the text extractor skips glyphs inside Type 3 glyph procedures (the scope chain holds a
`Type3Glyph` scope) and, when asked, invisible glyphs; it builds a `PdfLetter` from the event (display bounds through
the page's display transformation, captured once per extractor) and appends the letter's text, or the unmapped-character
text, to the plain text. Marked-content begin and end events outside Type 3 glyph procedures track the outermost
sequence with a string `/ActualText`:
its letters report the replacement and the span's number, and the plain text receives the replacement once, at the
span's first extracted letter, or when the span ends if it extracted none.

**Diagnostics.** Extraction never fails for malformed content, so it says what it could not do. Both extractors map the
interpreter's content issues with one `ExtractionIssueMapper` (the table is in *PdfTextExtractor*), so the text pass and
the image pass of a page describe a defect in the same way. The text extractor adds what only it can see: every warning
of every font the page shows (once per font and page, also when a shared interpreter loaded the font earlier), one
`UnmappedGlyphs` summary per font with a count and the reason from `PdfDocumentFont.GetUnmappedReason()`, and a
`LimitReached` issue naming `MaxTextLength` when the text limit truncates the page. The issues are bounded by
`PdfTextExtractionOptions.MaxIssues` (1,000): when the budget is spent, further issues are dropped and one
`IssueLimitReached` issue is added, except that `LimitReached` issues are always kept, so a truncated result
(`IsTruncated`) always has an issue that names the limit. The image extractor is bounded by the interpreter's
`MaxIssues` and does not report fonts or undecodable images (image data is never decoded). A letter whose font gives no
text has `Text` null (`HasUnicode` false) and counts in `Statistics.UnmappedGlyphCount`, unless an applied `/ActualText`
supplies the text; a glyph mapped to an empty string is known to be no text and is not unmapped.

**Text quality.** A glyph whose text is a private use character (`PdfLetter.IsPrivateUse`) is as little readable as an
unmapped glyph, so it is counted in `PdfPageText.Statistics.PrivateUseCount` under the same rule (an applied
`/ActualText` covers it) and summarized per font by an information issue of kind `PrivateUseCharacters`. Cleaning the
text is opt in: `PdfTextExtractionOptions.ExpandLigatures` and `UnicodeNormalization` (`None`, `NFC`, `NFKC`) rewrite
`PdfPageText.Text` with the public `PdfTextNormalizer` and leave the letters, the annotation texts, the text limit, and
the default output unchanged.

**Hidden content.** Text a reader does not see is still returned by every text extractor, which makes it an injection
vector for programs that read the text (a language model, for example) as well as the normal home of the text layer of
a scanned page. Each glyph and each drawn image is classified with the same rules (`ExtractionVisibility.Classify`) into
`PdfHiddenReasons` flags from the interpreter's event and the page: `InvisibleRenderMode` (rendering mode 3, or 7 for
clip only), `Transparent` (alpha 0 of every channel the glyph paints: fill alpha for modes 0 and 4, stroke alpha for 1
and 5, both for 2 and 6; images use the fill alpha), `ClippedOut` (the glyph or image box is entirely outside the clip
bounds of its state), `OutsideCropBox` (entirely outside `PdfPage.CropBox`, compared in page space, which is the space
extraction uses; touching counts as inside), `OptionalContentHidden` (the event's `IsOptionalContentHidden`), and
`ZeroSize` (a point size of zero, or an image placement with no area). The reasons are conservative and computed for
every letter, whatever the handling.

**Definite and undetermined.** The reasons fall into two categories, which the masks `PdfHiddenReasons.Definite` and
`PdfHiddenReasons.Undetermined` name (every single reason is in exactly one; `None` is in neither). A **definite**
reason means PdfKit evaluated the content and the glyph is not visible whatever a renderer does: `InvisibleRenderMode`,
`Transparent`, `ClippedOut`, `OutsideCropBox`, `OptionalContentHidden`, `ZeroSize`, `SameColorAsBackground`,
`LowContrast`, `BelowMinimumSize`, `Occluded`, and `GlyphDrawsNothing`. An **undetermined** reason means PdfKit cannot
decide from the content alone: `SoftMasked`, `BlendModeUnevaluated`, and `BackdropUnknown`. Undetermined means PdfKit
cannot decide from the content alone; render the page to check. The reason for the split is the consumer that renders
each page and inspects it visually: when PdfKit cannot tell whether text is visible it says undetermined, not hidden,
so that consumer can route the page to rendering and nothing visible is dropped. `PdfLetter.IsHidden` is true for a
definite reason only; `PdfLetter.IsVisibilityUndetermined` is true when there is an undetermined reason and no
definite one, so the two never hold together. A glyph with a definite and an undetermined reason is hidden, keeps all
its flags in `HiddenReasons`, and is counted once, as hidden: the verdict stands whatever a renderer does, because an
unevaluated mask or backdrop cannot make a clipped, tiny, transparent, or covered glyph visible. To keep the flags
meaningful, `ClassifyHeuristic` adds neither `BackdropUnknown` nor `BlendModeUnevaluated` to a glyph that already has a
definite reason (`SoftMasked` is an independent state flag and is always computed). No new `PdfIssueKind` exists:
undetermined text is not a defect of the file, so the page-level signal is the statistics, not an issue.

Eight **heuristic** reasons complete the flags (values 64 to 8192). They
are documented heuristics, never certain, and they favor misses over false positives.

*Background colors.* `SameColorAsBackground` (text only) compares the color the glyph shows with its background. The
background is the paint that covers the largest share of the glyph box, from the paint recorded so far
(`PaintTracker.FindBackdrop`, in `PaintTracker.Backdrop.cs`): the overlapping records are read newest first (down to a
fill that contains the whole box, beneath which older paint cannot show), and each fill counts for the part of the box
that newer fills do not cover (the exact area of a union of rectangles, `RectangleUnion`). Opaque solid fills of a known
color are grouped by color, and where no fill covers the box the page's white shows. Paint of an unknown color (an
image, a shading, a pattern, a curved or rotated or translucent fill, a Type 3 glyph's paint) that covers more than a
tenth of the box (`UnknownShareLimit`) makes the background unknown, which never matches; a smaller sliver is ignored.
Otherwise the page or color with the largest share is the background if that share is more than half of the box (a tie
or a plurality at or below half is unknown), so a glyph mostly on a fill is compared with the fill, and with a full
tracker a page background is unknown. A stroke has no recorded color, so it is never a background and never a cover: the
area it paints inside the box is summed (exact for the thin strips and rings that a stroked line or rectangle is
recorded as; for a curve, a diagonal, or more than 32 parts, an estimate: the line width times the length of the path
inside the box widened by half the width, `StrokeEstimate`, and for a path of more than 16 pieces its density, or the
whole bounds when the line is wider than 2 points), and when the total is more than half of the box (`StrokeShareLimit`)
the background is unknown, while a thinner stroke (a hairline crossing the text, a hairline box, the rules of a ruled
table cell) is ignored, so glyphs there see what lies behind the shape (`SameColorAsBackground` for white text on the
white page). Strokes older than a fill that contains the whole box lie beneath it and do not count. The work is bounded
by the probe bound of the tracker, at most 16 fills per query, and a constant number of strokes. Both colors are
converted to **sRGB** before they are compared (`ExtractionColors`, `ColorConversions`): DeviceGray, DeviceRGB,
DeviceCMYK as `(1 − c)(1 − k)`, CalGray, CalRGB, and Lab through CIE XYZ with the space's gamma, matrix, white point,
and range (adapted to the D65 white of sRGB by scaling X, Y, and Z; the black point is ignored), ICC based through its
`/Alternate` space when it has one with `/N` components, else by `/N` (a profile with a `/Range` other than 0 to 1 is
unknown), indexed through its palette (`TryToAlternate`) and the base space, and separation and DeviceN through the tint
transform to the alternate space (`TryToAlternate`); when the transform cannot be evaluated, tints that are all 0 (no
ink) are the white of the paper, and a colorant named `None` (or DeviceN of only `None`) paints nothing, so it matches
any known background, and a fill or stroke in it is not recorded as paint (the background behind it stays as it was). A
pattern, a space the resources do not define, a damaged space, and any color that cannot be converted are unknown and
never match; nesting is bounded (4 levels). The match is every sRGB channel within 0.03
(`ExtractionVisibility.ColorTolerance`, about 8 of 255 levels, with a slack of 1e-9 for floating-point rounding, so 0.97
gray on white matches) after the color is composited over the background under the blend mode with its constant alpha
(`ca` for fill, `CA` for stroke); stroke-only modes use the stroke color and fill-and-stroke needs both. The check is
skipped for a glyph that already has a certain reason.

*Blend modes.* `BlendModes` (`BlendModes.cs`) evaluates the blend mode of the graphics state on the two known colors
(`ResolvedColor.Over(background, alpha, mode)`): `TryResolve` reads the raw `/BM` value (a name, matched
case-sensitively against the sixteen names of ISO 32000-2 §11.3.5, `Compatible` being Normal; an array uses its first
recognized name), `Blend` applies the formula of the mode (the twelve separable modes per channel, with the edge cases
of ColorDodge and ColorBurn and `D(x)` of SoftLight; Overlay as HardLight with the arguments swapped; Hue, Saturation,
Color, and Luminosity through `Lum`, `Sat`, `ClipColor`, `SetLum`, and `SetSat`), and the result is
`(1 − α) × Cb + α × B(Cb, Cs)` for an opaque backdrop. Normal gives the plain alpha composite as before. The composite
replaces the glyph color in the checks, so white text under Multiply and black text under Screen, Lighten, Difference,
Exclusion, or ColorDodge on white are the color of the page. A mode whose name is not recognized, or any mode other than
Normal over a background that is not known, gives `BlendModeUnevaluated` (undetermined: the glyph may be visible, so it
is not hidden, is kept by `Exclude`, and is counted as undetermined; it is not given to a glyph that has a definite
reason). Soft masks (`SoftMasked`, also undetermined) and text in a Type 3 procedure are not evaluated.

*Transparency groups.* A form with `/Group << /S /Transparency >>` is composited as a whole, and the interpreter starts
its content with alpha 1, Normal, and no soft mask (`ResetGroupTransparency`), so the glyphs inside carry none of what
the group was painted with. `PaintTracker.BeginContent` therefore reads the invoking state of the scope event and keeps
a `GroupEffect` (`Group`: blend mode, fill and stroke alpha, an unevaluated flag) that `ClassifyBackground` applies to
the glyph as if it were painted directly: the alphas multiply (`ca` and `CA` of the group times the glyph's own), and a
non-Normal group mode is the glyph's mode. That is exact for a glyph in a group of any kind, because the group result
is the glyph's color with the product alpha, composited with the group's mode over the backdrop outside the group (a
non-isolated group removes its backdrop from its result). A group alpha of 0 shows nothing of what is inside, so it is
`SameColorAsBackground` whatever lies behind. It is marked `Unevaluated` (so the glyph gets `BlendModeUnevaluated`,
undetermined) when the group's mode name is not recognized; when a second non-Normal blend takes part (an enclosing
non-Normal group, or a mode the glyph sets itself, which cannot be combined without the group's content); when the group
is a knockout group; and when an enclosing form is an isolated or knockout group (the blend is then against that
group's content, not against what the tracker records). A Normal group only multiplies the alphas, and a Normal group
inside a non-Normal one, or a non-Normal group inside a Normal one that is neither isolated nor knockout, is evaluated.
A backdrop that is not known gives `BlendModeUnevaluated` for a group mode as for a glyph's own. The soft mask of a
group is `SoftMasked` through `InSoftMaskedGroup`, as before. If `ResetGroupTransparency` is off, the glyphs carry
the invoking values themselves and the group adds nothing (the tracker checks that the state inside was reset). The
cost is a constant per form: one frame field saved and restored, no per-glyph work beyond two multiplications.
Text in a Type 3 procedure is not evaluated.

`LowContrast` (text only) covers the band beyond that tolerance: when the background is known under the same rules and
the colors (the composite of the glyph color over the background under the blend mode) are not within the tolerance,
the WCAG 2.x contrast ratio `(L1 + 0.05) / (L2 + 0.05)` of the relative
luminances of the two sRGB colors (`ColorConversions.RelativeLuminance`) below
`PdfTextExtractionOptions.MinimumContrast` (default **1.1**; 1 turns it off; 1 to 21) gives the reason. The reasons are
exclusive: a glyph that matches within the tolerance has `SameColorAsBackground` only, and with fill and stroke the
weakest channel decides (both channels must be low contrast for `LowContrast`, both the same color for
`SameColorAsBackground`). On white the default flags gray from 0.957 up to the tolerance edge (0.96 gray has ratio 1.09,
and is flagged; 0.95 has 1.12, and is not); 0.85 gray (ratio 1.42), light watermark text, is not.

*Unknown backdrop.* Where the background is unknown the two checks above cannot decide, and white or black text over
a picture is a way to hide text that PdfKit cannot see through. `BackdropUnknown` (text only, undetermined) is given
when (1) the glyph has no definite reason, (2) it paints, (3) the blend mode is Normal and recognized (other modes keep
`BlendModeUnevaluated`), (4) `FindBackdrop` returned unknown for any cause (an image, shading, curve, rotated, or
translucent paint over more than a tenth of the box, which is the unchanged guard `UnknownShareLimit`; strokes over
more than half of the box; no paint above half of the box; more than 16 fills; the probe bound; and a tracker that
overflowed its 4,096 paints, which closes the bypass of flooding the page so that white on white falls back to "no
reason"), and (5) every channel the glyph paints has an **extreme** sRGB color: all three channels at least 0.9 (near
white) or all at most 0.1 (near black), `ExtractionVisibility.ExtremeColorLimit`. Fill and stroke text needs both
painted channels extreme (the weakest-channel rule); a pattern or an unconvertible color is not a candidate (it never
matches), and the `None` colorant is (undetermined rather than a wrong definite). The paint color is judged, not its
composite with the alpha. The reason for the color rule is that hiding text over a picture or shape that PdfKit cannot
see requires the white (or black) of a white (or dark) region; colored and mid-tone text matches a random backdrop
region only by luck, so ordinary captions and credits in color are not flagged. The test is two comparisons per channel
on the unknown outcome of a query that is made anyway, so it adds no tracker work. Limits: mid-tone text over a mid-tone
backdrop, a sliver under the 10 % guard, and the band edges at 0.9 and 0.1 are not flagged; black or white body text on
a photo, on a curved, rotated, or translucent fill, under a thick rule, or on a page over the paint limit is flagged
though it is visible, and the cost is one rendered page.

*Covers.* `Occluded` (text and images) needs one later paint whose axis-aligned region contains the whole box of the
glyph or the bounds of the image: an opaque solid fill (one axis-aligned rectangle, constant alpha 1, Normal blend mode,
no soft mask, outside translucent or soft-masked groups, inside only rectangular clips, so that its region is the
rectangle within the clip bounds) or an opaque image (axis-aligned outline, no `/SMask`, `/Mask`, or `/SMaskInData`, not
a stencil, same conditions). Because it is known only after the later content ran, it is decided in `GetResult` over the
letters' recorded paint position (`FindLate`, a snapshot: repeated reads agree and the extractor's state is not
changed); with `Exclude` the late letters and their text pieces (and a replacement text whose letters are all gone) are
then removed from the result. A late decision can turn a letter of undetermined visibility into a hidden one (a
soft-masked letter that a later box covers): the snapshot recount then moves it from the undetermined tally to the
hidden tally, subtracting its flags from `UndeterminedGlyphReasonCounts` and adding its flags to
`HiddenGlyphReasonCounts`. A late definite reason takes `BackdropUnknown` and `BlendModeUnevaluated` off the letter, as
the check at once never gives them next to a definite reason (`SoftMasked` stays, as it does there), so such a letter
ends with `Occluded` only; letters of undetermined visibility are never in the list of letters `Exclude` drops.
Annotation appearance paint is not recorded and annotation letters are never occluded. For
images, `PdfPageImage.VisibleFraction` also takes off the area the later covers cover (`GetUncoveredFraction`, see the
paint tracker below).

*Other reasons.* `SoftMasked` (text only, undetermined) is set when the state has a soft mask, or the transparency
group the glyph is
in was drawn with one (the mask is not evaluated; most soft masks are shadows and fades that leave text readable, so the
glyph is not hidden, but PdfKit cannot say so). `BelowMinimumSize` (text only) measures the glyph as rendered, from
its text rendering matrix `[Tfs × Th 0 0 Tfs 0 Trise] × Tm × CTM`: the vertical em size is the length of the matrix's
vertical unit vector (`PointSize`, the font size scaled by everything), the horizontal em size is the length of the
horizontal unit vector (the font size times `Tz` as a fraction of 100, times the horizontal scale of `Tm` and the CTM,
in any rotation); `Tc` and `Tw` do not count, and neither does the glyph's advance width, so a condensed font at an
ordinary size is not flagged. It is set when the vertical size is above zero (zero is `ZeroSize`) and the smaller of the
two sizes is below `PdfTextExtractionOptions.MinimumVisibleFontSize` (default 1 point; 0 turns it off): 12-point text at
`10 Tz` (1.2 points) is flagged with a minimum of 3, at `25 Tz` (exactly 3) and above it is not. There is one measure
and one option; no separate width threshold exists.
`GlyphDrawsNothing` (text only; exempt: text of white space, control, format, or combining mark characters only) is set
for a glyph that draws nothing: an embedded font's glyph with an empty outline (`PdfDocumentFont.IsGlyphOutlineEmpty`: a
TrueType glyph with no `glyf` data or no contours, a CFF charstring with no line, curve, subroutine call, or accent
composition; the outline is never drawn, and the answer is remembered per font and glyph), or a Type 3 glyph whose glyph
procedure was interpreted and painted nothing visible. The latter is decided while the procedure runs: the extractor
watches the procedure's scope (`BeginContent` and `EndContent`) and its paint events, a path counts when it has a fill
with an area (not a path of collinear points) or a stroke with a segment, an image when not degenerate, a shading when
the clip has an area, text when it paints and is not clipped out (whatever its Unicode value, except a glyph of an
embedded font with no outline), always inside the clip, in visible optional content, and with an alpha above zero for
the channel painted; a glyph is watched only when it is shown where its paint can show (not in hidden optional content,
an empty clip, or outside the clip), so a hidden first occurrence never gives a verdict for visible ones; the verdict is
remembered per font, code, and alpha context (at most 8,192 verdicts), so every later occurrence is flagged as it is
shown, and the first one is added by `FindLate` when the result is read (a run stopped by a limit proves nothing).
Partly clipped or partly off-page text is not hidden; `PdfLetter.VisibleFraction` is the fraction of the glyph's
page-space box inside the crop box and the clip bounds (1 for a zero-area box inside both regions).

**Paint tracker.** `PaintTracker` (internal, partial: the backdrop query is in `PaintTracker.Backdrop.cs`) records, in
paint order and in page space, up to 4,096 paints: opaque solid rectangles and opaque images (covers and known
backgrounds) and everything else as unknown paints over their bounds (shadings over the clip; everything inside a Type 3
procedure; paths in hidden optional content or outside the clip are not recorded), and a stroke as paint of an
unrecorded color that is never a cover (one ring or strip per part of axis-aligned lines and rectangles, at most 32
parts, with its exact painted area, else one record over its bounds widened by half the line width times the miter limit
with the estimate described above). It mirrors the state stack (`SaveState`, `RestoreState`, `BeginContent`,
`EndContent`) to know whether the clip in effect is exactly rectangular, whether an enclosing group was drawn
translucent or soft masked, and the `GroupEffect` of the enclosing transparency groups (blend mode and alphas, see
*Transparency groups* above; one small struct per frame, restored at the end of the form). Records are indexed by a 16 ×
16 grid over the crop box; a record over more than 16 cells goes to a list of at most 64 large records; a query reads
the large list and the cells of the glyph box (at most 16 cells, else unknown), newest first, and examines at most 64
records of each list, answering "unknown" or "not occluded" when that does not decide it (a backdrop query stops a list
at a fill that contains the whole box). The work of a query is therefore bounded by a constant (`Probes` counts it),
recording costs the cells a record covers, and memory is bounded by the cap. When the 4,096th record is exceeded, later
paint is dropped and every later background query answers unknown, also where an earlier solid fill lies (a dropped
paint may cover it, so that a dropped fill never turns into a false white-on-white or a stale same color); occlusion by
dropped paint is missed, which can only leave a glyph visible, never hide one. The `/BM` entry is read in one place,
`BlendModes.TryResolve` (a name, or the first recognized name of an array); the tracker's opacity test (`IsNormalBlend`)
uses it, so an opaque fill or image painted under `[/Normal]` or `[/Unknown /Normal]` is a cover and a known background
like one painted under `/Normal`, and a mode that is not recognized is not Normal. The coverage query of an image
(`GetUncoveredFraction`) collects the later opaque records that overlap the image's visible part, newest first, from the
large list and the cells it spans, examining at most 512 records and combining at most 64 rectangles, and computes the
exact area of their union by a sweep over the distinct x edges (`RectangleUnion`); what is not examined is not counted,
so the visible fraction is too large, never too small.

The `PdfTextExtractionOptions.OptionalContent` context is passed to
the interpreter the static `Extract` methods create (a caller with its own interpreter sets it in the interpreter's
options).

The text extractor tallies each definitely hidden glyph (`Statistics.HiddenGlyphCount`, and once per single flag of the
glyph, undetermined co-flags included, in `Statistics.HiddenGlyphReasonCounts`) and each glyph of undetermined
visibility (`Statistics.UndeterminedGlyphCount`, and once per undetermined flag in
`Statistics.UndeterminedGlyphReasonCounts`; a glyph is in exactly one of hidden, undetermined, or clean) after the
glyphs that `IncludeInvisibleText` dropped and after the text limit truncated the page are left out, and applies
`HiddenText`: `Include` (the default) keeps the letters and adds nothing, so that the text, letters, and issues are
those of the page's content alone; `Mark` also adds one `HiddenText` warning per page that has hidden glyphs (never for
undetermined ones only), with the number of glyphs, the count per reason in `Context`, and the page index, worded "page
N contains K invisible characters (likely an OCR text layer)" when glyphs hidden by rendering mode are at least half of
the glyphs seen (a heuristic, since a scanned page's text layer is invisible by rendering mode while ordinary pages
rarely hide most of their text that way), and otherwise by listing the reasons; `Exclude` also leaves the hidden letters
(definite reasons only; letters of undetermined visibility are always kept) out of the letters and the text, does not
charge them to `MaxTextLength`, still counts them, and says in the issue that they were excluded. Excluding must not
bring the text back through replacement text: a replacement-text span is not opened inside optional content that is off,
and a span from which a hidden letter was excluded is not written at its end. The summary issue counts against the issue
budget like the other summaries.

**Annotation text.** The text of a filled-in form field, a free text note, or a stamp is drawn by the annotation's
appearance stream (ISO 32000-2 §12.5.5), not by the page's content, so a page's default text does not hold it. With
`PdfTextExtractionOptions.AnnotationAppearances` the text extractor runs, after the page, the normal appearance of each
annotation of a selected kind (widgets, free text, stamps, other subtypes; popups never) with the same interpreter and
the appearance's fit matrix as the initial transformation, so the glyphs lie in the annotation's rectangle; each letter
is tagged with its annotation (`SourceAnnotation`, `SourceAnnotationIndex`) and, for a widget, its field
(`SourceFieldName`); and each annotation that showed text is listed in `PdfPageText.AnnotationTexts` and has a line of
its own after the page's text. Annotations a viewer does not show (the `Hidden` or `NoView` flag, `/OC` off in the
options' context) are skipped and counted in one `AnnotationAppearance` information issue; a widget with no usable
appearance, or whose form says its appearances are stale (`NeedAppearances`), reports the value of its text or choice
field instead (source `FormValue`, no letters, never for a password field). The pass shares `MaxTextLength` and
`MaxIssues` with the page, examines at most 10,000 annotations, and isolates a defect of one appearance. The default
(`None`) runs nothing, so default results are those of the page's content alone. Letters from appearances are an opt-in
addition after the page's letters, so consumers that map letters to the page's structure tree (marked-content
identifiers) must ignore letters that have a `SourceAnnotation`.

**Text under a region.** Quoting what a highlight marks and labeling what a link covers needs the letters inside
quadrilaterals that may be rotated. `PdfPageText.GetLettersIn`/`GetTextIn` and `PdfLetter.IsIn` test each letter's glyph
box (a quadrilateral in page space) against the region by a `PdfOverlapRule`: `Center` (the default; the box's center
is in the region, the boundary included), `HalfArea` (at least half the box's area is, from a polygon clip), `Any`
(some area is shared; touching is not), or `Contained` (all of it); the choice is configurable because the right rule
depends on how tightly the producer drew its regions, and the center rule is the default because a letter cannot be in
two regions that merely share an edge. A display-space rectangle is mapped to page space with the inverse of the page's
display transformation, so rotated pages are exact. The text joins the selected letters in content order and puts a
space at a gap or a line change (see *PdfTextExtractor*); words and reading order are the layout library's. Hidden
letters and letters from annotation appearances are not filtered by the page helpers (they carry their reasons and
`SourceAnnotation`); the annotation conveniences leave the appearance letters out.

**Content kinds.** Page furniture (running headers and footers, watermarks, layout decoration) repeats on every page and
pollutes search and language-model input, so tagging producers wrap it in `/Artifact` marked content (ISO 32000-2
§14.8.2.2) with a `/Type` (`Pagination`, `Layout`, `Page`, `Background`, `Inline`) and a `/Subtype` (`Header`, `Footer`,
`Watermark`, `PageNum`, `Bates`, ...). The text extractor classifies every glyph by the **innermost** `/Artifact`
sequence of its marked-content chain (`ExtractionContentKind`), which works for artifacts inside form XObjects, for
property lists named as page resources (the entries are resolved through the document's resolver, tolerantly), and
without `/MarkInfo` or a structure tree: no `/Artifact` in the chain is `Body`; `/Type /Pagination` (or no type)
with `/Subtype /Header`, `/Footer`, or `/Watermark` is that kind (a producer that writes only the subtype is accepted);
any other pagination artifact is `OtherPagination`; `/Type /Layout` and `/Type /Background` are `Layout` and
`Background` (a type other than `Pagination` wins over the subtype); everything else (no type and no known subtype,
`/Page`, `/Inline`, an unknown type) is `OtherArtifact`. The innermost `/Artifact` decides even when tagged content
(an MCID) lies inside it, so an artifact is never counted as body because it carries an MCID, unlike
`PdfStructureContent`, which links tagged content inside an artifact to its element. The result is cached per open
sequence when it begins, so a glyph costs one lookup. `PdfLetter.ContentKind` always holds the single kind.

`PdfTextExtractionOptions.ContentKinds` (a flags value, `All` by default, refused when `None` or with an undefined bit)
chooses the kinds that are extracted. A glyph of another kind leaves no trace, exactly like hidden text that is
excluded: it is not classified as hidden, tallied, or charged to `MaxTextLength`, its paint is still noted (so what it
covers is still decided, and the Type 3 watch sees it), and the replacement-text span that holds it does not write its
replacement at its end (the flag of the span that hidden exclusion uses), while a span opened by an excluded artifact
itself is never opened, so its `/ActualText` is neither read nor charged. With the default the new path is a single bit
test, and the output is byte for byte what extraction gave before. A file without `/Artifact` sequences has only `Body`
letters: `Body` equals the default, and an artifact kind gives nothing, with no issue. For such files the user guide
shows region extraction (`GetTextIn` on a band of the displayed page) and the header and footer detector of the Layout
package. `PdfPageText.GetLetters(kinds)` and `GetText(kinds)` view one extraction by kind (`GetText` joins like
`GetTextIn`); a region composes with them by extracting the kinds wanted and then selecting the region. Linking a
structure tree (`PdfStructureContent`) uses the options' kinds too: letters of a kind that is not chosen are in no
element and in no artifact.

**Cancellation.** The `Extract` methods pass their `CancellationToken` to the interpreter, which polls it before
the run, at the start of every content stream, and every 64 units of work (see *PdfContentInterpreter*). A cancelled
extraction throws `OperationCanceledException` and returns no partial result; cancellation is never an issue and never
swallowed. A caller that runs the page with its own interpreter passes the token to `Run` itself.

**Bounded output.** Hostile content can repeat text and images cheaply: a fan-out of forms repeats a leaf's glyphs, and
with them the text of each glyph's mapping, repeats empty marked-content spans whose replacement text is written each
time, and repeats the draws of an image with a large dictionary. The output of extraction is bounded by counts and by
per-item payloads:

- The letters are counted by the interpreter's `MaxGlyphs` (1,000,000); each letter has a fixed size apart from its
  text, which a ToUnicode mapping gives at most 256 UTF-16 code units per code (`CMap.MaxUnicodeLength`).
- The text extractor counts the text of every letter and every replacement text it reads against `MaxTextLength`
  (16,000,000 code units); when the next one would exceed it, it records no further letters or text, marks the result
  `IsTruncated` (also set when an interpreter limit stopped the run) with a `LimitReached` issue, and asks the
  interpreter to stop the run
  (`RequestStop`), since nothing more would be recorded. The outermost replacement-text sequence of every open
  sequence is remembered when the sequence begins, so neither a sequence nor a glyph walks the stack of open
  sequences.
- The drawn images are counted by the interpreter's `MaxImages` (100,000). Each listed image has a fixed size apart
  from its parameters, and the parameters of an image dictionary (with, for an inline image, the resources of the
  drawing content) are read once and shared by all its draws, the filter list included; the interpreter likewise
  expands an inline image's parameters once per operation in a run. So the image list grows with the number of draws,
  not with the size of an image's dictionary times its draws.

The parameters shared are bounded by the parsed content and the document's objects; a filter list longer than the
decoding limit of 16 filters is listed as written and refused when decoded.

**Images.** The image extractor keeps a stack of the resources of the running contents from the scope events (the
page's, a form's own or else the invoking content's, a Type 3 font's or else the invoking content's), so an inline
image's color space name resolves where it is drawn. Each image event becomes a `PdfPageImage` with its placement and
bounds in both spaces and the parameters of its dictionary, read once per dictionary (and drawing resources, for an
inline image) and shared by every draw (references resolved, unreadable entries treated as absent); drawn XObjects are
remembered by stream and object identifier. With `IncludeUndrawnImages`, `GetResult` then
walks the `/XObject` resources of the page and of the forms drawn (in the order first drawn, known forms tracked in a
set so a form run costs constant time) and adds each image stream not drawn, once.

**Image export.** `PdfPageImage.TryExportFile` decides from the image dictionary alone and never decodes a pixel. It
refuses stencil masks, soft masks, and explicit masks (a file would lose them), removes ASCII filters in front of the
one image or Flate filter, and then maps the filter to a container: `DCTDecode` to a JPEG (the stream unchanged; default
`/Decode`, or the inversion of an Adobe CMYK JPEG, whose marker the file carries too), `JPXDecode` to a JP2 file or a
codestream (unchanged), `FlateDecode` with a PNG predictor to a PNG (the stream is the `IDAT` payload; the palette is
rewritten as `PLTE`, an ICC profile recompressed as `iCCP`, a color key as `tRNS`), and `CCITTFaxDecode` to a TIFF with
one strip (unchanged). Everything else, or an image whose parameters do not match its dictionary, is a reason code the
caller maps to a fallback decoder. The mapping table is the one of `ImageContainerMap`, shared with the import
factories. The compressed data of a JPEG, JPEG 2000, or CCITT image is never decoded, so damage inside it is not
detected; the Flate data of a PNG is inflated once into a discarding sink (no pixel is read) and a truncated, damaged,
or wrongly sized stream is refused with `export.corrupt-data` or `export.length-mismatch`.

```mermaid
flowchart LR
    App[Application] --> Text[PdfTextExtractor]
    App --> Images[PdfImageExtractor]
    Text --> Interpreter[PdfContentInterpreter]
    Images --> Interpreter
    Interpreter -->|events| Text
    Interpreter -->|events| Images
    Text --> Page[PdfPage display transform]
    Images --> Page
    Images --> Stream[PdfStream.Decode]
```

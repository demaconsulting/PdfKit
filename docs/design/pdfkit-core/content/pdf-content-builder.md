### PdfContentBuilder

![Content Structure](ContentView.svg)

#### Purpose

The `PdfContentBuilder` unit writes the content stream of a page or form XObject through checked, fluent methods, one
per content-stream operator plus shape and placement helpers, and registers the resources the content uses. Its single
responsibility is to turn drawing calls into valid content: it refuses an operator outside the graphics object that
allows it, text without a font, unbalanced or improperly nested pairs, and invalid operands, and stores the content only
when it is complete. For Tagged PDF it also ties content to the structure tree: `Tag` marks content as content of a
structure element, `Artifact` marks content that is not part of the logical structure, and a guard applies the
structure builder's handling of content drawn outside both.

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfContentBuilder.cs` (state, graphics state, colors, marked
content, and `Finish`), `PdfContentBuilder.Paths.cs`, `PdfContentBuilder.Text.cs`, `PdfContentBuilder.Glyphs.cs`,
`PdfContentBuilder.XObjects.cs`, `PdfContentBuilder.Shading.cs` (`PaintShading`, `SetFillShading`, `SetStrokeShading`,
`SetFillPattern`, and `SetStrokePattern`), `PdfContentBuilder.Tagging.cs` (`Tag`, `Artifact`, and the guard),
`PdfMarkedContentScope.cs`, `PdfArtifactEnums.cs` (`PdfArtifactType`, `PdfArtifactSubtype`, `PdfArtifactEdges`),
`IContentTarget.cs`, `PdfGraphicsEnums.cs` (`PdfLineCap`, `PdfLineJoin`, `PdfFillRule`, `PdfTextRenderingMode`),
`PdfTextItem.cs`, and `PdfContentPlacement.cs`, and `Foundation/PdfColor.cs` (`PdfColor` with `PdfDeviceColorSpace`,
which belongs to this unit and is in the `Foundation` folder because every layer uses it).

#### Data Model

`PdfContentBuilder` (public sealed class, internal constructor) holds:

- `_target` (`IContentTarget`): the page or form that receives the resources and the content.
- `_writer` (`ContentWriter`): the bytes written so far.
- `_object` (private enumeration `PageLevel`, `Path`, `ClipPending`, `Text`): the graphics object the content is in.
- `_font` (`FontState?`, a private record of the `PdfFont`, its `PdfFontResource`, and the size): the font in effect.
- `_textRise` (`double`): the text rise in effect, set by `SetTextRise`, starting at 0.
- `_savedStates` (`Stack<SavedState>`, a private record struct of the font state and the text rise): the tracked
  graphics state at each open `q`; its count is `StateDepth`.
- `_markedContent` (`Stack<MarkedSequence>`, a private readonly record struct of `InText` and `Covering`): the open
  marked-content sequences; `InText` is `true` for one begun in the current text object, `Covering` for one that tags
  the content it holds (an artifact, or a property list with an `/MCID` entry).
- `_coveringSequences` (`int`): the number of open covering sequences; drawing is untagged when it is 0.
- `_untaggedNoted` (`bool`): set once the untagged drawing of this builder has been recorded, so that it is recorded
  once per builder.
- `_unmappableCharacters`: the handling of characters the font cannot encode (`Substitute` by default).
- `IsFinished`: set once the target has stored the content.

Invariants: `_object` is `PageLevel` when `Finish` writes; `_markedContent` entries with `InText` exist only while
`_object` is `Text`; `_coveringSequences` is the number of entries with `Covering`; nothing is written by a call that
throws.

`PdfMarkedContentScope` (public sealed class, internal constructor, `IDisposable`) holds the builder, the number of open
sequences right after its own sequence was begun (`_depth`), and a disposed flag. `PdfArtifactType` (`Pagination`,
`Layout`, `Page`, `Background`), `PdfArtifactSubtype` (`Header`, `Footer`, `Watermark`), and `PdfArtifactEdges` (a flags
enumeration: `None`, `Top`, `Bottom`, `Left`, `Right`) are public enumerations whose names are the PDF names of the
`/Type`, `/Subtype`, and `/Attached` entries of an artifact property list (ISO 32000-2 §14.8.2.2.2).

`PdfColor` is a readonly record struct of a `PdfDeviceColorSpace` and up to four components held in fields (so equality
is by value), with factories `FromGray`, `FromRgb` (components 0 to 1), `FromRgbBytes` (8-bit components divided by
255), and `FromCmyk`, and `Black` and `White`; the default value is black. `PdfTextItem` is a readonly record struct
holding a text or an adjustment (`IsText`, `Text`, `Adjustment`), with implicit conversions from `string` and `double`
and the named factories `FromString` and `FromDouble`. `IContentTarget` has `ResourceCache`, `Owner`, `GetResources()`,
and `WriteContent(byte[])`. `Owner` is the page or form XObject the content is for (`PageContentTarget` returns its
`PdfPage`, the form's nested target its `PdfFormXObject`, test doubles themselves); tagging numbers marked content per
owner and tells pages, whose content the guard checks, from forms, which it exempts. The internal
`DocumentResourceCache.Structure` (`PdfStructureBuilder?`, set by `PdfDocument` when its structure builder is created,
null before) is the builder's access to the document's structure builder; with none, nothing is tagged or guarded.

#### Key Methods

**Graphics state** (`SaveState`, `RestoreState`, `Transform`, `Translate`, `Scale`, `Rotate`, `SetLineWidth`,
`SetLineCap`, `SetLineJoin`, `SetMiterLimit`, `SetDashPattern`): check the state (`q`, `Q`, `cm` at page level; the
others at page level or in a text object) and operands, then write the operator. `SaveState` pushes the font and the
text rise in effect; `RestoreState` pops them and refuses an empty stack. The helpers build matrices with `PdfMatrix`.

**Colors** (`SetFillColor`, `SetStrokeColor`): choose `g`, `rg`, or `k` by the color space (uppercase for stroking) and
write the components.

**Paths** (`MoveTo`, `LineTo`, `CurveTo`, `CurveToFromCurrent`, `CurveToEnd`, `ClosePath`, `Rectangle`): `m` and `re`
start a path from page level or continue one; the others need a path (a current point). Painting methods (`Stroke`,
`CloseAndStroke`, `Fill`, `FillAndStroke`, `CloseFillAndStroke`, `EndPath`) need a path or a pending clip and return to
page level; `Clip` needs a path and leaves a pending clip that only painting may follow. The fill rule appends `*`.

**Shapes** (`RoundedRectangle`, `Ellipse`, `Circle`): write the shape as `m`, `l`, and `c` operators ending in `h`,
with Bézier control points at κ = 0.5522847498 of the radius. The rounded rectangle normalizes its corners, limits the
radius to half the smaller side, and writes `re` for a zero radius. A straight edge is written only when the side is
longer than twice the radius, so a limited radius (a pill or circle shape) writes no zero-length `l` operators; because
the limited radius is exactly half a side, the comparison is exact.

**Text** (`BeginText`, `EndText`, `SetFont`, `SetCharacterSpacing`, `SetWordSpacing`, `SetHorizontalScaling`,
`SetTextLeading`, `SetTextRenderingMode`, `SetTextRise`, `MoveText`, `MoveTextAndSetLeading`, `SetTextMatrix`,
`NextLine`): `BT` at page level enters the text object, `ET` leaves it (refused while a sequence begun in it is open);
`SetFont` gets the font's resource from the document cache, names it with prefix `F`, writes `Tf`, and records the
font state. `SetTextRise` writes `Ts` and records the rise.

**ShowText(text, kerning)**, **ShowText(params `ReadOnlySpan<PdfTextItem>`)**, **NextLineShowText(text)**, and
**NextLineShowText(wordSpacing, characterSpacing, text)**: require a text object and a font, map the text with
`PdfFont.MapText`, record the glyphs with `PdfFontResource.RecordUse`, and write the codes from `PdfFont.GetCodeBytes`
with `Tj`, `TJ`, `'`, or `"`. With kerning, the glyph indexes where `GetKerning` is non-zero split the text into runs
written as `TJ` with the negated kerning values; without such a pair `Tj` is written. The item overload checks every
item and maps every text first, then records the glyphs of each text with `RecordUse`, and only then writes the array,
so a refused item leaves both the content and the record of used glyphs unchanged (a font that embeds a subset must
not include glyphs that are never drawn).

After recording, and before writing the operator, each of the four calls passes its glyphs in the order shown and the
shown text to `BeginActualText`, and calls `EndActualText` after the operator; these two helpers hold the one
replacement-text rule shared with `ShowGlyphs` (step 4 below). With an embedded font (`PdfEmbeddedFont`), the
operator is wrapped in `/Span <</ActualText (text)>> BDC … EMC` when the text is not empty and the recorded
ToUnicode texts of its glyphs do not give it back. Because the check follows `RecordUse`, it sees the texts recorded
by the call itself: in a space followed by a no-break space, the no-break space shares the space glyph, which has just
received the space as its text, so the text does not map back. The decisions are:

- **Substituted characters.** A character the font lacks, a lone surrogate, or a code point out of range is shown as
  `.notdef`, which never has a recorded text, so such text is always wrapped, with the caller's original text as
  ActualText. Readers that support replacement text extract what the caller wrote; readers that ignore it extract
  nothing for `.notdef`, as before. A lone surrogate cannot be encoded and appears as U+FFFD in the ActualText.
- **Item arrays.** `ShowText(params ReadOnlySpan<PdfTextItem>)` joins the texts of the items in order and the glyphs of
  the items in order, and one span wraps the whole `TJ`. The joined glyphs and text are built only for an embedded font,
  so other fonts allocate nothing more.
- **`'` and `"`.** The span wraps the whole operator, operands included (`BDC … (codes) ' EMC` and
  `BDC … aw ac (codes) " EMC`); the line move and the spacing are graphics state and are not affected by marked
  content.
- **Kerned text.** One span wraps the whole `TJ` array.
- **Empty text.** No span. A character beyond the Basic Multilingual Plane is one glyph with a two-unit text, so it
  maps back and gets no span.
- **Other fonts.** Standard fonts, and any font that is not a `PdfEmbeddedFont`, never get a span: their codes are
  read back through the font's encoding, not a ToUnicode map with one text per glyph.

**ShowGlyphs(run)**: requires a text object and a font, refuses (`InvalidOperationException`) a font in effect that is
not a `PdfEmbeddedFont`, and refuses (`ArgumentException`) a glyph ID not less than the font's `GlyphCount`, all before
anything is recorded or written. It then:

1. makes each glyph with `PdfEmbeddedFont.GetGlyph(glyphId, text)`, the text being the run's glyph text (the cluster
   text on the first glyph of each cluster, none on the others), so the code is the glyph ID and the width the `/W`
   value;
2. lays the run out with these widths (`PdfGlyphRun.Layout`);
3. records all glyphs with one `RecordUse` call, which adds them to the subset and their texts to the ToUnicode map
   (the first text recorded for a glyph ID is kept);
4. calls `BeginActualText`, the helper shared with the text operators, with the glyphs and the run's text. When the
   font is a `PdfEmbeddedFont` and the text is not empty, `MapsBack` decides whether the ToUnicode map gives that
   text back: it goes through the glyphs in array order, which is the order they are shown (the layout's segments
   are consecutive slices of the run), gets each glyph's recorded text with `EmbeddedFontResource.TryGetText`, and
   matches it with an ordinal comparison at the position the previous texts reached in the text. The text maps back
   when every glyph has a recorded text and the texts together cover exactly the text. Recorded texts are the first
   ones and never change, so this holds in every save; a glyph without a recorded text has an empty entry that a
   later text can replace, so such a text never maps back. When the run does not map back (a glyph without text,
   such as the other glyphs of a multi-glyph cluster; a right-to-left run in visual order, whose clusters decrease;
   or a glyph mapped earlier to another text), the helper writes `/Span <</ActualText (…)>> BDC` with the run's
   whole text as a text string (PDFDocEncoding when it can encode the text, otherwise UTF-16BE `<FEFF…>`), which
   readers that support replacement text (ISO 32000-2 §14.9.4) extract instead of its glyphs. The font maps a
   glyph that never received a text in the document to no text (an empty ToUnicode destination), so readers that
   ignore replacement text (pypdf, for example) extract nothing for it; such readers extract the other runs from the
   map, in the order shown and with each glyph's first text;
5. writes each segment: when its offset differs from the offset written last (starting at 0), `Ts` with
   `_textRise + offset × size / 1000`; then `Tj` when the segment holds only glyphs, otherwise a `TJ` array of strings
   of consecutive glyph codes and the adjustments;
6. writes `Ts` with `_textRise` when the last offset written is not 0, and `EMC` (with `EndActualText`) when it wrote
   the span.

The span of a glyph run or of shown text is written directly and closed within the call, so it does not touch the
builder's marked-content stack and nests inside any sequence the caller has open.

The rise is tracked only within the builder: in a form XObject the rise inherited from the content that draws the form
is unknown and taken as 0, so a form drawn while a rise is in effect shows its runs offset by that rise and restores
its own rise afterwards (documented in the method's XmlDoc). Character spacing (`Tc`) is added after every glyph by
readers and shifts glyph runs; callers keep it at 0.

**DrawImage(image[, x, y, width, height])** and **DrawForm(form[, x, y])**: at page level, check the form (same cache
instance as the target, else `ArgumentException`; finished, else `InvalidOperationException`), apply the
untagged-content guard, and only then register the image (cache, prefix `Im`) or the form (prefix `Fm`), so a refused
drawing registers nothing; they write `Do`, wrapped in `q`, the placing `cm`, and `Q` for a placement.

**SetGraphicsState(state)**: checks the graphics object (page level or text), then registers the state (cache by value,
prefix `GS`) and writes `gs`. Registering a state with a soft mask draws the mask's group once per document
(`DocumentResourceCache.GetSoftMaskGroup`) before the name is written, so a callback that throws, a mask that uses
itself, or a disposed document leaves the content unchanged and the document without the objects and cache entries the
callback added (see **ResourceRegistry**; the cache is asked before the target's resources, so a
failed callback does not even make a page create a resource dictionary of its own).

**PaintShading(shading)**: at page level only, checks the shading, notes the drawing for the guard, then gets the
graphics state of the shading's stop-opacity mask from the cache (which draws the mask's group on first use), the
shading from the cache, names them (`GS`, `Sh`) in the target's `/ExtGState` and `/Shading` categories, and writes
`/Sh1 sh`, or `q /GS1 gs /Sh1 sh Q` for a shading with stop opacity. A refused or failed call writes and registers
nothing (a callback that throws propagates).

**SetFillShading(shading, matrix)** and **SetStrokeShading(shading, matrix)**: refuse (`ArgumentException`) a shading
with stop opacity, check the state (page level or text object, like the other color operators), get the shading pattern
for the shading and the matrix (the identity when null) from the cache, name it in `/Pattern` (`P`), and write
`/Pattern cs /P1 scn` or `/Pattern CS /P1 SCN`. The matrix maps the shading's coordinates to the default coordinate
system of the page or form; the builder does not track the current transformation matrix.

**SetFillPattern(pattern, matrix)** and **SetStrokePattern(pattern, matrix)**: check the state (page level or text
object, like the other color operators) and get the pattern stream for the pattern and the matrix (the identity when
null) from the cache, which draws the cell on first use (a callback that throws, or a cell that uses its own pattern,
propagates before anything is registered or written); then name it in `/Pattern` (`P`) and write `/Pattern cs /P1 scn`
or `/Pattern CS /P1 SCN`. The matrix is applied after the pattern's own matrix and maps to the default coordinate system
of the page or form. Choosing the pattern is not drawing; the fill or stroke that uses it is.

**BeginMarkedContent(tag)**, **(tag, properties)**, **(tag, mcid)** and **EndMarkedContent()**: write `BMC`, or `BDC`
with the property list serialized before anything is written (refused when it holds a reference or stream) or
`<</MCID n>>`, and push the sequence; `EMC` pops it, refusing an empty stack or a sequence begun on the other side of a
text object boundary. A sequence is covering (it tags its content) when its tag is `Artifact` or its property list has
an `/MCID` entry; popping a covering sequence lowers `_coveringSequences`.

**Tag(element)**: requires page level or a text object (like `BDC`), refuses (`ArgumentException`) an element whose
builder is not the document's `DocumentResourceCache.Structure`, then asks the structure builder to allocate the next
marked-content identifier of the owner (`AllocateMarkedContent(element, Owner)`), which also adds the kid to the
element, and writes `/Type <</MCID n>> BDC` with the element's structure type as the tag. The kid is an integer when
the content is on the element's own page, or a marked-content reference with `/Pg` otherwise; for a form XObject it is
a marked-content reference that is completed with `/Stm` and `/Pg` when the document is saved. The sequence is a
covering one. Returns a `PdfMarkedContentScope` over the new sequence. One element can be tagged many times, on several
pages and in forms, which is how a table that continues on the next page stays one `Table`.

**Artifact(type, subtype, boundingBox, attached)**: checks the optional values (undefined enumeration values, a
subtype without a `Pagination` type, undefined edge flags), builds the property list (`/Type`, `/Subtype`, `/BBox` from
`PdfRectangle.ToPdfArray`, and `/Attached` as the names of the set edges in the order Top, Bottom, Left, Right), and
begins the sequence with `BeginMarkedContent(Artifact)` (`/Artifact BMC`) when the list is empty and with the list
(`/Artifact <<…>> BDC`) otherwise. The sequence is a covering one. Readers that rebuild the logical text leave
artifacts out, which is how a running header or footer, or a table header repeated on a continuation page, is not read
twice. Returns a `PdfMarkedContentScope`.

**PdfMarkedContentScope.Dispose()**: calls `EndScope(depth)` on the builder and then marks the scope disposed; a second
call does nothing. **EndScope(depth)** does nothing once the builder is finished, refuses a sequence that is not the
innermost open one (the open count differs from `depth`), and otherwise calls `EndMarkedContent()`, so a scope stays
open when `EMC` is refused and can be disposed again after the cause is removed.

**Untagged-content guard (`NoteDrawing`)**: called before the operator is written by every painting operator except `n`
(so a path that is only a clip is not drawing), by `PaintShading` (the shading is painted without a path), by text
showing (through `RequireFont`, after the font is checked), by `DrawImage`, and by `DrawForm`, unless the form carries
tagged content. When a covering sequence is open, the builder was already noted, or there is no structure builder or its
handling is `Allow`, it does nothing; otherwise it calls `NoteUntaggedDrawing(Owner)`, which under `Report` records one
issue per content builder of a page (and under `Throw` throws before anything is written). Content builders of forms are
exempt. **NoteFormDrawn(form)**, called by both `DrawForm` overloads before the form is registered, calls
`NoteFormPainted(form, Owner)`, which returns whether the form carries tagged content and, for such a form, records the
page it is painted on, refusing painting it inside another form or more than once.

**Finish()**: refuses a finished builder, a state other than page level, an open `q`, and an open sequence, then calls
`WriteContent` and sets `IsFinished`; a failure of the target leaves the builder unfinished.

#### Error Handling

All checks happen before writing. `InvalidOperationException` reports a call that is not allowed in the current state,
text without a font, a glyph run without an embedded font, `Q` or `EMC` without a match, an unfinished form, an
incomplete `Finish`, and any call after `Finish`. `ArgumentOutOfRangeException` reports numbers that are not finite and
values outside their range (line width, miter limit, dash lengths and phase, radii, MCID, enumerations),
`ArgumentException` an all-zero dash pattern, a property list with indirect values, a null text item, a character that
cannot be encoded with `Throw` handling, a glyph ID the font does not have, a form of another document, a tagged
element of another document (or of none), and an artifact subtype without a `Pagination` type, and
`ArgumentNullException` null arguments. `Tag` also throws `InvalidOperationException` for an element that has ended, in
a path or after a clip, and when the page cannot be numbered (it already has a `/StructParents` entry that the
structure builder did not write); nothing is registered by a refused `Tag`. Drawing outside any tag or artifact throws
`InvalidOperationException` when the structure builder's untagged-content handling is `Throw`, and so does painting a
form with tagged content inside another form or more than once. Disposing a scope out of order throws
`InvalidOperationException`. `ObjectDisposedException` from the document cache or the target propagates. Not
thread-safe.

#### Dependencies

- **ContentWriter** — writes the operands and operators.
- **PdfMatrix** — the transformation helpers and the `cm` and `Tm` operands.
- **ResourceRegistry** — `ResourceRegistry` names resources; `DocumentResourceCache` adds them to the document.
- **PdfExtGState** — the graphics state parameters of `gs`, including the soft mask, whose group the cache draws with a
  second builder over a `StreamContentTarget` (see **ResourceRegistry**).
- **PdfFormXObject** — forms to draw (their reference and document).
- **PdfShading** — the shadings to paint and to use as colors; the cache adds their shading and pattern dictionaries,
  and the stop-opacity mask is a `PdfSoftMaskDefinition` whose group callback calls `PaintShading` again.
- **PdfTilingPattern** — the patterns to use as colors; the cache draws their cell with a second builder over a
  `StreamContentTarget` and adds the pattern streams.
- **PdfStructureBuilder** (StructureWriting subsystem) — `AllocateMarkedContent`, `NoteFormPainted`,
  `NoteUntaggedDrawing`, and `UntaggedContent`, reached through `DocumentResourceCache.Structure`; the document's
  `PdfStructureBuilder` and this builder depend on each other, as the structure builder tells forms from pages by their
  type.
- **PdfStructureElementBuilder** (StructureWriting subsystem) — the element tagged: its `Builder` (to check the
  document) and its `Type`.
- **PdfRectangle** (PdfPage unit, Document subsystem) — the bounding box of an artifact.
- **PdfFont** (Fonts subsystem) — `MapText`, `GetKerning`, `GetCodeBytes`, and `PdfFontResource.RecordUse`.
- **PdfEmbeddedFont** (Fonts subsystem) — `GlyphCount` and `GetGlyph` for glyph runs, and the check of whether shown
  text maps back through its ToUnicode texts.
- **PdfGlyphRun** — the glyph IDs, glyph texts, and layout of glyph runs.
- **PdfImage** (Images subsystem) — images to draw, added through the cache.
- **ObjectSerializer** (Writing subsystem) — serializes property lists, and the replacement-text span of glyph runs and
  shown text, before they are written.
- **PdfName**, **PdfDictionary**, **PdfArray**, **PdfInteger**, **PdfReference**, **PdfStream**, **PdfString**, and
  **PdfObject** (Objects subsystem) — tags, property lists, replacement text, and the check for indirect values.

#### Callers

- **PdfPage** (Document subsystem) — `BeginContent` creates a builder over a `PageContentTarget`.
- **PdfFormXObject** — `BeginContent` creates a builder over the form's target.
- **DocumentResourceCache** (ResourceRegistry unit) — creates a builder over a `StreamContentTarget` to draw the group
  of a soft mask and the cell of a tiling pattern.
- **PdfStructureBuilder** (StructureWriting subsystem) — reads `IContentTarget.Owner` through the hooks above to tell
  pages from forms.
- **PdfGraphicsState** and **PdfContentInterpreter** (Interpretation subsystem) — use the enumerations `PdfLineCap`,
  `PdfLineJoin`, `PdfFillRule`, and `PdfTextRenderingMode` for the interpreted state and events.
- Applications draw through the builder.

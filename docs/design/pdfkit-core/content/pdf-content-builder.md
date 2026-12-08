### PdfContentBuilder

![Content Structure](ContentView.svg)

#### Purpose

The `PdfContentBuilder` unit writes the content stream of a page or form XObject through checked, fluent methods, one
per content-stream operator plus shape and placement helpers, and registers the resources the content uses. Its single
responsibility is to turn drawing calls into valid content: it refuses an operator outside the graphics object that
allows it, text without a font, unbalanced or improperly nested pairs, and invalid operands, and stores the content only
when it is complete.

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfContentBuilder.cs` (state, graphics state, colors, marked
content, and `Finish`), `PdfContentBuilder.Paths.cs`, `PdfContentBuilder.Text.cs`, `PdfContentBuilder.XObjects.cs`,
`IContentTarget.cs`, `PdfColor.cs` (with `PdfColorSpace`), `PdfGraphicsEnums.cs` (`PdfLineCap`, `PdfLineJoin`,
`PdfFillRule`, `PdfTextRenderingMode`), `PdfTextItem.cs`, and `PdfContentPlacement.cs`.

#### Data Model

`PdfContentBuilder` (public sealed class, internal constructor) holds:

- `_target` (`IContentTarget`): the page or form that receives the resources and the content.
- `_writer` (`ContentWriter`): the bytes written so far.
- `_object` (private enumeration `PageLevel`, `Path`, `ClipPending`, `Text`): the graphics object the content is in.
- `_font` (`FontState?`, a private record of the `PdfFont`, its `PdfFontResource`, and the size): the font in effect.
- `_savedFonts` (`Stack<FontState?>`): the font at each open `q`; its count is `StateDepth`.
- `_markedContent` (`Stack<bool>`): the open marked-content sequences, `true` for one begun in the current text object.
- `_unmappableCharacters`: the handling of characters the font cannot encode (`Substitute` by default).
- `IsFinished`: set once the target has stored the content.

Invariants: `_object` is `PageLevel` when `Finish` writes; `_markedContent` entries marked `true` exist only while
`_object` is `Text`; nothing is written by a call that throws.

`PdfColor` is a readonly record struct of a `PdfColorSpace` and up to four components held in fields (so equality is by
value), with factories `FromGray`, `FromRgb` (components 0 to 1), `FromRgbBytes` (8-bit components divided by 255), and
`FromCmyk`, and `Black` and `White`; the default value is black. `PdfTextItem` is a readonly record struct holding a
text or an adjustment (`IsText`, `Text`, `Adjustment`), with implicit conversions from `string` and `double` and the
named factories `FromString` and `FromDouble`. `IContentTarget` has `ResourceCache`, `GetResources()`, and
`WriteContent(byte[])`.

#### Key Methods

**Graphics state** (`SaveState`, `RestoreState`, `Transform`, `Translate`, `Scale`, `Rotate`, `SetLineWidth`,
`SetLineCap`, `SetLineJoin`, `SetMiterLimit`, `SetDashPattern`): check the state (`q`, `Q`, `cm` at page level; the
others at page level or in a text object) and operands, then write the operator. `SaveState` pushes the font in effect;
`RestoreState` pops it and refuses an empty stack. The helpers build matrices with `PdfMatrix`.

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
font state.

**ShowText(text, kerning)**, **ShowText(params PdfTextItem[])**, **NextLineShowText(text)**, and
**NextLineShowText(wordSpacing, characterSpacing, text)**: require a text object and a font, map the text with
`PdfFont.MapText`, record the glyphs with `PdfFontResource.RecordUse`, and write the codes from `PdfFont.GetCodeBytes`
with `Tj`, `TJ`, `'`, or `"`. With kerning, the glyph indexes where `GetKerning` is non-zero split the text into runs
written as `TJ` with the negated kerning values; without such a pair `Tj` is written. The item overload checks every
item and maps every text first, then records the glyphs of each text with `RecordUse`, and only then writes the array,
so a refused item leaves both the content and the record of used glyphs unchanged (a font that embeds a subset must
not include glyphs that are never drawn).

**DrawImage(image[, x, y, width, height])** and **DrawForm(form[, x, y])**: at page level, register the image (cache,
prefix `Im`) or the form (same cache instance as the target, else `ArgumentException`; finished, else
`InvalidOperationException`; prefix `Fm`) and write `Do`, wrapped in `q`, the placing `cm`, and `Q` for a placement.

**SetGraphicsState(state)**: registers the state (cache by value, prefix `GS`) and writes `gs`.

**BeginMarkedContent(tag)**, **(tag, properties)**, **(tag, mcid)** and **EndMarkedContent()**: write `BMC`, or `BDC`
with the property list serialized before anything is written (refused when it holds a reference or stream) or
`<</MCID n>>`, and push the sequence; `EMC` pops it, refusing an empty stack or a sequence begun on the other side of a
text object boundary.

**Finish()**: refuses a finished builder, a state other than page level, an open `q`, and an open sequence, then calls
`WriteContent` and sets `IsFinished`; a failure of the target leaves the builder unfinished.

#### Error Handling

All checks happen before writing. `InvalidOperationException` reports a call that is not allowed in the current state,
text without a font, `Q` or `EMC` without a match, an unfinished form, an incomplete `Finish`, and any call after
`Finish`. `ArgumentOutOfRangeException` reports numbers that are not finite and values outside their range (line width,
miter limit, dash lengths and phase, radii, MCID, enumerations), `ArgumentException` an all-zero dash pattern, a
property list with indirect values, a null text item, an character that cannot be encoded with `Throw` handling, and a
form of another document, and `ArgumentNullException` null arguments. `ObjectDisposedException` from the document cache
or the target propagates. Not thread-safe.

#### Dependencies

- **ContentWriter** — writes the operands and operators.
- **PdfMatrix** — the transformation helpers and the `cm` and `Tm` operands.
- **ResourceRegistry** — `ResourceRegistry` names resources; `DocumentResourceCache` adds them to the document.
- **PdfExtGState** — the graphics state parameters of `gs`.
- **PdfFormXObject** — forms to draw (their reference and document).
- **PdfFont** (Fonts subsystem) — `MapText`, `GetKerning`, `GetCodeBytes`, and `PdfFontResource.RecordUse`.
- **PdfImage** (Images subsystem) — images to draw, added through the cache.
- **ObjectSerializer** (Writing subsystem) — serializes property lists before they are written.
- **PdfName**, **PdfDictionary**, **PdfArray**, **PdfInteger**, **PdfReference**, **PdfStream**, and **PdfObject**
  (Objects subsystem) — tags, property lists, and the check for indirect values.

#### Callers

- **PdfPage** (Document subsystem) — `BeginContent` creates a builder over a `PageContentTarget`.
- **PdfFormXObject** — `BeginContent` creates a builder over the form's target.
- Applications draw through the builder.

## Content

![Content Structure](ContentView.svg)

### Overview

The `Content` subsystem builds the content streams of pages and form XObjects (ISO 32000-2 §7.8 and §8). It gives
applications a checked, fluent builder that writes graphics state, color, path, shape, text, image, form, transparency,
and marked-content operators, refuses operators that are out of place or have invalid operands before anything is
written, and registers every font, image, form, and graphics state that the content uses: each is added to the
document once and named in the resources of each page or form that uses it. Form XObjects, reusable content painted on
any number of pages, are built with the same builder.

The subsystem lives in the `Content/` source folder. Its consumer-facing types are in the root namespace
`DemaConsulting.PdfKit`; its internals are in `DemaConsulting.PdfKit.Content`. It contains six units:

- **PdfContentBuilder** — the public builder (`PdfContentBuilder` in four partial files), with the value types it uses
  (`PdfColor`, `PdfColorSpace`, `PdfLineCap`, `PdfLineJoin`, `PdfFillRule`, `PdfTextRenderingMode`, `PdfTextItem`, and
  `PdfContentPlacement`) and the internal `IContentTarget` contract with the page or form it writes to.
- **PdfMatrix** — the public transformation matrix.
- **ContentWriter** — the internal syntax of content-stream operands and operators.
- **ResourceRegistry** — the internal naming of resources in one resource dictionary (`ResourceRegistry`) and the
  internal per-document cache of resource objects (`DocumentResourceCache`).
- **PdfExtGState** — the public graphics state parameter set for opacity and blend mode, with `PdfBlendMode`.
- **PdfFormXObject** — the public form XObject, with `PdfTransparencyGroup`.

The subsystem does not know pages or documents: a page target (`PageContentTarget`, a part of the PdfPage unit of the
Document subsystem) and the form's own target implement `IContentTarget`, and the per-document cache receives the
document's "add object" callback. It does not read or interpret existing content, build font programs (the Fonts
subsystem does, when the cache completes the document's fonts), or raise the document version for features that need
a later one (transparency needs PDF 1.4, embedded OpenType font programs PDF 1.6).

### Interfaces

**PdfContentBuilder**: the public builder.

- *Type*: Public sealed partial class with an internal constructor taking an `IContentTarget`.
- *Role*: Provider, consumed by applications through `PdfPage.BeginContent` and `PdfFormXObject.BeginContent`.
- *Contract*: Fluent methods returning the builder for `q`/`Q` (`SaveState`, `RestoreState`), `cm` (`Transform`,
  `Translate`, `Scale`, `Rotate`), `w`, `J`, `j`, `M`, `d`, `gs`, `g`/`rg`/`k` and `G`/`RG`/`K` (`SetFillColor`,
  `SetStrokeColor`), `m`, `l`, `c`, `v`, `y`, `h`, `re`, the shape helpers `RoundedRectangle`, `Ellipse`, and `Circle`,
  `S`, `s`, `f`, `f*`, `B`, `B*`, `b`, `b*`, `n`, `W`, `W*`, `BT`, `ET`, `Tf`, `Tc`, `Tw`, `Tz`, `TL`, `Tr`, `Ts`, `Td`,
  `TD`, `Tm`, `T*`, `Tj`/`TJ` (`ShowText` with optional kerning, or explicit `PdfTextItem` arrays), `'`, `"`, `Do`
  (`DrawImage`, `DrawForm`, in place or placed), `BMC`, `BDC` (property list or MCID), and `EMC`; `Finish()` stores the
  content once; `IsFinished`, `StateDepth`, `InTextObject`, and `UnmappableCharacters` report and configure state.
- *Constraints*: Not thread-safe. Misuse throws `InvalidOperationException` (state), `ArgumentOutOfRangeException`,
  `ArgumentException`, or `ArgumentNullException` (operands) before anything is written; registration and `Finish`
  throw `ObjectDisposedException` once the document is disposed.

**PdfFormXObject**: the public form XObject.

- *Type*: Public sealed class with an internal constructor; created by `PdfDocument.CreateFormXObject`.
- *Role*: Provider, consumed by applications and drawn by `PdfContentBuilder.DrawForm`.
- *Contract*: `BoundingBox`, `Matrix`, `Group`, `IsFinished`, `Reference`, and `BeginContent()` (once).
- *Constraints*: Belongs to one document; must be finished before it is drawn.

**PdfMatrix**, **PdfColor**, **PdfTextItem**, **PdfExtGState**, **PdfTransparencyGroup**, and the enumerations:
immutable public values with value equality, checked when they are created.

**IContentTarget**: the internal contract between the builder and the page or form it writes to.

- *Type*: Internal interface with `ResourceCache`, `GetResources()` (the target's `ResourceRegistry`, created on first
  use), and `WriteContent(byte[])`.
- *Role*: Consumed by `PdfContentBuilder`; implemented by `PageContentTarget` (Document subsystem) and by the form's
  nested target.

**DocumentResourceCache**: the internal per-document cache, created lazily by `PdfDocument` with its `AddObject`
callback and handed to its pages and forms. `CompleteFonts(Action<PdfObjectId, PdfObject> setObject)` completes every
font the document has used, in first-use order; `PdfDocument` calls it before saving and before its pages are imported.

**Consumed**: `PdfFont` (`MapText`, `GetKerning`, `GetCodeBytes`, `CreateResource`) and `PdfFontResource`
(`Reference`, `RecordUse`, `Complete`) from the *Fonts* subsystem; `PdfImage.AddTo` from the *Images* subsystem;
`ObjectSerializer.FormatReal` and `ObjectSerializer.ToBytes` from the *Writing* subsystem; the object model from the
*Objects* subsystem; `PdfRectangle` from the PdfPage unit of the *Document* subsystem.

### Design

**Validation state machine.** The builder tracks the graphics object of ISO 32000-2 §8.2 Figure 9 it is in:

```mermaid
stateDiagram-v2
    [*] --> PageLevel
    PageLevel --> Path: m, re, shape helpers
    Path --> Path: m, l, c, v, y, h, re
    Path --> ClipPending: W, W*
    Path --> PageLevel: S, s, f, f*, B, B*, b, b*, n
    ClipPending --> PageLevel: painting operator
    PageLevel --> Text: BT
    Text --> PageLevel: ET
```

Special graphics state (`q`, `Q`, `cm`) and XObjects (`Do`) are allowed at page level only; general graphics state,
colors, text state, `gs`, and marked content at page level and in a text object; text positioning and showing only in a
text object. Every method checks the state and its operands first and writes afterwards, so a refused call leaves the
content unchanged. The builder also keeps a stack of the font in effect at each open `q` (the font is part of the
graphics state), so text can be shown only when `Tf` has set a font that `Q` has not undone, and a stack of open
marked-content sequences, each marked with whether it was begun inside the current text object. `Finish` refuses an
open path, a pending clip, an open text object, an open `q`, or an open sequence, and then hands the bytes to the
target once.

**Syntax.** `ContentWriter` writes one operator per line with operands separated by single spaces. Numbers use
`ObjectSerializer.FormatReal` (invariant, plain decimal, ten decimal places) with a trailing `.0` removed; names,
strings, and property lists are serialized by `ObjectSerializer.ToBytes`, so escaping is identical to object syntax.

**Text.** `ShowText` maps the text to glyphs with the font in effect (`PdfFont.MapText`, substituting or rejecting
characters the font cannot encode), records the glyphs with the font's resource, and writes the glyph codes. With
kerning, the text is split wherever `PdfFont.GetKerning` is non-zero and written as `TJ` with the negated kerning value
between the runs (`[(A) 70 (V)] TJ` for Helvetica), so the drawn width equals `MeasureWidth` with kerning. Embedded
fonts work the same way with two-byte glyph ID codes, so the builder needs no font-specific code; word spacing (`Tw`)
applies only to the one-byte code 32 (ISO 32000-2 §9.3.3) and so does not affect text in embedded fonts.

**Font completion.** Every page and form of a document records the glyphs it shows in the one font resource the cache
holds for each font, so an embedded font's resource knows every glyph of the document. `CompleteFonts` asks each
resource, in the order the fonts were first used, to write its final objects through the callback.

**Resources.** A resource is first made an object of the document by `DocumentResourceCache`: fonts through
`PdfFont.CreateResource` and images through `PdfImage.AddTo`, keyed by instance, and graphics states through
`PdfExtGState.ToDictionary`, keyed by value; forms are already objects of their document. `ResourceRegistry` then
names the reference in the target's category dictionary (`/Font`, `/XObject`, `/ExtGState`) with the prefix `F`, `Im`,
`Fm`, or `GS`: a reference the category already holds keeps its name, and a new one gets the first `{prefix}{n}` the
category does not hold. A page target first makes sure the page has a resource dictionary of its own (copying inherited
resources), so registering never changes other pages.

**Forms.** A `PdfFormXObject` owns its resource dictionary and its target. `Finish` adds the stream
`<</Type /XObject /Subtype /Form /BBox … /Matrix … /Resources … /Group …>>` through the document's cache callback; the
form then has a reference and can be drawn by any builder of the same document (identified by the cache instance),
including other forms. The stream is stored unfiltered and compressed by the save.

**Placement.** `DrawImage(image, x, y, width, height)` and `DrawForm(form, x, y)` write `q`, the placing `cm`, `Do`,
and `Q`, so the placement does not leak into later content.

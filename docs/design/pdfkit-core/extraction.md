## Extraction

![Extraction Structure](ExtractionView.svg)

### Overview

The `Extraction` subsystem extracts what a page shows: its text as positioned letters and as plain text in content
order, and the images it draws. Both extractors are content devices (`PdfContentDevice` subclasses) that a
`PdfContentInterpreter` runs over a page; a static `Extract` does both steps, and an application that needs other
events in the same pass runs the page with its own interpreter and asks the extractor for its result.

The subsystem lives in the `Extraction/` source folder; every type is public and in the root namespace
`DemaConsulting.PdfKit`. It contains two units:

- **PdfTextExtractor** — the text extraction device (`PdfTextExtractor`), its letters (`PdfLetter`), its result
  (`PdfPageText`), and its options (`PdfTextExtractionOptions`).
- **PdfImageExtractor** — the image listing device (`PdfImageExtractor`), its page images (`PdfPageImage` with
  `PdfPageImageSource`), and its options (`PdfImageExtractionOptions`).

**Coordinate spaces.** Every position is given in page space, the page's default user space (y upward, crop box and
rotation not applied, the space the interpreter reports when a page runs with the identity transformation), and the
bounds are also given in display space, the page as a viewer shows it: origin at the top-left corner of the cropped and
rotated page, x to the right, y downward (`PdfPage.DisplayTransform`, see *PdfPage*). `/UserUnit` is not applied.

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
  `PdfPageText` has `Letters` (read-only list of `PdfLetter`), `Text`, and `IsTruncated`. `PdfLetter` is an immutable
  record of the letter's text, codes, font, sizes, geometry, rendering mode, colors, marked content, replacement text,
  and location. `PdfTextExtractionOptions` has `IncludeInvisibleText` (true), `UnmappedCharacter` (U+FFFD),
  `ApplyActualText` (true), and `MaxTextLength` (16,000,000).
- *Constraints*: Never throws for malformed content (what can be read is extracted); `ArgumentNullException`,
  `ArgumentException`, and `ArgumentOutOfRangeException` for invalid arguments, `ObjectDisposedException` when the
  document is disposed. One extractor per page and run; not thread-safe.

**PdfImageExtractor**: the image listing device.

- *Type*: Public sealed class deriving from `PdfContentDevice`.
- *Role*: Provider, consumed by applications.
- *Contract*: `Extract(PdfPage, PdfImageExtractionOptions?)` returns a read-only list of `PdfPageImage`; the
  constructor and `GetResult()` let a caller run the page itself. `PdfPageImage` gives the source, names, dictionary,
  parameters, masks, data, placement, bounds, location, and marked content, and `Decode()`.
  `PdfImageExtractionOptions` has `IncludeUndrawnImages` (false).
- *Constraints*: As for the text extractor; `PdfPageImage.Decode` throws `PdfFormatException` or
  `PdfUnsupportedFeatureException` for data that cannot be decoded.

**Consumed interfaces**:

- `PdfContentInterpreter`, `PdfContentDevice`, and the events `PdfGlyphEvent`, `PdfImageEvent`,
  `PdfMarkedContentEvent`, and `PdfContentScopeEvent` with `PdfContentScope`, `PdfContentLocation`,
  `PdfMarkedContent`, `PdfGraphicsState`, and `PdfColorState` (Interpretation subsystem).
- `PdfPage` (`DisplayTransform`, `Resources`, the internal `Resolver`), `PdfRectangle`, `PdfQuadrilateral`, and
  `PdfDisplayRectangle` (Document subsystem).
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

**Bounded output.** Hostile content can repeat text cheaply: a fan-out of forms repeats a leaf's glyphs, and with them
the text of each glyph's mapping, and repeats empty marked-content spans whose replacement text is written each time.
The output of extraction is bounded on three levels. The interpreter's `MaxGlyphs` (1,000,000) bounds the letters, and
its `MaxImages` (100,000) the images listed. A ToUnicode mapping gives at most 256 UTF-16 code units per code
(`CMap.MaxUnicodeLength`). The text extractor counts the text of every letter and every replacement text it reads
against `MaxTextLength` (16,000,000 code units); when the next one would exceed it, it records no further letters or
text and marks the result `IsTruncated`, which is also set when an interpreter limit stopped the run. With the defaults,
one page's text extraction holds at most about 0.4 GB (about 0.3 GB of letters and 64 MB of text) and its image list at
most about 150 MB, however the content repeats itself.

**Images.** The image extractor keeps a stack of the resources of the running contents from the scope events (the
page's, a form's own or else the invoking content's, a Type 3 font's or else the invoking content's), so an inline
image's color space name resolves where it is drawn. Each image event becomes a `PdfPageImage` with its parameters read
from the dictionary (references resolved, unreadable entries treated as absent) and its placement and bounds in both
spaces; drawn XObjects are remembered by stream and object identifier. With `IncludeUndrawnImages`, `GetResult` then
walks the `/XObject` resources of the page and of the forms drawn (in the order first drawn, known forms tracked in a
set so a form run costs constant time) and adds each image stream not drawn, once.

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

### PdfTextExtractor

![Extraction Structure](ExtractionView.svg)

#### Purpose

The `PdfTextExtractor` unit extracts the text of a page: one `PdfLetter` per glyph the page and the form XObjects it
draws show, with everything known about it, and the plain text in content order, with marked-content replacement text
(`/ActualText`) applied. It is a content device run by the content interpreter.

Source files: `src/DemaConsulting.PdfKit.Core/Extraction/PdfTextExtractor.cs`, `PdfLetter.cs`, `PdfPageText.cs`, and
`PdfTextExtractionOptions.cs`.

#### Data Model

`PdfTextExtractor` (public sealed class, a `PdfContentDevice`): the page, the options, the page's display
transformation (captured at construction, so one extraction uses one transformation), the list of letters, the plain
text builder, the open replacement-text span (`ActualTextSpan`: the marked-content node, the replacement text, the
span number, and whether the replacement was written), the open marked-content sequences whose begin event it received,
each with the outermost sequence with replacement text enclosing it (itself included; a reference map, entries removed
when the sequence ends), the count of spans opened so far, the length of the text kept so far (letters' text and
replacement texts read), and the truncated flag.

`PdfLetter` (public sealed record with internal constructor and internal `init` accessors): `Text` (null when unknown),
`Code`, `Cid`, `GlyphId`, `GlyphName`, `Font` and the derived `FontName` (`/BaseFont`, subset tag kept), `FontSize`
(`Tf`), `PointSize` (the length of the text rendering matrix's vertical axis), `Origin` and `EndPoint` (origin plus
the glyph's displacement), `Quad` and `Bounds` (page space), `DisplayBounds` (display space; the default value when the
mapped box is out of range), `Rotation` (baseline direction in display space, degrees clockwise, 0 to below 360),
`RenderingMode` and the derived `IsInvisible`, `IsVertical`, `FillColor`, `StrokeColor`, `MarkedContent` with the
derived `Mcid` (nearest) and `MarkedContentTags` (outermost first), `ActualText`, `ActualTextSpan`, `Location`, and
`IndexInOperation`.

`PdfPageText` (public sealed class): `Letters` (a copy), `Text`, and `IsTruncated`. `PdfTextExtractionOptions` (public
sealed record): `IncludeInvisibleText` (true), `UnmappedCharacter` (U+FFFD), `ApplyActualText` (true), `MaxTextLength`
(16,000,000), and `Default`.

Invariants: letters are in content order; the plain text holds each span's replacement at most once; the text kept
(the letters' text and the replacement texts read, which include everything in the plain text) never exceeds
`MaxTextLength`; once truncated, nothing more is recorded.

#### Key Methods

**Extract(page, options)**: creates an extractor, runs the page with a new `PdfContentInterpreter` (default options),
and returns `GetResult()`. **GetResult()**: a new `PdfPageText` of a copy of the letters, the text so far, and the
truncated flag. **ReportIssue(issue)**: sets the truncated flag for `OperationLimitReached` (the run stopped at an
interpreter limit); other issues are ignored.

**ShowGlyph(e)**: returns for a glyph whose scope chain holds a Type 3 glyph scope (text drawn by a glyph procedure is
part of the glyph), for an invisible glyph when invisible text is excluded, and once truncated. Otherwise it charges
the letter's text (or the unmapped-character text) to `TryCountText`, finds the glyph's span (returning if opening it
truncated the text),
builds the letter (`PointSize = hypot(TRM.c, TRM.d)`; `EndPoint = Origin + Advance`; `DisplayBounds` with
`PdfDisplayRectangle.TryCreate(display, Quad)`; `Rotation` from the baseline `(TRM.a, TRM.b)` mapped by the linear part
of the display transformation, `atan2(dy, dx)` in degrees, negative angles plus 360), adds it, and appends to the text:
the span's replacement when the span exists, replacement text is applied, and it was not yet written; nothing more for
the span's other letters; otherwise the letter's text or the unmapped-character text.

**BeginMarkedContent(e)**: remembers the sequence's outermost sequence with replacement text (its parent's, else itself
when it has a string `/ActualText`), so no event walks the stack of open sequences; then, when the sequence is not
inside a Type 3 glyph procedure (whose marked content belongs to the glyph's drawing and would otherwise add its
replacement each time the glyph is drawn), no span is open, and the sequence is its own outermost one, opens a span
(`OpenSpan`) with the next number; nothing once truncated. **EndMarkedContent(e)**: forgets the sequence; when it is the
open span's, writes the replacement if replacement text is applied, no letter wrote it, and the text is not truncated,
and closes the span.

**OpenSpan(node)** reads the replacement with `ReadActualText` and charges its length to `TryCountText`; null when it
cannot be read or does not fit. **TryCountText(length)**: adds the length to the text kept when the total stays within
`MaxTextLength`; otherwise sets the truncated flag, asks the interpreter to stop the run (`RequestStop`), and returns
false. **HasActualText(node)** tells whether the
`/ActualText` entry resolves to a string without decoding it, so searching enclosing sequences costs no decoding.

**FindSpan(markedContent)**: the outermost sequence with replacement text enclosing the glyph (`FindOutermost`): the
open span when it is the span's node; otherwise a span opened through `OpenSpan` (a defensive path for sequences that
began without an event), or null when there is none. **FindOutermost(node)** answers from the remembered sequences,
and walks the parents with `HasActualText` only for a sequence whose begin event it did not receive.

**ReadActualText(node)**: `/ActualText` of the property list, resolved through the page's resolver and decoded with
`PdfString.ToText` (UTF-16BE with a byte order mark, UTF-8 with its mark, or PDFDocEncoding); null when absent, not a
string, or unreadable.

#### Error Handling

The constructor throws `ArgumentNullException` for a null page, `ArgumentException` for a null unmapped-character text,
and `ArgumentOutOfRangeException` for a negative `MaxTextLength`. Text beyond `MaxTextLength` is not an error:
extraction keeps what it has and marks the result truncated. Content defects are the interpreter's (reported to
`ReportIssue`, which the extractor ignores); unreadable `/ActualText` values are ignored; a glyph box whose display
bounds are not finite gets the default display rectangle. `ObjectDisposedException` from the interpreter propagates.

#### Dependencies

- **PdfContentDevice** and **PdfContentInterpreter** (Interpretation subsystem) — the device base class, the glyph and
  marked-content events, scopes, locations, and marked content; the interpreter that runs the page.
- **PdfGraphicsState** (Interpretation subsystem) — the colors (`PdfColorState`) of the letters.
- **PdfDocumentFont** (Fonts subsystem) — the letter's font.
- **PdfPage** (Document subsystem) — the display transformation, the resolver, `PdfQuadrilateral`, `PdfRectangle`, and
  `PdfDisplayRectangle`.
- **PdfMatrix** (Content subsystem) — the text rendering and display matrices.
- **PdfObject**, **PdfName**, and **PdfString** (Objects subsystem) — reading `/ActualText`.

#### Callers

- Applications — extract the text of pages.

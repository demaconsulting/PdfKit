## Fonts

![Fonts Structure](FontsView.svg)

### Overview

The `Fonts` subsystem provides the fonts that page content shows text with. Today these are the 14 standard fonts that
every PDF reader supplies without embedding (ISO 32000-2 §9.6.2.2): the Helvetica, Times, and Courier families and the
Symbol and ZapfDingbats fonts. For each font the subsystem reports Adobe's published metrics, encodes text into the
font's character codes, measures text with or without kerning, and creates the font dictionary that a document refers
to. Its abstraction, `PdfFont`, is designed so that the planned TrueType and composite (CID) fonts plug in behind the
same members.

The subsystem lives in the `Fonts/` source folder. Its consumer-facing types (`PdfFont`, `PdfStandardFont`,
`PdfStandardFontName`, `PdfFontMetrics`, and `PdfUnmappableCharacterHandling`) are in the root namespace
`DemaConsulting.PdfKit`; its internals are in `DemaConsulting.PdfKit.Fonts`. It contains four units:

- **PdfFont** — the public font abstraction: encoding, measurement, line height, and the internal extension points
  that every font kind implements, with the glyph value (`PdfGlyph`) and the per-document font resource
  (`PdfFontResource`).
- **PdfStandardFont** — the 14 standard fonts: one instance each, metrics, widths, and kerning from the embedded AFM
  files, and their Type1 font dictionaries.
- **AfmParser** — reads Adobe Font Metrics files into the values above.
- **StandardEncodings** — WinAnsiEncoding, the built-in encodings of Symbol and ZapfDingbats with their Unicode
  mapping through the Adobe Glyph List, and access to the embedded font data files.

The subsystem embeds third-party data, imported unmodified under `Fonts/thirdparty/` (see the provenance README
there): Adobe's 14 Core14 AFM files with Adobe's notice `MustRead.html`, and the Adobe Glyph List and ITC Zapf Dingbats
Glyph List. Adobe's terms let the AFM files be redistributed only together with the notice, so the notice is embedded
with them in the library and packed with the glyph lists into the package.

The subsystem does not draw text: the content building code writes the codes it produces into content streams and
registers the font dictionaries in page resources. It embeds no font programs and does not read fonts from documents.

### Interfaces

**PdfFont**: The subsystem's public font abstraction.

- *Type*: Public abstract class; only the library derives from it (its constructor is `private protected`).
- *Role*: Provider, consumed by applications (to measure and encode text) and by the content building code.
- *Contract*: `BaseFontName` and `Metrics` (a `PdfFontMetrics` in 1/1000 of the font size); `CanEncode(string)`;
  `Encode(string, PdfUnmappableCharacterHandling = Substitute)` returns the font codes; `MeasureWidth(string,
  double fontSize, bool kerning = false)` returns points; `GetLineHeight(double fontSize)` returns
  `(Ascent − Descent) × fontSize / 1000`.
- *Constraints*: Immutable and thread-safe. A null text throws `ArgumentNullException`; a non-finite font size or an
  undefined handling value throws `ArgumentOutOfRangeException`; a character the font cannot encode with
  `PdfUnmappableCharacterHandling.Throw` throws `ArgumentException` naming the character and its index.

**PdfFont extension points**: The internal contract between fonts and the content building code.

- *Type*: Internal members of `PdfFont`: `MapText(string, PdfUnmappableCharacterHandling)` returns the `PdfGlyph`
  values of a text; `MeasureGlyphs(ReadOnlySpan<PdfGlyph>, bool kerning)` and `GetKerning(PdfGlyph, PdfGlyph)` give
  advances in 1/1000 of the font size; `GetCodeBytes(ReadOnlySpan<PdfGlyph>)` writes the codes for a text-showing
  operator; `CreateResource(Func<PdfObject, PdfReference> addObject)` creates the font's dictionary in one document
  and returns a `PdfFontResource` whose `Reference` goes into resource dictionaries and whose `RecordUse` receives the
  glyphs every text-showing operation shows.
- *Role*: Provider, consumed by the content building code, which caches one `PdfFontResource` per font and document
  so that every page and form of a document shares one font dictionary.
- *Contract*: Each font kind implements `TryMapCodePoint`, `SubstituteGlyph`, `GetKerning`, and `CreateResource`;
  the shared members are implemented once in `PdfFont`, so codes written and widths measured always agree.
- *Constraints*: `CreateResource` adds objects only through the callback, so whatever the callback throws (for
  example `ObjectDisposedException` from a disposed document) propagates.

**PdfStandardFont**: The 14 standard fonts.

- *Type*: Public sealed class deriving from `PdfFont`, with the static properties `Helvetica` … `ZapfDingbats`,
  `Get(PdfStandardFontName)`, and `Name`.
- *Role*: Provider, consumed by applications and the content building code.
- *Contract*: One instance per font; metrics and widths from the AFM files; WinAnsiEncoding for the text fonts and
  built-in encodings for Symbol and ZapfDingbats; the question mark (space for ZapfDingbats) as substitute.
- *Constraints*: Thread-safe; each font loads its data once, on first use of its metrics or text members. An
  undefined name throws `ArgumentOutOfRangeException`.

**Object model** (consumed): `PdfDictionary`, `PdfName`, `PdfReference`, and `PdfObject` to build font dictionaries,
`PdfRectangle` (part of the *PdfPage* unit) for the font bounding box, and `PdfFormatException` (see *PdfException*)
to report corrupt embedded data.

### Design

The four units form a pipeline that runs once per font, on first use:

1. `StandardEncodings` (through its `FontDataResources` class) reads the font's AFM file from the library's embedded
   resources.
2. `AfmParser` turns the file into an `AfmFontMetrics` value: global values, character metrics by glyph name, and
   kerning pairs by glyph name.
3. `PdfStandardFont` selects the encoding (WinAnsiEncoding, or a built-in encoding that `StandardEncodings` builds
   from the AFM codes and the glyph lists) and derives per-code tables: the width of each code by its glyph name, the
   kerning adjustment of each code pair, and the substitute glyph.
4. `PdfFont` uses these tables through `TryMapCodePoint`, `GetKerning`, and `SubstituteGlyph` to encode and measure
   text.

The AFM files number glyphs in Adobe's standard encoding, not in WinAnsiEncoding (code 39 is the right single quotation
mark in the AFM file but the apostrophe in WinAnsiEncoding), and some WinAnsi glyphs, such as the euro sign, are
unencoded there. Widths and kerning pairs are therefore always looked up by glyph name through the encoding in use.

Text is processed by Unicode scalar value: `PdfFont` combines surrogate pairs before asking the font, so a font that
covers characters beyond the Basic Multilingual Plane can map them. A `PdfGlyph` carries its code length, one byte for
the standard fonts and two for the planned composite fonts, and `GetCodeBytes` writes codes most significant byte
first, as ISO 32000-2 §9.4.3 requires.

The font dictionary is created per document because a font instance is shared by all documents while each document
needs its own indirect object. The content building code owns the per-document cache (keyed by font instance) and
calls `CreateResource` on a cache miss. The standard fonts add a single dictionary and need no record of the glyphs
used. The planned TrueType support will derive from `PdfFontResource` to collect the glyphs passed to `RecordUse` and
will add a completion step before saving that writes the font subset, widths, and ToUnicode map; this step is not part
of the current design because no requirement needs it yet.

Standard font dictionaries carry no `/Widths` array: ISO 32000-2 lets readers take the widths of the standard 14
fonts from their own copy of the same metrics. The text fonts name `/WinAnsiEncoding`, because without an encoding
entry a reader would use the font's standard encoding, which does not match the codes written.

The following diagram shows the data flow when a font is first used:

```mermaid
flowchart LR
    R[Embedded AFM file] --> P[AfmParser]
    P --> S[PdfStandardFont tables]
    E[StandardEncodings] --> S
    G[Glyph lists] --> E
    S --> F[PdfFont: encode and measure]
    F --> C[Content building code]
```

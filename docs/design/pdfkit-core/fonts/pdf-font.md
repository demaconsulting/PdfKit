### PdfFont

![Fonts Structure](FontsView.svg)

#### Purpose

The `PdfFont` unit is the font abstraction of the library. Its single responsibility is to turn text into font codes
and widths in the same way for every font kind, so that layout and content code are written once against
`PdfFont`, and each font kind only provides its character mapping, widths, kerning, and font dictionary.

Source files: `src/DemaConsulting.PdfKit.Core/Fonts/PdfFont.cs`, `PdfFontMetrics.cs`,
`PdfUnmappableCharacterHandling.cs`, `PdfGlyph.cs`, and `PdfFontResource.cs`.

#### Data Model

- **PdfFont** (public abstract class) holds no state of its own. Abstract members: `BaseFontName` (string),
  `Metrics` (`PdfFontMetrics`), and the internal `SubstituteGlyph`, `TryMapCodePoint`, `GetKerning`, and
  `CreateResource`. The constructor is `private protected`, so only library font kinds exist.
- **PdfFontMetrics** (public sealed record, required init properties) holds `Ascent`, `Descent`, `CapHeight`,
  `XHeight`, `BoundingBox` (`PdfRectangle`), `ItalicAngle`, `IsFixedPitch`, `UnderlinePosition`, and
  `UnderlineThickness`, all in glyph space units (1/1000 of the font size) except the angle in degrees.
- **PdfUnmappableCharacterHandling** (public enum): `Substitute` (default) and `Throw`.
- **PdfGlyph** (internal readonly record struct): `Code` (uint), `CodeLength` (1 or 2 bytes), and `Width` (1/1000 of
  the font size), plus the init-only `Text` (`string?`), the Unicode text the glyph shows, which embedded fonts record
  for their ToUnicode maps; null unless a font sets it. Invariant: `Code < 256^CodeLength`. For embedded fonts the
  two-byte code is the glyph ID.
- **PdfFontResource** (internal class): `Reference` (`PdfReference`, never null) to the font dictionary in one
  document, and the virtual `RecordUse(ReadOnlySpan<PdfGlyph>)` and `Complete(Action<PdfObjectId, PdfObject>)`, which
  do nothing in the base class.

All types are immutable except `PdfFontResource`, whose derived classes may collect glyphs; fonts are thread-safe.

#### Key Methods

**MapText(string text, PdfUnmappableCharacterHandling handling)** (internal): the single mapping from text to glyphs.

- *Algorithm*: Validate the handling value. Walk the text by UTF-16 position; a high surrogate followed by a low
  surrogate is combined into one scalar value, anything else (including an unpaired surrogate) is taken as its own
  value. Call `TryMapCodePoint`; when it fails, throw `ArgumentException` naming `U+XXXX` and the UTF-16 index for
  `Throw`, or use `SubstituteGlyph` for `Substitute`.
- *Postconditions*: One glyph per scalar value, in text order.

**Encode(string text, PdfUnmappableCharacterHandling handling = Substitute)**: `GetCodeBytes(MapText(...))`.

**GetCodeBytes(`ReadOnlySpan<PdfGlyph>` glyphs)** (internal static): sums the code lengths, then writes each code most
significant byte first.

**CanEncode(string text)**: walks the text like `MapText` and returns `false` at the first scalar value the font
cannot map; the empty text returns `true`.

**MeasureWidth(string text, double fontSize, bool kerning = false)**: validates the size is finite, maps with
`Substitute`, and returns `MeasureGlyphs(glyphs, kerning) × fontSize / 1000`.

**MeasureGlyphs(`ReadOnlySpan<PdfGlyph>` glyphs, bool kerning)** (internal): sums the widths and, when kerning, adds
`GetKerning(previous, current)` for each neighbor pair.

**GetKerning(int leftCodePoint, int rightCodePoint, double fontSize)**: validates the size is finite, maps each
character with `TryMapCodePoint` (the substitute glyph when it fails, as `MapText` does for `Substitute`), and returns
the internal `GetKerning(PdfGlyph, PdfGlyph) × fontSize / 1000`, the value `MeasureGlyphs` adds for the pair. Negative
tightens the pair. A standard font reads its AFM `KPX` pairs (the Courier fonts, Symbol, and ZapfDingbats have none),
an embedded font its `GPOS` kern feature or else its `kern` table. No shaping is done.

**GetAdvances(string text, double fontSize, bool kerning = false)**: validates the arguments, maps the text with
`MapText` (one glyph per Unicode scalar value, substituting unmappable characters), and returns for each glyph
`(Width + (kerning and not last ? GetKerning(this, next) : 0)) × fontSize / 1000`. The elements sum to `MeasureWidth` of
the same arguments up to floating-point rounding, and the content builder's kerned `TJ` places each glyph one such
advance after the previous one.

**GetLineHeight(double fontSize)**: validates the size and returns `(Ascent − Descent) × fontSize / 1000`.

**CreateResource(Func<PdfObject, PdfReference> addObject)** (internal abstract): implemented per font kind; called once
per document by the content building code.

**PdfFontResource.Complete(Action<PdfObjectId, PdfObject> setObject)** (virtual): the completion hook. The document
calls it, through its resource cache, before every save and before its pages are imported elsewhere, so that fonts
that embed a font program can write it, and whatever else depends on the glyphs recorded, under the identities they
reserved. The base implementation checks the callback and replaces nothing.

#### Error Handling

Argument errors are reported to the caller: `ArgumentNullException` for a null text or callback (including the
callback of `Complete`),
`ArgumentOutOfRangeException` for a non-finite font size or an undefined handling value, and `ArgumentException` for a
character the font cannot encode when rejection is selected. Nothing is handled locally; whatever a font's
`CreateResource` callback throws propagates.

#### Dependencies

- **PdfObject** (Objects subsystem) — `PdfObject`, `PdfReference`, and `PdfObjectId`, the types of the
  `CreateResource` and `Complete` contracts.
- **PdfPage** (Document subsystem) — `PdfRectangle` for `PdfFontMetrics.BoundingBox`.

#### Callers

- **PdfStandardFont** — derives from `PdfFont` and `PdfFontMetrics`, and creates `PdfGlyph` and `PdfFontResource`
  values.
- **PdfEmbeddedFont** — derives from `PdfFont`, creates `PdfGlyph` values with their `Text`, and derives its
  per-document resource from `PdfFontResource`, overriding `RecordUse` and `Complete`.
- **ResourceRegistry** (Content subsystem) — creates and caches the resources and completes them.
- **Applications** — measure and encode text through the public members.

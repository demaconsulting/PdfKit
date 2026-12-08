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
  the font size). Invariant: `Code < 256^CodeLength`.
- **PdfFontResource** (internal class): `Reference` (`PdfReference`, never null) to the font dictionary in one
  document, and the virtual `RecordUse(ReadOnlySpan<PdfGlyph>)`, empty in the base class.

All types are immutable except `PdfFontResource`, whose derived classes may collect glyphs; fonts are thread-safe.

#### Key Methods

**MapText(string text, PdfUnmappableCharacterHandling handling)** (internal): the single mapping from text to glyphs.

- *Algorithm*: Validate the handling value. Walk the text by UTF-16 position; a high surrogate followed by a low
  surrogate is combined into one scalar value, anything else (including an unpaired surrogate) is taken as its own
  value. Call `TryMapCodePoint`; when it fails, throw `ArgumentException` naming `U+XXXX` and the UTF-16 index for
  `Throw`, or use `SubstituteGlyph` for `Substitute`.
- *Postconditions*: One glyph per scalar value, in text order.

**Encode(string text, PdfUnmappableCharacterHandling handling = Substitute)**: `GetCodeBytes(MapText(...))`.

**GetCodeBytes(ReadOnlySpan<PdfGlyph> glyphs)** (internal static): sums the code lengths, then writes each code most
significant byte first.

**CanEncode(string text)**: walks the text like `MapText` and returns `false` at the first scalar value the font
cannot map; the empty text returns `true`.

**MeasureWidth(string text, double fontSize, bool kerning = false)**: validates the size is finite, maps with
`Substitute`, and returns `MeasureGlyphs(glyphs, kerning) × fontSize / 1000`.

**MeasureGlyphs(ReadOnlySpan<PdfGlyph> glyphs, bool kerning)** (internal): sums the widths and, when kerning, adds
`GetKerning(previous, current)` for each neighbor pair.

**GetLineHeight(double fontSize)**: validates the size and returns `(Ascent − Descent) × fontSize / 1000`.

**CreateResource(Func<PdfObject, PdfReference> addObject)** (internal abstract): implemented per font kind; called once
per document by the content building code.

#### Error Handling

Argument errors are reported to the caller: `ArgumentNullException` for a null text or callback,
`ArgumentOutOfRangeException` for a non-finite font size or an undefined handling value, and `ArgumentException` for a
character the font cannot encode when rejection is selected. Nothing is handled locally; whatever a font's
`CreateResource` callback throws propagates.

#### Dependencies

- **PdfObject** (Objects subsystem) — `PdfObject` and `PdfReference`, the types of the `CreateResource` contract.
- **PdfPage** (Document subsystem) — `PdfRectangle` for `PdfFontMetrics.BoundingBox`.

#### Callers

- **PdfStandardFont** — derives from `PdfFont` and `PdfFontMetrics`, and creates `PdfGlyph` and `PdfFontResource`
  values.
- **Applications** — measure and encode text through the public members.

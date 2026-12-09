### PdfStandardFont

![Fonts Structure](FontsView.svg)

#### Purpose

The `PdfStandardFont` unit provides the 14 standard fonts. Its single responsibility is to turn each font's embedded
Adobe metrics and encoding into the character mapping, widths, kerning, substitute glyph, and font dictionary that
`PdfFont` needs, and to let decoded fonts of existing documents find the standard font a name refers to, with its
widths by glyph name and its built-in encoding.

Source files: `src/DemaConsulting.PdfKit.Core/Fonts/PdfStandardFont.cs` and `PdfStandardFontName.cs`.

#### Data Model

- **PdfStandardFontName** (public enum): `Helvetica`, `HelveticaBold`, `HelveticaOblique`, `HelveticaBoldOblique`,
  `TimesRoman`, `TimesBold`, `TimesItalic`, `TimesBoldItalic`, `Courier`, `CourierBold`, `CourierOblique`,
  `CourierBoldOblique`, `Symbol`, and `ZapfDingbats`, in this order.
- **PdfStandardFont** (public sealed class): `Name`, `BaseFontName` (the PostScript name, such as `Times-BoldItalic`),
  and a `Lazy<FontData>` loaded in `ExecutionAndPublication` mode. A static array holds the single instance of each
  font, indexed by name; the static properties and `Get` return from it.
- **FontData** (private, immutable): `Metrics`, `Encoding` (`StandardEncoding`), `Widths` (`short[256]`),
  `WidthsByName` (`Dictionary<string, short>`, the AFM width of every glyph by name), `HasGlyph`
  (`bool[256]`), `Kerning` (`Dictionary<int, short>` keyed by `left << 8 | right`), and `Substitute` (`PdfGlyph`).
  Widths and kerning values are whole font units (1/1000 of the font size), which is how the Core14 AFM files state
  them; `short` keeps the tables at a quarter of the memory of `double` values for the widths and about two thirds
  for the kerning dictionary, and the values are widened to `double` where `PdfGlyph` and `GetKerning` use them.

#### Key Methods

**FontData.Load(PdfStandardFont font)**: builds the font's tables on first use.

- *Algorithm*:
  1. Read `{BaseFontName}.afm` through `FontDataResources` and parse it with `AfmParser`.
  2. Select the encoding: `StandardEncodings.CreateSymbol` or `CreateZapfDingbats` from the AFM codes and glyph names
     for the two symbolic fonts, `StandardEncodings.WinAnsi` for the others.
  3. For each code 0 to 255, take the glyph name from the encoding and its width (converted by `ToFontUnits`) from the
     AFM character metrics by name; record which codes have a glyph and the codes of each glyph name.
  4. Convert each AFM kerning pair (its adjustment converted by `ToFontUnits`) into adjustments for every combination
     of the codes of its two glyph names.
  5. Choose the substitute: the code of `?`, else of the space.
  6. Build `PdfFontMetrics`: the AFM values, with `Ascender ?? FontBBox.Top`, `Descender ?? FontBBox.Bottom`,
     `CapHeight ?? ascent`, and `XHeight ?? 0`.
- *Postconditions*: The tables are immutable and shared by all threads.

**TryMapCodePoint(int codePoint, out PdfGlyph glyph)**: succeeds when the encoding has a code for the character and the
font has a glyph at that code; the glyph is `(code, 1, Widths[code])`.

**GetKerning(PdfGlyph left, PdfGlyph right)**: the table value for the code pair, or 0.

**ToFontUnits(double value)** (internal static): returns the value as a `short` when it is a whole number from
-32,768 to 32,767, and otherwise throws `PdfFormatException`, because only corrupt data has other values. Pure.

**CreateResource(Func<PdfObject, PdfReference> addObject)**: adds
`<</Type /Font /Subtype /Type1 /BaseFont /{BaseFontName} /Encoding /WinAnsiEncoding>>` (without `/Encoding` for
Symbol and ZapfDingbats) through the callback and returns `new PdfFontResource(reference)`. It does not load the
font's data. No `/Widths` array is written, which ISO 32000-2 allows for the standard 14 fonts.

**Get(PdfStandardFontName name)**: returns the instance of a defined name.

**TryGetByName(string name, out PdfStandardFont? font)** (static): returns the font whose PostScript name equals the
name. Otherwise the name, without spaces, is split at the first comma or hyphen into a family and a style, a trailing
`PSMT`, `MT`, or `PS` is removed from each, and the family is matched case-insensitively: `Helvetica` and `Arial`;
`Times`, `TimesRoman`, and `TimesNewRoman`; `Courier` and `CourierNew` select the regular face of their standard
family, and the style (`""`, `Roman`, `Regular`, `Normal`; `Bold`; `Italic`, `Oblique`; `BoldItalic`,
`BoldOblique`) selects one of its four faces by offset in `PdfStandardFontName`; `Symbol` and `ZapfDingbats` or
`Dingbats` ignore the style. Any other family or style finds nothing. Subset tags are left to the caller.

**TryGetGlyphWidth(string glyphName, out double width)** (internal): the AFM width of a glyph name from
`WidthsByName`, also for glyphs no code of the writing encoding reaches.

**GetBuiltInEncoding()** (internal): the font's own encoding for Symbol and ZapfDingbats, `StandardEncodings.Standard`
for the text fonts; the encoding a document's font dictionary naming the font without `/Encoding` uses.

#### Error Handling

`Get` throws `ArgumentOutOfRangeException` for an undefined name, and `CreateResource`, `TryGetByName`, and
`TryGetGlyphWidth` throw `ArgumentNullException` for a null argument. Loading throws `PdfFormatException` when the
embedded data is corrupt (a parse error, a width or kerning value that is not a whole number in the `short` range, or
neither a question mark nor a space glyph) and `InvalidOperationException` when a file is not embedded; both mean a
broken build and cannot occur with the shipped data. `Lazy<T>` caches such an exception, so every later use reports it
again.

#### Dependencies

- **PdfFont** — the base class, `PdfFontMetrics`, `PdfGlyph`, and `PdfFontResource`.
- **AfmParser** — parses the AFM files.
- **StandardEncodings** — WinAnsiEncoding, the built-in encodings, and `FontDataResources`.
- **PdfObject**, **PdfName**, **PdfDictionary** (Objects subsystem) — the font dictionary.
- **PdfPage** (Document subsystem) — `PdfRectangle` for the bounding box.
- **PdfException** — `PdfFormatException` for corrupt data.

#### Callers

- **Applications** — select fonts and encode and measure text.
- **The content building code** — through the `PdfFont` extension points.
- **PdfDocumentFont** — the name lookup, the built-in encodings, and the widths by glyph name.
- **PdfContentInterpreter** (Interpretation subsystem) — `Get(name).Metrics` (ascent and descent) for the glyph boxes of
  standard fonts without a font descriptor.

### AfmParser

![Fonts Structure](FontsView.svg)

#### Purpose

The `AfmParser` unit reads Adobe Font Metrics (AFM) files (Adobe Technical Note 5004). Its single responsibility is to
turn the text of an AFM file into the font-wide values, character metrics, and kerning pairs that text layout needs.

Source files: `src/DemaConsulting.PdfKit.Core/Fonts/AfmParser.cs` and `AfmFontMetrics.cs`.

#### Data Model

- **AfmFontMetrics** (internal sealed record, required init properties): `FontName` (string), `FontBoundingBox`
  (`AfmBoundingBox`), `ItalicAngle`, `IsFixedPitch`, `UnderlinePosition`, `UnderlineThickness` (defaults 0, false, 0,
  0 when absent), `CapHeight`, `XHeight`, `Ascender`, `Descender` (nullable: null when absent), `Characters`
  (`IReadOnlyList<AfmCharacterMetric>` in file order), and `KernPairs` (`IReadOnlyList<AfmKernPair>` in file order).
- **AfmBoundingBox** (record struct): `Left`, `Bottom`, `Right`, `Top`.
- **AfmCharacterMetric** (record struct): `Code` (−1 for an unencoded glyph, else 0 to 255), `Name`, `Width`.
- **AfmKernPair** (record struct): `Left` and `Right` glyph names and `Adjustment`.

The values keep the file's glyph space units; the parser derives nothing, so each font decides how to fill gaps.

#### Key Methods

**Parse(string text)**: parses a complete file.

- *Algorithm*: Split the text into lines (LF; a trailing CR is trimmed with the other whitespace) and skip blank lines.
  A section state machine dispatches each line by its first token:
  - *Start*: the first line must be `StartFontMetrics`.
  - *Header*: `FontName`, `FontBBox` (four numbers), `ItalicAngle`, `IsFixedPitch` (`true` or `false`),
    `UnderlinePosition`, `UnderlineThickness`, `CapHeight`, `XHeight`, `Ascender`, and `Descender` are stored;
    `StartCharMetrics` enters the character section, `StartKernPairs` (or `StartKernPairs0`) the kerning section, and
    `EndFontMetrics` ends parsing; other keys (comments, names, versions, composites) are skipped.
  - *Character metrics*: each line is split at `;` into items whose first token is the key; `C` (decimal) or `CH`
    (hexadecimal enclosed in exactly one pair of angle brackets, such as `<56>`; any other form is malformed) gives the
    code, `WX` or `W0X` the width, and `N` the name; other items (bounding boxes, ligatures) are skipped.
    `EndCharMetrics` returns to the header.
  - *Kerning pairs*: `KPX left right adjustment` lines are stored; other pair kinds are skipped. `EndKernPairs`
    returns to the header.
- *Postconditions*: `EndFontMetrics` was reached, and the font name, bounding box, and character section are present.
  Numbers are parsed with the invariant culture and must be finite.

#### Error Handling

`PdfFormatException` is thrown for a missing start or end line, a file ending inside a section, a missing font name,
bounding box, or character section, a character without code, width, or name, a code outside −1 to 255, a value that
is not a number or boolean, or a `KPX` line that is not two names and a number; the message names the line.
`ArgumentNullException` is thrown for a null text. The parser reads only the library's own embedded data, so errors
mean corrupt data and are never tolerated.

#### Dependencies

- **PdfException** — `PdfFormatException`.

#### Callers

- **PdfStandardFont** — parses each standard font's AFM file on first use.

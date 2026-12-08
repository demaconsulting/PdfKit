### StandardEncodings

![Fonts Structure](FontsView.svg)

#### Purpose

The `StandardEncodings` unit provides the single-byte encodings of the standard fonts and access to the embedded font
data. Its responsibility is the mapping between Unicode characters, font codes, and glyph names: WinAnsiEncoding for
the text fonts and the built-in encodings of Symbol and ZapfDingbats, together with reading the data files these
mappings and the font metrics come from.

Source files: `src/DemaConsulting.PdfKit.Core/Fonts/StandardEncodings.cs` (with the `StandardEncoding` class) and
`FontDataResources.cs`.

#### Data Model

- **StandardEncoding** (internal sealed class, immutable): a `string?[256]` of glyph names per code (null for an
  undefined code) and a `Dictionary<int, byte>` from Unicode scalar value to code.
- **StandardEncodings** (internal static class): three constant strings of WinAnsi glyph names (0x20 to 0x7E, 0x80 to
  0x9F with `-` for undefined codes, 0xA0 to 0xFF), the code page 1252 Unicode values for 0x80 to 0x9F, the Symbol
  Greek aliases (U+0394 `Delta`, U+03A9 `Omega`, U+03BC `mu`), and three `Lazy<T>` values: WinAnsiEncoding, the Adobe
  Glyph List, and the ITC Zapf Dingbats Glyph List.
- **FontDataResources** (internal static class): the resource prefix `DemaConsulting.PdfKit.Fonts.Data.`, the
  resource suffix `.gz` (the embedded copies are gzip-compressed; see *Font Data Storage* in the *Fonts* subsystem
  design), and the file names of the notice and the glyph lists. It is stateless.

#### Key Methods

**WinAnsi** (property): builds WinAnsiEncoding once by placing the three name tables at their codes (218 defined codes)
and mapping each defined code to its Unicode value, which is the code itself except from 0x80 to 0x9F, where it is
the code page 1252 character. The space and hyphen glyphs appear again at 0xA0 and 0xAD, which therefore map
U+00A0 and U+00AD. Codes below 0x20, 0x7F, 0x81, 0x8D, 0x8F, 0x90, and 0x9D stay undefined, so no character maps to
them (ISO 32000-2 Annex D notes that readers may show some of them as bullets, but they are reserved).

**CreateBuiltIn(codeNames, toUnicode, aliases)**: places each glyph name at its code (codes outside 0 to 255 are
ignored), maps each glyph's Unicode value to its code with the lowest code winning, then adds each alias at the code of
its glyph name when that glyph is encoded.

**CreateSymbol(codeNames)**: `CreateBuiltIn` with the Adobe Glyph List and the Greek aliases, because the Adobe Glyph
List maps `Delta`, `Omega`, and `mu` to the increment, ohm, and micro signs.

**CreateZapfDingbats(codeNames)**: `CreateBuiltIn` with the ITC Zapf Dingbats Glyph List, falling back to the Adobe
Glyph List for names it lacks (`space`).

**ParseGlyphList(string text)**: reads lines `name;XXXX[ XXXX…]`, skipping blank lines and `#` comments; entries with
several values (character sequences) are skipped, and the first entry of a duplicated name is kept.

**FontDataResources.ReadBytes(string fileName)**: opens the manifest resource
`DemaConsulting.PdfKit.Fonts.Data.{name}.gz` of the library assembly, decompresses it through a `GZipStream` into a
memory stream, and returns a new array holding exactly the bytes of the original third-party file. Exposed so the
bytes can be compared with the checksums recorded at import.

**FontDataResources.ReadText(string fileName)**: `ReadBytes` decoded as Latin-1 (the files are ASCII), which maps
every byte to one character.

#### Error Handling

`ParseGlyphList` throws `PdfFormatException` naming the line when a line is not a name and hexadecimal values separated
by one semicolon. `ReadBytes` and `ReadText` throw `InvalidOperationException` when the file is not embedded, and
`InvalidDataException` (from `GZipStream`) when the embedded copy is not valid gzip data. All of these mean a broken
build. Null arguments throw `ArgumentNullException`; an encoding table that does not have 256 entries throws
`ArgumentException`.

#### Dependencies

- **PdfException** — `PdfFormatException`.
- The embedded data files under `Fonts/thirdparty/` (Adobe Core14 AFM files with `MustRead.html`, `glyphlist.txt`,
  and `zapfdingbats.txt`), compressed by the project file at build time and embedded with logical names by file
  name.
- **System.IO.Compression** (.NET) — `GZipStream` to decompress the embedded copies.

#### Callers

- **PdfStandardFont** — selects WinAnsiEncoding or builds the built-in encodings, and reads the AFM files through
  `FontDataResources`.

### ToUnicodeCMapWriter

![Fonts Structure](FontsView.svg)

#### Purpose

The `ToUnicodeCMapWriter` unit writes the ToUnicode CMaps (ISO 32000-2 §9.10.3, Adobe Technical Note 5411) that map
the two-byte codes of a composite font back to Unicode text. Its single responsibility is the exact CMap text for a
given code-to-text map.

Source file: `src/DemaConsulting.PdfKit.Core/Fonts/ToUnicodeCMapWriter.cs`.

#### Data Model

N/A - the unit is a stateless static class. Its constants are `MaxBlockEntries` (100 entries per `bfchar` block, the
PostScript limit) and `MaxTextLength` (256 UTF-16 code units, the 512-byte limit of a CMap destination string).

#### Key Methods

**Write(IReadOnlyDictionary&lt;int, string&gt; map)**: writes the CMap.

- *Algorithm*:
  1. Validate every entry: codes 0 to 65535, texts of 1 to 256 UTF-16 code units.
  2. Write the fixed header: `/CIDInit /ProcSet findresource begin`, `12 dict begin`, `begincmap`, the
     `/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >>`, `/CMapName /Adobe-Identity-UCS`,
     `/CMapType 2`, and the codespace range `<0000> <FFFF>`.
  3. Sort the entries by code and write them in `bfchar` blocks of at most 100 entries, each as
     `<XXXX> <UTF-16BE hex>` with uppercase hexadecimal digits.
  4. Write the fixed trailer: `endcmap`, `CMapName currentdict /CMap defineresource pop`, `end`, `end`.
- *Postconditions*: the output is ASCII with LF line endings and depends only on the map, so the same map always gives
  the same bytes; an empty map gives the frame without a `bfchar` block.

Each code gets its own `bfchar` entry rather than a `bfrange`: the codes of a subset are sparse glyph IDs, so ranges
would rarely apply, and single entries keep the output simple to verify.

#### Error Handling

`ArgumentNullException` for a null map, `ArgumentOutOfRangeException` for a code outside 0 to 65535, and
`ArgumentException` for a null, empty, or too long text. All entries are validated before any output is produced.
Texts are written as UTF-16 code units unchanged; producing valid text is the caller's responsibility.

#### Dependencies

N/A - the unit uses only the .NET base class library.

#### Callers

- The Fonts subsystem's embedded-font code, which writes the ToUnicode stream of each embedded font when a document
  is saved.

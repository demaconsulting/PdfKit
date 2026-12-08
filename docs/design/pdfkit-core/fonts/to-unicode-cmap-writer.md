### ToUnicodeCMapWriter

![Fonts Structure](FontsView.svg)

#### Purpose

The `ToUnicodeCMapWriter` unit writes the ToUnicode CMaps (ISO 32000-2 §9.10.3, Adobe Technical Note 5411) that map
the two-byte codes of a composite font back to Unicode text. Its single responsibility is the exact CMap text for a
given code-to-text map and a given set of codes that show no text of their own.

Source file: `src/DemaConsulting.PdfKit.Core/Fonts/ToUnicodeCMapWriter.cs`.

#### Data Model

N/A - the unit is a stateless static class. Its constants are `MaxBlockEntries` (100 entries per `bfchar` block, the
PostScript limit) and `MaxTextLength` (256 UTF-16 code units, the 512-byte limit of a CMap destination string).

#### Key Methods

**Write(IReadOnlyDictionary&lt;int, string&gt; map, IReadOnlyCollection&lt;int&gt;? emptyCodes = null)**: writes the
CMap.

- *Algorithm*:
  1. Validate every entry of `map`: codes 0 to 65535, texts of 1 to 256 UTF-16 code units; collect the entries in a
     dictionary sorted by code.
  2. Validate every code of `emptyCodes` (0 to 65535, not a key of `map`) and add it with the empty text; a code
     listed twice is written once.
  3. Write the fixed header: `/CIDInit /ProcSet findresource begin`, `12 dict begin`, `begincmap`, the
     `/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >>`, `/CMapName /Adobe-Identity-UCS`,
     `/CMapType 2`, and the codespace range `<0000> <FFFF>`.
  4. Split the sorted entries into consecutive chunks of at most 100 (`Chunk`, one linear pass) and write each chunk
     as a `bfchar` block, each entry as `<XXXX> <UTF-16BE hex>` with uppercase hexadecimal digits, or as
     `<XXXX> <>` for a code without text.
  5. Write the fixed trailer: `endcmap`, `CMapName currentdict /CMap defineresource pop`, `end`, `end`.
- *Postconditions*: the output is ASCII with LF line endings and depends only on the entries, so the same entries
  always give the same bytes; no entries give the frame without a `bfchar` block.

Each code gets its own `bfchar` entry rather than a `bfrange`: the codes of a subset are sparse glyph IDs, so ranges
would rarely apply, and single entries keep the output simple to verify.

An empty destination (`<XXXX> <>`) states that a code shows no text of its own. A reader that finds no entry for a
code extracts it in its own way, often as the glyph ID taken as a character; with the empty destination it extracts
nothing. Embedded fonts use it for the glyphs that never received a text in the document, such as the other glyphs of
a multi-glyph cluster, whose text the cluster's first glyph already carries. An empty destination is preferred over a
zero-width character such as U+200B, which readers would extract as a character.

#### Error Handling

`ArgumentNullException` for a null map; `ArgumentOutOfRangeException` for a code of `map` or `emptyCodes` outside 0
to 65535; `ArgumentException` for a null, empty, or too long text, or for a code of `emptyCodes` that is also a key of
`map`. All entries are validated before any output is produced. Texts are written as UTF-16 code units unchanged;
producing valid text is the caller's responsibility.

#### Dependencies

N/A - the unit uses only the .NET base class library.

#### Callers

- The Fonts subsystem's embedded-font code, which writes the ToUnicode stream of each embedded font when a document
  is saved.

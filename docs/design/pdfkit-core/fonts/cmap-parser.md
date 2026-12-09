### CMapParser

![Fonts Structure](FontsView.svg)

#### Purpose

The `CMapParser` unit reads the CMaps that documents embed: the `/Encoding` CMaps of Type 0 fonts, which split strings
into codes and map codes to CIDs, and the `/ToUnicode` CMaps of any font, which map codes to text. Its single
responsibility is turning CMap programs into a queryable `CMap`, tolerantly and within fixed limits, and providing the
predefined CMaps PdfKit supports (Identity-H and Identity-V).

Source files (in `src/DemaConsulting.PdfKit.Core/Fonts/`): `CMapParser.cs`, `CMap.cs`, and `CodespaceRange.cs`.

#### Data Model

- **CodespaceRange** (internal readonly record struct): `Length` (1 to 4 bytes), `Low`, and `High` (big-endian
  unsigned values).
- **CMap** (internal sealed class): the own and effective codespace ranges (own followed by the parent chain's), a
  dictionary of `cidchar` mappings, lists of `cidrange` and notdef ranges (`MappedRange`: low, high, start CID), a
  dictionary of single-code Unicode texts (`bfchar` and array-form `bfrange`), a list of incrementing Unicode ranges
  (`UnicodeRange`: low, high, start text), `Name`, `WritingMode`, `UseCMapName`, `Parent`, `IsIdentity`,
  `IsUnknownPredefined`, `MappingCount`, and `Warnings` (at most 100).
- **CMapParser** (internal static class): stateless; a private `Operand` record (kind, bytes, integer, name, array
  items) and a private `EntryReader` delegate that reads one entry of a block.

Constants: `CMap.MaxMappings` = 1,048,576 (each code of a range counted, codespace ranges included),
`CMap.MaxRangeSpan` = 65,536, and `CMap.MaxUnicodeLength` = 256 (UTF-16 code units of text per code, so that the text of
one glyph stays small however often the content shows it). Codes are looked up by value (`<20>` and `<0020>` are the
same code); four-byte values above 0x7FFFFFFF are stored as negative `int` values consistently. Invariant: a CMap is
filled while loading and only read afterwards.

#### Key Methods

**CMapParser.Parse(data)**: reads tokens with the `Lexer`. Non-keywords become operands (strings, integers, names,
arrays of strings; other tokens become empty operands); the last two are remembered. Keywords start blocks
(`begincodespacerange`, `begincidchar`, `begincidrange`, `beginnotdefchar`, `beginnotdefrange`, `beginbfchar`,
`beginbfrange`), which are read by `ReadBlock` up to the matching `end…` keyword (any other keyword also ends the block,
with a warning); `usecmap` after a name records `UseCMapName`; `def` after `/WMode n` or `/CMapName /name` sets the
writing mode or name; everything else is skipped.

**ReadBlock(lexer, cmap, endKeyword, arity, readEntry, entry)**: reads each entry as soon as its operands are read,
keeping only those operands (a window of `arity`, two or three), so a block of any length is read in constant memory.
When the window is full, the block's entry reader (`ReadCodespaceRange`, `ReadCidChar`, `ReadCidRange`, `ReadBfChar`,
or `ReadBfRange`) returns how many operands it used: all of them for an entry read; one for an entry whose types do
not match (two for a code with an unknown glyph name), with a warning, the rest kept as the start of the next entry; or
none when the CMap holds `MaxMappings` mappings, after which the rest of the block is still lexed to its end keyword
(so the CMap's later definitions are read) but nothing is kept. Operands left at the end that form no entry are
reported. Codes must be strings of 1 to 4 bytes, of equal length in a range.
`bfchar` destinations are strings (UTF-16BE) or glyph names (`GlyphNames.ToUnicode`); `bfrange` destinations are a
string or an array of strings, one per code (codes past the array's end are not mapped). `AddUnicodeChar` and
`AddUnicodeRange` cut a text longer than `MaxUnicodeLength` to that length (one less when the cut would split a
surrogate pair) with a warning.

**Lexical errors**: a `PdfFormatException` from the lexer is recorded and parsing resumes one byte after its offset;
an error at `(` (an unterminated literal string) ends the CMap, since scanning it again from each later byte would take
quadratic time.

**CMap.ReadCode(bytes, out length, out matched)**: for lengths 1 to 4, the first codespace range of that length that
contains the bytes, byte by byte, ends the code. Otherwise the code is as long as the shortest range whose first byte
matches, or the shortest range, never past the end, and is unmatched. Without ranges, codes are two bytes.

**CMap.GetCid(code)**: the CMap's and then its parents' `cidchar`, `cidrange`, or Identity mappings; then the notdef
mappings of the chain; else null. **CMap.GetUnicode(code)**: the chain's single-code texts, then its ranges, where the
code's offset is added to the last character (a surrogate pair counting as one) of the start text; a result beyond
U+10FFFF, a surrogate, or a text that would grow past `MaxUnicodeLength` (a last character incremented into a
surrogate pair) gives null.

**CMap.AttachParent(parent)**: sets the parent, appends its effective ranges, and inherits its writing mode unless
the CMap set its own. **CMap.CreateIdentity(vertical)** and **CMap.CreateUnknownPredefined(name)**: two-byte
codespace 0000 to FFFF; Identity maps codes to equal CIDs; the stand-in maps nothing, takes the vertical mode from a
`-V` suffix, and records a warning.

**CMap.DecodeDestination(bytes)**: UTF-16BE (`Encoding.BigEndianUnicode`, unpaired surrogates becoming U+FFFD); a
single byte is that character; the last byte of another odd-length destination is ignored.

#### Error Handling

Nothing is thrown for malformed data: every defect (lexical error, wrong operand types, overlong codes, reversed or
overlong ranges, mappings beyond the limit, destinations longer than `MaxUnicodeLength`, blocks ended by the wrong
keyword, unknown predefined CMaps) is recorded
in `Warnings` and the rest of the CMap is read. The memory a parse takes is bounded by the CMap's limits and one
entry's operands, not by the length of a block, and its time is linear in the data (the size of which the caller
bounds: `PdfDocumentFont` decodes a CMap stream to at most 16 MiB). Reaching `MaxMappings` drops the rest of the
current block. `ReadCode` throws
`ArgumentException` for an empty span; `CreateUnknownPredefined` and `AttachParent` throw `ArgumentNullException` for
null arguments.

#### Dependencies

- **Lexer** (Parsing subsystem) — tokens of the CMap program.
- **SimpleFontEncoding** — `GlyphNames.ToUnicode` for glyph-name destinations.
- **PdfException** — the lexer's `PdfFormatException`, caught and recorded.

#### Callers

- **PdfDocumentFont** — parses encoding and ToUnicode CMaps and builds the predefined CMaps.

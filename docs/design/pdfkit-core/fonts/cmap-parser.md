### CMapParser

![Fonts Structure](FontsView.svg)

#### Purpose

The `CMapParser` unit reads the CMaps that documents embed: the `/Encoding` CMaps of Type 0 fonts, which split strings
into codes and map codes to CIDs, and the `/ToUnicode` CMaps of any font, which map codes to text. Its single
responsibility is turning CMap programs into a queryable `CMap`, tolerantly and within fixed limits, and providing the
predefined CMaps: Identity-H and Identity-V built in, and every other predefined CMap (the CJK CMaps, and the CID to
Unicode maps of the Adobe CJK collections) from providers registered through `PdfPredefinedCMaps`, so that the data
lives in the optional `DemaConsulting.PdfKit.CJK` package (PdfKitCjk) and Core stays free of it.

Source files (in `src/DemaConsulting.PdfKit.Core/Fonts/`): `CMapParser.cs`, `CMap.cs`, `CodespaceRange.cs`,
`PdfPredefinedCMaps.cs`, and `IPdfPredefinedCMapProvider.cs`.

#### Data Model

- **CodespaceRange** (internal readonly record struct): `Length` (1 to 4 bytes), `Low`, and `High` (big-endian
  unsigned values).
- **CMap** (internal sealed class): the own and effective codespace ranges (own followed by the parent chain's), a
  dictionary of `cidchar` mappings, lists of `cidrange` and notdef ranges (`MappedRange`: low, high, start CID), a
  dictionary of single-code Unicode texts (`bfchar` and array-form `bfrange`; an empty destination is stored as an empty
  text, meaning "no text"), a list of incrementing Unicode ranges (`UnicodeRange`: low, high, start text; an empty start
  text again means "no text"), `Name`, `WritingMode`, `UseCMapName`, `Parent`, `IsIdentity`, `IsUnknownPredefined`,
  `MappingCount`, and `Warnings` (at most 100).
- **CMapParser** (internal static class): stateless; a private `Operand` record (kind, bytes, integer, name, array
  items, and whether array elements were skipped) and a private `EntryReader` delegate that reads one entry of a block.
- **RangeIndex** (private sealed class of `CMap`): for each of the CID, notdef, and Unicode range lists with at least 32
  ranges, the first codes sorted ascending with the position of each range, built on first use and again when ranges
  were added; `IsSorted` is false when two ranges overlap. The index is published through a volatile write after a
  build under a lock on the range list, so many threads making the first lookups of a finished CMap build it once and
  never see a half-built one.
- **IPdfPredefinedCMapProvider** (public interface): `TryGetCMap(name, out ReadOnlyMemory<byte> data)`, the bytes of a
  predefined CMap resource in Adobe's CMap syntax; thread-safe, no exception for unknown names, same bytes for the same
  name.
- **PdfPredefinedCMaps** (public static class): the process-wide registry. State: one snapshot (`Registry`) of the
  registered providers (an array) and the parsed CMaps by name (`ConcurrentDictionary`), replaced as a whole whenever
  the registration changes and read without a lock; whether discovery ran. Public members `Register`, `Unregister`, and
  `IsAvailable`; internal `TryGetCMap`, `HasProvider`, and `Reset` (for tests).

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
surrogate pair) with a warning. An empty destination is a complete entry that is kept (it counts as a mapping and is
reserved against the limits): the code maps to no text, and the first mapping of a code wins even when it is empty.

**Lexical errors**: a `PdfFormatException` from the lexer is recorded and parsing resumes one byte after its offset;
an error at `(` (an unterminated literal string) ends the CMap, since scanning it again from each later byte would take
quadratic time.

**CMap.ReadCode(bytes, out length, out matched)**: for lengths 1 to 4, the first codespace range of that length that
contains the bytes, byte by byte, ends the code. Otherwise the code is as long as the shortest range whose first byte
matches, or the shortest range, never past the end, and is unmatched. Without ranges, codes are two bytes.

**CMap.GetCid(code)**: the CMap's and then its parents' `cidchar`, `cidrange`, or Identity mappings; then the notdef
mappings of the chain; else null. Range lookups scan the list in the order read when it has fewer than 32 ranges or
overlapping ranges (the first range containing the code wins); otherwise they binary-search the sorted index for the
last range starting at or below the code and test its end, which, because the ranges do not overlap, finds the same
range. The Unicode range lookup works the same way. **CMap.TryGetUnicode(code, out text)**: the chain's single-code
texts, then its ranges, where the code's offset is added to the last character (a surrogate pair counting as one) of the
start text; it returns true when the CMap states a mapping, with a null text for an empty destination (explicitly no
text), and false when it states none; a result beyond U+10FFFF, a surrogate, or a text that would grow past
`MaxUnicodeLength` (a last character incremented into a surrogate pair) gives false with a null text.
**CMap.GetUnicode(code)** is the text of `TryGetUnicode`, or null. **CMap.HasUnicodeMappings** is true when the CMap or
its parents state any Unicode mapping, an empty destination included. **CMap.HasUnicodeText** is true only when the CMap
or its parents map at least one code to non-empty text, so a CMap of only empty destinations is not a text source.

**CMap.AttachParent(parent)**: sets the parent, appends its effective ranges, and inherits its writing mode unless
the CMap set its own. **CMap.CreateIdentity(vertical)** and **CMap.CreateUnknownPredefined(name)**: two-byte
codespace 0000 to FFFF; Identity maps codes to equal CIDs; the stand-in maps nothing, takes the vertical mode from a
`-V` suffix, and records a warning.

**PdfPredefinedCMaps.TryGetCMap(name)**: `Identity-H` and `Identity-V` are built in. Otherwise a cached parse is
returned; else the registered providers are asked in registration order and the first that returns non-empty data
wins; when none has the name and discovery has not run, discovery runs once (`EnsureDiscovered`, under the registry lock
so that concurrent first uses wait for it) and the providers are asked again. Discovery loads the assembly
`DemaConsulting.PdfKit.CJK` with `Assembly.Load` and invokes the static method `Register` of
`DemaConsulting.PdfKit.CJK.PdfKitCjk` by reflection; a missing, unreadable, or failing package is ignored (the flag is
set either way). The data is parsed with `CMapParser.Parse`, the name is set when the data states none, and a
`usecmap` name is resolved recursively (at most eight levels) through the same lookup, attached with `AttachParent`;
when the used CMap is not available the CMap is not available either. A lookup takes one snapshot and uses its
providers and its cache throughout; parsing is serialized by a lock of the snapshot that re-checks the cache, so
concurrent first uses of a name ask the providers and parse it once and share the one instance. `Register` and
`Unregister` publish a new snapshot with an empty cache under the lock, so a CMap that was parsed from an older provider
list while the registration changed is cached only in the older snapshot and is never served afterwards; registering
an instance already registered does nothing. `HasProvider` runs discovery and
reports whether any provider is registered, which decides whether diagnostics suggest the CJK package. The registry is
not trimming-safe by itself: a trimmed application calls `PdfKitCjk.Register()` explicitly.

**CMap.DecodeDestination(bytes)**: UTF-16BE (`Encoding.BigEndianUnicode`, unpaired surrogates becoming U+FFFD); a
single byte is that character; the last byte of another odd-length destination is ignored.

#### Error Handling

Nothing is thrown for malformed data: every defect (lexical error, wrong operand types, overlong codes, reversed or
overlong ranges, mappings beyond the limit, destinations longer than `MaxUnicodeLength`, blocks ended by the wrong
keyword, destination arrays of other elements than strings, unavailable predefined CMaps) is recorded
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
- **PdfKitCjk** (optional package, found by reflection only; no compile-time dependency) — provides the CJK data.

#### Callers

- **PdfDocumentFont** — parses encoding and ToUnicode CMaps, asks `PdfPredefinedCMaps` for predefined CMaps and for the
  CID to Unicode maps of CJK collections.
- **PdfKitCjk** — registers its provider with `PdfPredefinedCMaps.Register`.

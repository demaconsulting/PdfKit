### PdfDocumentFont

![Fonts Structure](FontsView.svg)

#### Purpose

The `PdfDocumentFont` unit is a font read from an existing document. Its single responsibility is decoding: turning
the bytes a content stream shows into character codes, and each code into its Unicode text, CID, glyph ID, glyph name,
and widths, while reporting the font's descriptor, Type 3 entries, and embedded program. It consults the embedded
program only for what maps codes to glyphs (built-in encodings, charsets, character maps), never for outlines. It is
the font abstraction of text extraction and content interpretation, and it is not a `PdfFont`, because it cannot show
new text.

Source files (all in `src/DemaConsulting.PdfKit.Core/Fonts/`): `PdfDocumentFont.cs` (loading, codes, text,
`GetUnmappedReason`, CIDs,
glyph IDs), `PdfDocumentFont.Simple.cs` (encoding of simple fonts), `PdfDocumentFont.Composite.cs` (descendant
CIDFont, encoding CMap, CIDToGIDMap, character collection description), `PdfDocumentFont.Type3.cs`,
`PdfDocumentFont.Widths.cs`,
`PdfDocumentFont.Programs.cs` (embedded programs: built-in encodings, glyph IDs, program text, advances),
`PdfDocumentFont.Streams.cs` (the font-stream size limits and the `StreamCache`), and the value types
`PdfDocumentFontKind.cs`, `PdfFontDescriptor.cs`, `PdfFontProgram.cs`, `PdfFontProgramKind.cs`, and
`PdfCharacterCode.cs`.

#### Data Model

`PdfDocumentFont` is a public sealed partial class. Its public state, set once while loading:

- `Kind` (`PdfDocumentFontKind`: `Type1`, `MMType1`, `TrueType`, `Type3`, `Type0CidFontType0`, `Type0CidFontType2`,
  `Unknown`), `IsComposite`, `BaseFontName` (empty when absent), `StandardFont` (`PdfStandardFontName?`), and
  `Dictionary` (the font dictionary).
- `Descriptor` (`PdfFontDescriptor?`), `Program` (`PdfFontProgram?`), `IsSymbolic`, `IsVertical`, and `FontMatrix`
  (`PdfMatrix`; [0.001 0 0 0.001 0 0] except for Type 3 fonts).
- `Type3CharProcs`, `Type3Resources` (`PdfDictionary?`), `Type3BoundingBox` (`PdfRectangle?`), `ProgramFontMatrix`
  (`PdfMatrix?`: the embedded Type 1 or CFF program's matrix; the CFF default when its Top DICT states none; null
  otherwise or when not invertible), `DetectedProgramKind` (`PdfFontProgramKind?`: the format the embedded program's
  data actually has, recognized from its first bytes; null without a program or for unrecognized data), and `Warnings`
  (at most 100 strings).

Private state: the resolver, the `StreamCache` the font was loaded with, the ToUnicode `CMap` (null when absent,
dangling, not a stream, undecodable, or without mappings; one with only empty destinations is kept, because its empty
destinations still give those codes no text; shared with the other fonts of the cache that name the same stream; the
internal `HasToUnicode` tells whether it maps at least one code to non-empty text (`CMap.HasUnicodeText`), so a map of
only empty destinations is not usable, which `PdfAObjectScan` uses for the PDF/A level A and U check), the
`SimpleFontEncoding` of simple fonts, the encoding `CMap` of composite fonts (Identity-H when unusable), the CIDToGIDMap
(`ushort[]`, at most 65,536 entries; null for Identity), the simple widths (`double[256]`, NaN where not stated), the
stated `/MissingWidth`, and for composite fonts `/DW` (default 1000), `/DW2` (default 880 and −1000), and the `/W` and
`/W2` tables (`CidMetrics<T>`: a dictionary of individual values, at most 1,048,576, and a list of ranges, each at most
65,536 CIDs; the first value given for a CID wins). From the embedded program: the `Type1FontInfo` of a Type 1 program,
the `CffFontReader` of a CFF program (bare or the `CFF ` table of an OpenType program), and the `CmapTable` subtables of
a TrueType or OpenType program — the best Unicode subtable without (3, 0), the (3, 0) subtable, and the (1, 0) subtable
(null when the program has no `cmap` table) — and the program's `post` glyph names (`SfntPostNames`, null without a
version 1.0 or 2.0 table), the program's advances (`ushort[]` from `hmtx`, with `head.unitsPerEm`) and the
`GlyphOutlineProbe` of its TrueType outlines (null without `glyf` and `loca`), all held by a private `ProgramInfo` read
once per program stream and format and shared.

Font-stream limits (internal constants): `MaxProgramBytes` = 64 MiB (the largest fonts in use, complete CJK and
pan-Unicode fonts, are 15 to 30 MB), `MaxCMapBytes` = 16 MiB (a CMap mapping every glyph of a 65,536-glyph font one by
one takes about 1.5 MB; 16 MiB holds about as many single mappings as a CMap keeps), and `MaxCidToGidMapBytes` = 1 MiB
(only 65,536 two-byte entries, 128 KiB, are read).

`StreamCache` (internal sealed nested class): a dictionary from (stream instance, use) to the result read from the
stream (a `LoadedCMap` with its warnings, a `ProgramInfo`, or a `ushort[]` CIDToGIDMap) or a `Failure` (the message of
the exception it raised); `Budget` (`FilterPipeline.DecodeBudget?`, set by the caller; null for the size limits only);
and `BudgetRefusals`, the count of decodes refused because the budget had too little left. A use is `CMapUse`,
`CidToGidMapUse`, or `ProgramUse(kind)`, so a stream read as two formats is read once per format.

`PdfFontDescriptor` is a public sealed record of the descriptor entries (`FontName`, `FontFamily`, `Flags`,
`FontBoundingBox`, `ItalicAngle`, `Ascent`, `Descent`, `CapHeight`, `XHeight`, `StemV`, `MissingWidth`,
`FontWeight`, `Dictionary`) with the flag tests `IsFixedPitch`, `IsSerif`, `IsSymbolic`, `IsNonsymbolic`, and
`IsItalic`; missing or malformed entries read as 0 or null. `PdfFontProgram` is a public sealed class holding `Kind`
(`PdfFontProgramKind`: `Type1`, `TrueType`, `Type1C`, `CidFontType0C`, `OpenType`, `Unknown`), `Stream`, and the
resolver. `PdfCharacterCode` is a public readonly record struct (`CharacterCode`, `Length`).

Invariant: after `Load` returns nothing changes, so every lookup is a pure read.

#### Key Methods

**Load(fontDictionary, resolver)**: loads with a new `StreamCache` without a budget, so only the size limits apply.

**Load(fontDictionary, resolver, streams)** (internal): checks the arguments, then runs each loading step inside a guard
that turns a `PdfException` into a warning: kind and name (subtype; `Type0`, or no subtype with `/DescendantFonts`, is
composite; the name without its subset tag is looked up with `PdfStandardFont.TryGetByName` for Type 1, MMType1, and
TrueType fonts; a `/BaseFont` that is a string rather than a name is decoded by `ReadBaseFontName` as a text string,
`PdfString.ToText` (UTF-16BE with a byte order mark, UTF-8 with one, else PDFDocEncoding), with NUL characters removed
and the result trimmed, and a warning `The /BaseFont entry is a string, not a name; ...` is added; a string with no
usable text leaves the name empty with a warning, and once the descriptor is read (for simple fonts before the standard
font, the widths, and the encoding are used) the descriptor's `/FontName` becomes the `BaseFontName` and the standard
font lookup is repeated for it); the ToUnicode CMap; then the composite or simple entries. A CMap stream the font names
(`LoadCMap`) is read once per cache: it is decoded within `MaxCMapBytes` and parsed by `CMapParser`, its warnings copied
with a `CMap:` prefix, and its parent taken from the stream's `/UseCMap` (a stream, read recursively at most 4 levels
deep within the same limit and never a stream already on the chain, or a name) or the `usecmap` operand; Identity-H and
Identity-V are created directly and other names become `CMap.CreateUnknownPredefined` stand-ins. The loaded CMap and its
warnings are kept by the cache; a later font naming the same stream takes them without decoding.

**StreamCache.Read(stream, use, read)**: returns the kept result of the stream and use; a kept failure is thrown again
as a `PdfFormatException` with its message. Otherwise runs `read`, keeping its result, or the message of the
`PdfException` it throws, unless `BudgetRefusals` grew meanwhile (a refused stream may be read under a later budget).
**StreamCache.Decode(stream, resolver, maxBytes)**: decodes through `PdfStream.DecodeCompletely` with a budget of its
own whose limit is the smaller of `maxBytes` and what `Budget` has left, so every filter's output is bounded by both
(intermediate outputs of a chain included); what that budget used is charged to `Budget` whatever the outcome. A
failure that spent the stream's budget when the limit came from `Budget` (not from `maxBytes`) counts as a refusal and
is rethrown as a `PdfFormatException` naming the font data limit. Unfiltered data is returned without copying.

**LoadComposite**: the encoding CMap (Identity-H with a warning when `/Encoding` is unusable or an embedded CMap has
neither codespace ranges nor CID mappings), `IsVertical` from its writing mode, the descendant (the first element of
`/DescendantFonts`, or a bare dictionary) with its subtype as the kind and its `/BaseFont` when the font has none, its
descriptor and program, `/CIDToGIDMap` for CIDFontType2 (Identity, absent, or a stream of two-byte big-endian glyph
IDs, decoded within `MaxCidToGidMapBytes` and read once per cache), and the widths.

**LoadProgram**: takes the `ProgramInfo` of the program stream and format from the cache, reading it on first use
(`ReadProgram`): the stream is decoded within `MaxProgramBytes` (the decoded array used as it is when it fills one) and
read by kind: `Type1FontReader.Read` with the stream's `/Length1`; `CffFontReader.Read` for `Type1C` and
`CIDFontType0C`; `SfntReader.TryReadTableDirectory` for TrueType and OpenType, whose `CFF ` table goes to
`CffFontReader`, whose `cmap` table gives the three `CmapTable` subtables (the glyph count from `maxp`, else 65,536),
whose `post` table gives the glyph names (`SfntPostNames.Read`; null for versions other than 1.0 and 2.0), and whose
`head`, `hhea`, and `hmtx` tables give the advances (`ReadSfntAdvances`: units per em from 16 to 16384, the
full metrics the `hmtx` table holds, up to `hhea.numberOfHMetrics`; none, silently, when a table is missing or short).
`ReadProgram` reads only the program and its stream dictionary, so its result can be shared. Reader warnings are kept
with a `Font program:` prefix and copied into each font; a program that is not an sfnt font adds a warning, and a simple
TrueType font whose program has neither a `cmap` table nor a CFF table adds one. The font then takes the readers, the
subtables, the advances, and the program's font matrix.

**LoadSimple**: descriptor, `IsSymbolic` (descriptor flag, else Symbol or ZapfDingbats), program, the encoding
(`SimpleFontEncoding.Create` over the default base: for fonts other than TrueType, the built-in encoding of an embedded
Type 1 or name-keyed CFF program; else the standard font's built-in encoding for Symbol and ZapfDingbats, none for
other symbolic fonts, WinAnsiEncoding for TrueType, StandardEncoding otherwise; ZapfDingbats names for
ZapfDingbats; producer conventions only without a ToUnicode map), and `/FirstChar`, `/LastChar`, `/Widths`, and
`/MissingWidth`; a TrueType font without `/Widths` takes the width of each code from the program's advances
(`LoadProgramWidths`: the advance of the glyph `GetGlyphId` selects, times 1000 / units per em, for every code that
selects a glyph other than 0; glyphs beyond the full metrics share the last advance). Type 3 fonts first read
`/FontMatrix` (six finite numbers with a nonzero normal determinant, else the
default with a warning), `/CharProcs`, `/Resources`, and `/FontBBox`.

**ReadCode(bytes, out length)** and **ReadCodes(bytes)**: one byte for simple fonts; `CMap.ReadCode` for composite
fonts. An empty span throws in `ReadCode` and yields an empty list in `ReadCodes`.

**GetUnicode(code)**: the sources are tried in a fixed precedence, and the first that states something decides:

1. **ToUnicode CMap, for the codes it maps.** A mapped code gives its text. A code the CMap maps to an empty destination
   (`CMap.TryGetUnicode` true with a null text) has no text, and no lower source is consulted for it (an earlier review
   fix, B04). A code the CMap does not state anything about falls through to the next source: a *partial* CMap overrides
   only the codes it maps, as in pdf.js. A CMap that maps nothing at all is not kept (it is ignored with the warning
   `The ToUnicode CMap maps no codes; it is ignored.`), so every code falls through.
2. **Simple fonts: the encoding's glyph name** (`/Differences` over the base encoding or the default base) through the
   Adobe Glyph List (`SimpleFontEncoding.GetUnicode`).
3. **Simple fonts: the embedded program's Unicode character map**: the lowest Unicode value the program's Unicode
   subtable gives the glyph the code selects (`GetGlyphId`).
4. **Simple fonts: the glyph's `post` table name.** The glyph the code selects through the program's character map
   (a symbolic TrueType font's (3, 0) subtable under 0xF000, or its (1, 0) subtable, which have no Unicode values) is
   named by the `post` table (`SfntPostNames`: version 1.0 or 2.0, with the 258 standard Macintosh names), and the name
   gives text through `GlyphNames.ToUnicode` (no producer conventions; glyph 0 has none).

For composite fonts, after the ToUnicode CMap: the text the code's CID (not 0) has in the CID to Unicode map of the
font's Adobe CJK character collection when the font has one, else the text of the glyph's name in a name-keyed CFF
program (`GlyphNames.ToUnicode` without producer conventions). The collection map is found when the composite font is
loaded (`LoadCollectionUnicode`), only for a font without a ToUnicode map whose encoding CMap is not an unavailable
predefined one and whose descendant's `/CIDSystemInfo`
has registry Adobe and the ordering Japan1, GB1, CNS1, Korea1, or KR: it is the CMap `Adobe-{ordering}-UCS2` from
`PdfPredefinedCMaps` (a ToUnicode-style CMap whose codes are CIDs), or, when no provider has it, the name is remembered
for the reason. **GetCid(code)**: null for simple fonts and unavailable predefined CMaps; otherwise
`CMap.GetCid(code) ?? 0`. A composite font's predefined encoding CMap comes from `PdfPredefinedCMaps.TryGetCMap` (shared
and immutable; its warnings are copied into the font's), else the stand-in `CMap.CreateUnknownPredefined`.
**GetGlyphName(code)**: the encoding's glyph name of simple fonts, else (when the encoding names no glyph for the code)
the `post` table name of the glyph the code selects in the embedded TrueType program (null for glyph 0 and unnamed
glyphs); the charset name of a CIDFontType0 font's name-keyed CFF glyph. This is the name `PdfLetter.GlyphName` reports.

**GetGlyphId(code)**: composite fonts map the CID through the CIDToGIDMap (0 past its end); CIDFontType0 fonts without
one use a CID-keyed CFF charset (glyph 0 for CIDs it lacks), or the CID itself in a name-keyed program (0 at or beyond
the glyph count) or without a program. Simple fonts:

- *TrueType with a `cmap` table* (ISO 32000-2 §9.6.5.4): a nonsymbolic font first selects by name — the encoding's glyph
  name (StandardEncoding filling undefined codes), its single Unicode character through the Unicode subtable, else its
  MacRomanEncoding code through the (1, 0) subtable; then every font selects by byte — the code under 0xF000, 0xF100,
  0xF200, or alone in the (3, 0) subtable, else the code in the (1, 0) subtable; a symbolic font then tries the name;
  last the code itself is looked up in the Unicode subtable, because producers often mark Latin fonts symbolic. That
  last step is skipped (glyph 0, nothing is drawn) for a nonsymbolic font whose encoding names the character of the code
  with a name that has a Unicode value (`EncodingNamesCharacter`): code 0xE0 is U+2021 in MacRomanEncoding, so a font
  whose only subtable is (3, 1) mapping U+00E0 has no glyph for it, and the glyph the code's own value U+00E0 selects
  would be the wrong character. Names without a Unicode value (`g23` of a subset font) and symbolic fonts keep the
  fallback. The code-based (1, 0) lookup runs only when the program has a (1, 0) subtable.
- *Name-keyed CFF*: the code's glyph name selects the charset glyph of that name (0 when absent); without a name, or
  with unknown charset names, the program's built-in encoding selects the glyph directly.
- *Otherwise* (Type 1 programs select glyphs by name only, Type 3 fonts, no program): null.

**IsGlyphOutlineEmpty(glyphId)** (internal): tells, from the structure of the embedded program alone, that a glyph has
no outline to draw, for the hidden-text reason `GlyphDrawsNothing`. A CFF program (bare, or the `CFF ` table of an
OpenType program) answers through `CffFontReader.IsCharStringEmpty`, which reads the CharStrings INDEX lazily (kept
after the first query) and hands the glyph's charstring to `GlyphOutlineProbe.IsCharStringEmpty`; a TrueType program (an
sfnt with `glyf`, `loca`, `head`, and `maxp`) answers through the `GlyphOutlineProbe` that `ProgramInfo.Outlines` holds.
The probe never draws or validates outlines: a TrueType glyph is empty when its `loca` range has length 0 or its header
states 0 contours (a composite glyph, a range outside `glyf`, a glyph past the glyph count, and a malformed range are
not empty); a charstring is empty when it consists only of numbers, stem hints, hint masks, moves, and an `endchar` with
at most a width operand, walking at most 10,000 operators, and anything else (a line, a curve, `callsubr`, `callgsubr`,
an escaped operator, an accent composition, no `endchar`, a truncated operand) is not provably empty. Type 1 programs,
Type 3 fonts, standard fonts, and fonts without a program answer false (the extractor handles Type 3 glyphs by
interpreting their procedure).

**GetWidth(code)**: composite fonts look up the CID in `/W`, else `/DW`, divided by 1000. Simple fonts take the stated
width (or, for a TrueType font without `/Widths`, the program's advance), else the stated `/MissingWidth`, else the
standard font's AFM width of the code's glyph name, else 0; glyph
space values are multiplied by 0.001, or by the font matrix's `A` for Type 3 fonts.

**GetVerticalMetrics(code)**: the CID's `/W2` values divided by 1000, else (`DW2[1]`, half the width, `DW2[0]`) /
1000.

**GetUnmappedReason()**: a short explanation, for diagnostics, of why codes of this font have no Unicode text; never
null or empty, never throws. It answers by inspecting the font, not a code, and names only the sources the font has
(`DescribeSimpleSources`): for a simple font with a ToUnicode map
`the ToUnicode map has no entry for these codes, and {sources} for them`, without one
`no ToUnicode map, and {sources} for these codes`, where the sources are `the encoding gives no text` (no `cmap` table
in an embedded program, or no program), `the encoding and the character map of the font program give no text` (a program
with a `cmap` table), or `the encoding, and the character map and glyph names of the font program` (a program with a
`cmap` table), or `the encoding, and the character map and glyph names of the font program, give no text` (a program
that has a `cmap` table and `post` names; `post` names without a `cmap` table are never consulted, since no code selects
a glyph); for a composite font with a ToUnicode map `the ToUnicode map has no entry for these codes`, without one
`CID font without ToUnicode`, or, when the encoding CMap is a predefined CMap no provider has,
`CID font without ToUnicode; predefined CMap UniJIS-UCS2-H (character collection Adobe-Japan1) is not available` (naming
the CMap and, when its descendant font's `/CIDSystemInfo` gives both `/Registry` and `/Ordering`, the character
collection, read lazily by the private `DescribeCharacterCollection` through `ResolveDescendant`; a `PdfException` from
a damaged entry only drops the collection from the text), or, when the collection's CID to Unicode map is not available,
`CID font without ToUnicode; the CID to Unicode map Adobe-Japan1-UCS2 is not available`. Both unavailable forms end with
`; reference DemaConsulting.PdfKit.CJK` while `PdfPredefinedCMaps.HasProvider()` is false, that is while no provider
(which includes the CJK package that discovery would have registered) is registered.

**GetType3CharProc(code)**: the `/CharProcs` stream named by the code's glyph name; null when absent or unreadable.

**PdfFontDescriptor.Read** (internal) and **PdfFontProgram.Find** (internal) read the descriptor and locate the
program in `/FontFile`, `/FontFile2`, or `/FontFile3` (with its `/Subtype`); **PdfFontProgram.GetData(resolver)**
decodes the stream completely within `MaxProgramBytes` (`PdfStream.DecodeToArray`), with the font's resolver by
default.

**Program format detection.** The entry and `/Subtype` only declare the format (`PdfFontProgram.Kind`); producers
mislabel programs (an `OTTO` OpenType font under `/Type1C`, a bare CFF program under `/OpenType` or `/FontFile2`), and
reading a wrongly labeled program with the wrong reader gave a `FontError` and no glyph IDs (a CFF reader on `OTTO`
stopped at "major version 79"). `ReadProgram` therefore recognizes the format from the decoded data with
`PdfFontProgram.Detect` (internal): `OTTO` is OpenType; `00 01 00 00`, `true`, and `ttcf` are TrueType; `%!` and the PFB
marker `80 01` are Type 1; a header of major version 1 whose header size is at least 4 and within the data and whose
offset size is 1 to 4 is bare CFF (`Type1C`; reported as `CidFontType0C` once the reader finds it CID-keyed). The reader
follows the data and the declared kind is used only when the data starts like none of them (so garbage still gets the
declared reader's warnings). When the declaration and the data disagree (`IsSameFormat`: the two CFF kinds are one
format), `DescribeMislabel` adds a warning that names both and says how the program is read; a missing or unknown
`/Subtype` over recognizable data is reported the same way. The detected format is kept in the shared `ProgramInfo`
(cached per stream and declared kind) and exposed as `PdfDocumentFont.DetectedProgramKind`.

**Fallback** (static): a lazily built font loaded from `<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>` with a
resolver for direct objects only.

#### Error Handling

`Load` throws `ArgumentNullException` for null arguments and lets the document's `ObjectDisposedException` pass; every
`PdfException` raised while reading the font's objects (reference cycles, undecodable streams, an undecodable font
program, a font stream decoded beyond its size limit or beyond what the cache's budget has left) is caught per loading
step and recorded as a warning, and the step's defaults apply: a font without its ToUnicode CMap decodes text through
its encoding, without its program it has no program glyph IDs or advances, without its CIDToGIDMap it uses Identity,
and without its encoding CMap it uses Identity-H. Memory and time are bounded: each font stream decodes to at most its
size limit, the CMap parser keeps at most one entry's operands, and with a budget the streams of all fonts loaded with
one cache decode to at most the budget, a shared stream once. The program readers never
throw for malformed program data; their defects are copied into the warnings. Malformed entries of the wrong type are
recorded as warnings without exceptions. `ReadCode` throws `ArgumentException` for an empty span. `GetUnmappedReason`
never throws (an unreadable `/CIDSystemInfo` only drops the character collection from its text). `GetType3CharProc`
returns null when the stream cannot be read. `PdfFontProgram.GetData` propagates the decoding exceptions of `PdfStream`
(including `PdfFormatException` beyond 64 MiB) because the caller asked for the data explicitly. A font is immutable
after loading and thread-safe; a `StreamCache` is used by one thread at a time.

#### Dependencies

- **CMapParser** — parses the encoding and ToUnicode CMaps and builds the predefined Identity CMaps.
- **SimpleFontEncoding** — the encoding of simple fonts.
- **StandardEncodings** — the default base encodings.
- **PdfStandardFont** — the name lookup, built-in encodings, and AFM widths by glyph name.
- **Type1FontReader** — the cleartext font matrix and built-in encoding of embedded Type 1 programs.
- **CffFontReader** — the charset, built-in encoding, and font matrix of embedded CFF programs.
- **SfntReader** — the lenient table directory of embedded TrueType and OpenType programs.
- **CmapTable** — the Unicode, (3, 0), and (1, 0) subtables of their character maps, and the reverse Unicode lookup.
- **PdfMatrix** (Content subsystem) — the font matrix.
- **PdfObject**, **PdfName**, **PdfString**, **PdfArray**, **PdfDictionary**, and **PdfStream** (Objects subsystem) —
  the font's objects, read through `IPdfObjectResolver`.
- **PdfPage** (Document subsystem) — `PdfRectangle` for bounding boxes.
- **PdfException** — the failures recorded as warnings.
- **FilterPipeline** (Filters subsystem) — `DecodeBudget`, the budget charged for the font streams decoded, through
  `PdfStream.DecodeCompletely`.

#### Callers

- Applications — decode the fonts of page resources.
- **PdfContentInterpreter** (Interpretation subsystem) — loads the fonts content selects (or `Fallback`) through its
  `StreamCache` with the run's font budget (`PdfInterpreterOptions.MaxFontBytes`), splits shown
  strings into codes, and reports each code's text, CID, glyph ID, glyph name, widths, and Type 3 glyph procedure.
- **PdfTextExtractor** (Extraction subsystem) — letters carry the decoded font, its `Warnings` are reported as issues,
  and `GetUnmappedReason()` explains the glyphs without Unicode text; **PdfImageExtractor** reads the
  resources of Type 3 glyph procedures.

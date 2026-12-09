### PdfDocumentFont

![Fonts Structure](FontsView.svg)

#### Purpose

The `PdfDocumentFont` unit is a font read from an existing document. Its single responsibility is decoding: turning
the bytes a content stream shows into character codes, and each code into its Unicode text, CID, glyph ID, glyph name,
and widths, while reporting the font's descriptor, Type 3 entries, and embedded program. It consults the embedded
program only for what maps codes to glyphs (built-in encodings, charsets, character maps), never for outlines. It is
the font abstraction of text extraction and content interpretation, and it is not a `PdfFont`, because it cannot show
new text.

Source files (all in `src/DemaConsulting.PdfKit.Core/Fonts/`): `PdfDocumentFont.cs` (loading, codes, text, CIDs,
glyph IDs), `PdfDocumentFont.Simple.cs` (encoding of simple fonts), `PdfDocumentFont.Composite.cs` (descendant
CIDFont, encoding CMap, CIDToGIDMap), `PdfDocumentFont.Type3.cs`, `PdfDocumentFont.Widths.cs`,
`PdfDocumentFont.Programs.cs` (embedded programs: built-in encodings, glyph IDs, program text), and the value types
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
  otherwise or when not invertible), and `Warnings` (at most 100 strings).

Private state: the resolver, the ToUnicode `CMap` (null when absent or empty), the `SimpleFontEncoding` of simple
fonts, the encoding `CMap` of composite fonts (Identity-H when unusable), the CIDToGIDMap (`ushort[]`, at most 65,536
entries; null for Identity), the simple widths (`double[256]`, NaN where not stated), the stated `/MissingWidth`, and
for composite fonts `/DW` (default 1000), `/DW2` (default 880 and −1000), and the `/W` and `/W2` tables
(`CidMetrics<T>`: a dictionary of individual values, at most 1,048,576, and a list of ranges, each at most 65,536 CIDs;
the first value given for a CID wins). From the embedded program: the `Type1FontInfo` of a Type 1 program, the
`CffFontReader` of a CFF program (bare or the `CFF ` table of an OpenType program), and the `CmapTable` subtables of a
TrueType or OpenType program — the best Unicode subtable without (3, 0), the (3, 0) subtable, and the (1, 0) subtable
(null when the program has no `cmap` table).

`PdfFontDescriptor` is a public sealed record of the descriptor entries (`FontName`, `FontFamily`, `Flags`,
`FontBoundingBox`, `ItalicAngle`, `Ascent`, `Descent`, `CapHeight`, `XHeight`, `StemV`, `MissingWidth`,
`FontWeight`, `Dictionary`) with the flag tests `IsFixedPitch`, `IsSerif`, `IsSymbolic`, `IsNonsymbolic`, and
`IsItalic`; missing or malformed entries read as 0 or null. `PdfFontProgram` is a public sealed class holding `Kind`
(`PdfFontProgramKind`: `Type1`, `TrueType`, `Type1C`, `CidFontType0C`, `OpenType`, `Unknown`), `Stream`, and the
resolver. `PdfCharacterCode` is a public readonly record struct (`Code`, `Length`).

Invariant: after `Load` returns nothing changes, so every lookup is a pure read.

#### Key Methods

**Load(fontDictionary, resolver)**: checks the arguments, then runs each loading step inside a guard that turns a
`PdfException` into a warning: kind and name (subtype; `Type0`, or no subtype with `/DescendantFonts`, is composite;
the name without its subset tag is looked up with `PdfStandardFont.TryGetByName` for Type 1, MMType1, and TrueType
fonts); the ToUnicode CMap; then the composite or simple entries. A CMap stream is decoded and parsed by
`CMapParser`, its warnings copied with a `CMap:` prefix, and its parent taken from the stream's `/UseCMap` (a stream,
read recursively at most 4 levels deep and never a stream already on the chain, or a name) or the `usecmap` operand;
Identity-H and Identity-V are created directly and other names become `CMap.CreateUnknownPredefined` stand-ins.

**LoadComposite**: the encoding CMap (Identity-H with a warning when `/Encoding` is unusable or an embedded CMap has
neither codespace ranges nor CID mappings), `IsVertical` from its writing mode, the descendant (the first element of
`/DescendantFonts`, or a bare dictionary) with its subtype as the kind and its `/BaseFont` when the font has none, its
descriptor and program, `/CIDToGIDMap` for CIDFontType2 (Identity, absent, or a stream of two-byte big-endian glyph
IDs), and the widths.

**LoadProgram**: decodes the program stream and reads it by kind: `Type1FontReader.Read` with the stream's
`/Length1`; `CffFontReader.Read` for `Type1C` and `CIDFontType0C`; `SfntReader.TryReadTableDirectory` for TrueType and
OpenType, whose `CFF ` table goes to `CffFontReader` and whose `cmap` table gives the three `CmapTable` subtables (the
glyph count from `maxp`, else 65,536). Reader warnings are copied with a `Font program:` prefix; a program that is not
an sfnt font, or a simple TrueType program without a `cmap` table, adds a warning.

**LoadSimple**: descriptor, `IsSymbolic` (descriptor flag, else Symbol or ZapfDingbats), program, the encoding
(`SimpleFontEncoding.Create` over the default base: for fonts other than TrueType, the built-in encoding of an embedded
Type 1 or name-keyed CFF program; else the standard font's built-in encoding for Symbol and ZapfDingbats, none for
other symbolic fonts, WinAnsiEncoding for TrueType, StandardEncoding otherwise; ZapfDingbats names for
ZapfDingbats; producer conventions only without a ToUnicode map), and `/FirstChar`, `/LastChar`, `/Widths`, and
`/MissingWidth`. Type 3 fonts first read `/FontMatrix` (six finite numbers with a nonzero normal determinant, else the
default with a warning), `/CharProcs`, `/Resources`, and `/FontBBox`.

**ReadCode(bytes, out length)** and **ReadCodes(bytes)**: one byte for simple fonts; `CMap.ReadCode` for composite
fonts. An empty span throws in `ReadCode` and yields an empty list in `ReadCodes`.

**GetUnicode(code)**: the ToUnicode text; else for simple fonts the encoding's text, then the program's text (the
lowest Unicode value the program's Unicode subtable gives the code's glyph); else for composite fonts the text of the
glyph's name in a name-keyed CFF program (`GlyphNames.ToUnicode` without producer conventions). **GetCid(code)**: null
for simple fonts and unknown predefined CMaps; otherwise `CMap.GetCid(code) ?? 0`. **GetGlyphName(code)**: the
encoding's glyph name of simple fonts; the charset name of a CIDFontType0 font's name-keyed CFF glyph.

**GetGlyphId(code)**: composite fonts map the CID through the CIDToGIDMap (0 past its end); CIDFontType0 fonts without
one use a CID-keyed CFF charset (glyph 0 for CIDs it lacks), or the CID itself in a name-keyed program (0 at or beyond
the glyph count) or without a program. Simple fonts:

- *TrueType with a `cmap` table* (ISO 32000-2 §9.6.5.4): a nonsymbolic font first selects by name — the encoding's
  glyph name (StandardEncoding filling undefined codes), its single Unicode character through the Unicode subtable, else
  its MacRomanEncoding code through the (1, 0) subtable; then every font selects by byte — the code under 0xF000,
  0xF100, 0xF200, or alone in the (3, 0) subtable, else the code in the (1, 0) subtable; a symbolic font then tries the
  name; last the code itself is looked up in the Unicode subtable, because producers often mark Latin fonts symbolic.
- *Name-keyed CFF*: the code's glyph name selects the charset glyph of that name (0 when absent); without a name, or
  with unknown charset names, the program's built-in encoding selects the glyph directly.
- *Otherwise* (Type 1 programs select glyphs by name only, Type 3 fonts, no program): null.

**GetWidth(code)**: composite fonts look up the CID in `/W`, else `/DW`, divided by 1000. Simple fonts take the stated
width, else the stated `/MissingWidth`, else the standard font's AFM width of the code's glyph name, else 0; glyph
space values are multiplied by 0.001, or by the font matrix's `A` for Type 3 fonts.

**GetVerticalMetrics(code)**: the CID's `/W2` values divided by 1000, else (`DW2[1]`, half the width, `DW2[0]`) /
1000.

**GetType3CharProc(code)**: the `/CharProcs` stream named by the code's glyph name; null when absent or unreadable.

**PdfFontDescriptor.Read** (internal) and **PdfFontProgram.Find** (internal) read the descriptor and locate the
program in `/FontFile`, `/FontFile2`, or `/FontFile3` (with its `/Subtype`); **PdfFontProgram.GetData(resolver)**
decodes the stream completely, with the font's resolver by default.

**Fallback** (static): a lazily built font loaded from `<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>` with a
resolver for direct objects only.

#### Error Handling

`Load` throws `ArgumentNullException` for null arguments and lets the document's `ObjectDisposedException` pass; every
`PdfException` raised while reading the font's objects (reference cycles, undecodable streams, an undecodable font
program) is caught per loading step and recorded as a warning, and the step's defaults apply. The program readers never
throw for malformed program data; their defects are copied into the warnings. Malformed entries of the wrong type are
recorded as warnings without exceptions. `ReadCode` throws `ArgumentException` for an empty span. `GetType3CharProc`
returns null when the stream cannot be read. `PdfFontProgram.GetData` propagates the decoding exceptions of `PdfStream`
because the caller asked for the data explicitly. The unit is immutable after loading and thread-safe.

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

#### Callers

- Applications — decode the fonts of page resources.
- **PdfContentInterpreter** (Interpretation subsystem) — loads the fonts content selects (or `Fallback`), splits shown
  strings into codes, and reports each code's text, CID, glyph ID, glyph name, widths, and Type 3 glyph procedure.
- **PdfTextExtractor** (Extraction subsystem) — letters carry the decoded font; **PdfImageExtractor** reads the
  resources of Type 3 glyph procedures.

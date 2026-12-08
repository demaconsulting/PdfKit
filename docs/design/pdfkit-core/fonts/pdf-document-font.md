### PdfDocumentFont

![Fonts Structure](FontsView.svg)

#### Purpose

The `PdfDocumentFont` unit is a font read from an existing document. Its single responsibility is decoding: turning
the bytes a content stream shows into character codes, and each code into its Unicode text, CID, glyph ID, glyph name,
and widths, while reporting the font's descriptor, Type 3 entries, and embedded program. It is the font abstraction of
text extraction and content interpretation, and it is not a `PdfFont`, because it cannot show new text.

Source files (all in `src/DemaConsulting.PdfKit.Core/Fonts/`): `PdfDocumentFont.cs` (loading, codes, text, CIDs,
glyph IDs), `PdfDocumentFont.Simple.cs` (encoding of simple fonts), `PdfDocumentFont.Composite.cs` (descendant
CIDFont, encoding CMap, CIDToGIDMap), `PdfDocumentFont.Type3.cs`, `PdfDocumentFont.Widths.cs`, and the value types
`PdfDocumentFontKind.cs`, `PdfFontDescriptor.cs`, `PdfFontProgram.cs`, `PdfFontProgramKind.cs`, and
`PdfCharacterCode.cs`.

#### Data Model

`PdfDocumentFont` is a public sealed partial class. Its public state, set once while loading:

- `Kind` (`PdfDocumentFontKind`: `Type1`, `MMType1`, `TrueType`, `Type3`, `Type0CidFontType0`, `Type0CidFontType2`,
  `Unknown`), `IsComposite`, `BaseFontName` (empty when absent), `StandardFont` (`PdfStandardFontName?`), and
  `Dictionary` (the font dictionary).
- `Descriptor` (`PdfFontDescriptor?`), `Program` (`PdfFontProgram?`), `IsSymbolic`, `IsVertical`, and `FontMatrix`
  (`PdfMatrix`; [0.001 0 0 0.001 0 0] except for Type 3 fonts).
- `Type3CharProcs`, `Type3Resources` (`PdfDictionary?`), `Type3BoundingBox` (`PdfRectangle?`), and `Warnings` (at most
  100 strings).

Private state: the resolver, the ToUnicode `CMap` (null when absent or empty), the `SimpleFontEncoding` of simple
fonts, the encoding `CMap` of composite fonts (Identity-H when unusable), the CIDToGIDMap (`ushort[]`, at most 65,536
entries; null for Identity), the simple widths (`double[256]`, NaN where not stated), the stated `/MissingWidth`, and
for composite fonts `/DW` (default 1000), `/DW2` (default 880 and −1000), and the `/W` and `/W2` tables
(`CidMetrics<T>`: a dictionary of individual values, at most 1,048,576, and a list of ranges, each at most 65,536 CIDs;
the first value given for a CID wins).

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

**LoadSimple**: descriptor and program, `IsSymbolic` (descriptor flag, else Symbol or ZapfDingbats), the encoding
(`SimpleFontEncoding.Create` over the default base: the standard font's built-in encoding for Symbol and ZapfDingbats,
none for other symbolic fonts, WinAnsiEncoding for TrueType, StandardEncoding otherwise; ZapfDingbats names for
ZapfDingbats; producer conventions only without a ToUnicode map), and `/FirstChar`, `/LastChar`, `/Widths`, and
`/MissingWidth`. Type 3 fonts first read `/FontMatrix` (six finite numbers with a nonzero normal determinant, else the
default with a warning), `/CharProcs`, `/Resources`, and `/FontBBox`.

**ReadCode(bytes, out length)** and **ReadCodes(bytes)**: one byte for simple fonts; `CMap.ReadCode` for composite
fonts. An empty span throws in `ReadCode` and yields an empty list in `ReadCodes`.

**GetUnicode(code)**: the ToUnicode text, else (simple fonts only) the encoding's text. **GetCid(code)**: null for
simple fonts and unknown predefined CMaps; otherwise `CMap.GetCid(code) ?? 0`. **GetGlyphId(code)**: the CID through
the CIDToGIDMap (0 past its end), or the CID itself. **GetGlyphName(code)**: the encoding's glyph name of simple fonts.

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
`PdfException` raised while reading the font's objects (reference cycles, undecodable streams) is caught per loading
step and recorded as a warning, and the step's defaults apply. Malformed entries of the wrong type are recorded as
warnings without exceptions. `ReadCode` throws `ArgumentException` for an empty span. `GetType3CharProc` returns null
when the stream cannot be read. `PdfFontProgram.GetData` propagates the decoding exceptions of `PdfStream` because the
caller asked for the data explicitly. The unit is immutable after loading and thread-safe.

#### Dependencies

- **CMapParser** — parses the encoding and ToUnicode CMaps and builds the predefined Identity CMaps.
- **SimpleFontEncoding** — the encoding of simple fonts.
- **StandardEncodings** — the default base encodings.
- **PdfStandardFont** — the name lookup, built-in encodings, and AFM widths by glyph name.
- **PdfMatrix** (Content subsystem) — the font matrix.
- **PdfObject**, **PdfName**, **PdfString**, **PdfArray**, **PdfDictionary**, and **PdfStream** (Objects subsystem) —
  the font's objects, read through `IPdfObjectResolver`.
- **PdfPage** (Document subsystem) — `PdfRectangle` for bounding boxes.
- **PdfException** — the failures recorded as warnings.

#### Callers

- Applications — decode the fonts of page resources.
- The content interpretation and text extraction units of later steps of the roadmap.

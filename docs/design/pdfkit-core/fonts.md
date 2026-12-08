## Fonts

![Fonts Structure](FontsView.svg)

### Overview

The `Fonts` subsystem provides the fonts that page content shows text with. Today these are the 14 standard fonts that
every PDF reader supplies without embedding (ISO 32000-2 §9.6.2.2): the Helvetica, Times, and Courier families and the
Symbol and ZapfDingbats fonts. For each font the subsystem reports Adobe's published metrics, encodes text into the
font's character codes, measures text with or without kerning, and creates the font dictionary that a document refers
to. Its abstraction, `PdfFont`, is designed so that the planned TrueType and composite (CID) fonts plug in behind the
same members.

The subsystem lives in the `Fonts/` source folder. Its consumer-facing types (`PdfFont`, `PdfStandardFont`,
`PdfStandardFontName`, `PdfFontMetrics`, and `PdfUnmappableCharacterHandling`) are in the root namespace
`DemaConsulting.PdfKit`; its internals are in `DemaConsulting.PdfKit.Fonts`. It contains eight units:

- **PdfFont** — the public font abstraction: encoding, measurement, line height, and the internal extension points
  that every font kind implements, with the glyph value (`PdfGlyph`) and the per-document font resource
  (`PdfFontResource`).
- **PdfStandardFont** — the 14 standard fonts: one instance each, metrics, widths, and kerning from the embedded AFM
  files, and their Type1 font dictionaries.
- **AfmParser** — reads Adobe Font Metrics files into the values above.
- **StandardEncodings** — WinAnsiEncoding, the built-in encodings of Symbol and ZapfDingbats with their Unicode
  mapping through the Adobe Glyph List, and access to the embedded font data files.
- **SfntReader** — reads and validates one face of a TrueType or OpenType font or collection: its tables, metrics,
  embedding permissions, PostScript name, and kerning pairs.
- **CmapTable** — maps Unicode code points to glyph IDs through the face's Unicode character map.
- **TrueTypeSubsetter** — validates the glyph data of TrueType faces and writes font programs: subsets with stable
  glyph IDs, standalone copies of whole faces, and the sfnt table directory with its checksums.
- **ToUnicodeCMapWriter** — writes the ToUnicode CMaps that map glyph codes back to Unicode text.

The last four units are the internal font-program layer for embedding TrueType and OpenType fonts (see *Font
Programs* below).

The subsystem embeds third-party data, imported unmodified under `Fonts/thirdparty/` (see the provenance README
there): Adobe's 14 Core14 AFM files with Adobe's notice `MustRead.html`, and the Adobe Glyph List and ITC Zapf Dingbats
Glyph List. Adobe's terms let the AFM files be redistributed only together with the notice, so the notice is embedded
with them in the library and packed with the glyph lists into the package. The data is stored compressed (see *Font
Data Storage* below).

The subsystem does not draw text: the content building code writes the codes it produces into content streams and
registers the font dictionaries in page resources. It does not read fonts from documents. The font-program units work
on font files at the byte level only: they do not shape text, discover system fonts, or interpret or rasterize glyph
outlines.

### Interfaces

**PdfFont**: The subsystem's public font abstraction.

- *Type*: Public abstract class; only the library derives from it (its constructor is `private protected`).
- *Role*: Provider, consumed by applications (to measure and encode text) and by the content building code.
- *Contract*: `BaseFontName` and `Metrics` (a `PdfFontMetrics` in 1/1000 of the font size); `CanEncode(string)`;
  `Encode(string, PdfUnmappableCharacterHandling = Substitute)` returns the font codes; `MeasureWidth(string,
  double fontSize, bool kerning = false)` returns points; `GetLineHeight(double fontSize)` returns
  `(Ascent − Descent) × fontSize / 1000`.
- *Constraints*: Immutable and thread-safe. A null text throws `ArgumentNullException`; a non-finite font size or an
  undefined handling value throws `ArgumentOutOfRangeException`; a character the font cannot encode with
  `PdfUnmappableCharacterHandling.Throw` throws `ArgumentException` naming the character and its index.

**PdfFont extension points**: The internal contract between fonts and the content building code.

- *Type*: Internal members of `PdfFont`: `MapText(string, PdfUnmappableCharacterHandling)` returns the `PdfGlyph`
  values of a text; `MeasureGlyphs(ReadOnlySpan<PdfGlyph>, bool kerning)` and `GetKerning(PdfGlyph, PdfGlyph)` give
  advances in 1/1000 of the font size; `GetCodeBytes(ReadOnlySpan<PdfGlyph>)` writes the codes for a text-showing
  operator; `CreateResource(Func<PdfObject, PdfReference> addObject)` creates the font's dictionary in one document
  and returns a `PdfFontResource` whose `Reference` goes into resource dictionaries and whose `RecordUse` receives the
  glyphs every text-showing operation shows.
- *Role*: Provider, consumed by the content building code, which caches one `PdfFontResource` per font and document
  so that every page and form of a document shares one font dictionary.
- *Contract*: Each font kind implements `TryMapCodePoint`, `SubstituteGlyph`, `GetKerning`, and `CreateResource`;
  the shared members are implemented once in `PdfFont`, so codes written and widths measured always agree.
- *Constraints*: `CreateResource` adds objects only through the callback, so whatever the callback throws (for
  example `ObjectDisposedException` from a disposed document) propagates.

**PdfStandardFont**: The 14 standard fonts.

- *Type*: Public sealed class deriving from `PdfFont`, with the static properties `Helvetica` … `ZapfDingbats`,
  `Get(PdfStandardFontName)`, and `Name`.
- *Role*: Provider, consumed by applications and the content building code.
- *Contract*: One instance per font; metrics and widths from the AFM files; WinAnsiEncoding for the text fonts and
  built-in encodings for Symbol and ZapfDingbats; the question mark (space for ZapfDingbats) as substitute.
- *Constraints*: Thread-safe; each font loads its data once, on first use of its metrics or text members. An
  undefined name throws `ArgumentOutOfRangeException`.

**Font program units**: The internal interface of the font-program layer.

- *Type*: Internal classes in `DemaConsulting.PdfKit.Fonts`: `SfntReader.GetFaceCount(ReadOnlySpan<byte>)` and
  `SfntReader.ReadFace(byte[], int)` return a validated `SfntFace`; `CmapTable.Read(SfntFace)` and
  `GetGlyphId(int)` map code points; `GlyfTable.Read(SfntFace)` validates TrueType glyph data;
  `TrueTypeSubsetter.Subset(SfntFace, GlyfTable, IReadOnlyCollection<int>)` and `ExtractFace(SfntFace)` return font
  programs; `ToUnicodeCMapWriter.Write(IReadOnlyDictionary<int, string>)` returns CMap data.
- *Role*: Provider, consumed by the embedded-font code of the subsystem.
- *Contract*: All validation of font data happens when a face and its glyph table are read; building font programs and
  CMaps afterwards raises only argument errors. Outputs are deterministic.
- *Constraints*: Stateless or immutable and thread-safe. Malformed data throws `PdfFormatException` with the byte
  offset; fonts PdfKit cannot embed throw `PdfUnsupportedFeatureException` (see *PdfException*).

**Object model** (consumed): `PdfDictionary`, `PdfName`, `PdfReference`, and `PdfObject` to build font dictionaries,
`PdfRectangle` (part of the *PdfPage* unit) for the font bounding box, and `PdfFormatException` (see *PdfException*)
to report corrupt embedded data.

### Design

The four units form a pipeline that runs once per font, on first use:

1. `StandardEncodings` (through its `FontDataResources` class) reads the font's AFM file from the library's embedded
   resources.
2. `AfmParser` turns the file into an `AfmFontMetrics` value: global values, character metrics by glyph name, and
   kerning pairs by glyph name.
3. `PdfStandardFont` selects the encoding (WinAnsiEncoding, or a built-in encoding that `StandardEncodings` builds
   from the AFM codes and the glyph lists) and derives per-code tables: the width of each code by its glyph name, the
   kerning adjustment of each code pair, and the substitute glyph.
4. `PdfFont` uses these tables through `TryMapCodePoint`, `GetKerning`, and `SubstituteGlyph` to encode and measure
   text.

The AFM files number glyphs in Adobe's standard encoding, not in WinAnsiEncoding (code 39 is the right single quotation
mark in the AFM file but the apostrophe in WinAnsiEncoding), and some WinAnsi glyphs, such as the euro sign, are
unencoded there. Widths and kerning pairs are therefore always looked up by glyph name through the encoding in use.

Text is processed by Unicode scalar value: `PdfFont` combines surrogate pairs before asking the font, so a font that
covers characters beyond the Basic Multilingual Plane can map them. A `PdfGlyph` carries its code length, one byte for
the standard fonts and two for the planned composite fonts, and `GetCodeBytes` writes codes most significant byte
first, as ISO 32000-2 §9.4.3 requires.

The font dictionary is created per document because a font instance is shared by all documents while each document
needs its own indirect object. The content building code owns the per-document cache (keyed by font instance) and
calls `CreateResource` on a cache miss. The standard fonts add a single dictionary and need no record of the glyphs
used. The planned TrueType support will derive from `PdfFontResource` to collect the glyphs passed to `RecordUse` and
will add a completion step before saving that writes the font subset, widths, and ToUnicode map; this step is not part
of the current design because no requirement needs it yet.

Standard font dictionaries carry no `/Widths` array: ISO 32000-2 lets readers take the widths of the standard 14
fonts from their own copy of the same metrics. The text fonts name `/WinAnsiEncoding`, because without an encoding
entry a reader would use the font's standard encoding, which does not match the codes written.

The following diagram shows the data flow when a font is first used:

```mermaid
flowchart LR
    R[Embedded gzip copy of the AFM file] --> D[FontDataResources: decompress]
    D --> P[AfmParser]
    P --> S[PdfStandardFont tables]
    E[StandardEncodings] --> S
    G[Glyph lists] --> E
    S --> F[PdfFont: encode and measure]
    F --> C[Content building code]
```

#### Font Programs

Embedding a TrueType or OpenType font needs four steps that the font-program units provide, all at the byte level:

1. `SfntReader` validates one face of the font data (a single font or a face of a collection) and records its tables
   and the values the font descriptor and widths need. Malformed fonts are rejected here, with the byte offset of the
   defect, and so are fonts PdfKit cannot embed (CFF2 or CID-keyed CFF outlines, bitmap-only fonts, web fonts).
2. `CmapTable` maps text to glyph IDs through the best Unicode subtable of the face; a damaged subtable falls back to
   the next one rather than failing.
3. `GlyfTable` (part of `TrueTypeSubsetter`) validates all TrueType glyph data up front: glyph locations, composite
   records, and the absence of composite cycles and of nesting deeper than 16 levels. `TrueTypeSubsetter` then builds a
   subset that keeps the used glyphs and their components at their original glyph IDs and empties the others, or a
   standalone copy of the whole face; `SfntWriter` (also part of `TrueTypeSubsetter`) writes the table directory and
   checksums.
4. `ToUnicodeCMapWriter` writes the map from each glyph code back to the text it shows.

Glyph IDs stay stable because the codes of an embedded font (Identity-H encoding) are glyph IDs written into content
streams before the set of used glyphs is known; a subset that renumbered glyphs would invalidate them. Composite glyph
records stay valid for the same reason. Because all font data is validated when it is read, building a subset when a
document is saved cannot fail on font data.

The following diagram shows the data flow from font data to the embedded font program and ToUnicode map:

```mermaid
flowchart LR
    D[Font file or collection] --> R[SfntReader: validated face]
    R --> C[CmapTable: code point to glyph ID]
    R --> G[GlyfTable: validated glyph data]
    C --> U[Used glyph IDs and their text]
    G --> S[TrueTypeSubsetter: subset or whole face]
    U --> S
    S --> W[SfntWriter: font program]
    U --> T[ToUnicodeCMapWriter: ToUnicode map]
```

#### Font Data Storage

The 17 data files (14 AFM files, `MustRead.html`, and the two glyph lists) hold about 706 KB of text, which would be
embedded in the assembly of every target framework. The data is therefore stored compactly, while the files stay
exactly as Adobe distributes them:

- **Repository files unmodified.** The files under `Fonts/thirdparty/` are never edited; their SHA-256 checksums are
  recorded in the provenance README.
- **Compressed at build time.** The `CompressPdfKitFontData` target of the project file compresses each file with gzip
  (an inline `RoslynCodeTaskFactory` task using `GZipStream`, so no extra tool is needed and the step runs the same
  with `dotnet build` and `dotnet pack` on Windows and Linux and with Visual Studio's MSBuild). The copies are written
  to the intermediate folder of each target framework (`obj/…/font-data/{file}.gz`), so parallel inner builds never
  share a file. Inputs and outputs map one to one, so only changed files are compressed again, and the copies are
  recorded for `dotnet clean`. The copies are embedded with the logical names
  `DemaConsulting.PdfKit.Fonts.Data.{file}.gz`.
- **Decompressed on load.** `FontDataResources` wraps the resource stream in a `GZipStream`, which restores the
  original bytes exactly; each font decompresses and parses its file once, on first use.
- **Size.** The embedded data is about 153 KB instead of about 706 KB (about 22 %), which brought the Release
  `DemaConsulting.PdfKit.Core.dll` from about 1.03 MB down to about 0.48 MB per target framework.
- **License.** Adobe's notice permits use, copying, and distribution provided that the copyright notices are retained,
  the AFM files are not distributed without the notice, and modifications are noted in the modified files. gzip is a
  lossless storage encoding, not a modification: the bytes the library reads are identical to Adobe's files, with
  every copyright notice in place. The notice itself is embedded (compressed in the same way) beside the AFM files and
  packed uncompressed under `licenses/thirdparty/` in the NuGet package, with the glyph lists, whose BSD-3-Clause
  license text is in their headers, and the provenance README. Unit tests decompress every embedded file and compare
  its SHA-256 checksum with the provenance README, which proves that the data used is unmodified.

Brotli would compress further but is not available to MSBuild on .NET Framework; deflate's 32 KB window limits what
one archive of all files would gain over separate files, so each file is compressed on its own and stays addressable by
name.

Once loaded, each font keeps compact per-code tables: the widths as a `short[256]` and the kerning pairs as a
`Dictionary<int, short>`, because the Core14 AFM files state every width and kerning value as a whole number of font
units. A value that is not a whole number in the `short` range can only come from corrupt data and is reported as
`PdfFormatException` (see *PdfStandardFont*). The tables are built only for fonts that are used.

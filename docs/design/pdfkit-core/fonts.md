## Fonts

![Fonts Structure](FontsView.svg)

### Overview

The `Fonts` subsystem provides the fonts that page content shows text with: the 14 standard fonts that every PDF
reader supplies without embedding (ISO 32000-2 §9.6.2.2), namely the Helvetica, Times, and Courier families and the
Symbol and ZapfDingbats fonts, and TrueType and OpenType fonts that the application supplies and documents embed. For
each font the subsystem reports its metrics, encodes text into the font's character codes, measures text with or
without kerning, and creates the font objects that a document refers to. Both kinds implement one abstraction,
`PdfFont`, so text layout code works with either.

The subsystem lives in the `Fonts/` source folder. Its consumer-facing types (`PdfFont`, `PdfStandardFont`,
`PdfStandardFontName`, `PdfEmbeddedFont`, `PdfFontOutlineFormat`, `PdfFontMetrics`, and
`PdfUnmappableCharacterHandling`) are in the root namespace `DemaConsulting.PdfKit`; its internals are in
`DemaConsulting.PdfKit.Fonts`. It contains nine units:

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
- **PdfEmbeddedFont** — the public embedded TrueType or OpenType font: loading and licensing, character mapping to
  glyph IDs, widths and kerning, and the composite font (`EmbeddedFontResource`) it forms in each document.

`SfntReader`, `CmapTable`, `TrueTypeSubsetter`, and `ToUnicodeCMapWriter` are the internal font-program layer that
`PdfEmbeddedFont` builds on (see *Font Programs* and *Embedded Fonts* below).

The subsystem embeds third-party data, imported unmodified under `Fonts/thirdparty/` (see the provenance README
there): Adobe's 14 Core14 AFM files with Adobe's notice `MustRead.html`, and the Adobe Glyph List and ITC Zapf Dingbats
Glyph List. Adobe's terms let the AFM files be redistributed only together with the notice, so the notice is embedded
with them in the library and packed with the glyph lists into the package. The data is stored compressed (see *Font
Data Storage* below).

The subsystem does not draw text: the content building code writes the codes it produces into content streams and
registers the font dictionaries in page resources. It does not read fonts from documents. Embedded fonts are worked on
at the byte level only: the subsystem does not shape text (no `GSUB` or `GPOS` processing), discover system fonts, or
interpret or rasterize glyph outlines; applications pass font data and, for complex scripts, glyphs shaped elsewhere.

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

**PdfEmbeddedFont**: An embedded TrueType or OpenType font.

- *Type*: Public sealed class deriving from `PdfFont`, with the factories `Load(byte[], int faceIndex = 0)`,
  `Load(ReadOnlySpan<byte>, int)`, `Load(Stream, int)`, and `Load(string path, int)`, the static
  `GetFaceCount(ReadOnlySpan<byte>)`, the properties `OutlineFormat` (`PdfFontOutlineFormat.TrueType` or `Cff`),
  `GlyphCount`, `UnitsPerEm`, `Weight`, and `IsSubsettable`, and the methods `TryGetGlyphId(int codePoint, out int)`
  and `GetAdvanceWidth(int glyphId)`.
- *Role*: Provider, consumed by applications and the content building code.
- *Contract*: The font is validated completely when loaded; codes are two-byte glyph IDs; widths are the advances in
  glyph space units rounded to whole numbers; kerning comes from the `kern` table; each document embeds the font as a
  Type0 font with Identity-H encoding whose objects are completed when the document is saved.
- *Constraints*: Immutable and thread-safe. Null input throws `ArgumentNullException`, an unreadable stream or empty
  path `ArgumentException`, a face index outside the font `ArgumentOutOfRangeException`; malformed data throws
  `PdfFormatException`, unsupported formats `PdfUnsupportedFeatureException`, and fonts whose license forbids
  embedding `PdfFontLicenseException` (see *PdfException*).

**Font completion**: The internal contract by which a document finishes its embedded fonts.

- *Type*: `PdfFontResource.Complete(Action<PdfObjectId, PdfObject> setObject)`, a no-op in the base class, and the
  `PdfGlyph.Text` property, which carries the Unicode text of each glyph to `RecordUse`.
- *Role*: Provider, consumed by the content building code's per-document cache, which the document calls before every
  save and before its pages are imported elsewhere.
- *Contract*: Each call reflects every glyph recorded until then and keeps the object identities the resource was
  created with; dictionaries are completed in place and streams replaced through the callback.
- *Constraints*: Font data was validated at load, so completion raises no font errors; a null callback throws
  `ArgumentNullException`.

**Font program units**: The internal interface of the font-program layer.

- *Type*: Internal classes in `DemaConsulting.PdfKit.Fonts`: `SfntReader.GetFaceCount(ReadOnlySpan<byte>)` and
  `SfntReader.ReadFace(byte[], int)` return a validated `SfntFace`; `CmapTable.Read(SfntFace)` and
  `GetGlyphId(int)` map code points; `GlyfTable.Read(SfntFace)` validates TrueType glyph data;
  `TrueTypeSubsetter.Subset(SfntFace, GlyfTable, IReadOnlyCollection<int>)` and `ExtractFace(SfntFace)` return font
  programs; `ToUnicodeCMapWriter.Write(IReadOnlyDictionary<int, string>, IReadOnlyCollection<int>?)` returns
  CMap data, mapping the codes of the second argument to no text.
- *Role*: Provider, consumed by `PdfEmbeddedFont`.
- *Contract*: All validation of font data happens when a face and its glyph table are read; building font programs and
  CMaps afterwards raises only argument errors. Outputs are deterministic.
- *Constraints*: Stateless or immutable and thread-safe. Malformed data throws `PdfFormatException` with the byte
  offset; fonts PdfKit cannot embed throw `PdfUnsupportedFeatureException` (see *PdfException*).

**Object model** (consumed): `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfStream`, `PdfReference`, and
`PdfObject` to build font dictionaries and font program streams, `PdfRectangle` (part of the *PdfPage* unit) for the
font bounding box, and the exceptions of *PdfException* to report corrupt data, unsupported fonts, and license
refusals.

### Design

The standard-font units form a pipeline that runs once per font, on first use:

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
the standard fonts and two for the composite fonts of embedded TrueType and OpenType fonts (`PdfEmbeddedFont`), and
`GetCodeBytes` writes codes most significant byte first, as ISO 32000-2 §9.4.3 requires.

The font dictionary is created per document because a font instance is shared by all documents while each document
needs its own indirect object. The content building code owns the per-document cache (keyed by font instance) and
calls `CreateResource` on a cache miss. The standard fonts add a single dictionary and need no record of the glyphs
used, so their resource's `RecordUse` and `Complete` do nothing. Embedded fonts derive from `PdfFontResource` to
collect the glyphs passed to `RecordUse` and write their font program, widths, and ToUnicode map in `Complete` (see
*Embedded Fonts* below).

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
4. `ToUnicodeCMapWriter` writes the map from each glyph code back to the text it shows, and from each glyph code that
   shows no text of its own (such as the other glyphs of a multi-glyph cluster) to no text, so readers extract nothing
   for it rather than an arbitrary character.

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

#### Embedded Fonts

`PdfEmbeddedFont` joins the font-program units to the `PdfFont` abstraction:

1. **Load.** `Load` copies the data and runs every check a later save relies on: `SfntReader.ReadFace`,
   `CmapTable.Read`, and, for TrueType outlines, `GlyfTable.Read`. It then applies the embedding permissions
   (`OS/2.fsType`): Bitmap embedding only refuses, and Restricted License embedding refuses unless Preview and Print or
   Editable embedding is also set; No subsetting makes the font embedded whole. A refusal throws
   `PdfFontLicenseException`, before any document is touched.
2. **Encode and measure.** `TryMapCodePoint` maps a character through the `cmap` to a glyph ID, which is the two-byte
   code (Identity-H); the glyph carries the character as its `Text`. Widths are the `hmtx` advances scaled to glyph
   space and rounded to whole units, the values the saved `/W` array states, so measured and drawn text agree.
3. **Add to a document.** `CreateResource` returns an `EmbeddedFontResource`, which adds five objects at once: the
   Type0 font, the CIDFont (`CIDFontType2` with `/CIDToGIDMap /Identity`, or `CIDFontType0` for CFF outlines), the
   font descriptor, and placeholders for the font program and the ToUnicode map. Their numbers are fixed from then on.
4. **Record.** Every text-showing operation passes its glyphs to `RecordUse`, which collects the glyph IDs and the
   first text recorded per glyph.
5. **Complete.** Before a save, and before its pages are imported elsewhere, the document calls `Complete` through its
   resource cache. The resource subsets the font (or extracts the whole face), names it with a tag derived from the
   glyph set, writes the compact `/W` array and the names in place, and replaces the two placeholder streams. The
   ToUnicode map gives each used glyph its first recorded text, and every used glyph without one an empty
   destination. It does nothing when nothing new was recorded since the last completion.

Content written before the subset exists stays valid because codes are glyph IDs (CID = GID) and the subset keeps
glyph IDs. A CFF font is embedded whole as `/FontFile3 /Subtype /OpenType`; its CIDs are glyph IDs because CID-keyed
CFF fonts are refused when loaded.

The following diagram shows how an embedded font reaches a saved document:

```mermaid
flowchart LR
    F[Font file] --> L[PdfEmbeddedFont.Load: validate and license]
    L --> M[Encode and measure: glyph IDs and widths]
    M --> B[Content building code: codes in content streams]
    B --> R[EmbeddedFontResource.RecordUse: glyphs and texts]
    R --> C[Complete on save or import]
    C --> P[Subset or whole font program]
    C --> W[Names and /W array]
    C --> T[ToUnicode map]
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

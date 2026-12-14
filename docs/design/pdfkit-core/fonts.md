## Fonts

![Fonts Structure](FontsView.svg)

### Overview

The `Fonts` subsystem provides the fonts that page content shows text with: the 14 standard fonts that every PDF
reader supplies without embedding (ISO 32000-2 §9.6.2.2), namely the Helvetica, Times, and Courier families and the
Symbol and ZapfDingbats fonts, and TrueType and OpenType fonts that the application supplies and documents embed. For
each font the subsystem reports its metrics, encodes text into the font's character codes, measures text with or
without kerning, and creates the font objects that a document refers to. Both kinds implement one abstraction,
`PdfFont`, so text layout code works with either. The subsystem also decodes the fonts of existing documents
(`PdfDocumentFont`): it splits shown strings into character codes and gives each code's Unicode text, CID, glyph ID,
glyph name, and widths, with the font's descriptor and embedded program, for text extraction, interpretation, and
rendering; it consults the embedded font programs for their built-in encodings, charsets, and character maps.

The subsystem lives in the `Fonts/` source folder. Its consumer-facing types (`PdfFont`, `PdfStandardFont`,
`PdfStandardFontName`, `PdfEmbeddedFont`, `PdfFontOutlineFormat`, `PdfFontMetrics`,
`PdfUnmappableCharacterHandling`, `PdfDocumentFont`, `PdfDocumentFontKind`, `PdfFontDescriptor`, `PdfFontProgram`,
`PdfFontProgramKind`, and `PdfCharacterCode`) are in the root namespace `DemaConsulting.PdfKit`; its internals are in
`DemaConsulting.PdfKit.Fonts`. It contains fourteen units:

- **PdfFont** — the public font abstraction: encoding, measurement, line height, and the internal extension points
  that every font kind implements, with the glyph value (`PdfGlyph`) and the per-document font resource
  (`PdfFontResource`).
- **PdfStandardFont** — the 14 standard fonts: one instance each, metrics, widths, and kerning from the embedded AFM
  files, and their Type1 font dictionaries.
- **AfmParser** — reads Adobe Font Metrics files into the values above.
- **StandardEncodings** — the base encodings WinAnsiEncoding, StandardEncoding, MacRomanEncoding, and
  MacExpertEncoding, the built-in encodings of Symbol and ZapfDingbats with their Unicode mapping through the Adobe
  Glyph List (including its multi-character entries), and access to the embedded font data files.
- **SfntReader** — reads and validates one face of a TrueType or OpenType font or collection: its tables, metrics,
  embedding permissions, PostScript name, and kerning pairs.
- **CmapTable** — maps Unicode code points to glyph IDs through the face's Unicode character map.
- **TrueTypeSubsetter** — validates the glyph data of TrueType faces and writes font programs: subsets with stable
  glyph IDs, standalone copies of whole faces, and the sfnt table directory with its checksums.
- **CffSubsetter** — builds CID-keyed CFF subsets of name-keyed CFF font programs with stable glyph IDs, keeping the
  used charstrings and the subroutines they reach (found by a structural Type 2 walk), and writes the CFF structures.
- **ToUnicodeCMapWriter** — writes the ToUnicode CMaps that map glyph codes back to Unicode text.
- **PdfEmbeddedFont** — the public embedded TrueType or OpenType font: loading and licensing, character mapping to
  glyph IDs, widths and kerning, and the composite font (`EmbeddedFontResource`) it forms in each document.
- **PdfDocumentFont** — the public decoded font of an existing document: kind and name, character codes, Unicode
  text, CIDs, glyph IDs, widths and vertical metrics, the font descriptor (`PdfFontDescriptor`), the Type 3 entries,
  the embedded program (`PdfFontProgram`), and the warnings of tolerant loading.
- **CMapParser** — reads the CMaps embedded in documents (Type 0 encodings and ToUnicode maps) into a `CMap`, and
  provides the predefined Identity CMaps.
- **SimpleFontEncoding** — the single-byte encoding of a simple font read from a document (`/Encoding`,
  `/BaseEncoding`, `/Differences`), and the mapping of glyph names to Unicode text (`GlyphNames`).
- **Type1FontReader** — reads the cleartext part of an embedded Type 1 font program: its font name, font matrix, and
  built-in encoding (`Type1FontInfo`).
- **CffFontReader** — reads the structures of an embedded CFF font program that map codes, glyph names, and CIDs to
  glyph IDs: the Top DICT, the charset, and the built-in encoding, with the 391 standard strings
  (`CffStandardStrings`).

`SfntReader`, `CmapTable`, `TrueTypeSubsetter`, `CffSubsetter`, and `ToUnicodeCMapWriter` are the internal font-program
layer that
`PdfEmbeddedFont` builds on (see *Font Programs* and *Embedded Fonts* below); `SfntReader` (its lenient table
directory read) and `CmapTable` (its exact subtables and reverse lookup) also serve `PdfDocumentFont`, together with
`Type1FontReader` and `CffFontReader` (see *Decoded Fonts* below).

The subsystem embeds third-party data, imported unmodified under `Fonts/thirdparty/` (see the provenance README
there): Adobe's 14 Core14 AFM files with Adobe's notice `MustRead.html`, and the Adobe Glyph List and ITC Zapf Dingbats
Glyph List. Adobe's terms let the AFM files be redistributed only together with the notice, so the notice is embedded
with them in the library and packed with the glyph lists into the package. The data is stored compressed (see *Font
Data Storage* below).

The subsystem does not draw text: the content building code writes the codes it produces into content streams and
registers the font dictionaries in page resources. Fonts of existing documents are decoded from their dictionaries,
CMaps, and the code-mapping parts of their embedded programs: the cleartext of Type 1 programs (never decrypted), the
Top DICT, charset, and encoding of CFF programs, and the character map of TrueType and OpenType programs; glyph
outlines, charstrings, the predefined CFF Expert charsets and encoding, the `post` table glyph names, and the data of
the predefined CJK CMaps (supplied by the optional PdfKitCjk package through registered providers) are not read.
Embedded fonts are worked on at the byte level only: the subsystem does not shape text (no `GSUB` substitution, mark
positioning, or contextual `GPOS` lookups; only the `GPOS` pair kerning and the `kern` table are applied),
discover system fonts, or interpret or rasterize glyph outlines; applications pass font data and, for complex scripts,
glyphs shaped elsewhere.

### Interfaces

**PdfFont**: The subsystem's public font abstraction.

- *Type*: Public abstract class; only the library derives from it (its constructor is `private protected`).
- *Role*: Provider, consumed by applications (to measure and encode text) and by the content building code.
- *Contract*: `BaseFontName` and `Metrics` (a `PdfFontMetrics` in 1/1000 of the font size); `CanEncode(string)`;
  `Encode(string, PdfUnmappableCharacterHandling = Substitute)` returns the font codes; `MeasureWidth(string,
  double fontSize, bool kerning = false)` returns points; `GetKerning(int leftCodePoint, int rightCodePoint, double
  fontSize)` returns the pair adjustment in points (negative tightens); `GetAdvances(string, double fontSize, bool
  kerning = false)` returns the advance of each Unicode scalar value including the kerning that follows it, summing to
  `MeasureWidth`; `GetLineHeight(double fontSize)` returns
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
  `GlyphCount`, `UnitsPerEm`, `Weight`, and `IsSubsettable`, and the methods `TryGetGlyphId(int codePoint, out int)`,
  `GetAdvanceWidth(int glyphId)`, and `GetGlyphKerning(int, int, double fontSize)`.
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
  programs; `CffSubsetter.Subset(ReadOnlyMemory<byte>, IReadOnlyCollection<int>, string)` returns a CID-keyed CFF
  subset; `ToUnicodeCMapWriter.Write(IReadOnlyDictionary<int, string>, IReadOnlyCollection<int>?)` returns
  CMap data, mapping the codes of the second argument to no text.
- *Role*: Provider, consumed by `PdfEmbeddedFont`.
- *Contract*: All validation of font data happens when a face and its glyph table are read; building font programs and
  CMaps afterwards raises only argument errors. Outputs are deterministic.
- *Constraints*: Stateless or immutable and thread-safe. Malformed data throws `PdfFormatException` with the byte
  offset; fonts PdfKit cannot embed throw `PdfUnsupportedFeatureException` (see *PdfException*).
- *Decoding use*: `SfntReader.TryReadTableDirectory(byte[])` returns an `SfntTableDirectory` (tables and the `maxp`
  glyph count) for an embedded program without requiring any table, or null for data that is not an sfnt font;
  `CmapTable.ReadUnicode(byte[], SfntTable, int)` and `ReadSubtable(byte[], SfntTable, int platformId, int
  encodingId, int)` read the Unicode subtables (without (3, 0)) or one exact subtable from a raw table position, and
  `TryGetCode(int glyphId, out int)` maps a glyph back to its lowest code. These never throw for malformed data.

**Object model** (consumed): `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfStream`, `PdfReference`, and
`PdfObject` to build font dictionaries and font program streams, `PdfRectangle` (part of the *PdfPage* unit) for the
font bounding box, and the exceptions of *PdfException* to report corrupt data, unsupported fonts, and license
refusals. Decoded fonts also read these objects through an `IPdfObjectResolver` (the document), decode streams through
`PdfStream.DecodeCompletely` with a `FilterPipeline.DecodeBudget` (*Filters* subsystem) that bounds each stream and
the streams of all fonts loaded with one stream cache, report the font matrix as a `PdfMatrix` (part of the *Content*
subsystem), and take PDFDocEncoding from the *PdfString* unit.

**PdfDocumentFont**: The decoded font of an existing document.

- *Type*: Public sealed class with the factory `Load(PdfDictionary fontDictionary, IPdfObjectResolver resolver)` and
  the static `Fallback`; the properties `Kind` (`PdfDocumentFontKind`), `IsComposite`, `BaseFontName`,
  `StandardFont` (`PdfStandardFontName?`), `Dictionary`, `Descriptor` (`PdfFontDescriptor?`), `FontMatrix`,
  `IsVertical`, `IsSymbolic`, `Program` (`PdfFontProgram?`), `Type3CharProcs`, `Type3Resources`,
  `Type3BoundingBox`, `ProgramFontMatrix`, and `Warnings`; the methods `ReadCode(ReadOnlySpan<byte>, out int length)`,
  `ReadCodes(ReadOnlySpan<byte>)` (a list of `PdfCharacterCode`), `GetUnicode(int)`, `GetCid(int)`,
  `GetGlyphId(int)`, `GetGlyphName(int)`, `GetWidth(int)`, `GetVerticalMetrics(int)`, and `GetType3CharProc(int)`.
- *Role*: Provider, consumed by applications and by the content interpretation and extraction code of later steps.
- *Contract*: Codes, text, CIDs, glyph IDs, and widths follow ISO 32000-2 §9.4.3, §9.6, §9.6.5.4, §9.7, and §9.10 as
  described in *Decoded Fonts* below; widths are text space units at font size 1. Not a `PdfFont`: a decoded font cannot
  show new text.
- *Constraints*: Loading never throws for malformed or hostile font data (only null arguments and the document's own
  `ObjectDisposedException` propagate); every defect is a warning, and a font stream decoded beyond its size limit
  (64 MiB for a program, 16 MiB for a CMap, 1 MiB for a CIDToGIDMap) is ignored with a warning. Immutable after
  loading and thread-safe; `GetType3CharProc` and `PdfFontProgram.GetData` read the document and are as thread-safe as
  it is. The interpreter loads fonts through the internal overload `Load(PdfDictionary, IPdfObjectResolver,
  StreamCache)`, which shares the font streams already read and charges what it decodes to the cache's budget.

**PdfStandardFont lookups**: Standard fonts by name, for decoded fonts.

- *Type*: Public `PdfStandardFont.TryGetByName(string, out PdfStandardFont?)`; internal `TryGetGlyphWidth(string,
  out double)` and `GetBuiltInEncoding()`.
- *Role*: Provider, consumed by `PdfDocumentFont` (and applications, for the name lookup).
- *Contract*: The 14 PostScript names and the common aliases (Arial, Times New Roman, Courier New, with comma or hyphen
  styles and MT or PS suffixes) find their standard font; widths by glyph name are the AFM values; the built-in
  encoding is StandardEncoding for the text fonts and the AFM encoding for Symbol and ZapfDingbats.
- *Constraints*: Thread-safe; a null argument throws `ArgumentNullException`.

**Decoding units**: The internal interface of the decoding layer.

- *Type*: Internal classes in `DemaConsulting.PdfKit.Fonts`: `CMapParser.Parse(ReadOnlyMemory<byte>)` returns a
  `CMap` (`ReadCode`, `GetCid`, `GetUnicode`, `AttachParent`, `CreateIdentity`, `CreateUnknownPredefined`);
  `SimpleFontEncoding.Create(PdfObject?, IPdfObjectResolver, StandardEncoding?, bool, bool, ICollection<string>)`
  returns the glyph name and text of each code; `GlyphNames.ToUnicode(string, bool, bool)` maps a glyph name to text;
  `StandardEncodings.Standard`, `MacRoman`, `MacExpert`, and `AdobeGlyphListSequences` supply the base encodings;
  `Type1FontReader.Read(byte[], long? length1)` returns a `Type1FontInfo` (font name, matrix, built-in encoding);
  `CffFontReader.Read(ReadOnlyMemory<byte>, ICollection<string>)` returns a `CffFontReader` (`IsCidKeyed`,
  `FontMatrix`, `GlyphCount`, `BuiltInEncoding`, `GetGlyphName`, `GetGlyphId(string)`, `GetGlyphIdForCid`,
  `GetBuiltInGlyphId`) or null for an unusable program.
- *Role*: Provider, consumed by `PdfDocumentFont`.
- *Contract*: Parsing and building never throw for malformed data; defects become warnings; limits bound memory and
  work (65,536 codes per range, 1,048,576 mappings per CMap; 1 MiB of Type 1 cleartext and 100 lexical errors; 48 CFF
  DICT operands and 255-byte CFF names).
- *Constraints*: Stateless, or immutable once built, and thread-safe.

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
   checksums. For CFF outlines, `CffSubsetter` builds a CID-keyed CFF subset instead (see below).
4. `ToUnicodeCMapWriter` writes the map from each glyph code back to the text it shows, and from each glyph code that
   shows no text of its own (such as the other glyphs of a multi-glyph cluster) to no text, so readers extract nothing
   for it rather than an arbitrary character.

Glyph IDs stay stable because the codes of an embedded font (Identity-H encoding) are glyph IDs written into content
streams before the set of used glyphs is known; a subset that renumbered glyphs would invalidate them. Composite glyph
records stay valid for the same reason. Because all font data is validated when it is read, building a TrueType subset
when a document is saved cannot fail on font data.

A CFF font is subset the same way, by `CffSubsetter`: it keeps the charstrings of the used glyphs (and of the base and
accent glyphs of accented glyphs) at their original glyph IDs and makes every other charstring a lone `endchar`. The
subset is written as a CID-keyed CFF program (`/FontFile3 /Subtype /CIDFontType0C`) whose charset gives CID *i* to glyph
*i*, because a CIDFontType0 font has no CID-to-GID map and maps CIDs through the charset; it keeps only the global and
local subroutines the kept charstrings reach, which a structural walk of the charstrings finds, and keeps their numbers
stable. Charstrings are not validated when a CFF font is loaded (only the INDEX structure is), so the walk can reject a
font when the document is saved; the font is then embedded whole as an OpenType program instead, and saving does not
fail. CFF2 fonts are not supported.

The following diagram shows the data flow from font data to the embedded font program and ToUnicode map:

```mermaid
flowchart LR
    D[Font file or collection] --> R[SfntReader: validated face]
    R --> C[CmapTable: code point to glyph ID]
    R --> G[GlyfTable: validated glyph data]
    C --> U[Used glyph IDs and their text]
    G --> S[TrueTypeSubsetter: subset or whole face]
    R --> F[CffSubsetter: CID-keyed CFF subset]
    U --> S
    U --> F
    S --> W[SfntWriter: font program]
    F --> W2[CffWriter: CFF program]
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
   resource cache. The resource subsets the font (a TrueType subset, or a CID-keyed CFF subset for CFF outlines; or
   extracts the whole face), names it with a tag derived from the
   glyph set, writes the compact `/W` array and the names in place, and replaces the two placeholder streams. The
   ToUnicode map gives each used glyph its first recorded text, and every used glyph without one an empty
   destination. It does nothing when nothing new was recorded since the last completion.

Content written before the subset exists stays valid because codes are glyph IDs (CID = GID) and the subset keeps
glyph IDs. A CFF font is embedded as a CID-keyed subset (`/FontFile3 /Subtype /CIDFontType0C`) whose CIDs are the glyph
IDs by its charset, or, when its license forbids subsetting or its charstrings cannot be followed, whole as
`/FontFile3 /Subtype /OpenType`, whose CIDs are glyph IDs because CID-keyed CFF fonts are refused when loaded.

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

#### Decoded Fonts

`PdfDocumentFont` reads a font dictionary of an existing document in a fixed order, each step guarded so that a
defect becomes a warning instead of an exception:

1. **Type and name.** `/Subtype` gives the kind (`Type0`, or no subtype with `/DescendantFonts`, makes the font
   composite); `/BaseFont` gives the name, and for simple Type 1 and TrueType fonts the name without its subset tag is
   looked up with `PdfStandardFont.TryGetByName`, aliases included.
2. **ToUnicode.** `/ToUnicode` is decoded within 16 MiB and parsed by `CMapParser`, which reads each block entry by
   entry; a `/UseCMap` stream (or the `usecmap` operand) becomes its parent, at most 4 levels deep and never a stream
   already on the chain. A map without mappings is dropped.
3. **Composite fonts.** `/Encoding` is Identity-H or Identity-V, an embedded CMap stream (with its own parents), or
   another predefined name, which comes from the registered providers of predefined CMaps (the CJK CMaps of the optional
   PdfKitCjk package, found automatically or registered explicitly) or else becomes a stand-in that splits two-byte
   codes and maps no CIDs. A composite font without ToUnicode in an Adobe CJK collection also loads the collection's CID
   to Unicode map from the providers. The descendant CIDFont gives the kind, the descriptor and program, `/CIDToGIDMap`
   (CIDFontType2 only), and `/DW`, `/W`, `/DW2`, `/W2`.
4. **Embedded program.** The descriptor's program stream is decoded and read by kind: `Type1FontReader` for
   `/FontFile` (cleartext up to `/Length1` or `eexec`), `CffFontReader` for `/FontFile3` `Type1C` and
   `CIDFontType0C`, and `SfntReader.TryReadTableDirectory` for `/FontFile2` and `/FontFile3` `OpenType`, whose `CFF `
   table goes to `CffFontReader`, whose `cmap` table gives the Unicode, (3, 0), and (1, 0) subtables through
   `CmapTable`, and whose `hmtx` table gives the glyph advances. The program is decoded within 64 MiB; an unreadable
   program is a warning, and the font decodes without it.
5. **Simple fonts.** The descriptor and program, then the encoding: `SimpleFontEncoding` applies `/Encoding` over a
   default base chosen by the font — the built-in encoding of an embedded Type 1 or name-keyed CFF program, else the AFM
   encodings of Symbol and ZapfDingbats, WinAnsiEncoding for nonsymbolic TrueType fonts, StandardEncoding for other
   nonsymbolic fonts, and none for other symbolic fonts. Glyph names map to text through `GlyphNames`; the `gXX` and
   `cDD` producer conventions apply only when the font has no ToUnicode map. `/FirstChar`, `/LastChar`, `/Widths`, and
   the descriptor's `/MissingWidth` give the widths, and a TrueType font without `/Widths` takes the advances of the
   glyphs its codes select in the embedded program; Type 3 fonts add `/FontMatrix`, `/CharProcs`, `/Resources`, and
   `/FontBBox`.

Every font stream (program, CMap, CIDToGIDMap) is read through a `StreamCache`: the public `Load` uses a new one, so
only the size limits apply; the interpreter keeps one per interpreter, so a stream several fonts share is decoded and
read once, and gives it a budget per run, so the streams of all the fonts a run loads decode to at most its font
limit. A stream refused by the budget is not kept, so a later budget may read it.

Lookups are then pure table reads: a code's text comes from the ToUnicode map first and from the encoding second (for
symbolic TrueType fonts, third from the program's Unicode subtable through the glyph; for composite fonts with a
name-keyed CFF program, from the glyph's charset name); a composite code's CID from the CMap (CID 0 when unmapped); its
glyph ID from the CIDToGIDMap, the CID-keyed CFF charset, or the CID; a simple code's glyph ID through the TrueType
character map by ISO 32000-2 §9.6.5.4 or the CFF charset by glyph name; its width from the width tables, with the
standard font's AFM width by glyph name as the last resort for simple fonts. The fallback
font is a Helvetica font loaded the same way from an in-memory dictionary.

The following diagram shows the data flow of decoding a shown string:

```mermaid
flowchart LR
    S[Shown string bytes] --> C[ReadCodes: one byte or CMap codespace]
    C --> U[GetUnicode]
    T[ToUnicode CMap] --> U
    E[SimpleFontEncoding and GlyphNames] --> U
    C --> I[GetCid and GetGlyphId]
    M[Encoding CMap and CIDToGIDMap] --> I
    P[Program: Type 1 encoding, CFF charset, cmap] --> I
    P --> E
    C --> W[GetWidth and GetVerticalMetrics]
    X[Widths, W, W2, AFM widths] --> W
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

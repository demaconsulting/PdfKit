### SimpleFontEncoding

![Fonts Structure](FontsView.svg)

#### Purpose

The `SimpleFontEncoding` unit gives each single-byte code of a simple font read from a document its glyph name and
Unicode text. Its single responsibility is the simple-font encoding of ISO 32000-2 §9.6.5 — a base encoding with
`/Differences` — together with the mapping of glyph names to text by the Adobe Glyph List Specification and common
producer conventions.

Source files (in `src/DemaConsulting.PdfKit.Core/Fonts/`): `SimpleFontEncoding.cs` and `GlyphNames.cs`.

#### Data Model

- **SimpleFontEncoding** (internal sealed class, immutable): `string?[256]` glyph names, `string?[256]` texts
  decoded once at construction, `BaseEncodingName` (the base's PDF name, `BuiltIn` for the caller's default, or
  null), and `HasDifferences`. The constants name the five base encodings; `PdfDoc` is PDFDocEncoding as glyph names,
  built on first use.
- **GlyphNames** (internal static class): the reverse Adobe Glyph List (character to its name that comes first in
  ordinal order), built on first use; names longer than 256 characters map to nothing.

#### Key Methods

**SimpleFontEncoding.Create(encoding, resolver, defaultBase, zapfDingbats, producerConventions, warnings)**: resolves
`/Encoding`; a name is the base encoding, a dictionary supplies `/BaseEncoding` and `/Differences`, anything else is
reported. The base is found by `FindBaseEncoding` (StandardEncoding, WinAnsiEncoding, MacRomanEncoding,
MacExpertEncoding, PDFDocEncoding); an unknown name is reported and, like no name, gives `defaultBase`. The base's
glyph names fill the table, and `/Differences` overrides them: an integer sets the next code (clamped to −1 … 256), a
name sets the code and advances it; names out of range, names before any integer, names longer than
`MaxGlyphNameLength` (255 characters, the CFF limit; the code keeps its base name, so every per-glyph lookup by glyph
name stays short), and elements of other types are reported once each.

**GetGlyphName(code)** and **GetUnicode(code)**: table reads, null outside 0 to 255.

**PdfDoc** (static): each code from 0x18 that PDFDocEncoding defines, named by `GlyphNames.GetName` of its character,
so that PDFDocEncoding works as a base encoding like the others.

**GlyphNames.ToUnicode(glyphName, zapfDingbats, producerConventions)**: cuts the name at the first period, splits it at
underscores, and maps each component through, in order: the ITC Zapf Dingbats Glyph List (ZapfDingbats only), the
Adobe Glyph List, its sequence entries, a small first-party table of Unicode space names the list lacks (`enquad`,
`emquad`, `emspace`, `threeperemspace`, `fourperemspace`, `sixperemspace`, `figurespace`, `punctuationspace`,
`thinspace`, `hairspace`, `narrownobreakspace`, `mediummathematicalspace`, for U+2000 to U+200A, U+202F, and U+205F),
`uni` followed by groups of four uppercase hexadecimal digits (no surrogates),
`u` followed by four to six uppercase hexadecimal digits (a Unicode scalar value), and, when allowed, `gXX`/`GXX` (two
hexadecimal digits) and `cDD`/`CDD`/`cidDD` (two or three decimal digits) for characters 0x20 to 0xFF. Unmapped
components are dropped; an empty result is null. The scan walks the name once with `IndexOf` and builds a
`StringBuilder` only when a second component maps, so mapping a single-component name (nearly every glyph name of a
font program, all of which a new interpreter maps when it loads a font) allocates nothing but the result. An earlier
LINQ form of this method allocated a delegate, a closure, and three iterators per name and cost each new interpreter
about 175 KiB on a document with a TrueType font.

**GlyphNames.GetName(codePoint)**: the reverse list's name, else `uniXXXX` (or `uXXXXX` beyond the Basic Multilingual
Plane). The supplementary names are not used in this direction, so names the library writes stay stable.

The supplementary table is first party: its entries are the Unicode Character Database names of the characters,
lowercased with spaces and hyphens removed and written by hand (facts, licensed under the Unicode License), consulted
only after the Adobe Glyph List and its sequences, so it can never change a name the list defines. The third-party
Adobe files are not touched (see `Fonts/thirdparty/README.md`).

#### Error Handling

Malformed encodings never throw: defects are added to the caller's warning collection. Null `resolver`, `warnings`, or
glyph name throw `ArgumentNullException`; failures of the resolver to read referenced objects (`PdfException`)
propagate to the caller, which records them. Both classes are thread-safe.

#### Dependencies

- **StandardEncodings** — the base encodings and the Adobe and Zapf Dingbats glyph lists with their sequences.
- **PdfObject**, **PdfName**, **PdfArray**, and **PdfDictionary** (Objects subsystem) — the `/Encoding` value.
- **PdfString** (Objects subsystem) — `PdfDocEncoding` to build PDFDocEncoding.
- **PdfException** — passed on from the resolver.

#### Callers

- **PdfDocumentFont** — builds the encoding of simple fonts.
- **CMapParser** — maps glyph-name destinations of `bfchar` to text.

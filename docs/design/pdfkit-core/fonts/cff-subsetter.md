### CffSubsetter

![Fonts Structure](FontsView.svg)

#### Purpose

The `CffSubsetter` unit builds the font programs PdfKit embeds for fonts with CFF outlines: a CID-keyed CFF subset that
holds only the charstrings of the glyphs a document shows, at their original glyph IDs, and only the subroutines those
charstrings reach. Charstrings are copied byte for byte; they are walked (never drawn) only to find the subroutines and
accent components they use.

Source files: `src/DemaConsulting.PdfKit.Core/Fonts/CffSubsetter.cs`, `CffCharStringScanner.cs`, and `CffWriter.cs`.

#### Output Form and Design Choices

- **CID-keyed, CIDs equal glyph IDs.** PdfKit shows an embedded font as a Type0 font with Identity-H encoding over a
  CIDFontType0 descendant, where a code is the glyph ID. A CIDFontType0 font has no CID-to-GID map: CIDs map to glyphs
  through the program's charset. The subset is therefore written as a CID-keyed CFF (the `CIDFontType0C` form) whose
  charset lists CID *i* for glyph *i*. A name-keyed source is converted with the `ROS` Adobe-Identity-0, one Font DICT
  in an FDArray that holds the source's Private DICT, and an FDSelect (format 3, one range) that assigns every glyph to
  that Font DICT. Glyph IDs stay stable, so page content written before the subset exists stays valid.
- **Stable glyph IDs by empty charstrings.** Unused glyphs are kept as a lone `endchar` (1 byte) instead of being
  renumbered, which keeps GIDs and CIDs equal without rewriting anything; the glyph count is the highest kept ID plus
  one.
- **Subroutines are subset, indices stay stable.** Unreached subroutines become a lone `return`; trailing unreached
  ones are removed as long as the count stays in its bias class (below 1240: 107; below 33900: 1131; else 32768), so
  every `callsubr` and `callgsubr` operand in a kept charstring keeps its meaning and no charstring is rewritten.
  Reachability comes from `CffCharStringScanner`.
- **Unsupported.** CFF2 (major version 2) is not supported and never reaches the subsetter (the font loader rejects it);
  a CID-keyed source is also refused by the loader and, if it ever arrived, rejected here.

#### Data Model

- **CffSubsetter.Source** (private sealed class): the program bytes, the Top DICT bytes and operands, and the position
  and length (as `(int Offset, int Length)` pairs into the program) of every String INDEX entry, charstring, global
  subroutine, and local subroutine, plus the position and length of the Private DICT.
- **CffCharStringScanner** (internal sealed class, not thread-safe): the global and local subroutine ranges, the operand
  stack (integers or unknown), the stem count, a step budget, and the sets of used global and local subroutine indices.
- **CffWriter** (internal static class): the INDEX writer, fixed-width DICT integers and operators, and the DICT entry
  splitter.

#### Key Methods

**CffSubsetter.Subset(ReadOnlyMemory&lt;byte&gt; cff, IReadOnlyCollection&lt;int&gt; usedGlyphIds, string fontName)**:
builds a subset.

- *Algorithm*:
  1. Parse the program: header, Name, Top DICT, String, and global Subr INDEXes; the Top DICT's CharStrings INDEX; the
     Private DICT and its local Subr INDEX (through `CffFontReader.ReadIndex` and `ReadDict`). Reject a program that is
     CID-keyed or whose structures leave the data. Validate every used glyph ID.
  2. Collect the kept glyphs: glyph 0, the used glyphs, and, for each kept glyph whose charstring ends with the
     four-argument `endchar` (`adx ady bchar achar`), the glyphs the Standard encoding names for `bchar` and `achar`
     (looked up through the charset names of `CffFontReader`), transitively. Every kept charstring is scanned once.
  3. Build the charstrings (kept bytes, or `endchar`), and the subroutines (used bytes, or `return`, trailing unused
     ones removed within the bias class).
  4. Assemble the program: header, Name INDEX (the given name), Top DICT INDEX, String INDEX, global Subr INDEX, charset
     (format 2: one range from CID 1, or format 0 without entries for one glyph), FDSelect, CharStrings INDEX, FDArray
     INDEX, Private DICT, and local Subr INDEX. The Top DICT starts with `ROS` (SIDs 391 and 392, supplement 0), as
     Adobe TN5176 requires of a CID-keyed font, written with compact integers (two, two, and one byte, so the operator
     sits at bytes 5 and 6, where veraPDF's fast path looks for it); it continues with the source's `FontBBox` and
     `FontMatrix` bytes, the identification strings (`version`, `Notice`, `FullName`, `FamilyName`, `Weight`,
     `Copyright`) renumbered into the new String INDEX, `CIDCount`, and the offsets of `charset`, `CharStrings`,
     `FDArray`, and `FDSelect`. Every offset is a five-byte integer, so the Top DICT and FDArray lengths are known
     before the offsets, which are then computed and the two structures rewritten. The Private DICT keeps every entry
     (widths, hinting values) except `Subrs`, which is rewritten to the size of the DICT because the local subroutines
     directly follow it.
- *Postconditions*: the output loads back through `CffFontReader` as a CID-keyed program of the highest kept ID plus one
  glyphs with `GetGlyphIdForCid(i) = i`; kept charstrings, `defaultWidthX`, `nominalWidthX`, and hint data equal the
  source's, so outlines and widths of kept glyphs are identical. The output depends only on the program, the glyph set,
  and the given font name.

**CffCharStringScanner.Scan((int Offset, int Length) charString)**: walks one charstring and the subroutines it calls.

- *Algorithm*: execute the Type 2 operators structurally. Numbers (28, 32 to 246, 247 to 254, and the 16.16 form 255)
  are pushed as integers (a number with a fraction is unknown). `hstem`, `vstem`, `hstemhm`, and `vstemhm` add half the
  stack depth to the stem count; `hintmask` and `cntrmask` do the same and skip `(stems + 7) / 8` mask bytes; path
  operators clear the stack; `callsubr` and `callgsubr` pop the number, add the bias of the subroutine count, record the
  index, and run the subroutine (at most 10 levels deep); `return` ends a subroutine and `endchar` ends the charstring,
  recording the base and accent codes when the stack holds four or five values and accepting a width alone (none or one
  value); any other count is malformed. A subroutine that runs out of data acts
  as if it returned. The top-level charstring must end with `endchar`, executed directly or inside a (nested)
  subroutine as Technical Note 5177 allows; a top-level `return` or running out of data without `endchar` is malformed.
  `add`, `sub`, `neg`, `dup`, and `exch`
  follow their values; other arithmetic and stack operators only change the depth; flex operators clear the stack.
- *Rationale*: subroutine numbers and mask sizes are the only values the structure depends on, and a lone `endchar`
  walk is enough for accent components. Nothing is drawn or measured.

**CffWriter.WriteIndex(IReadOnlyList&lt;byte[]&gt; entries)**: writes an INDEX with the count, the smallest offset size
(1 to 4 bytes) that holds the end offset, the offsets, and the data; an empty INDEX is only its zero count.
**CffWriter.SplitDict(ReadOnlySpan&lt;byte&gt;)**: splits a DICT into entries (key, and the range of the operands and
operator), bounds-checking every operand.

#### Error Handling

- `Subset` throws `ArgumentNullException` for null arguments and `ArgumentOutOfRangeException` for a used glyph ID
  outside the font (before any work).
- `Subset` throws `PdfFormatException` (code `FontProgramInvalid`) for a program that is truncated, not CFF version 1,
  or CID-keyed; whose INDEXes, Private DICT, or local subroutines leave the data, whose `Private` operator lacks a size
  and an offset, or whose `Subrs` operator lacks exactly one offset or locates the subroutines inside the Private DICT;
  or whose kept charstrings the scanner cannot follow: a reserved or unsupported operator (including `index` and
  `roll`), a call with an empty stack or a computed, unknown, or out-of-range subroutine number, a subroutine nested
  deeper than 10, a truncated number or hint mask, a charstring that returns or runs out of data without `endchar`, an
  `endchar` with other than 0, 1, 4, or 5 operands, an
  operand stack deeper than 96, an accent component the font does
  not have, or more than 4,000,000 operators over all kept charstrings (calls can fan out exponentially).
- The caller (`EmbeddedFontResource`) catches `PdfFormatException` and embeds the whole font as an OpenType program
  instead, so saving never fails because of a CFF font. The save path has no diagnostics channel, so this fallback is
  silent; `PdfEmbeddedFont.IsSubsettable` is documented to say that subsetting is attempted.

#### Dependencies

- **CffFontReader** — INDEX and DICT reading (`ReadIndex`, `ReadDict`), and the glyph names of the charset.
- **StandardEncodings** — the glyph name of each Standard encoding code.
- **PdfException** — `PdfFormatException`.

#### Callers

- The Fonts subsystem's embedded-font code (`EmbeddedFontResource`), which builds the font program of each embedded CFF
  font when a document is saved.

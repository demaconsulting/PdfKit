### Type1FontReader

![Fonts Structure](FontsView.svg)

#### Purpose

The `Type1FontReader` unit reads the cleartext part of a Type 1 font program embedded in a document (`/FontFile`, the
Adobe Type 1 Font Format). Its single responsibility is to find the definitions a decoded font needs from the program —
the built-in encoding, which is the base encoding of a font whose dictionary names none (ISO 32000-2 §9.6.5.2), the
font matrix, and the font name — without decrypting the private part or interpreting glyph programs.

Source file: `src/DemaConsulting.PdfKit.Core/Fonts/Type1FontReader.cs` (with the result type `Type1FontInfo`).

#### Data Model

- **Type1FontReader** (internal static class): stateless; constants `MaxCleartextLength` (1 MiB), `MaxSyntaxErrors`
  (100), and the number of errors described in warnings (5). A private `Scanner` wraps the `Lexer` with the error
  count and an end flag.
- **Type1FontInfo** (internal sealed class): `FontName` (`string?`), `FontMatrix` (`double[]?`, six finite numbers as
  stated, not yet checked to be invertible), `Encoding` (`StandardEncoding?`: `StandardEncodings.Standard` itself for
  `StandardEncoding`, otherwise the 256 glyph names the array names, `.notdef` and unnamed codes undefined),
  `UsesStandardEncoding`, and `Warnings` (at most 20). Invariant: filled by the reader and only read afterwards.

#### Key Methods

**Read(byte[] data, long? length1)**: reads the cleartext.

- *Algorithm*:
  1. Find the cleartext: a PFB file (bytes 0x80 0x01) holds it in its first segment, whose four-byte little-endian
     length follows; otherwise it is the first `/Length1` bytes when that value is between 1 and the data length (else
     a warning), or the whole data. The `eexec` keyword (as a token of its own) ends it in any case, and at most 1 MiB
     is read (with a warning).
  2. Read the tokens with the PDF `Lexer`; a name token selects a definition: `/FontName` takes the next name;
     `/FontMatrix` takes `[` or `{`, six numbers, and `]` or `}`; `/Encoding` takes `StandardEncoding`, or an integer
     (the array size) followed by entries up to the next `def`, where each `put` preceded by an integer from 0 to 255
     and a name names that code (the `for` loop that fills the array with `.notdef` does not match, because `exch`
     precedes its name). Only the first definition of each is used.
  3. Record a warning when nothing was found.
- *Postconditions*: never throws for malformed data; the result describes each defect.

**Scanner.TryNext(out token)**: the next token; a lexer error is recorded (the first five described), and reading
resumes one byte after its offset, or ends at an unterminated literal string (whose scanning again from each later byte
would take quadratic time) and after 100 errors (which bounds the work on binary data).

#### Error Handling

Nothing is thrown for malformed data: an out-of-range `/Length1`, a missing cleartext, a matrix that is not six numbers,
an encoding that is neither `StandardEncoding` nor an array, an array naming no codes, lexical errors, and an overlong
cleartext are recorded as warnings, and whatever was read is kept. Number tokens in exponent notation (`1e-3`) are not
numbers to the PDF lexer, so such a matrix is ignored with a warning. `ArgumentNullException` is thrown for null data.

#### Dependencies

- **Lexer** (Parsing subsystem) — tokens of the PostScript cleartext and the `eexec` keyword search.
- **StandardEncodings** — `StandardEncoding` and the `StandardEncoding` type of the result.
- **PdfException** — the lexer's `PdfFormatException`, caught and recorded.

#### Callers

- **PdfDocumentFont** — reads `/FontFile` programs for their built-in encoding and font matrix.

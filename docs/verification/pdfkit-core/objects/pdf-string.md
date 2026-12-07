### PdfString

#### Verification Approach

The `PdfString` unit is verified with unit tests in `Objects/PdfStringTests.cs`. The unit has no dependencies beyond
its base class and the .NET base class library, so no mocking is used. The internal PDFDocEncoding table is
exercised through `ToText`, with expected characters taken from ISO 32000-2 Annex D rather than from the
implementation.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Bytes and syntax form are preserved, and undefined forms are rejected.
- UTF-16BE, UTF-8, and PDFDocEncoding text decode correctly, including surrogate pairs, language escapes, symbols,
  diacritics, and undefined codes.
- Damaged text (odd UTF-16BE length, invalid UTF-8) decodes to its readable part without throwing.

#### Test Scenarios

**PdfString_Constructor_BytesAndFormat_Preserved**: binary bytes in hexadecimal form are preserved. This scenario is
tested by `PdfString_Constructor_BytesAndFormat_Preserved`.

**PdfString_Constructor_DefaultFormat_IsLiteral**: the literal form is the default. This scenario is tested by
`PdfString_Constructor_DefaultFormat_IsLiteral`.

**PdfString_Constructor_UndefinedFormat_ThrowsArgumentOutOfRangeException** (error path): an undefined form is
rejected. This scenario is tested by `PdfString_Constructor_UndefinedFormat_ThrowsArgumentOutOfRangeException`.

**PdfString_ToText_Utf16BeBom_DecodesUtf16**: `FE FF 00 41 00 E9` decodes to `Aé`. This scenario is tested by
`PdfString_ToText_Utf16BeBom_DecodesUtf16`.

**PdfString_ToText_Utf16BeSurrogatePair_DecodesSupplementaryCharacter**: a surrogate pair decodes to U+1F600. This
scenario is tested by `PdfString_ToText_Utf16BeSurrogatePair_DecodesSupplementaryCharacter`.

**PdfString_ToText_Utf16BeOddLength_IgnoresTrailingByte** (error path): a stray trailing byte is ignored. This
scenario is tested by `PdfString_ToText_Utf16BeOddLength_IgnoresTrailingByte`.

**PdfString_ToText_Utf16BeLanguageEscape_RemovesEscape**: an `en` language escape is removed from `Hi`. This scenario
is tested by `PdfString_ToText_Utf16BeLanguageEscape_RemovesEscape`.

**PdfString_ToText_Utf16BeUnpairedEscape_DropsEscapeOnly** (error path): a lone escape character is dropped and the
surrounding text kept. This scenario is tested by `PdfString_ToText_Utf16BeUnpairedEscape_DropsEscapeOnly`.

**PdfString_ToText_Utf8Bom_DecodesUtf8**: `EF BB BF E2 82 AC` decodes to `€`. This scenario is tested by
`PdfString_ToText_Utf8Bom_DecodesUtf8`.

**PdfString_ToText_InvalidUtf8_UsesReplacementCharacter** (error path): a lone continuation byte becomes U+FFFD.
This scenario is tested by `PdfString_ToText_InvalidUtf8_UsesReplacementCharacter`.

**PdfString_ToText_AsciiBytes_DecodesAscii**: ASCII text decodes unchanged. This scenario is tested by
`PdfString_ToText_AsciiBytes_DecodesAscii`.

**PdfString_ToText_PdfDocEncodingSymbols_DecodesSymbols**: codes `80`, `85`, `93`, `92`, `99`, and `A0` decode to
bullet, en dash, fi ligature, trademark, Z caron, and euro. This scenario is tested by
`PdfString_ToText_PdfDocEncodingSymbols_DecodesSymbols`.

**PdfString_ToText_PdfDocEncodingDiacritics_DecodesDiacritics**: codes `18`–`1F` decode to the eight spacing
diacritics. This scenario is tested by `PdfString_ToText_PdfDocEncodingDiacritics_DecodesDiacritics`.

**PdfString_ToText_Latin1RangeAndControls_DecodesUnchanged**: tab, line feed, carriage return, and Latin-1 letters
decode to the same code points. This scenario is tested by `PdfString_ToText_Latin1RangeAndControls_DecodesUnchanged`.

**PdfString_ToText_UndefinedCodes_DecodeToReplacementCharacter** (boundary): codes `7F`, `9F`, and `AD` decode to
U+FFFD. This scenario is tested by `PdfString_ToText_UndefinedCodes_DecodeToReplacementCharacter`.

**PdfString_ToText_LongPdfDocEncodingText_DecodesAllBytes** (boundary): 1000 bytes decode completely. This scenario is
tested by `PdfString_ToText_LongPdfDocEncodingText_DecodesAllBytes`.

**PdfString_ToText_EmptyOrBomOnly_ReturnsEmpty** (boundary): an empty string and bare byte order marks decode to
empty text, and formatting matches decoding. This scenario is tested by `PdfString_ToText_EmptyOrBomOnly_ReturnsEmpty`.

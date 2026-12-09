### Type1FontReader

#### Verification Approach

The `Type1FontReader` unit (`Type1FontReader` and `Type1FontInfo`) is verified with unit tests in
`Fonts/Type1FontReaderTests.cs`. Each test writes the cleartext of a Type 1 program as PostScript text (followed, where
it matters, by stand-in encrypted bytes holding definitions that must not be read), or builds a PFB file byte by byte,
so every definition the reader must find or skip is visible in the test. The PDF lexer and the standard encodings are
documented dependencies used as they are; nothing is mocked.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- `StandardEncoding` gives the StandardEncoding instance; an encoding array takes the codes its `put` entries name,
  leaving `.notdef` entries and codes outside 0 to 255 undefined.
- The font matrix is read as an array or a procedure of six numbers; the font name is read.
- The cleartext ends at `/Length1`, at `eexec`, at the end of a PFB ASCII segment, and after 1 MiB; definitions after
  it are never read.
- Malformed definitions, lexical errors, and truncated programs are warnings, never exceptions; reading stops after
  100 lexical errors and at an unterminated string.

#### Test Scenarios

**Type1FontReader_Read_StandardEncoding_ReadsNameMatrixAndEncoding**: a program with comments, a nested string, and
other definitions has StandardEncoding, the name `ABCDEF+Test`, and the matrix [0.001 0 0 0.001 0 0], without warnings.
This scenario is tested by `Type1FontReader_Read_StandardEncoding_ReadsNameMatrixAndEncoding`.

**Type1FontReader_Read_EncodingArray_ReadsPutEntries**: an array filled with `.notdef` by a `for` loop names 65 `alpha`
and 66 `beta`; `dup 32 /.notdef put` and `dup 300 /ignored put` leave codes undefined; the procedure matrix {0.002 0
0.0005 0.002 0 0} is read. This scenario is tested by `Type1FontReader_Read_EncodingArray_ReadsPutEntries`.

**Type1FontReader_Read_CleartextBounds_Length1AndEexec** (boundary): a `/Length1` ending before `/Encoding` gives no
encoding but the earlier name; a `/Length1` beyond the data is reported and `eexec` still ends the cleartext, so the
definitions after it are not read; an exact `/Length1` reads the encoding. This scenario is tested by
`Type1FontReader_Read_CleartextBounds_Length1AndEexec`.

**Type1FontReader_Read_PfbSegments_ReadsAsciiSegment**: the ASCII segment of a PFB file is read as the cleartext,
ignoring `/Length1`. This scenario is tested by `Type1FontReader_Read_PfbSegments_ReadsAsciiSegment`.

**Type1FontReader_Read_MalformedDefinitions_IgnoredWithWarnings** (error path): a five-number matrix (the encoding after
it still read), a matrix that is not an array, an `ISOLatin1Encoding` encoding, an array naming no codes, an array
without its `def` (still read), and a program starting with `eexec` are handled as specified, with warnings. This
scenario is tested by `Type1FontReader_Read_MalformedDefinitions_IgnoredWithWarnings`.

**Type1FontReader_Read_HostileData_NeverThrows** (error path): three stray delimiters are skipped and the definition
after them read; 500 stray parentheses stop reading after 100 errors with a warning; an unterminated string ends the
cleartext after the definition before it; every prefix of a valid program is read without an exception; null data is
rejected. This scenario is tested by `Type1FontReader_Read_HostileData_NeverThrows`.

**Type1FontReader_Read_LongCleartext_Bounded** (boundary): a definition placed after more than 1 MiB of comments is not
read, the one before them is, and the bound is reported. This scenario is tested by
`Type1FontReader_Read_LongCleartext_Bounded`.

### ObjectSerializer

#### Verification Approach

The `ObjectSerializer` unit is verified with unit tests in `Writing/ObjectSerializerTests.cs`, which cover both
`ObjectSerializer` and `PdfOutput`. Expected bytes are asserted exactly. Where the bytes must also be readable, they
are parsed back with the Parsing subsystem's `Lexer` and `ObjectParser`, an independent read-back oracle documented in
*Writing*. Output goes to memory streams; nothing is mocked. Compressed bytes are never compared, because they may
differ between .NET versions; compressed streams are checked by decoding them.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every object type is written in the exact expected syntax and reads back equal (reals to ten decimal places).
- Reals never use an exponent and always contain a decimal point.
- Streams carry a direct, exact `/Length`, and only eligible streams are compressed on output, without changing the
  objects in memory.
- Crypt filters are always left out with the decode parameters at their positions, the other filters and parameters
  are kept aligned, and the objects in memory are unchanged.
- With an encryptor, the strings and stream data of an object are encrypted under its written identity (the stream
  length is the encrypted length, string syntax is kept), the encryption dictionary, packed bodies, and signature
  contents stay in the clear, and metadata left unencrypted is marked with the identity crypt filter in every filter
  shape.
- Unwritable objects are refused with `InvalidOperationException`.
- Positions, tracked placeholders, and the digest cover exactly the expected bytes.

#### Test Scenarios

**ObjectSerializer_WriteValue_Scalars_WritesPdfSyntax**: null, both booleans, and integers including the 64-bit
maximum are written as keywords and invariant decimals. This scenario is tested by
`ObjectSerializer_WriteValue_Scalars_WritesPdfSyntax`.

**ObjectSerializer_FormatReal_Values_WritesPlainDecimal** (boundary): 1E-07, 1E+20, 1E-11, negative zero, 0.1, -2.5,
612, -1.5E-06, 123456789.12345679, and 2.5E+15 are written as `0.0000001`, `100000000000000000000.0`, `0.0`, `0.0`,
`0.1`, `-2.5`, `612.0`, `-0.0000015`, `123456789.12345679`, and `2500000000000000.0`, and each reads back as a real of
that value; the precision boundary is covered too: 0.12345678912345 is written as `0.1234567891`, 1.00000000004 as
`1.0`, 6E-11 as `0.0000000001`, and -4E-11 as `0.0`, the documented rounding to ten decimal places. This scenario is
tested by `ObjectSerializer_FormatReal_Values_WritesPlainDecimal`.

**ObjectSerializer_FormatReal_NotFinite_ThrowsArgumentOutOfRangeException** (error path): infinity and NaN are
refused. This scenario is tested by `ObjectSerializer_FormatReal_NotFinite_ThrowsArgumentOutOfRangeException`.

**ObjectSerializer_WriteValue_Names_EscapesAndRoundTrips**: names with a space, a number sign, a slash, every
delimiter, a non-ASCII letter, and the empty name are written with `#XX` escapes and read back as the same name. This
scenario is tested by `ObjectSerializer_WriteValue_Names_EscapesAndRoundTrips`.

**ObjectSerializer_WriteValue_LiteralString_EscapesAndRoundTrips**: a string with parentheses, a backslash, CR, LF,
NUL, and high bytes is written with exact escapes and raw binary bytes and reads back with the same bytes and form.
This scenario is tested by `ObjectSerializer_WriteValue_LiteralString_EscapesAndRoundTrips`.

**ObjectSerializer_WriteValue_HexString_WritesUppercasePairs**: binary bytes in hexadecimal form are written as
`<00FF800A>` and read back unchanged. This scenario is tested by
`ObjectSerializer_WriteValue_HexString_WritesUppercasePairs`.

**ObjectSerializer_WriteValue_Containers_WritesInOrderWithSingleSpaces**: nested and empty arrays and dictionaries
are written with single spaces and dictionary entries in order, and read back with the same key order. This scenario
is tested by `ObjectSerializer_WriteValue_Containers_WritesInOrderWithSingleSpaces`.

**ObjectSerializer_WriteValue_DeepAndSharedValues_WritesThem** (boundary): 64 nested arrays (the parser limit) are
written and read back, and an array shared twice without a cycle is written twice. This scenario is tested by
`ObjectSerializer_WriteValue_DeepAndSharedValues_WritesThem`.

**ObjectSerializer_WriteValue_References_WritesThroughRemap**: a reference is written unchanged without a remap,
renumbered with one, and as `null` when the remap has no entry for its target. This scenario is tested by
`ObjectSerializer_WriteValue_References_WritesThroughRemap`.

**ObjectSerializer_WriteIndirectObject_Stream_WritesActualLength**: a stream declaring a wrong length is written with
the exact framing and its real length in the original key position; the dictionary in memory keeps the wrong value and
the parser reads the data back. This scenario is tested by
`ObjectSerializer_WriteIndirectObject_Stream_WritesActualLength`.

**ObjectSerializer_WriteIndirectObject_StreamWithoutLength_AppendsLength** (boundary): a stream with an empty
dictionary gets `/Length` appended in the output only. This scenario is tested by
`ObjectSerializer_WriteIndirectObject_StreamWithoutLength_AppendsLength`.

**ObjectSerializer_WriteIndirectObject_CompressStreams_CompressesOnlyEligibleStreams**: with compression on, an
unfiltered stream gains `/Filter /FlateDecode`, while an already filtered stream, an XMP metadata stream, and a stream
with decode parameters are written unchanged; every stream decodes to the content and the in-memory stream is
unchanged. This scenario is tested by
`ObjectSerializer_WriteIndirectObject_CompressStreams_CompressesOnlyEligibleStreams`.

**ObjectSerializer_WriteIndirectObject_CryptFilteredStream_WritesWithoutCryptFilters** (boundary): with the plain
settings, a lone `/Crypt` filter is dropped with its parameters and the data is written unchanged;
`[/Crypt /FlateDecode]` with `[<<crypt>> <<Predictor 12>>]` becomes `[/FlateDecode]` with `[<<Predictor 12>>]`; a
stream without a crypt filter is unchanged; and the dictionaries in memory never change. The other filter shapes are
covered by the *FilterPipeline* tests. This scenario is tested by
`ObjectSerializer_WriteIndirectObject_CryptFilteredStream_WritesWithoutCryptFilters`.

**ObjectSerializer_WriteIndirectObject_IndirectCryptFilterEntries_WritesWithoutCryptFilters** (boundary): with
settings that carry a resolver, a stream with `/Filter R` naming `/Crypt` and indirect parameters is written without
either entry; a stream with references to `[/Crypt /FlateDecode]` and `[<<crypt>> <<Predictor 12>>]` is written with
direct `[/FlateDecode]` and `[<<Predictor 12>>]`; neither names `Crypt` or `StdCF`; a stream whose indirect entries
name no crypt filter is written with the same references; and the dictionaries in memory never change. This scenario
is tested by `ObjectSerializer_WriteIndirectObject_IndirectCryptFilterEntries_WritesWithoutCryptFilters`.

**ObjectSerializer_WriteIndirectObject_WithEncryptor_EncryptsStringsAndStreamData**: with a handler for object 4, a
literal and a hexadecimal string and a stream with a string in its dictionary are written encrypted (no secret text in
the output, the hexadecimal syntax kept, the strings and the stream data decrypt with the handler, `/Length` is the
encrypted length); the same dictionary written as the encryption dictionary object (object 9) and packed with `ToBytes`
is in the clear; the values in memory are unchanged. This scenario is tested by
`ObjectSerializer_WriteIndirectObject_WithEncryptor_EncryptsStringsAndStreamData`.

**ObjectSerializer_WriteIndirectObject_WithEncryptor_SignatureContentsStayInClear**: the hexadecimal `/Contents` of a
dictionary with `/Type /Sig`, and of one with a byte range, stay in the clear (the other string of the first is
encrypted), and an ordinary dictionary's `/Contents` is encrypted. This scenario is tested by
`ObjectSerializer_WriteIndirectObject_WithEncryptor_SignatureContentsStayInClear`.

**ObjectSerializer_WriteIndirectObject_WithEncryptorAndClearMetadata_PutsIdentityCryptFilterFirst** (boundary): metadata
streams with no filter, a filter name, a name with parameters, a two-element array with one parameter dictionary,
references to a filter and its parameters, and a stored `/Crypt` filter are written unencrypted with `/Crypt` first and
`<< /Type /CryptFilterDecodeParms /Name /Identity >>` first in `/DecodeParms`, the other parameters aligned (`null`
where there is none), and the stored crypt filter replaced. This scenario is tested by
`ObjectSerializer_WriteIndirectObject_WithEncryptorAndClearMetadata_PutsIdentityCryptFilterFirst`.

**ObjectSerializer_WriteIndirectObject_IndirectMetadataTypeWithCompression_StaysUncompressedWithIdentityFilter**
(boundary): with compression on and a handler that leaves metadata in the clear, a metadata stream whose `/Type` and
`/Subtype` are references is not compressed and is written with only `/Crypt` and the identity parameters, while an
ordinary stream is compressed and encrypted. This scenario is tested by
`ObjectSerializer_WriteIndirectObject_IndirectMetadataTypeWithCompression_StaysUncompressedWithIdentityFilter`.

**ObjectSerializer_WriteValue_UnwritableObjects_ThrowsInvalidOperationException** (error path): a self-containing
array, 65 nested arrays, a stream nested as a direct value, and a name with a NUL byte are refused. This scenario is
tested by `ObjectSerializer_WriteValue_UnwritableObjects_ThrowsInvalidOperationException`.

**ObjectSerializer_WriteIndirectObject_TrackedObjects_RecordsPositions**: a tracked zero-filled string and a tracked
array used twice in a dictionary get one and two recorded ranges whose bytes are exactly their serialization; the
untracked dictionary gets none. This scenario is tested by
`ObjectSerializer_WriteIndirectObject_TrackedObjects_RecordsPositions`.

**ObjectSerializer_ToBytes_Value_MatchesWrittenBytes**: serializing to an array gives the same renumbered bytes as
writing to an output. This scenario is tested by `ObjectSerializer_ToBytes_Value_MatchesWrittenBytes`.

**ObjectSerializer_PdfOutput_Writes_TracksPositionAndBytes** (boundary): one byte, a block larger than the internal
buffer, and ASCII text are passed to the stream in order and counted exactly. This scenario is tested by
`ObjectSerializer_PdfOutput_Writes_TracksPositionAndBytes`.

**ObjectSerializer_PdfOutput_Hash_CoversBytesSinceStart**: the digest equals SHA-256 of exactly the bytes written
after the hash started, and asking again without a new start is refused. This scenario is tested by
`ObjectSerializer_PdfOutput_Hash_CoversBytesSinceStart`.

**ObjectSerializer_PdfOutput_ReadOnlyStream_ThrowsArgumentException** (error path): a read-only stream and a null
stream are refused. This scenario is tested by `ObjectSerializer_PdfOutput_ReadOnlyStream_ThrowsArgumentException`.

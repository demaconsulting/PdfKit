### PdfName

#### Verification Approach

The `PdfName` unit is verified with unit tests in `Objects/PdfNameTests.cs`. The unit has no dependencies beyond its
base class and the .NET base class library, so no mocking is used. Tests create names from text and from bytes and
assert on equality, hashing, bytes, and text.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Names are equal, including through `==`, exactly when their bytes are equal; letter case matters.
- Text is encoded as UTF-8; bytes are presented as UTF-8 when valid and byte for byte otherwise.
- Predefined names carry the keys they are named after, `PdfName.Of` equals a constructed name for any text, and it
  returns the shared instance for exactly the predefined names.

#### Test Scenarios

**PdfName_Equals_SameBytesDifferentInstances_ReturnsTrue**: a name from text and a name from bytes are equal and hash
alike. This scenario is tested by `PdfName_Equals_SameBytesDifferentInstances_ReturnsTrue`.

**PdfName_EqualityOperator_ParsedAndPredefined_ReturnsTrue**: `==` and `!=` compare a parsed name with predefined
names by value and handle null. This scenario is tested by `PdfName_EqualityOperator_ParsedAndPredefined_ReturnsTrue`.

**PdfName_Equals_CaseDiffers_ReturnsFalse**: `Type` and `type` are different names. This scenario is tested by
`PdfName_Equals_CaseDiffers_ReturnsFalse`.

**PdfName_Constructor_Text_EncodesUtf8Bytes**: `Café` is stored as its UTF-8 bytes and round-trips. This scenario is
tested by `PdfName_Constructor_Text_EncodesUtf8Bytes`.

**PdfName_FromBytes_ValidUtf8_ReturnsUtf8Value**: the bytes `C3 A9` present as `é`. This scenario is tested by
`PdfName_FromBytes_ValidUtf8_ReturnsUtf8Value`.

**PdfName_FromBytes_InvalidUtf8_ReturnsLatin1Value** (error path): the bytes `41 E9` are not valid UTF-8 and present
as `Aé`, byte for byte. This scenario is tested by `PdfName_FromBytes_InvalidUtf8_ReturnsLatin1Value`.

**PdfName_FromBytes_SourceModified_NameUnchanged**: the source buffer is modified after the name is created; the name
is unchanged. This scenario is tested by `PdfName_FromBytes_SourceModified_NameUnchanged`.

**PdfName_Constructor_EmptyText_CreatesEmptyName** (boundary): the empty name is created from text and from bytes;
both are equal and empty. This scenario is tested by `PdfName_Constructor_EmptyText_CreatesEmptyName`.

**PdfName_Constructor_Null_ThrowsArgumentNullException** (error path): a null text is rejected. This scenario is
tested by `PdfName_Constructor_Null_ThrowsArgumentNullException`.

**PdfName_ToString_Called_ReturnsSlashPrefixedName**: `MediaBox` formats as `/MediaBox`. This scenario is tested by
`PdfName_ToString_Called_ReturnsSlashPrefixedName`.

**PdfName_PredefinedNames_Read_HaveExpectedValues**: a sample of predefined names, including every name added for
writing and page editing, have their expected values and equal freshly built names. This scenario is tested by
`PdfName_PredefinedNames_Read_HaveExpectedValues`.

**PdfName_Of_KnownAndUnknownText_EqualsConstructedName**: `PdfName.Of` equals `new PdfName` for a predefined text, for
an unknown text, and for the empty text; it returns the shared instance for the predefined text and a new instance each
time for the unknown text; a null text is rejected. This scenario is tested by
`PdfName_Of_KnownAndUnknownText_EqualsConstructedName`.

**PdfNames_Find_EveryPredefinedName_ReturnsTheSharedInstance**: `PdfNames.Find` returns, for the text of every
predefined name (found by reflection), that name's instance, whose value is its property name, and returns null for
text that no predefined name has. This scenario is tested by
`PdfNames_Find_EveryPredefinedName_ReturnsTheSharedInstance`.

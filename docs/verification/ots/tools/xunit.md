## xUnit Verification

This document provides the verification evidence for the xUnit OTS software item. Requirements
for this OTS item are defined in the xUnit OTS Software Requirements document.

### Required Functionality

xUnit v3 (xunit.v3 and xunit.runner.visualstudio) is the unit-testing framework used by the project's six test
projects: `DemaConsulting.PdfKit.Core.Tests`, `DemaConsulting.PdfKit.Layout.Tests`,
`DemaConsulting.PdfKit.Signing.Tests`, `DemaConsulting.PdfKit.CJK.Tests`, `DemaConsulting.PdfKit.Tool.Tests`, and
`OtsSoftwareTests`. It discovers and runs
all test methods and writes TRX result files that feed into coverage reporting and requirements traceability. Passing
tests confirm the framework is functioning correctly.

### Verification Approach

xUnit is verified by self-validation evidence from the CI pipeline. Each scenario names a specific
test method that xUnit must discover, execute, and record in a TRX result file. The scenarios cover
every test project: nine representative library tests run in `DemaConsulting.PdfKit.Core.Tests`,
and one representative test each runs in `DemaConsulting.PdfKit.Layout.Tests`,
`DemaConsulting.PdfKit.Signing.Tests`, `DemaConsulting.PdfKit.CJK.Tests`, `DemaConsulting.PdfKit.Tool.Tests`, and
`OtsSoftwareTests`. A passing pipeline run for all scenarios constitutes evidence that both requirements are satisfied.

### Test Scenarios

#### PdfKitCore_Open_ByteArray_ReportsPageCount

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Core.Tests`;
the test opens a single-page fixture from a byte array and
verifies that the document reports one page.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### PdfName_Equals_SameBytesDifferentInstances_ReturnsTrue

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Core.Tests`;
the test verifies that two separately created names with
the same bytes are equal.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### PdfString_ToText_Utf16BeBom_DecodesUtf16

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Core.Tests`;
the test verifies that a string starting with the UTF-16BE
byte order mark is decoded as UTF-16 text.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### Lexer_NextToken_LiteralStringEscapes_DecodesEscapes

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Core.Tests`;
the test verifies that the lexer decodes the escape
sequences of a literal string.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### CrossReferenceReader_Read_ClassicTable_LocatesObjects

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Core.Tests`;
the test verifies that a classic cross-reference
table locates every object of a file.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### FlateFilter_Decode_ZlibData_ReturnsOriginal

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Core.Tests`;
the test verifies that zlib-compressed data decompresses to the
original bytes.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### Rc4_Transform_Rfc6229Key40Bits_MatchesKeyStream

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Core.Tests`;
the test verifies that the RC4 key stream of a 40-bit key
matches the RFC 6229 test vectors.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### PdfDate_TryParse_CompleteDate_ParsesAllFields

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Core.Tests`;
the test verifies that a complete PDF date string is parsed
with all of its fields and its offset.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### PageTree_Build_NestedTree_ListsPagesInDocumentOrder

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Core.Tests`;
the test verifies that the pages of a nested page tree
are listed in document order.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### PdfKitLayout_Analyze_TwoColumnPage_ReadsColumnByColumn

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Layout.Tests`; the test
verifies that a two-column page is read column by column.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### PdfKitSigning_Workflow_ThreeSequentialSigners_AllSignaturesValid

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Signing.Tests`; the test
verifies that three signers signing one after another leave every signature intact.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### PdfKitCjk_Register_ExplicitRegistration_DecodesText

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.CJK.Tests`; the test
verifies that Korean text is extracted through a predefined CMap after the CJK package is registered explicitly.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### Context_Create_NoArguments_ReturnsDefaultContext

**Scenario**: xUnit discovers and runs this test in `DemaConsulting.PdfKit.Tool.Tests`; the test
verifies that creating a command-line context with no arguments yields the default context.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

#### TestResults_TrxSerializer_PassedAndFailedResults_WritesValidTrx

**Scenario**: xUnit discovers and runs this test in `OtsSoftwareTests`; the test verifies that the
TestResults TRX serializer writes a well-formed TRX test run that names every test and keeps its
outcome.

**Expected**: xUnit executes the test, the test passes, and the result appears in the TRX output.

**Requirement coverage**: `PdfKit-OTS-xUnit-Execute`, `PdfKit-OTS-xUnit-Report`.

### Requirements Coverage

- **`PdfKit-OTS-xUnit-Execute`**: PdfKitCore_Open_ByteArray_ReportsPageCount,
  PdfName_Equals_SameBytesDifferentInstances_ReturnsTrue,
  PdfString_ToText_Utf16BeBom_DecodesUtf16,
  Lexer_NextToken_LiteralStringEscapes_DecodesEscapes,
  CrossReferenceReader_Read_ClassicTable_LocatesObjects,
  FlateFilter_Decode_ZlibData_ReturnsOriginal,
  Rc4_Transform_Rfc6229Key40Bits_MatchesKeyStream,
  PdfDate_TryParse_CompleteDate_ParsesAllFields,
  PageTree_Build_NestedTree_ListsPagesInDocumentOrder,
  PdfKitLayout_Analyze_TwoColumnPage_ReadsColumnByColumn,
  PdfKitSigning_Workflow_ThreeSequentialSigners_AllSignaturesValid,
  PdfKitCjk_Register_ExplicitRegistration_DecodesText,
  Context_Create_NoArguments_ReturnsDefaultContext,
  TestResults_TrxSerializer_PassedAndFailedResults_WritesValidTrx
- **`PdfKit-OTS-xUnit-Report`**: PdfKitCore_Open_ByteArray_ReportsPageCount,
  PdfName_Equals_SameBytesDifferentInstances_ReturnsTrue,
  PdfString_ToText_Utf16BeBom_DecodesUtf16,
  Lexer_NextToken_LiteralStringEscapes_DecodesEscapes,
  CrossReferenceReader_Read_ClassicTable_LocatesObjects,
  FlateFilter_Decode_ZlibData_ReturnsOriginal,
  Rc4_Transform_Rfc6229Key40Bits_MatchesKeyStream,
  PdfDate_TryParse_CompleteDate_ParsesAllFields,
  PageTree_Build_NestedTree_ListsPagesInDocumentOrder,
  PdfKitLayout_Analyze_TwoColumnPage_ReadsColumnByColumn,
  PdfKitSigning_Workflow_ThreeSequentialSigners_AllSignaturesValid,
  PdfKitCjk_Register_ExplicitRegistration_DecodesText,
  Context_Create_NoArguments_ReturnsDefaultContext,
  TestResults_TrxSerializer_PassedAndFailedResults_WritesValidTrx

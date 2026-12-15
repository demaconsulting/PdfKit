## PdfException

### Verification Approach

The `PdfException` unit is verified with unit tests in `PdfExceptionTests.cs`. The exception types depend only on
the .NET base class library, so no mocking or test doubles are used. Tests construct each type, throw it where the
catch behavior matters, and assert on the message, the inner exception, the offset, and the type relationships. The
The stack check is run with the stack nearly exhausted by the `StackTestRunner` test helper. The absence of any
experimental or obsolete tier on the public API is verified by the system test
`PdfKitCore_PublicApi_NoExperimentalOrObsoleteTier_Found`.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every derived exception type can be caught as `PdfException`.
- Password and unsupported-feature exceptions are not format exceptions.
- A font license exception keeps its message, cause, and embedding permissions (0 when not given) and is not a format
  exception.
- A format exception reports the offset it was given, reports no offset when none was given, and rejects a negative
  offset.
- Every exception has a non-empty code: the general code of its type by default, the one set at its creation otherwise;
  an empty code is rejected; password failures carry the encryption scheme and unsupported-feature failures the feature.
- Every code constant of the catalog is lowercase, dot-separated, and used once; representative throw sites of the
  filters, parser, images, fonts, license check, and file structure report their specific codes.
- Refusals are marked as such and other format exceptions are not; the stack check passes on a normal stack and
  refuses when the stack is nearly exhausted.

### Test Scenarios

**PdfException_DerivedTypes_CaughtAsBase_AllAreCaught**: one instance of each derived type is thrown and caught as
`PdfException`; every instance is caught unchanged. This scenario is tested by
`PdfException_DerivedTypes_CaughtAsBase_AllAreCaught`.

**PdfException_Constructor_MessageAndInner_PreservesBoth**: the base type is constructed with a message and a cause;
both are preserved. This scenario is tested by `PdfException_Constructor_MessageAndInner_PreservesBoth`.

**PdfException_DefaultConstructors_Called_ProvideMessages**: each type is constructed without arguments; every
message is non-empty text. This scenario is tested by `PdfException_DefaultConstructors_Called_ProvideMessages`.

**PdfException_Code_DefaultPerTypeAndOverridable_ReportsCode**: each type without a code reports its general code
(`pdf.failure`, `format.malformed`, `encryption.password-required`, `feature.unsupported`, `font.license-restricted`), a
format exception created with `{ Code = format.xref-invalid }` reports it, a wrapper created without a code reports the
default of its type, and an empty or null code is rejected. This scenario is tested by
`PdfException_Code_DefaultPerTypeAndOverridable_ReportsCode`.

**PdfException_SchemeAndFeature_Given_Reported**: a password exception reports no scheme unless given, and the
`/Filter`, `/SubFilter`, `/V`, and `/R` it is given; an unsupported-feature exception reports no feature unless given.
This scenario is tested by `PdfException_SchemeAndFeature_Given_Reported`.

**PdfErrorCodes_Constants_UniqueAndWellFormed**: every public constant of `PdfErrorCodes`, found by reflection, matches
the pattern of lowercase kebab-case words separated by dots, no two constants have the same value or name, and there are
more than 50 of them. This scenario is tested by `PdfErrorCodes_Constants_UniqueAndWellFormed`.

**PdfException_Code_RepresentativeThrowSites_ReportSpecificCodes**: an unknown stream filter gives `filter.unsupported`
with the feature `Bogus`; bad ASCIIHex data `format.stream-invalid`; an unterminated array `format.syntax`; bad JPEG and
PNG data `format.image-invalid`; bad font data `font.program-invalid`; fonts with the bitmap-only and restricted
`fsType` the two license codes; a file with a header and no objects `format.xref-invalid`. This scenario is tested by
`PdfException_Code_RepresentativeThrowSites_ReportSpecificCodes`.

**StandardSecurityHandler_Create_WrongOrMissingPassword_ThrowsPdfPasswordException**,
**StandardSecurityHandler_Create_PublicKeyHandler_ThrowsPdfUnsupportedFeatureException**,
**StandardSecurityHandler_Create_UnsupportedVersionOrRevision_ThrowsPdfUnsupportedFeatureException**, and
**StandardSecurityHandler_Create_UnsupportedCryptFilterMethod_ThrowsPdfUnsupportedFeatureException** (verified in the
Security subsystem's handler tests): a wrong password gives `encryption.password-incorrect` and a missing one
`encryption.password-required`, both with `Standard` and the document's `/V` and `/R`; a public-key handler gives
`encryption.unsupported-handler` with the feature `Adobe.PubSec`; an unknown version or revision gives
`encryption.unsupported-version` with `V{v}R{r}`; an unknown crypt filter method gives `encryption.unsupported-method`
with the method. These scenarios are tested by the tests of the same names.

**PdfException_FormatException_OffsetGiven_ReportsOffset**: a format exception is constructed with offset 1234, with
and without a cause; both report the offset and keep the message and cause. This scenario is tested by
`PdfException_FormatException_OffsetGiven_ReportsOffset`.

**PdfException_FormatException_NoOffset_OffsetIsNull**: a format exception is constructed without an offset; the
offset is absent. This scenario is tested by `PdfException_FormatException_NoOffset_OffsetIsNull`.

**PdfException_FormatException_NegativeOffset_ThrowsArgumentOutOfRangeException** (boundary): both offset
constructors are called with -1; each throws `ArgumentOutOfRangeException`. This scenario is tested by
`PdfException_FormatException_NegativeOffset_ThrowsArgumentOutOfRangeException`.

**PdfException_PasswordAndUnsupported_MessageAndInner_PreservesBoth**: password and unsupported-feature exceptions
are constructed with a message and a cause; each keeps both and neither is a format exception. This scenario is
tested by `PdfException_PasswordAndUnsupported_MessageAndInner_PreservesBoth`.

**PdfException_FormatException_StackCheckAndRefusal_MarksRefusals** (boundary): a refusal is marked with its message
and no offset, an ordinary format exception is not marked, the stack check passes on a normal stack, and with the
stack nearly exhausted it throws a refusal. This scenario is tested by
`PdfException_FormatException_StackCheckAndRefusal_MarksRefusals`.

**PdfException_FontLicenseException_Constructors_PreserveMessageAndPermissions**: each constructor keeps the message,
cause, and permissions it is given, the permissions default to 0, and the exception is not a format exception. This
scenario is tested by `PdfException_FontLicenseException_Constructors_PreserveMessageAndPermissions`.

**IPdfIssue_EveryFamily_ReportsCodeSeverityMessageAndLocation**: one `PdfIssue`, `PdfContentIssue`, `PdfUaIssue`, and
`PdfAIssue` are read through `IPdfIssue`; each has a non-empty code and message and a defined severity, the `PdfIssue`
reports the page and object it was given, the content issue (an unreadable-content error) has no page, the UA issue
reports its page, and the PDF/A issue reports `pdfa.encrypted`, an error, and no page. This scenario is tested by
`IPdfIssue_EveryFamily_ReportsCodeSeverityMessageAndLocation`.

**PdfIssue_KindsOfEveryFamily_MapToOneDefinedCode** (boundary): the code of every defined kind of `PdfIssueKind` (except
`Other`), `PdfContentIssueKind`, `PdfUaIssueKind`, and `PdfAIssueKind` is a constant of the catalog and not
`issue.other`; the codes of the extraction, UA, and PDF/A kinds are all different; `Other` and a kind the version does
not know map to `issue.other`. This scenario is tested by `PdfIssue_KindsOfEveryFamily_MapToOneDefinedCode`.

**PdfSignatureIssue_EveryKind_HasOneCodeAndSeverity** (verified in the Signing tests): every
`PdfSignatureIssueKind` has a distinct `signature.*` code of the catalog, no page and no object, errors for a signature
that does not verify and warnings for weak, unsupported, untrusted, and incompletely analyzed ones, and an unknown kind
maps to `issue.other`. This scenario is tested by `PdfSignatureIssue_EveryKind_HasOneCodeAndSeverity`.

**PdfErrorCodes_Constants_ListedInUserGuideCatalog**: the codes in the table of the *Error Codes* section of the user
guide are exactly the constants of `PdfErrorCodes`, each listed once. This scenario is tested by
`PdfErrorCodes_Constants_ListedInUserGuideCatalog`.

**PdfErrorCodes_Constants_NamedInUserGuideConstantsTable**: the table *Constants of PdfErrorCodes* of the user guide
names exactly the constants of `PdfErrorCodes`, each once and with its code. This scenario is tested by
`PdfErrorCodes_Constants_NamedInUserGuideConstantsTable`.

**PdfErrorCodes_LimitFamily_OnlyBudgetCodes**: the codes that start with `limit.` are exactly `limit.decoded-size`,
`limit.exceeded`, `limit.issues-exceeded`, and `limit.nesting-depth`, and the predictor row size has the code
`format.predictor-row-size`. This scenario is tested by `PdfErrorCodes_LimitFamily_OnlyBudgetCodes`.

**Predictor_Decode_RowSizeBeyondMaximum_ThrowsFormatPredictorRowSizeNotALimit** (error path, in the Filters tests): a
predictor with a row of `int.MaxValue` 16-bit components throws `PdfFormatException` with `format.predictor-row-size`,
not a `limit.*` code. This scenario is tested by
`Predictor_Decode_RowSizeBeyondMaximum_ThrowsFormatPredictorRowSizeNotALimit`.

**PdfStream_GetDecodedData_BeyondLimit_ThrowsLimitDecodedSize** (error path, in the Objects tests): a Flate stream that
expands past the limit and unfiltered data larger than it both throw `PdfFormatException` with `limit.decoded-size`;
`DecodeOutput_GetSpan_FillToLimit_KeepsAllBytesAndRefusesNext` checks the same code at the output buffer. These
scenarios are tested by the tests of the same names.

**PdfContentInterpreter_Run_HostileFlateContent_SkippedWithinDefaultLimit** and
**PdfContentInterpreter_Run_UnreadableContent_CodeSaysWhetherALimitWasSpent** (in the Interpretation tests): the
unreadable-content issue of a form whose decoded size exceeds the default limit has the code `limit.decoded-size`, the
limit name `MaxContentBytes` with its value, the resource category `XObject`, and an error severity; a form with an
unknown filter keeps `content.unreadable` and no limit name; a spent parsed-value budget is `limit.exceeded` with the
limit name `MaxContentValues`. These scenarios are tested by the tests of the same names.

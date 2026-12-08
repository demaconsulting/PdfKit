## PdfException

### Verification Approach

The `PdfException` unit is verified with unit tests in `PdfExceptionTests.cs`. The exception types depend only on
the .NET base class library, so no mocking or test doubles are used. Tests construct each type, throw it where the
catch behavior matters, and assert on the message, the inner exception, the offset, and the type relationships. The
stack check is run with the stack nearly exhausted by the `StackTestRunner` test helper.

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

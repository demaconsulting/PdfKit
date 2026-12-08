### PdfObject

#### Verification Approach

The `PdfObject` unit is verified with unit tests in `Objects/PdfObjectTests.cs`. The scalar types, identities, and
references have no dependencies and are tested directly. `PdfReference.ResolveChain` is tested against
`TestObjectResolver`, an in-memory `IPdfObjectResolver` test double that supplies indirect objects by identity and
counts its lookups; the double is the documented boundary of the unit (the resolver interface).

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Null and booleans are shared instances; integers keep 64-bit values exactly; reals reject non-finite values.
- Identities and references compare by value, and identities reject out-of-range numbers.
- Reference chains resolve to the first non-reference object, missing values resolve to the PDF null object, and a
  cycle throws `PdfFormatException`.

#### Test Scenarios

**PdfObject_NullInstance_ReadTwice_ReturnsSameInstance**: the shared null object is read twice; the same instance is
returned and formats as `null`. This scenario is tested by `PdfObject_NullInstance_ReadTwice_ReturnsSameInstance`.

**PdfObject_BooleanFromValue_BothValues_ReturnsSharedInstances**: both .NET booleans are converted; the shared
instances with the right values and keywords are returned. This scenario is tested by
`PdfObject_BooleanFromValue_BothValues_ReturnsSharedInstances`.

**PdfObject_Integer_LargeValue_PreservesExactValue** (boundary): 5,000,000,000 is stored; the value and its text are
exact. This scenario is tested by `PdfObject_Integer_LargeValue_PreservesExactValue`.

**PdfObject_Real_FractionalValue_PreservesValue**: -0.5 is stored; the value and its invariant text are preserved.
This scenario is tested by `PdfObject_Real_FractionalValue_PreservesValue`.

**PdfObject_NumberToDouble_IntegerAndReal_ReturnsMagnitude**: an integer and a real are read through the common
numeric type; both report their magnitude and keep their concrete types. This scenario is tested by
`PdfObject_NumberToDouble_IntegerAndReal_ReturnsMagnitude`.

**PdfObject_Real_NonFinite_ThrowsArgumentOutOfRangeException** (error path): not-a-number and both infinities are
rejected. This scenario is tested by `PdfObject_Real_NonFinite_ThrowsArgumentOutOfRangeException`.

**PdfObject_ObjectId_SameNumbers_AreEqual**: identities built separately from the same numbers are equal, hash alike,
and format as `12 3`; a different generation is not equal. This scenario is tested by
`PdfObject_ObjectId_SameNumbers_AreEqual`.

**PdfObject_ObjectId_OutOfRange_ThrowsArgumentOutOfRangeException** (error path): a negative number, a negative
generation, and generation 65536 are rejected. This scenario is tested by
`PdfObject_ObjectId_OutOfRange_ThrowsArgumentOutOfRangeException`.

**PdfObject_ObjectId_MaxGeneration_IsAccepted** (boundary): generation 65535 is accepted. This scenario is tested by
`PdfObject_ObjectId_MaxGeneration_IsAccepted`.

**PdfObject_Reference_SameIdentity_AreEqual**: references to the same identity are equal through every equality
member and format as `7 0 R`; a reference to another identity is not equal. This scenario is tested by
`PdfObject_Reference_SameIdentity_AreEqual`.

**PdfObject_ResolveChain_ReferenceToReference_ReturnsFinalObject**: object 2 refers to object 1, which holds an
integer; resolving object 2 returns the integer. This scenario is tested by
`PdfObject_ResolveChain_ReferenceToReference_ReturnsFinalObject`.

**PdfObject_ResolveChain_DirectObject_ReturnsSameObject**: a direct object resolves to itself with no lookup. This
scenario is tested by `PdfObject_ResolveChain_DirectObject_ReturnsSameObject`.

**PdfObject_ResolveChain_NullOrMissing_ReturnsPdfNull**: a null value and a reference to a missing object both
resolve to the PDF null object. This scenario is tested by `PdfObject_ResolveChain_NullOrMissing_ReturnsPdfNull`.

**PdfObject_ResolveChain_Cycle_ThrowsPdfFormatException** (error path): objects 1 and 2 refer to each other;
resolving throws `PdfFormatException`. This scenario is tested by
`PdfObject_ResolveChain_Cycle_ThrowsPdfFormatException`.

**PdfObject_ResolveChain_NullResolver_ThrowsArgumentNullException** (error path): a null resolver is rejected. This
scenario is tested by `PdfObject_ResolveChain_NullResolver_ThrowsArgumentNullException`.

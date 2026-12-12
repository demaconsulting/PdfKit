## CjkRegistration

### Verification Approach

`CjkRegistration` is verified with unit tests in `CjkRegistrationTests.cs`. The tests call `PdfKitCjk` and its provider
directly, and use the PdfKitCore registry (`PdfPredefinedCMaps`, a documented dependency, reset to the state of a new
process) to observe the registration. Nothing is mocked.

### Test Environment

N/A - standard test environment. The tests share the process-wide registry and run one after the other.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The provider returns the resource of a carried CMap and nothing for other names, and refuses a null name.
- Registering twice registers once, and the single provider can be removed.
- The list of names is a new list with the 64 names on every call.

### Test Scenarios

**CjkRegistration_Provider_KnownUnknownAndNullNames** (boundary, error path): `UniJIS-UCS2-H` gives its resource text
(containing the resource header), `NoSuchCMap` and a path-like name give false with empty data, and a null name is
refused. This scenario is tested by `CjkRegistration_Provider_KnownUnknownAndNullNames`.

**CjkRegistration_Register_Twice_RegistersOnce**: after a reset and two registrations `90ms-RKSJ-V` is available, one
removal of the provider succeeds and a second reports false. This scenario is tested by
`CjkRegistration_Register_Twice_RegistersOnce`.

**CjkRegistration_CMapNames_ListsNamesAsACopy**: two reads give equal lists of 64 names, including `Adobe-Korea1-UCS2`,
that are not the same object, and the provider property is one instance. This scenario is tested by
`CjkRegistration_CMapNames_ListsNamesAsACopy`.

## PdfSigningTypes

### Verification Approach

`PdfSigningTypes` is verified with unit tests in `PdfSigningTypesTests.cs`. The types have no collaborators other than
the PdfKitCore exception base class, so each is constructed and exercised directly; the use of the field lock by the
signer and the verifier is verified with those units.

### Test Environment

N/A - standard test environment; no files, certificates, or network are used.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Field locks protect exactly the specified fields, compare as specified, and invalid locks are refused.
- The certification levels carry their DocMDP values and the signing exception is a PdfKit exception with its cause.

### Test Scenarios

**PdfFieldLock_Locks_ActionsAndAncestors**: an include lock protects its field and descendants but not a similarly named
field; an exclude lock protects every other field; the default locks every field. This scenario is tested by
`PdfFieldLock_Locks_ActionsAndAncestors`.

**PdfFieldLock_Fields_CallerListChangedAfterwards_LockUnchanged**: a lock built from a list that the caller then adds
to and changes keeps the original names and locks only them; the list it reports is not the caller's list and cannot be
changed; a null list is still refused by validation. This scenario is tested by
`PdfFieldLock_Fields_CallerListChangedAfterwards_LockUnchanged`.

**PdfFieldLock_IsSameAs_ActionAndFieldSet**: include locks listing the same fields in another order are the same; a
lock with fewer fields or another action is not; locks of every field are the same whatever they list. This scenario is
tested by `PdfFieldLock_IsSameAs_ActionAndFieldSet`.

**PdfFieldLock_Validate_InvalidLocks_Throw** (error path): an undefined action (naming the option), an empty field name,
and an include lock without fields are refused; an exclude lock without fields is valid. This scenario is tested by
`PdfFieldLock_Validate_InvalidLocks_Throw`.

**PdfCertificationLevel_Values_MatchDocMdpPermissions**: no changes, form filling, and form filling and annotations are
1, 2, and 3. This scenario is tested by `PdfCertificationLevel_Values_MatchDocMdpPermissions`.

**PdfSigningException_Constructors_MessageAndCause**: the default, message, and message-and-cause constructors give a
PdfKit exception with a non-empty default message, the given message, and the given cause. This scenario is tested by
`PdfSigningException_Constructors_MessageAndCause`.

**PdfTimestampException_Constructors_KindStatusTransientAndCode**: the timestamp exception is a signing exception and a
PdfKit exception, caught by a handler for the signing exception, with the code `signing.timestamp-failed`, a default
message, the kind other by default, no status, the given cause, and a transience that is true for the unreachable and
timed-out kinds and for HTTP 408, 429, 500, 502, 503, and 504, and false for the other kinds and for HTTP 400, 401, and
404. This scenario is tested by `PdfTimestampException_Constructors_KindStatusTransientAndCode`.

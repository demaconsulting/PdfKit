## SignatureFieldReader

### Verification Approach

`SignatureFieldReader` is verified with unit tests in `SignatureFieldReaderTests.cs`. Field trees, signature
dictionaries, and permissions are built with the PdfKitCore object API (a documented dependency) in documents generated
by the test support. Nothing is mocked.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Nested fields report qualified names, inherited types and values, and widgets.
- Cyclic, deep, and missing trees are bounded; permissions and locks are decoded with their defaults.

### Test Scenarios

**SignatureFieldReader_ReadFields_NestedFields_QualifiedNamesAndInheritedType**: a parent `approvals` of type `/Sig`
with a signed kid `qa` (two widgets) and an empty kid `lead` gives `approvals.qa` and `approvals.lead`, both signature
fields, with the value, widgets, and identities. This scenario is tested by
`SignatureFieldReader_ReadFields_NestedFields_QualifiedNamesAndInheritedType`.

**SignatureFieldReader_ReadFields_CyclicOrDeepOrMissing_Bounded** (error path): a field that is its own kid ends
without fields; a 71-level tree is truncated; a document without a form has no fields. This scenario is tested by
`SignatureFieldReader_ReadFields_CyclicOrDeepOrMissing_Bounded`.

**SignatureFieldReader_GetDocMdpSignatureAndFieldLock_CertifiedDocument_ReadsPermissions**: the signature named by
`/Perms /DocMDP` is found with its identity, its level 3, and its FieldMDP lock on `Comment`. This scenario is tested by
`SignatureFieldReader_GetDocMdpSignatureAndFieldLock_CertifiedDocument_ReadsPermissions`.

**SignatureFieldReader_ReadLock_Actions_DecodedWithDefaults** (boundary): `/Exclude` with a field and `/All` are
decoded; a DocMDP reference without parameters gives form filling; a signature without FieldMDP has no lock. This
scenario is tested by `SignatureFieldReader_ReadLock_Actions_DecodedWithDefaults`.

**SignatureFieldReader_GetDeclaredCertificationLevel_PermissionValues_ValidOnly** (boundary): the catalog claim is null
without permissions and with a direct `/DocMDP` dictionary, and the referenced identity otherwise. The declared level is
form filling for an absent `/P`, no changes for 1, and form filling and annotations for 3. There is none for 0, 7, or a
signature without a DocMDP transform, while the lenient reading gives form filling for invalid values. This scenario is
tested by `SignatureFieldReader_GetDeclaredCertificationLevel_PermissionValues_ValidOnly`.

**SignatureFieldReader_ReadFields_OversizedFieldLists_CappedAndTruncated** (boundary): a root field list and a kids
array each larger than the 10 000 field limit are capped as they are queued and reported truncated, keeping the leading
fields in order. This scenario is tested by `SignatureFieldReader_ReadFields_OversizedFieldLists_CappedAndTruncated`.

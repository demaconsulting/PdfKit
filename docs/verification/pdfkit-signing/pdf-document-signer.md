## PdfDocumentSigner

### Verification Approach

`PdfDocumentSigner` is verified with unit tests in `PdfDocumentSignerTests.cs`. The signer is the external test signer
that records its calls and can fail, or the PdfCertificateSigner unit; the time-stamping authority is the in-process
test authority; documents come from the test support; results are read back with PdfKitCore and the
SignatureFieldReader unit. The other signing units run for real, as the facade's documented dependencies.

### Test Environment

N/A - standard test environment; certificates are created in memory and no network is used.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Invalid requests fail before any key operation; failures write nothing and keep the cause.
- The signature dictionary, revisions, and result are as specified; permissions and locks are applied.

### Test Scenarios

**PdfDocumentSigner_SignAsync_InvalidOptions_ThrowsBeforeSigning** (error path): undefined encoding and digest, a
negative page index, a 10-byte reservation, an include lock without fields, a half-point rectangle, a 100-point font, a
visible signature without a rectangle, a null signer, page 3 of a one-page document, and a read-only output are refused
with no signature made. This scenario is tested by `PdfDocumentSigner_SignAsync_InvalidOptions_ThrowsBeforeSigning`.

**PdfDocumentSigner_SignAsync_CanceledOrSignerFails_NothingWritten** (error path): a canceled token stops signing; a
signer failure becomes a signing exception with the cryptographic exception inside; the output stays empty. This
scenario is tested by `PdfDocumentSigner_SignAsync_CanceledOrSignerFails_NothingWritten`.

**PdfDocumentSigner_SignAsync_LongerExistingStream_TruncatedToSignedFile**: a seekable stream at position 0 that holds 2
000 000 bytes ends up exactly as long as the reported file length, and its content verifies as signed. This scenario is
tested by `PdfDocumentSigner_SignAsync_LongerExistingStream_TruncatedToSignedFile`.

**PdfDocumentSigner_SignAsync_PendingEdits_SavedAsOwnRevisionWithResult**: a pending title change becomes revision 1 and
the signature revision 2; the dictionary has its type, filter, encoding, name, and reason; the result reports the field,
the time truncated to seconds, the length, the byte range, and sizes. This scenario is tested by
`PdfDocumentSigner_SignAsync_PendingEdits_SavedAsOwnRevisionWithResult`.

**PdfDocumentSigner_SignAsync_CustomInfoAndXmpProperties_ReadBackAndSignatureIntact**,
**PdfDocumentSigner_SignAsync_PendingPropertyEditsOnOpenedDocument_BecomeOwnRevisionBeforeSignature**: a saved PDF/A-3b
document with an Info entry and XMP properties in two namespaces is signed; the signed file starts with the unsigned
bytes, the one signature is intact over the whole file, both stores read back exactly (an ampersand included), and the
PDF/A checker finds nothing before and after. Pending property edits of an opened document become revision 2 and the
signature revision 3, covering them. These scenarios are tested by the tests of the same names.

**PdfDocumentSigner_SignAsync_PropertyWrittenAfterSigning_IsLaterRevisionNotPermittedAndNotWholeFile**: a property
changed in an incremental update after signing is a later revision: the digest and the signature value still verify, the
signature does not cover the whole file, the one later revision is classified as another change that is not permitted,
so the signature is not intact unless the analysis of later changes is switched off, and the update reads the later
value while the signed revision reads the signed one; this is why properties are written before signing. This scenario
is tested by `PdfDocumentSigner_SignAsync_PropertyWrittenAfterSigning_IsLaterRevisionNotPermittedAndNotWholeFile`.
**PdfDocumentSigner_SignAsync_PermissionRules_EnforcedAndLocksApplied**: certifying a signed document is refused;
signing a field with a lock dictionary records its lock as the signature's FieldMDP lock, both without a requested lock
and with the same requested lock; a different (weaker) requested lock is refused with a signing exception naming the
field, before the signer is called. This scenario is tested by
`PdfDocumentSigner_SignAsync_PermissionRules_EnforcedAndLocksApplied`.

**PdfDocumentSigner_AddDocumentTimestampAsync_TokenChecked**: a token with a wrong imprint is refused; a valid one
reports the authority's time and the field name; a 1-byte reservation is refused. This scenario is tested by
`PdfDocumentSigner_AddDocumentTimestampAsync_TokenChecked`.

**PdfDocumentSigner_SignAsync_TimestampTimeout_NotReportedAsCancellation** (error path): an authority that fails with a
cancellation exception while the caller did not cancel is reported as a timestamp exception of kind timed out (which a
handler for the signing exception catches); when the caller cancels, the call ends as a cancellation. This scenario is
tested by `PdfDocumentSigner_SignAsync_TimestampTimeout_NotReportedAsCancellation`.

**PdfDocumentSigner_SignAsync_SignerTimeout_NotReportedAsCancellation** (error path): a signer that fails with a
cancellation exception while the caller did not cancel is reported as a signing exception with the timeout as its
cause; a call with a canceled token ends as a cancellation. This scenario is tested by
`PdfDocumentSigner_SignAsync_SignerTimeout_NotReportedAsCancellation`.

**PdfDocumentSigner_AddDocumentTimestampAsync_AuthorityFails_RaisesTimestampException** (error path): an authority that
cannot be reached gives a timestamp exception of kind unreachable with the transport exception as its cause, caught as
a signing exception. This scenario is tested by
`PdfDocumentSigner_AddDocumentTimestampAsync_AuthorityFails_RaisesTimestampException`.

**PdfDocumentSigner_SignAsync_OutputNotAtStart_Throws** (error path): a seekable stream that already holds bytes is
refused for signing and for adding a document timestamp, before the signer is called and without writing. This scenario
is tested by `PdfDocumentSigner_SignAsync_OutputNotAtStart_Throws`.

**PdfDocumentSigner_SignAsync_CertifyWithUnreadableSignatureValue_Throws** (error path): a signature field whose value
is not a dictionary still counts as signed, so certification is refused before the signer is called. This scenario is
tested by `PdfDocumentSigner_SignAsync_CertifyWithUnreadableSignatureValue_Throws`.

**PdfDocumentSigner_SignAsync_CertificationPermsTamperedLater_StillRefused** (error path): a document certified with no
changes permitted, then an unsigned update that removes `/Perms` or redirects `/DocMDP` to another dictionary, is still
refused for a further signature with a signing exception, before the signer is called. This scenario is tested by
`PdfDocumentSigner_SignAsync_CertificationPermsTamperedLater_StillRefused`.

**PdfDocumentSigner_SignAsync_CertifyingFieldRenamedLater_StillRefused** (error path): a document certified with no
changes permitted, then an unsigned update that renames the certifying signature field and removes `/Perms`, is still
refused for a signature in a new field with a signing exception, before the signer is called, because the covered
revision's certification is matched by the signature value's object identity rather than the field's name. This
scenario is tested by `PdfDocumentSigner_SignAsync_CertifyingFieldRenamedLater_StillRefused`.

**PdfDocumentSigner_SignAsync_NewFieldUnderFormFillCertification_RefusedUnlessAllowed** (error path): in a document
certified with form filling, a new signature field is refused with a signing exception naming it, before the signer is
called; an existing empty field signs and stays intact; with `AllowNewSignatureFieldsUnderFormFillCertification` the
new field is created. This scenario is tested by
`PdfDocumentSigner_SignAsync_NewFieldUnderFormFillCertification_RefusedUnlessAllowed`.

**PdfDocumentSigner_AddEmptySignatureField_NewField_SavedAndFilledLater**: an empty field added to an opened document
is saved incrementally as an empty signature field; signing it by name later fills it, in its own rectangle, without
a second field, and the result verifies. This scenario is tested by
`PdfDocumentSigner_AddEmptySignatureField_NewField_SavedAndFilledLater`.

**PdfDocumentSigner_AddEmptySignatureField_InvalidRequests_RefusedWithoutEdit** (error path): a null document or name, a
rectangle under one point, an invalid lock, a name with a period, page 3 of a one-page document, the name of an existing
field, an encrypted document, and a document certified with form filling are refused and add no field; a document
certified with form filling and annotations accepts the field. This scenario is tested by
`PdfDocumentSigner_AddEmptySignatureField_InvalidRequests_RefusedWithoutEdit`.

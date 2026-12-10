## SignatureByteRange

### Verification Approach

`SignatureByteRange` is verified with unit tests in `SignatureByteRangeTests.cs`. Placeholders are saved with the
PdfKitCore document and save API (a documented dependency) and the patched files reopened with it; checks run on small
byte strings and on files signed by the library, with byte range values replaced in the tests. Nothing is mocked.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Placeholders have fixed lengths, patch in place, and reopen without repair.
- Valid byte ranges find their revision and contents; every malformed shape is invalid with a problem.

### Test Scenarios

**SignatureByteRange_Patch_SavedPlaceholders_CoversAllButContents**: a 1024-byte placeholder is 2050 bytes and the
array 45 bytes; the patched values read back, cover everything except the string, the written contents read back, the
file is not repaired, and contents of 1025 bytes are refused. This scenario is tested by
`SignatureByteRange_Patch_SavedPlaceholders_CoversAllButContents`.

**SignatureByteRange_Digest_TwoRanges_MatchesConcatenation**: the two parts around a gap, "abc" and "xyz", give the
SHA-256 digest of their concatenation. This scenario is tested by
`SignatureByteRange_Digest_TwoRanges_MatchesConcatenation`.

**SignatureByteRange_Check_SignedFile_FindsRevisionAndContents**: a signed file's byte range is valid, covers revision 1
and the whole file, and yields the CMS (a SEQUENCE) without the zero padding. This scenario is tested by
`SignatureByteRange_Check_SignedFile_FindsRevisionAndContents`.

**SignatureByteRange_Check_MalformedValues_Invalid** (error path): a number, three values, a negative value, a start
other than 0, an inverted gap, a tail past the file, a gap starting at 0, and an empty gap are invalid. This scenario is
tested by `SignatureByteRange_Check_MalformedValues_Invalid`.

**SignatureByteRange_Check_GapNotContentsOrTooLarge_Invalid** (error path and boundary): a gap with a non-hex digit, a
gap not starting at `<`, and a gap over the size limit are invalid; a valid gap in a file without revisions that ends at
the end of the file is valid with its contents. This scenario is tested by
`SignatureByteRange_Check_GapNotContentsOrTooLarge_Invalid`.

**SignatureByteRange_Check_RevisionBoundary_WithAndWithoutEndOfLine** (boundary): ending one byte early (before the
end-of-line) finds revision 1 without covering the whole file; ending three bytes early is invalid. This scenario is
tested by `SignatureByteRange_Check_RevisionBoundary_WithAndWithoutEndOfLine`.

**SignatureByteRange_IsInsideObject_GapPosition_FoundInOwnObjectOnly** (error path and boundary): a gap inside
`5 0 obj ... endobj` is inside object 5 0, also with a name ending in "obj" before it; it is not inside it for another
object number or generation, after the object's `endobj`, or without a closing `endobj`. This scenario is tested by
`SignatureByteRange_IsInsideObject_GapPosition_FoundInOwnObjectOnly`.

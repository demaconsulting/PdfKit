### CrossReferenceRepair

#### Verification Approach

The `CrossReferenceRepair` unit is verified with unit tests in `Parsing/CrossReferenceRepairTests.cs`. Damaged files
come from the hand-authored repair fixtures (`malformed-startxref`, `linear-scan-stream-noise`,
`object-stream-linear-scan-fallback`) and from the independent `PdfTestFileBuilder`. The object-stream callback is
implemented in the test with the real parser and object stream reader, the way the object store implements it. The
documented dependencies are real; no mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Objects are located at their real offsets, the last definition winning, including after streams with wrong
  lengths and streams of non-syntax bytes.
- Markers inside stream data, strings, comments, names, and larger tokens are ignored, and a header whose parts are
  separated by a comment is still found.
- The trailer is built from the newest usable trailer, or from the last catalog; `/Encrypt` and `/ID` come only from the
  trailer that supplied the root, so an older trailer's encryption is never applied.
- A later definition of an object records a repair note, capped at 100 plus a summary, and the same replacement in
  structured form with the same cap and a count of the rest.
- Compressed objects are added from object streams, the later version winning; unreadable streams are skipped, and a
  compressed catalog becomes the root.
- Object streams are opened one at a time, and again only when a compressed catalog must be searched for.
- Random noise is scanned to the end; a file without objects is reported as `PdfFormatException`.

#### Test Scenarios

**CrossReferenceRepair_Scan_FileWithoutCrossReference_LocatesObjects** (error path): the fixture without a table is
rebuilt with the catalog as root. This scenario is tested by
`CrossReferenceRepair_Scan_FileWithoutCrossReference_LocatesObjects`.

**CrossReferenceRepair_Scan_IncrementalUpdate_LaterDefinitionWinsAndTrailersMerge**: the newest object 2 is used, and
the trailer combines `/Info` from the original with `/ID` from the update. This scenario is tested by
`CrossReferenceRepair_Scan_IncrementalUpdate_LaterDefinitionWinsAndTrailersMerge`.

**CrossReferenceRepair_Scan_MarkersInsideStreamsAndStrings_AreIgnored** (error path): a decoy object and trailer
inside stream data and a string, and headers inside larger tokens, are ignored. This scenario is tested by
`CrossReferenceRepair_Scan_MarkersInsideStreamsAndStrings_AreIgnored`.

**CrossReferenceRepair_Scan_DecoyHeaderText_KeepsRealObject** (error path): the repro table of the issue: a header
named inside another object (`/3 0 obj`), a commented header, a string holding a header, a hexadecimal string, and the
control with nothing appended all leave the real page at its offset with its three entries and record no repair note
(five cases). This scenario is tested by `CrossReferenceRepair_Scan_DecoyHeaderText_KeepsRealObject`.

**CrossReferenceRepair_Scan_CommentBetweenGenerationAndObj_RegistersObject** (boundary): `3 0 % c` followed by `obj` on
the next line registers object 3 at the offset of its number. This scenario is tested by
`CrossReferenceRepair_Scan_CommentBetweenGenerationAndObj_RegistersObject`.

**CrossReferenceRepair_Scan_DecoyTrailerInCommentOrString_IsIgnored** (error path): `trailer` in a comment, a string,
and a name does not supply the root. This scenario is tested by
`CrossReferenceRepair_Scan_DecoyTrailerInCommentOrString_IsIgnored`.

**CrossReferenceRepair_Scan_UnbalancedParenthesisNoise_DoesNotHideObjects** (error path): unclosed `(` and `<`, in
runs longer than the string-skip window and with no partner, do not hide the objects after them. This
scenario is tested by `CrossReferenceRepair_Scan_UnbalancedParenthesisNoise_DoesNotHideObjects`.

**CrossReferenceRepair_Scan_MultilineStringBetweenObjects_HidesDecoyHeader** (error path): a literal string with
unescaped line breaks, a nested pair, and an escaped parenthesis, holding decoy headers for object 3, is skipped whole,
so the real page stays at its offset and no repair note is recorded. This scenario is tested by
`CrossReferenceRepair_Scan_MultilineStringBetweenObjects_HidesDecoyHeader`.

**CrossReferenceRepair_Scan_AnchorWithoutId_DoesNotBorrowOlderId** (boundary): when the trailer that supplies the root
has no `/ID`, an older trailer's `/ID` is not carried. This scenario is tested by
`CrossReferenceRepair_Scan_AnchorWithoutId_DoesNotBorrowOlderId`.

**CrossReferenceRepair_Scan_LaterDefinition_RecordsRepairNote**: an object defined twice yields one note naming the
object and the earlier offset. This scenario is tested by `CrossReferenceRepair_Scan_LaterDefinition_RecordsRepairNote`.

**CrossReferenceRepair_Scan_ManyReplacements_NotesCapped** (boundary): 149 replacements yield 100 notes and one summary
note of the other 49. This scenario is tested by `CrossReferenceRepair_Scan_ManyReplacements_NotesCapped`.

**CrossReferenceRepair_Scan_ManyReplacements_StructuredRecordsCapped** (boundary): the same 149 replacements yield 100
structured records of object 2 in file order, each record's later offset being the next one's earlier offset, and 49
unrecorded replacements. This scenario is tested by
`CrossReferenceRepair_Scan_ManyReplacements_StructuredRecordsCapped`.

**CrossReferenceRepair_Scan_OverflowingGeneration_FindsObjectWithGenerationZero**: a file that writes its page as
`3 18446744073709551616 obj` and its content stream as `4 233245 obj` (the shape of the pdf.js file
`poppler-85140-0.pdf`, with a wrong `/Count`) has both objects in the table with generation 0, and two records with the
generation as written and the offset of the header. This scenario is tested by
`CrossReferenceRepair_Scan_OverflowingGeneration_FindsObjectWithGenerationZero`.

**CrossReferenceRepair_Scan_ManyClampedGenerations_RecordsCapped** (boundary): 150 objects with the generation 99999
give 100 records and 50 unrecorded clamps. This scenario is tested by
`CrossReferenceRepair_Scan_ManyClampedGenerations_RecordsCapped`.

**CrossReferenceRepair_Scan_GenerationNotDigits_FindsNoObject** (error path): `3 1.5 obj` is not taken for an object
header, so only object 1 is found and no clamp is recorded. This scenario is tested by
`CrossReferenceRepair_Scan_GenerationNotDigits_FindsNoObject`.

**CrossReferenceRepair_Scan_PageTreeTopsAndDeclaredRoot_AreRecorded**: a file with a top (object 3), an inner node with
a `/Parent` (4), a top that a later definition turns into a string (5), another top (6), and two trailers records the
tops 3 and 6 in file order, and the direct root dictionary of the newest trailer as the declared root. This scenario is
tested by `CrossReferenceRepair_Scan_PageTreeTopsAndDeclaredRoot_AreRecorded`.

**CrossReferenceRepair_Scan_NoTrailer_HasNoDeclaredRoot** (boundary): a file without a trailer has no declared root and
no page tree tops. This scenario is tested by `CrossReferenceRepair_Scan_NoTrailer_HasNoDeclaredRoot`.

**CrossReferenceRepair_Scan_OlderTrailerEncrypt_NotCarried** (error path): the verbatim repro of the issue, whose first
trailer names `/Encrypt` and last does not, yields a trailer without `/Encrypt`. This scenario is tested by
`CrossReferenceRepair_Scan_OlderTrailerEncrypt_NotCarried`.

**CrossReferenceRepair_Scan_ChosenTrailerEncrypt_CarriedWithItsId**: `/Encrypt` and `/ID` of the newest trailer, which
supplies the root, are carried together. This scenario is tested by
`CrossReferenceRepair_Scan_ChosenTrailerEncrypt_CarriedWithItsId`.

**CrossReferenceRepair_Scan_RootFromOlderTrailer_TakesEncryptFromThatTrailer** (boundary): when the newest trailer names
a missing root, the older trailer that supplies the root also supplies `/Encrypt` and `/ID`. This scenario is tested by
`CrossReferenceRepair_Scan_RootFromOlderTrailer_TakesEncryptFromThatTrailer`.

**CrossReferenceRepair_Scan_TrailersDisagreeOnEncrypt_FlagsConflict** (error path): two trailers naming the same root,
one with `/Encrypt` and one without, set `HasConflictingEncrypt` on the table, and two trailers with the same
`/Encrypt` do not. This scenario is tested by `CrossReferenceRepair_Scan_TrailersDisagreeOnEncrypt_FlagsConflict`.

**CrossReferenceRepair_Scan_StreamNoiseFixture_LocatesObjects** (error path): a stream of bytes that are not valid
tokens does not stop the scan. This scenario is tested by `CrossReferenceRepair_Scan_StreamNoiseFixture_LocatesObjects`.

**CrossReferenceRepair_Scan_StreamWithWrongLength_LocatesFollowingObjects** (error path): a stream claiming 99,999
bytes does not hide the next object. This scenario is tested by
`CrossReferenceRepair_Scan_StreamWithWrongLength_LocatesFollowingObjects`.

**CrossReferenceRepair_Scan_NoUsableTrailer_UsesLastCatalog** (error path): without a trailer the last catalog (with
its generation) is the root, and a trailer naming a missing root is overridden. This scenario is tested by
`CrossReferenceRepair_Scan_NoUsableTrailer_UsesLastCatalog`.

**CrossReferenceRepair_Scan_StreamTrailerAndObjectStream_AreRecorded**: a cross-reference stream dictionary serves as
the trailer and the object stream is recorded. This scenario is tested by
`CrossReferenceRepair_Scan_StreamTrailerAndObjectStream_AreRecorded`.

**CrossReferenceRepair_AddObjectStreams_ObjectStream_AddsCompressedObjects**: the repair fixture's compressed page is
added. This scenario is tested by `CrossReferenceRepair_AddObjectStreams_ObjectStream_AddsCompressedObjects`.

**CrossReferenceRepair_AddObjectStreams_CompressedCatalog_SetsRoot**: a catalog found only in an object stream becomes
the root of a new trailer, leaving the scanned trailer unchanged. This scenario is tested by
`CrossReferenceRepair_AddObjectStreams_CompressedCatalog_SetsRoot`.

**CrossReferenceRepair_AddObjectStreams_RootNamesNonCatalog_UsesCompressedCatalog** (error path): a trailer root naming
an existing page-tree object does not hide the compressed catalog, which becomes the root. This scenario is tested by
`CrossReferenceRepair_AddObjectStreams_RootNamesNonCatalog_UsesCompressedCatalog`.

**CrossReferenceRepair_AddObjectStreams_RootNamesCompressedCatalog_KeepsRoot**: a root naming a compressed catalog is
kept even when a later catalog exists. This scenario is tested by
`CrossReferenceRepair_AddObjectStreams_RootNamesCompressedCatalog_KeepsRoot`.

**CrossReferenceRepair_AddObjectStreams_DirectAndCompressedVersions_LaterWins**: a compressed version after a direct
one wins, and a direct version after a compressed one wins. This scenario is tested by
`CrossReferenceRepair_AddObjectStreams_DirectAndCompressedVersions_LaterWins`.

**CrossReferenceRepair_AddObjectStreams_UnreadableStream_IsSkipped** (error path): a callback that throws or returns
nothing adds no entries. This scenario is tested by `CrossReferenceRepair_AddObjectStreams_UnreadableStream_IsSkipped`.

**CrossReferenceRepair_AddObjectStreams_CatalogSearch_ReopensStreamsOneAtATime** (boundary): with the catalog only in
the second of two object streams, the streams are opened in file order to register their objects and opened again one
at a time to find the catalog; with a direct catalog they are opened once each. This scenario is tested by
`CrossReferenceRepair_AddObjectStreams_CatalogSearch_ReopensStreamsOneAtATime`.

**CrossReferenceRepair_Scan_NoObjects_ThrowsPdfFormatException** (error path): a file of junk with an empty trailer is
reported. This scenario is tested by `CrossReferenceRepair_Scan_NoObjects_ThrowsPdfFormatException`.

**CrossReferenceRepair_Scan_RandomNoiseAroundObjects_LocatesObjects** (error path): 256 KiB of seeded random bytes
around two objects are scanned to the end within a timeout, and both objects are found. This scenario is tested by
`CrossReferenceRepair_Scan_RandomNoiseAroundObjects_LocatesObjects`.

**CrossReferenceRepair_Scan_LongUnterminatedStringRun_LookaheadIsLinear** (boundary): the four objects of the issue
followed by 200,000 `(` and by 200,000 `(a` pairs, with no cross-reference data, are scanned with at most three bytes
of failed string look-ahead per byte of the file plus 2 MiB (the unbounded look-ahead costs about 4,096 bytes per
opener, 800 MB in all), and all four objects are found. The test checks the work counted by the internal
`Scan(data, out failedLookaheadBytes)` overload rather than the time. This scenario is tested by
`CrossReferenceRepair_Scan_LongUnterminatedStringRun_LookaheadIsLinear`.

**CrossReferenceRepair_Scan_ManyClosedStrings_NoFailedLookahead**: 50,000 balanced strings after the objects are skipped
with no failed look-ahead, and the trailer's root is kept. This scenario is tested by
`CrossReferenceRepair_Scan_ManyClosedStrings_NoFailedLookahead`.

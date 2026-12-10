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
- Markers inside stream data, strings, and larger tokens are ignored.
- The trailer is built from the newest usable trailer, or from the last catalog.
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

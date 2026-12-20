### CrossReferenceReader

#### Verification Approach

The `CrossReferenceReader` unit is verified with unit tests in `Parsing/CrossReferenceReaderTests.cs`. Its
documented dependencies (lexer, object parser, filter pipeline) are real; no mocking is used.

Inputs come from three sources:

- the hand-authored classic, cross-reference stream, hybrid, and malformed-`startxref` fixtures;
- files assembled by the independent `PdfTestFileBuilder`, whose recorded offsets are the expected values;
- small hand-written uncompressed cross-reference streams.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Classic tables, cross-reference streams (compressed or not), and hybrid files locate every object at its offset.
- The `/Prev` chain yields the newest entries across mixed section kinds and stops at a cycle.
- Revisions are recorded oldest first with their offsets, kinds, previous offsets, trailers, and ends (-1 when there
  is no end marker).
- Junk before the header, a subsection numbered from 1, a short subsection, and unusable entries are read.
- The offset correction is reported: the junk length for header-relative offsets, and 0 for a normal file and for
  junk-prefixed data whose offsets are physical.
- Malformed `startxref` values, tables, trailers, and streams are reported as `PdfFormatException`.
- The limit on the entries of a section is a parameter: a classic table and a stream with as many entries as the limit
  are read, one with more is refused, and the default is 8,388,608.

#### Test Scenarios

**CrossReferenceReader_Read_ClassicTable_LocatesObjects**: three objects, one with generation 2, are located, with
the trailer and one classic section. This scenario is tested by `CrossReferenceReader_Read_ClassicTable_LocatesObjects`.

**CrossReferenceReader_Read_ClassicFixture_LocatesObjects**: the classic fixture's objects are at its table offsets.
This scenario is tested by `CrossReferenceReader_Read_ClassicFixture_LocatesObjects`.

**CrossReferenceReader_Read_EntryEndOfLineForms_ReadsEntries** (boundary): entries ending in CR LF, space LF, and space
CR are read (three cases). This scenario is tested by `CrossReferenceReader_Read_EntryEndOfLineForms_ReadsEntries`.

**CrossReferenceReader_Read_CrossReferenceStream_LocatesObjectsAndCompressedObjects**: compressed and uncompressed
streams locate direct objects, two compressed objects, and the stream itself (two cases). This scenario is tested by
`CrossReferenceReader_Read_CrossReferenceStream_LocatesObjectsAndCompressedObjects`.

**CrossReferenceReader_Read_StreamFixture_LocatesObjects**: the cross-reference stream fixture's four objects are
located. This scenario is tested by `CrossReferenceReader_Read_StreamFixture_LocatesObjects`.

**CrossReferenceReader_Read_BrotliXrefStream_ReadsEntries**: a cross-reference stream and an object stream compressed
with `/BrotliDecode` locate the direct objects, two compressed objects, and the stream itself. This scenario is tested
by `CrossReferenceReader_Read_BrotliXrefStream_ReadsEntries`.

**CrossReferenceReader_Read_HybridFile_MergesStreamEntries**: an object the classic table marks free is filled in as
compressed from the hybrid stream, whose offset is recorded. This scenario is tested by
`CrossReferenceReader_Read_HybridFile_MergesStreamEntries`.

**CrossReferenceReader_Read_HybridFixture_LocatesCompressedObject**: the hybrid fixture's compressed page is located.
This scenario is tested by `CrossReferenceReader_Read_HybridFixture_LocatesCompressedObject`.

**CrossReferenceReader_Read_IncrementalUpdate_NewestEntryWins**: a rewritten object resolves to its new offset. This
scenario is tested by `CrossReferenceReader_Read_IncrementalUpdate_NewestEntryWins`.

**CrossReferenceReader_Read_IncrementalUpdateMixedKinds_FollowsPrevChain**: classic, stream, and classic revisions are
all followed. This scenario is tested by `CrossReferenceReader_Read_IncrementalUpdateMixedKinds_FollowsPrevChain`.

**CrossReferenceReader_Read_IncrementalUpdate_RecordsRevisions**: two revisions report the builder's offsets and ends,
the previous offset, and the newest trailer. This scenario is tested by
`CrossReferenceReader_Read_IncrementalUpdate_RecordsRevisions`.

**CrossReferenceReader_Read_RevisionWithoutEndMarker_ReportsUnknownEnd** (boundary): an original without its own
`startxref` and `%%EOF` reports -1. This scenario is tested by
`CrossReferenceReader_Read_RevisionWithoutEndMarker_ReportsUnknownEnd`.

**CrossReferenceReader_Read_PrevCycle_StopsAtRepeatedSection** (error path): an update whose `/Prev` names itself is
read once, within a timeout. This scenario is tested by `CrossReferenceReader_Read_PrevCycle_StopsAtRepeatedSection`.

**CrossReferenceReader_Read_SubsectionStartsAtOne_CorrectsNumbering** (error path): a first subsection numbered from
1 is renumbered from 0. This scenario is tested by `CrossReferenceReader_Read_SubsectionStartsAtOne_CorrectsNumbering`.

**CrossReferenceReader_Read_JunkBeforeHeader_CorrectsOffsets** (error path): offsets shifted by a 34-byte prefix are
corrected, including the revision end. This scenario is tested by
`CrossReferenceReader_Read_JunkBeforeHeader_CorrectsOffsets`.

**CrossReferenceReader_Read_OffsetConventions_ReportsOffsetBase** (boundary): the same file read as written, behind a
5-byte prefix with header-relative offsets, and behind a prefix with physical offsets reports offset bases of 0, 5,
and 0. This scenario is tested by `CrossReferenceReader_Read_OffsetConventions_ReportsOffsetBase`.

**CrossReferenceReader_Read_ShortSubsection_StopsAtTrailer** (error path): a subsection declaring five entries but
holding two is read. This scenario is tested by `CrossReferenceReader_Read_ShortSubsection_StopsAtTrailer`.

**CrossReferenceReader_Read_UnusableEntries_ReadAsFree** (error path): a classic entry at offset 0 and a stream row of
type 7 are free. This scenario is tested by `CrossReferenceReader_Read_UnusableEntries_ReadAsFree`.

**CrossReferenceReader_Read_StreamWithUnusableLength_FindsEndstream** (error path): a cross-reference stream with an
indirect or wrong length is read (two cases). This scenario is tested by
`CrossReferenceReader_Read_StreamWithUnusableLength_FindsEndstream`.

**CrossReferenceReader_Read_BadStartXref_ThrowsPdfFormatException** (error path): no `startxref`, an offset outside
the file, an offset at the header, and a non-numeric offset are reported (four cases). This scenario is tested by
`CrossReferenceReader_Read_BadStartXref_ThrowsPdfFormatException`.

**CrossReferenceReader_Read_MalformedClassicTable_ThrowsPdfFormatException** (error path): malformed entries, entry
types, and subsection headers, a non-dictionary trailer, a non-integer `/Prev`, and an `/XRefStm` outside the file
are reported (six cases). This scenario is tested by
`CrossReferenceReader_Read_MalformedClassicTable_ThrowsPdfFormatException`.

**CrossReferenceReader_Read_MalformedStream_ThrowsPdfFormatException** (error path): the following are reported
(thirteen cases). This scenario is tested by `CrossReferenceReader_Read_MalformedStream_ThrowsPdfFormatException`.

- truncated data;
- `/W` that is short, too wide, all zero, or negative;
- a missing `/Size`, an odd or overflowing `/Index`;
- a wrong `/Type`;
- unknown, image, and indirect filters;
- a declared size beyond the entry limit.

**CrossReferenceReader_Read_IndexStartNearInt64Max_ThrowsPdfFormatException** (boundary): an `/Index` range starting
at the largest 64-bit integer with two entries, whose last object number would wrap around in a naive range check, is
reported as an invalid `/Index`. This scenario is tested by
`CrossReferenceReader_Read_IndexStartNearInt64Max_ThrowsPdfFormatException`.

**CrossReferenceReader_Read_EntryLimitParameter_RefusesOnlyBeyondLimit** (boundary): a classic table of three entries
and a cross-reference stream of three entries are read with an entry limit of 3 and refused with a limit of 2 ("too many
entries"); the default limit is 8,388,608 and reads the table. This scenario is tested by
`CrossReferenceReader_Read_EntryLimitParameter_RefusesOnlyBeyondLimit`.

**CrossReferenceReader_Read_DuplicateRowsBeyondLimit_ThrowsPdfFormatException** (boundary): a classic table of five rows
for three object numbers, in two subsections, is read with a limit of 5 and refused with a limit of 4, because the limit
counts rows, not unique object numbers. This scenario is tested by
`CrossReferenceReader_Read_DuplicateRowsBeyondLimit_ThrowsPdfFormatException`.

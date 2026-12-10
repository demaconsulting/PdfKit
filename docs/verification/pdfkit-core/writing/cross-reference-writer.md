### CrossReferenceWriter

#### Verification Approach

The `CrossReferenceWriter` unit is verified with unit tests in `Writing/CrossReferenceWriterTests.cs`. The writer is
driven through a real `ObjectSerializer` and `PdfOutput` (its documented dependency) over memory streams. Classic
tables are asserted byte for byte; complete minimal files are read back with the Parsing subsystem's
`CrossReferenceReader`, and stream sections are parsed with `ObjectParser`, the independent read-back oracle documented
in *Writing*. Nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Classic tables have the exact entry format, the free-list head when asked, and one subsection per run.
- Cross-reference streams hold every entry and their own, use the narrowest widths, and read back.
- Invalid entries are refused with `ArgumentException`.

#### Test Scenarios

**CrossReferenceWriter_WriteTable_Entries_Writes20ByteEntriesAndTrailer**: two entries given out of order after five
leading bytes produce the exact table with the free-list head and the trailer, at offset 5. This scenario is tested by
`CrossReferenceWriter_WriteTable_Entries_Writes20ByteEntriesAndTrailer`.

**CrossReferenceWriter_WriteTable_SparseNumbers_WritesOneSubsectionPerRun** (boundary): objects 1, 2, 5 (free), and
1,000,000 produce three subsections in number order without a free-list head. This scenario is tested by
`CrossReferenceWriter_WriteTable_SparseNumbers_WritesOneSubsectionPerRun`.

**CrossReferenceWriter_WriteTable_InvalidEntries_ThrowsArgumentException** (error path): a duplicate number, object 0,
a compressed entry, an eleven-digit offset, a generation above 65535 or below 0, a negative offset, and a free entry
with an out-of-range generation or offset are refused. This scenario is tested by
`CrossReferenceWriter_WriteTable_InvalidEntries_ThrowsArgumentException`.

**CrossReferenceWriter_WriteTable_BoundaryValues_Writes20ByteEntries** (boundary): the largest ten-digit offset and
generation 65535 are written at their full field widths. This scenario is tested by
`CrossReferenceWriter_WriteTable_BoundaryValues_Writes20ByteEntries`.

**CrossReferenceWriter_WriteStream_InvalidEntries_ThrowsArgumentException** (error path): a negative offset, a
generation above 65535, and a compressed entry with a negative index are refused by the stream form. This scenario is
tested by `CrossReferenceWriter_WriteStream_InvalidEntries_ThrowsArgumentException`.

**CrossReferenceWriter_WriteTableAndEnd_MinimalFile_ReadsBack**: a two-object file with a table and its end is read
by the reader with both objects, the trailer, and one classic section. This scenario is tested by
`CrossReferenceWriter_WriteTableAndEnd_MinimalFile_ReadsBack`.

**CrossReferenceWriter_WriteStream_Entries_ReadsBackWithOwnEntry**: with and without compression, a stream section
with an in-use and a compressed entry reads back with those entries, its own entry at its offset, the free-list head,
and the trailer entries. This scenario is tested by `CrossReferenceWriter_WriteStream_Entries_ReadsBackWithOwnEntry`.

**CrossReferenceWriter_WriteStream_LargeOffset_UsesNarrowestWidths** (boundary): offsets beyond 65,535 give
`/W [1 3 1]`, two runs give `/Index [1 2 9 1]`, and the data is exactly three five-byte rows. This scenario is tested
by `CrossReferenceWriter_WriteStream_LargeOffset_UsesNarrowestWidths`.

**CrossReferenceWriter_WriteStream_OffsetBase_SubtractsBaseFromOwnEntry**: a stream written after ten bytes with a
base of four records its own entry at offset six. This scenario is tested by
`CrossReferenceWriter_WriteStream_OffsetBase_SubtractsBaseFromOwnEntry`.

**CrossReferenceWriter_WriteEnd_Offset_WritesStartXrefAndEof**: the end of a revision is exactly
`startxref`, the offset, and `%%EOF` on their own lines, and a negative offset is refused. This scenario is tested by
`CrossReferenceWriter_WriteEnd_Offset_WritesStartXrefAndEof`.

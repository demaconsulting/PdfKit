### IncrementalWriter

#### Verification Approach

The `IncrementalWriter` unit is verified with unit tests in `Writing/IncrementalWriterTests.cs`. Originals are the
hand-authored fixtures (`classic-xref-single-page.pdf`, `xref-stream-single-page.pdf`, and `hybrid-xref.pdf`), loaded
with `FixtureLoader`. The originals' section offsets and objects, and the updated files, are read with `ParsedPdf`
(`TestSupport/ParsedPdf.cs`), which uses the Parsing subsystem as the independent read-back oracle documented in
*Writing*. The other Writing units are the writer's documented dependencies and are used as they are.

#### Test Environment

N/A - standard test environment. Files are written to memory streams.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every update starts with the exact original bytes and reads back with the changes and the earlier revisions.
- The new section has the original's kind and links to the previous section; offsets follow the original's
  convention.
- An update without changes is the original file; invalid inputs are refused before anything is written.
- Reported offsets and tracked positions are positions in the complete file.
- New and changed streams are appended without crypt filters and still decode.

#### Test Scenarios

**IncrementalWriter_Write_ClassicOriginal_PreservesPrefixAndAppendsTable**: a changed page and a new string appended
to the classic fixture give the exact prefix, a second classic section linked by `/Prev`, the changes, `/Size` 5,
the carried `/Root`, and the reported offsets and lengths. This scenario is tested by
`IncrementalWriter_Write_ClassicOriginal_PreservesPrefixAndAppendsTable`.

**IncrementalWriter_Write_StreamOriginal_AppendsStreamSection**: a changed catalog appended to the cross-reference
stream fixture gives a stream section numbered 5 (the old `/Size`), linked to the previous one, with `/Size` 6. This
scenario is tested by `IncrementalWriter_Write_StreamOriginal_AppendsStreamSection`.

**IncrementalWriter_Write_HybridOriginal_AppendsClassicTableWithoutXRefStm**: a changed page tree appended to the
hybrid fixture gives a classic section without `/XRefStm`, and the page stored in the object stream still reads. This
scenario is tested by `IncrementalWriter_Write_HybridOriginal_AppendsClassicTableWithoutXRefStm`.

**IncrementalWriter_Write_JunkBeforeHeader_WritesOffsetsRelativeToBase** (boundary): the classic fixture after 13
bytes of junk, updated with an offset base of 13, reads back with the new section and object at their physical
offsets, and `startxref` holds the section offset minus 13. This scenario is tested by
`IncrementalWriter_Write_JunkBeforeHeader_WritesOffsetsRelativeToBase`.

**IncrementalWriter_Write_NoChanges_WritesOriginalOnly** (boundary): an update without changes outputs the original
and reports no new revision, no section, and no objects. This scenario is tested by
`IncrementalWriter_Write_NoChanges_WritesOriginalOnly`.

**IncrementalWriter_Write_OriginalWithoutFinalLineBreak_AddsSeparator** (boundary): an original ending in `%%EOF`
without a line break gets a line feed before the first changed object, and the file reads back. This scenario is
tested by `IncrementalWriter_Write_OriginalWithoutFinalLineBreak_AddsSeparator`.

**IncrementalWriter_Write_HighObjectNumber_KeepsNumberAndExtendsSize** (boundary): changes to objects 1 and 1,000,000
give one subsection each, keep the identities, and set `/Size` to 1,000,001. This scenario is tested by
`IncrementalWriter_Write_HighObjectNumber_KeepsNumberAndExtendsSize`.

**IncrementalWriter_Write_TrackedPlaceholder_PatchedFileReadsBack**: a tracked zero-filled placeholder in a new object
is reported after the start offset, patched with bytes of equal length, and reads back with the patched value. This
scenario is tested by `IncrementalWriter_Write_TrackedPlaceholder_PatchedFileReadsBack`.

**IncrementalWriter_Write_CryptFilteredStream_WritesWithoutCryptFilters**: the classic fixture's page gains a new
content stream filtered by `[/Crypt /FlateDecode]` with `[<</Name /StdCF>> null]`, as a page imported from an
encrypted document has; the appended bytes contain no `/Crypt`, the stream reads back with `[/FlateDecode]` and no
decode parameters and decodes to its content, and the original bytes are kept. This scenario is tested by
`IncrementalWriter_Write_CryptFilteredStream_WritesWithoutCryptFilters`.

**IncrementalWriter_Write_IndirectCryptFilterEntries_WritesWithoutCryptFilters**: the classic fixture's page gains a
new content stream whose `/Filter` and `/DecodeParms` are references to `[/Crypt /FlateDecode]` and
`[<</Name /StdCF>> null]`, held by the input's resolver but not among the changes; the appended bytes contain neither
`/Crypt` nor `/StdCF`, the stream reads back with a direct `[/FlateDecode]` and no decode parameters and decodes to
its content, only the two changes are written, and the original bytes are kept. This scenario is tested by
`IncrementalWriter_Write_IndirectCryptFilterEntries_WritesWithoutCryptFilters`.

**IncrementalWriter_Write_InvalidInput_RefusedBeforeWriting** (error path): a trailer with `/Encrypt` gives
`PdfUnsupportedFeatureException`; an object changed twice, an offset base beyond the previous section, and a
full-save option give `ArgumentException`; nothing is written. This scenario is tested by
`IncrementalWriter_Write_InvalidInput_RefusedBeforeWriting`.

**IncrementalWriter_Write_OffsetsBeyondOriginal_RefusedBeforeWriting** (boundary): a previous section offset equal to
the length of the original, a previous section offset one past it, and an offset base one past it, give
`ArgumentException`; nothing is written. This scenario is tested by
`IncrementalWriter_Write_OffsetsBeyondOriginal_RefusedBeforeWriting`.

**IncrementalWriter_Write_SizePastMaximum_RefusedBeforeWriting** (boundary): an update of a cross-reference stream
original whose previous size is `int.MaxValue`, and an update of a classic original that changes object number
`int.MaxValue`, are refused with `InvalidOperationException` before anything, even the original, is written. This
scenario is tested by `IncrementalWriter_Write_SizePastMaximum_RefusedBeforeWriting`.

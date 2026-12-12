## Parsing

### Verification Approach

The `Parsing` subsystem is verified with integration tests in `Parsing/ParsingSubsystemTests.cs`. Each test drives
the subsystem the way the object store will:

1. Read the cross-reference data, or repair it by scanning.
2. Parse objects at their entries, using object streams for compressed objects.
3. Resolve indirect stream lengths through a small resolver over the same table.

All five units and their documented dependencies (the object model and the filter pipeline) are real; nothing is
mocked.

Inputs come from two independent sources:

- The hand-authored fixtures in `Fixtures/` (provenance in `Fixtures/README.md`).
- Files assembled by `TestSupport/PdfTestFileBuilder.cs`. The builder computes every offset itself, records them for
  assertions, and introduces specific defects (wrong offsets, wrong lengths, a wrong `startxref`, a wrongly numbered
  subsection, a cyclic `/Prev`).

Tests that could loop on a defect run with a timeout, so a hang fails the test.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- Every object of a classic file, and compressed objects in cross-reference-stream and hybrid files, are parsed at
  their entries.
- A file with three revisions of mixed kinds reports each revision's offset, kind, and end, and resolves the newest
  version of a changed object.
- Common writer mistakes are read the way mainstream readers read them.
- Stream data is delimited correctly with direct, indirect, and wrong lengths.
- Files with broken or missing cross-reference data, including compressed objects, are recovered by repair.
- Hostile nesting is reported as `PdfFormatException`, and a cyclic `/Prev` chain terminates.

### Test Scenarios

**ParsingSubsystem_ReadObjects_ClassicFile_ParsesEveryObject**: every in-use object of the classic fixture is
parsed with its references. This scenario is tested by `ParsingSubsystem_ReadObjects_ClassicFile_ParsesEveryObject`.

**ParsingSubsystem_ReadObjects_CompressedObject_ParsesThroughObjectStream**: the page of the object-stream fixture is
located by its cross-reference stream and parsed from its object stream. This scenario is tested by
`ParsingSubsystem_ReadObjects_CompressedObject_ParsesThroughObjectStream`.

**ParsingSubsystem_ReadObjects_HybridFile_ParsesCompressedObject**: the compressed page of the hybrid fixture is
parsed through the hybrid stream's entry. This scenario is tested by
`ParsingSubsystem_ReadObjects_HybridFile_ParsesCompressedObject`.

**ParsingSubsystem_IncrementalUpdates_ThreeRevisions_ReportsRevisionsAndNewestObjects**: a classic original, a
cross-reference stream update that moves object 3 into an object stream, and a classic update that redefines it with
generation 1 report three revisions with the builder's offsets and ends; object 3 resolves to its newest version.
This scenario is tested by `ParsingSubsystem_IncrementalUpdates_ThreeRevisions_ReportsRevisionsAndNewestObjects`.

**ParsingSubsystem_CommonDefects_WriterMistakes_AreRead** (error path): junk before the header, a subsection
numbered from 1, a doubled minus sign, and a key without value are all read. This scenario is tested by
`ParsingSubsystem_CommonDefects_WriterMistakes_AreRead`.

**ParsingSubsystem_StreamLength_DirectIndirectAndWrong_DelimitsData** (boundary): content containing the word
`endstream` is kept whole with direct and indirect lengths, and also with a wrong length, because the `endstream` that
ends the object is preferred over the one inside the data. This
scenario is tested by `ParsingSubsystem_StreamLength_DirectIndirectAndWrong_DelimitsData`.

**ParsingSubsystem_StreamLength_CommentBeforeEndstream_DelimitsData** (boundary): data containing `endstream` followed
by a comment before the real keyword is delimited by its length. This scenario is tested by
`ParsingSubsystem_StreamLength_CommentBeforeEndstream_DelimitsData`.

**ParsingSubsystem_Repair_OlderTrailerEncrypt_DoesNotDecryptPlainFile** (error path): repair of a file whose first
trailer names `/Encrypt` and last does not yields a trailer without it. This scenario is tested by
`ParsingSubsystem_Repair_OlderTrailerEncrypt_DoesNotDecryptPlainFile`.

**ParsingSubsystem_Repair_DecoyAndCommentedHeaders_KeepRealObjects** (error path): a header with a comment before `obj`
is registered, and a name decoy and a comment decoy do not replace it. This scenario is tested by
`ParsingSubsystem_Repair_DecoyAndCommentedHeaders_KeepRealObjects`.

**ParsingSubsystem_Repair_BrokenCrossReference_RecoversObjects** (error path): a file with a wrong `startxref` and
wrong entry offsets fails to read and is repaired, and the catalog loads from its real offset. This scenario is tested
by `ParsingSubsystem_Repair_BrokenCrossReference_RecoversObjects`.

**ParsingSubsystem_Repair_ObjectStreamWithoutCrossReference_RecoversCompressedObject** (error path): the repair
fixture without any table yields its compressed page after the object streams are added. This scenario is tested by
`ParsingSubsystem_Repair_ObjectStreamWithoutCrossReference_RecoversCompressedObject`.

**ParsingSubsystem_MalformedInput_DeepNestingAndPrevCycle_ReportOrTerminate** (error path): an object nested a
million levels deep is reported with an offset, and an update whose `/Prev` names itself is read once. This scenario
is tested by `ParsingSubsystem_MalformedInput_DeepNestingAndPrevCycle_ReportOrTerminate`.

**ParsingSubsystem_OffsetBase_JunkBeforeHeader_ReportsCorrection** (boundary): the classic fixture behind seven bytes
of junk reports an offset base of 7, and the corrected entries load the catalog. This scenario is tested by
`ParsingSubsystem_OffsetBase_JunkBeforeHeader_ReportsCorrection`.

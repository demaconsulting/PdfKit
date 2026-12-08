## Writing

### Verification Approach

The `Writing` subsystem is verified with integration tests in `Writing/WritingSubsystemTests.cs`. Each test assembles
complete single-revision PDF files from the subsystem's units — a header, objects written by `ObjectSerializer`,
object streams from `ObjectStreamWriter`, a trailer from `TrailerBuilder`, and a section and end from
`CrossReferenceWriter` — and reads them back.

Read-back uses the Parsing subsystem (`CrossReferenceReader`, `ObjectParser`, `Lexer`, and `ObjectStreamReader`) as an
independent oracle: the writers share no code with the readers, so a file the readers accept and decode to the
original values is evidence that the written syntax and structure are correct. This dependency of the Writing tests
on the Parsing subsystem is deliberate and documented here. Nothing is mocked.

### Test Environment

N/A - standard test environment. Files are written to memory streams.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- Every object type, including awkward names, strings, and reals, reads back equal from a written file.
- Objects packed into an object stream and located by a cross-reference stream read back.
- Unfiltered streams written with compression on are Flate-compressed in the file and decode to the original.
- The file identifier is reproducible for equal content, changes with the content, and keeps a source's permanent
  part.
- Placeholders patched at their reported positions with values of equal length read back with the new values.

### Test Scenarios

**WritingSubsystem_SerializeObjects_EveryObjectType_ReadsBackEqual**: a dictionary holding null, a boolean, an
integer, tiny and huge reals, a name with a space and delimiters and a non-ASCII letter, a literal string needing every
escape plus binary bytes, a hexadecimal string, nested containers, and a reference is written with a stream into a
file with a classic table; both read back equal and the stream length is exact. This scenario is tested by
`WritingSubsystem_SerializeObjects_EveryObjectType_ReadsBackEqual`.

**WritingSubsystem_CrossReferenceStreams_ObjectStreamFile_ReadsBack**: a catalog and a page tree are packed into a
compressed object stream and located by a cross-reference stream; the reader finds a stream section with compressed
entries and both objects read back through the object stream. This scenario is tested by
`WritingSubsystem_CrossReferenceStreams_ObjectStreamFile_ReadsBack`.

**WritingSubsystem_StreamCompression_UnfilteredStream_ReadsBackCompressed**: repetitive content in an unfiltered
stream is written with compression on; the file holds it Flate-compressed and smaller, it decodes to the content, and
the in-memory stream is unchanged. This scenario is tested by
`WritingSubsystem_StreamCompression_UnfilteredStream_ReadsBackCompressed`.

**WritingSubsystem_FileIdentifier_ContentDigest_ChangesWithContent**: files with equal content get equal identifiers,
a file with other content a different one, a new file two equal parts, and a file written with a source identifier
keeps its permanent part. This scenario is tested by `WritingSubsystem_FileIdentifier_ContentDigest_ChangesWithContent`.

**WritingSubsystem_Positions_PatchedPlaceholders_ReadBackPatchedValues**: a signature-like dictionary with a
zero-filled hexadecimal string and a fixed-width integer array is written with both tracked; both are patched in place
with values of equal length, and the file reads back with the patched values. This scenario is tested by
`WritingSubsystem_Positions_PatchedPlaceholders_ReadBackPatchedValues`.

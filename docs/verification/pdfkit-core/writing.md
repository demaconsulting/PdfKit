## Writing

### Verification Approach

The `Writing` subsystem is verified with integration tests in `Writing/WritingSubsystemTests.cs`. Each test assembles
complete PDF files from the subsystem's units — a header, objects written by `ObjectSerializer`, object streams from
`ObjectStreamWriter`, a trailer from `TrailerBuilder`, and a section and end from `CrossReferenceWriter` — or through
the save operations `DocumentWriter` and `IncrementalWriter`, and reads them back. The save operations take a
document state from an in-memory `TestObjectResolver` or from a hand-authored fixture, standing in for the *Document*
subsystem at the boundary.

Read-back uses the Parsing subsystem (`CrossReferenceReader`, `ObjectParser`, `Lexer`, and `ObjectStreamReader`,
directly or through the `ParsedPdf` test helper in `TestSupport/ParsedPdf.cs`) as an independent oracle: the writers
share no code with the readers, so a file the readers accept and decode to the original values is evidence that the
written syntax and structure are correct. This dependency of the Writing tests on the Parsing subsystem is deliberate
and documented here. Nothing is mocked.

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
- A full save reads back with the same pages, content, and information in every format, writing only reachable
  objects numbered densely; information held directly in the trailer is written as an object.
- An incremental update keeps the original bytes and adds a revision that reads back with the changes.
- Encrypted documents and invalid options are refused before anything is written; a decrypted copy names no crypt
  filter.
- A full save with encryption writes an encryption dictionary and encrypted strings and streams (also in encrypted
  object streams) that the Security subsystem decrypts to the original values.
- No full save or incremental update of an unencrypted document names a crypt filter, and the streams still decode.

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

**WritingSubsystem_FullSave_Document_ReadsBackSamePagesAndContent**: a one-page document with a content stream and a
title is saved with a classic table (compressed and uncompressed), a cross-reference stream, and object streams
(compressed and uncompressed); each file reads back with the same page tree, media box, decoded content, title, and
section kind. This scenario is tested by `WritingSubsystem_FullSave_Document_ReadsBackSamePagesAndContent`.

**WritingSubsystem_FullSave_DirectInfo_KeepsDocumentInformation** (boundary): a trailer holding the information
dictionary directly is saved; the new trailer refers to an object holding the title and author. This scenario is
tested by `WritingSubsystem_FullSave_DirectInfo_KeepsDocumentInformation`.

**WritingSubsystem_Renumber_SparseAndUnreachable_WritesDenseReachableObjects**: a catalog at 500 and a page tree at
90,000 become objects 1 and 2, an orphan is not written, and a reference to a missing object reads as null. This
scenario is tested by `WritingSubsystem_Renumber_SparseAndUnreachable_WritesDenseReachableObjects`.

**WritingSubsystem_IncrementalSave_ClassicFixture_AppendsRevision**: the classic fixture with a changed page and a new
information dictionary is updated; the output starts with the original, has a second revision at the reported
offset, and reads back with the rotation and title. This scenario is tested by
`WritingSubsystem_IncrementalSave_ClassicFixture_AppendsRevision`.

**WritingSubsystem_Encryption_EncryptedDocument_RefusedUnlessDecryptedCopy** (error path): a full save and an
incremental update of an encrypted document are refused with `PdfUnsupportedFeatureException` and no output; the
decrypted full copy has no `/Encrypt`. This scenario is tested by
`WritingSubsystem_Encryption_EncryptedDocument_RefusedUnlessDecryptedCopy`.

**WritingSubsystem_Encryption_DecryptedCopy_WritesStreamsWithoutCryptFilters**: the decrypted copy of a document whose
streams name a crypt filter alone (with its parameters) and before Flate has no `/Crypt` filter and no decode
parameters, and both streams decode to their content. This scenario is tested by
`WritingSubsystem_Encryption_DecryptedCopy_WritesStreamsWithoutCryptFilters`.

**WritingSubsystem_Encryption_EncryptedSave_DecryptsWithSecurityHandler**: a document state with a string and a content
stream is saved with AES-256, a cross-reference stream, and object streams; the Parsing subsystem reads the file, the
Security subsystem authenticates the user password against the written encryption dictionary, the catalog read from the
decrypted object stream holds its string, the content stream decrypts to the original, and the secret text is not in the
file. This scenario is tested by `WritingSubsystem_Encryption_EncryptedSave_DecryptsWithSecurityHandler`.

**WritingSubsystem_NoCryptFilters_FullAndIncrementalSaves_WriteStreamsWithoutCryptFilters**: an unencrypted document
state whose streams name a crypt filter alone (with its parameters) and before Flate (with aligned parameters), as
pages imported from an encrypted document do, is saved in full, and the same two streams are added to the classic
fixture in an incremental update; neither file contains `/Crypt`, and every stream reads back without decode
parameters and decodes to its content. This scenario is tested by
`WritingSubsystem_NoCryptFilters_FullAndIncrementalSaves_WriteStreamsWithoutCryptFilters`.

**WritingSubsystem_NoCryptFilters_IndirectFilterEntries_WriteStreamsWithoutCryptFilters**: the same two streams, but
with `/Filter` and `/DecodeParms` given as indirect references to `/Crypt`, `<</Name /StdCF>>`,
`[/Crypt /FlateDecode]`, and `[<</Name /StdCF>> null]`, are saved in full from an unencrypted document state and
added to the classic fixture in an incremental update whose resolver holds the filter objects without changing them;
neither file contains `/Crypt` or `/StdCF`, every stream reads back without decode parameters and decodes to its
content, and the full save writes only the catalog and the two streams. This scenario is tested by
`WritingSubsystem_NoCryptFilters_IndirectFilterEntries_WriteStreamsWithoutCryptFilters`.

**WritingSubsystem_Options_InvalidCombination_RefusedBeforeWriting** (error path): object streams with a classic
table are refused with `ArgumentException` and nothing is written. This scenario is tested by
`WritingSubsystem_Options_InvalidCombination_RefusedBeforeWriting`.

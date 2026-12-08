### DocumentWriter

#### Verification Approach

The `DocumentWriter` unit is verified with unit tests in `Writing/DocumentWriterTests.cs`. The document state is an
in-memory `TestObjectResolver` (`TestSupport/TestObjectResolver.cs`) standing in for a document, plus a small
resolver double whose objects cannot be read. The other Writing units are the writer's documented dependencies and
are used as they are. Written files are read back with `ParsedPdf` (`TestSupport/ParsedPdf.cs`), which uses the
Parsing subsystem as the independent read-back oracle documented in *Writing*. Compressed bytes are never compared
across runtimes; determinism is checked within one run.

#### Test Environment

N/A - standard test environment. Files are written to memory streams.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The header carries the version (raised to 1.5 for a cross-reference stream) and the binary comment line.
- Only reachable objects are written, renumbered densely, with references to missing objects written as null.
- Both section formats read back, with the reported offsets; object streams hold every packable object, at most 100
  per stream.
- An information dictionary held directly in the trailer is written as an object the new trailer refers to.
- Encrypted inputs are refused without output unless a decrypted copy is requested; no full save, decrypted copy or
  not, names a crypt filter.
- Equal inputs give identical bytes; invalid inputs are reported.

#### Test Scenarios

**DocumentWriter_Write_Header_WritesVersionAndBinaryComment** (boundary): versions 1.7 and 1.4 with a table, and 1.4
and 2.0 with a cross-reference stream, give `%PDF-1.7`, `%PDF-1.4`, `%PDF-1.5`, and `%PDF-2.0`, each followed by the
binary comment line. This scenario is tested by `DocumentWriter_Write_Header_WritesVersionAndBinaryComment`.

**DocumentWriter_Write_UnreachableObjects_AreOmitted**: a document with an information dictionary and an orphan
object is saved with three objects; the information reads back. This scenario is tested by
`DocumentWriter_Write_UnreachableObjects_AreOmitted`.

**DocumentWriter_Write_SparseNumbers_RenumbersDensely** (boundary): a catalog at 1,000,000 and a page tree at 7 become
objects 1 and 2, the identity map reports it, the catalog's references follow, a reference to a missing object reads
as null, and `/Size` is 3. This scenario is tested by `DocumentWriter_Write_SparseNumbers_RenumbersDensely`.

**DocumentWriter_Write_TableFormat_WritesClassicSection**: the file has one classic section at the reported offset, a
trailer of exactly `/Size`, `/Root`, and `/ID` with the source's permanent part, the reported object offsets, length,
and start offset. This scenario is tested by `DocumentWriter_Write_TableFormat_WritesClassicSection`.

**DocumentWriter_Write_StreamFormat_WritesCrossReferenceStream**: the file has one stream section numbered 3, after
the two body objects, at the reported offset, with `/Size` 4. This scenario is tested by
`DocumentWriter_Write_StreamFormat_WritesCrossReferenceStream`.

**DocumentWriter_Write_ObjectStreams_PacksNonStreamObjects** (boundary): 150 dictionaries, the catalog, and the page
tree (152 objects) are packed into two object streams, while a content stream and an object holding a tracked
placeholder are written directly; the placeholder's position is reported and the last dictionary reads back. This
scenario is tested by `DocumentWriter_Write_ObjectStreams_PacksNonStreamObjects`.

**DocumentWriter_Write_EncryptedInput_RequiresRemoveEncryption** (error path): an encrypted input is refused with
`PdfUnsupportedFeatureException` and nothing written; with `RemoveEncryption` the copy has no `/Encrypt` and no
encryption dictionary. This scenario is tested by `DocumentWriter_Write_EncryptedInput_RequiresRemoveEncryption`.

**DocumentWriter_Write_DirectInfo_WritesInformationObject** (boundary): with a table and with a cross-reference
stream, a trailer holding the information directly, with a title and an author stored as an object, is saved; the
new trailer's `/Info` refers to object 2, which holds the title and refers to the author; the trailer in memory is
unchanged. This scenario is tested by `DocumentWriter_Write_DirectInfo_WritesInformationObject`.

**DocumentWriter_Write_CryptFilteredStreams_RemovesCryptFilters**: a stream filtered by `[/Crypt /FlateDecode]` with
parameters `[<</Name /StdCF>> null]` is written with `[/FlateDecode]` and no decode parameters, and decodes to its
content, both in a decrypted copy of an encrypted input and in a full save of an unencrypted input (as after
importing pages from an encrypted document). This scenario is tested by
`DocumentWriter_Write_CryptFilteredStreams_RemovesCryptFilters`.

**DocumentWriter_Write_IndirectCryptFilterEntries_OmitsCryptFiltersAndTheirObjects**: a stream whose `/Filter` and
`/DecodeParms` are references to `[/Crypt /FlateDecode]` and `[<</Name /StdCF>> null]`, and a stream whose `/Filter`
is a reference to `/Crypt`, are saved without compression, both as a decrypted copy of an encrypted input and as a
full save of an unencrypted input; the first is written with a direct `[/FlateDecode]` and no decode parameters, the
second with no filter, both decode to their content, only the catalog, the page tree, and the two streams are written
(the filter and parameter objects are not), and the bytes contain neither `/Crypt` nor `/StdCF`. This scenario is
tested by `DocumentWriter_Write_IndirectCryptFilterEntries_OmitsCryptFiltersAndTheirObjects`.

**DocumentWriter_Write_SameInputTwice_ProducesIdenticalBytes**: saving the same document twice with a table, and with
a cross-reference stream and object streams, gives identical bytes. This scenario is tested by
`DocumentWriter_Write_SameInputTwice_ProducesIdenticalBytes`.

**DocumentWriter_Write_InvalidInput_Throws** (error path): a trailer without `/Root` and a catalog reference to a
missing object give `PdfFormatException`, an unreadable object propagates `PdfFormatException`, and object streams with
a table give `ArgumentException`. This scenario is tested by `DocumentWriter_Write_InvalidInput_Throws`.

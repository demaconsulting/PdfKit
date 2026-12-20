### PdfDocument

#### Verification Approach

The `PdfDocument` unit is verified with unit tests in `Document/PdfDocumentTests.cs`. The document is a facade over
the object store and the page tree, so the tests use real file bytes from the independent `PdfTestFileBuilder` and
the fixtures, and the real store and page tree; nothing is mocked. `PdfRevision` is verified through the revisions
of files whose section offsets the builder records. Saved output is opened again with `PdfDocument.Open`, whose
reading is verified by the reading scenarios of this unit, and the *Writing* subsystem that performs the saves is a
documented dependency, used as is.

The structure members of `PdfDocument` (the `StructureBuilder` property and the completion every save runs) are verified
by the tests named below in the unit tests of this unit (`Document/PdfDocumentTests.cs`); the *StructureWriting*
subsystem verifies the structure builder itself, and its tests (`StructureWriting/PdfStructureBuilderTests.cs`) cover
the same saves in more detail but are not the evidence for the requirements of this unit. The tests drive a created or
opened document through its public members and read the saved result back, the structure writing subsystem and the
Content subsystem being documented dependencies used as they are.

Likewise the import options of the page import and the features that leave with a removed page have no test of their
own here: the `PageFeatureEditor` tests (`Document/PageFeatureEditorTests.cs`) drive them through the public members of
a created or opened `PdfDocument` (`ImportPages`, `AppendDocument`, and `RemovePage`), save the document, and read the
result back, the page feature editor and the import options being documented dependencies used as they are.

#### Test Environment

The file tests write a temporary file in a FileScope `ScratchDirectory` under the system temporary folder, which deletes
it; otherwise N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Form XObjects are created with their values and added when finished, refused after disposal; fonts, images, and
  graphics states are shared across pages and page list rebuilds, and refused after disposal.
- Every `Open` method reads the document; the stream is read from its position and left open; the file is
  released; an array and memory are shared without copying; invalid arguments and a missing file are reported.
- The open options choose the document-level resource limits: the defaults are the library's limits, each limit's
  documented range is validated (boundaries accepted, values beyond refused), and every `Open` method
  applies them; a document that exceeds a limit is refused (an exceeded entry limit repairs the table) and opens under
  a higher limit or the default.
- Header and catalog versions combine as specified; a catalog version that cannot be loaded is ignored; junk before
  the header is tolerated; data without a valid header is refused with `PdfFormatException`.
- Revisions match the builder's offsets and kinds and list the objects their sections define and free; a repaired
  document has none.
- Objects, references, typed resolution, and cycles behave as specified; pages and information are cached.
- A created document has the documented minimal structure and saves to a valid empty document.
- Added objects are numbered past the file's numbers and resolve at once; set objects replace loaded ones and refresh
  the page list; invalid identities and null values are refused.
- Saves to a stream, a file, and an array give the same bytes; invalid arguments are refused before anything is
  written; incremental saves keep the original prefix and write only changed objects, or nothing new when nothing
  changed; the documented refusals throw the documented exceptions.
- Saves and imports complete the embedded fonts: placeholders become subsets, later saves rewrite the same objects
  with larger subsets, and a refused incremental save leaves the placeholders as they were.
- Version setting writes the header of a created document or the catalog version of an opened one, and refuses
  values that are not PDF versions; information set on a document without it, or holding it directly in the trailer,
  is added to the trailer as an object.
- Pages are added, inserted, moved, and removed as requested, the returned pages accept content, and positions
  outside the page list are refused; imported pages are inserted in the requested order at the requested position,
  and invalid imports are refused before anything is copied.
- Imports take the options they are given (the defaults when none): the outline items, form fields, and structure of
  the imported pages follow them, the document information only when asked, and null options are refused; a removed
  page takes its outline items, widgets, and structure content with it.
- Every member throws `ObjectDisposedException` after disposal.
- XMP metadata reads as text from plain and Flate-compressed streams and from every byte order mark XMP allows, is
  absent without a metadata stream, parses as XML, and is refused as malformed when not well-formed or holding a DTD;
  set metadata (text or XML document) is saved uncompressed with its type and subtype, replaces earlier metadata, is
  carried by an incremental save, and can be removed; invalid metadata is refused without changing the document.
- Page indexes are found by page dictionary and follow page moves; named destinations are found in `/Dests` and the
  name tree for names and strings alike.
- A document's structure builder writes, at a save, the parent tree, next key, identifier tree, language, title
  preference, and the page and catalog entries of the structure it was given; a save while an element is open is
  refused and works once the element has ended; saving twice reuses the objects of the trees, so the file does not
  grow.
- A damaged page tree does not make `Pages` throw: the pages that can be read are returned and the damage is in
  `Issues`; a document without a page tree has no pages and a page access failure; a clean document has no issues.
- A repaired file's replaced objects are reported with their identity and offsets, and replacements beyond the
  recording cap are summarized with a count.
- `ValidatePages` reports dangling and non-stream `/Contents` entries with their page, is idempotent, caps its issues,
  and is discarded by edits; `Issues` omits the content check until it runs.
- `Open` validates the pages for every source when asked and takes null options as the defaults; the call
  shapes of the first release still compile and work.
- The issue kinds added for document-level issues have their explicit numeric values.

#### Test Scenarios

**PdfDocument_Open_Stream_ReadsFromPositionAndLeavesStreamOpen**: a file after a consumed prefix is read from the
stream's position, and the stream remains usable. This scenario is tested by
`PdfDocument_Open_Stream_ReadsFromPositionAndLeavesStreamOpen`.

**PdfDocument_Open_SharedBufferMemoryStream_SharesBytesFromPosition**: with sharing requested through the options, a
growable memory stream after a consumed prefix is read in place from its position; a change made in the stream's buffer
before an object is first read is seen by the document, the stream stays open, and its position is unchanged. This
scenario is tested by `PdfDocument_Open_SharedBufferMemoryStream_SharesBytesFromPosition`.

**PdfDocument_Open_SharedBufferNonMemoryStream_CopiesAndLeavesStreamOpen** (boundary): a memory stream over an array
(hidden buffer), a buffered stream, and a growable memory stream opened without sharing are all copied: a later change
to the source does not reach the document, and the streams stay open. This scenario is tested by
`PdfDocument_Open_SharedBufferNonMemoryStream_CopiesAndLeavesStreamOpen`.

**PdfDocument_Open_FilePath_ReadsFileAndReleasesIt**: the file can be deleted while the document is in use. This
scenario is tested by `PdfDocument_Open_FilePath_ReadsFileAndReleasesIt`.

**PdfDocument_Open_ArrayAndMemory_ShareTheBuffer**: one buffer opens as an array and as memory into independent
documents. This scenario is tested by `PdfDocument_Open_ArrayAndMemory_ShareTheBuffer`.

**PdfDocument_Open_InvalidArguments_ThrowArgumentExceptions** (error path): null stream, path, and array, an empty
path, and a disposed stream are refused. This scenario is tested by
`PdfDocument_Open_InvalidArguments_ThrowArgumentExceptions`.

**PdfDocument_Open_MissingFile_ThrowsFileNotFoundException** (error path): the file system error propagates. This
scenario is tested by `PdfDocument_Open_MissingFile_ThrowsFileNotFoundException`.

**PdfDocument_Version_HeaderAndCatalog_ReportsLaterVersion**: header 1.4 alone, 1.4 with catalog 1.7, 2.0 with
catalog 1.7, and an invalid catalog version give the expected effective version. This scenario is tested by
`PdfDocument_Version_HeaderAndCatalog_ReportsLaterVersion`.

**PdfDocument_Version_DamagedCatalogVersion_UsesHeaderVersion** (error path): a catalog `/Version` referring to an
unterminated dictionary leaves the header version in effect, the document opens, and the damaged object is still
reported when it is loaded. This scenario is tested by `PdfDocument_Version_DamagedCatalogVersion_UsesHeaderVersion`.

**PdfDocument_Open_JunkBeforeHeader_OpensDocument** (boundary): bytes before the header are tolerated. This scenario
is tested by `PdfDocument_Open_JunkBeforeHeader_OpensDocument`.

**PdfDocument_Open_NotAPdf_ThrowsPdfFormatException** (error path): empty data, one byte, a text file, another format's
text, the start of a PNG file, and 4 KiB of random bytes are refused with the message "The data has no %PDF- header; it
is not a PDF file.". This scenario is tested by `PdfDocument_Open_NotAPdf_ThrowsPdfFormatException`.

**PdfDocument_Open_HeaderWithoutStructure_ThrowsPdfFormatException** (error path): a header with no objects (alone, with
an end marker, or with an invalid version) is refused. This scenario is tested by
`PdfDocument_Open_HeaderWithoutStructure_ThrowsPdfFormatException`.

**PdfDocument_Open_NoHeaderWithoutCatalogAndPages_ThrowsNotAPdf** (error path): objects with no header that are no
document (a string object, a catalog without pages, a font) are refused as not being a PDF file, so the acceptance of a
missing header needs a catalog with a page tree. This scenario is tested by
`PdfDocument_Open_NoHeaderWithoutCatalogAndPages_ThrowsNotAPdf`.

**PdfDocument_Open_NoHeader_OpensWithHeaderMissingIssue** (boundary): a file whose first line is a comment of binary
bytes and whose classic table is correct opens with one page, header version 1.4, no repair, and one
`FileStructureRepaired` warning with the code `format.header-missing` and the context key `assumedVersion`. This
scenario is tested by `PdfDocument_Open_NoHeader_OpensWithHeaderMissingIssue`.

**PdfDocument_Open_NoHeaderAndNoXref_OpensThroughRepair** (boundary): a file with neither a header nor cross-reference
data opens through the repair scan with its page and the header issue. This scenario is tested by
`PdfDocument_Open_NoHeaderAndNoXref_OpensThroughRepair`.

**PdfDocument_Open_HeaderWithoutValidVersion_OpensWithInvalidVersionIssue** (boundary): the headers `%PDF-1.`, `%PDF-1`,
and `%PDF-x.y` open with one page, version 1.4, and one issue with the code `format.header-version-invalid` whose
context `header` quotes the header text. This scenario is tested by
`PdfDocument_Open_HeaderWithoutValidVersion_OpensWithInvalidVersionIssue`.

**PdfDocument_Issues_ValidHeader_HasNoHeaderIssue**: a well-formed file has no `FileStructureRepaired` issue and keeps
its header version. This scenario is tested by `PdfDocument_Issues_ValidHeader_HasNoHeaderIssue`.

**PdfDocument_TrailerAndCatalog_Read_ReturnDictionaries**: the trailer names the catalog, which is the cached first
object. This scenario is tested by `PdfDocument_TrailerAndCatalog_Read_ReturnDictionaries`.

**PdfDocument_Revisions_IncrementalUpdates_DescribesEachRevision**: a classic original, a cross-reference stream
update, and a hybrid update give three revisions with the builder's offsets, kinds, hybrid offset, end offsets, and
`/Prev` links. This scenario is tested by `PdfDocument_Revisions_IncrementalUpdates_DescribesEachRevision`.

**PdfDocument_Revisions_IncrementalUpdates_ListDefinedAndFreedObjects**: a classic original, a hybrid update with a
compressed object, and a hand-written classic update that rewrites one object, frees one, and adds one list the
original's objects, the object stream and compressed object (generation 0) of the hybrid stream, and the last update's
rewrite and addition with the freed number, never object 0. This scenario is tested by
`PdfDocument_Revisions_IncrementalUpdates_ListDefinedAndFreedObjects`.

**PdfDocument_Revisions_RepairedDocument_IsEmpty** (boundary): a file without cross-reference data is repaired and has
no revisions. This scenario is tested by `PdfDocument_Revisions_RepairedDocument_IsEmpty`.

**PdfDocument_GetObjectAndResolve_References_ReturnObjects**: a stored reference is returned as is, a reference chain
resolves to its end, and typed resolution returns the object or null. This scenario is tested by
`PdfDocument_GetObjectAndResolve_References_ReturnObjects`.

**PdfDocument_Resolve_ReferenceCycle_ThrowsPdfFormatException** (error path): two objects referring to each other are
reported within the timeout. This scenario is tested by `PdfDocument_Resolve_ReferenceCycle_ThrowsPdfFormatException`.

**PdfDocument_PagesAndInfo_RepeatedAccess_ReturnSameInstances**: the page list and information are built once. This
scenario is tested by `PdfDocument_PagesAndInfo_RepeatedAccess_ReturnSameInstances`.

**PdfDocument_Info_NoInfoDictionary_ReturnsEmptyInformation** (boundary): a document without `/Info` reports empty
information. This scenario is tested by `PdfDocument_Info_NoInfoDictionary_ReturnsEmptyInformation`.

**PdfDocument_Open_EncryptedDocument_ReportsEncryption**: an AES-256 fixture opens with its password and reports
encryption, an unencrypted file does not, and a missing password is refused. This scenario is tested by
`PdfDocument_Open_EncryptedDocument_ReportsEncryption`.

**PdfDocument_Encryption_EncryptedPlainAndDisposed_ReportsNullsOrThrows**: an AES-256 fixture opened with its owner
password reports AES-256 and the owner credential, a plain file and a created document report null, and the property
is refused with `ObjectDisposedException` after disposal. This scenario is tested by
`PdfDocument_Encryption_EncryptedPlainAndDisposed_ReportsNullsOrThrows`.

**PdfDocument_Dispose_Members_ThrowObjectDisposedException** (error path): after two calls to `Dispose`, every member
throws, including adding and replacing objects, saving, and setting the version. This scenario is tested by
`PdfDocument_Dispose_Members_ThrowObjectDisposedException`.

**PdfDocument_Info_SetAfterDispose_ThrowsObjectDisposedException** (error path): information read from a file whose
trailer names an indirect information dictionary is disposed with its document; setting the title then throws
`ObjectDisposedException`, and the property and the entry keep the old title. This scenario is tested by
`PdfDocument_Info_SetAfterDispose_ThrowsObjectDisposedException`.

**PdfDocument_Create_NewDocument_HasCatalogAndEmptyPageTree**: a created document has version 1.7, the catalog as
object 1 naming the page tree root as object 2 with a zero count, no pages, revisions, information, encryption, or
repair. This scenario is tested by `PdfDocument_Create_NewDocument_HasCatalogAndEmptyPageTree`.

**PdfDocument_Create_NewDocument_HasValidHeaderAndNoHeaderIssue**: a created document has a valid header, with the
created version 1.7, and reports no `format.header-missing` or `format.header-version-invalid` issue. This scenario is
tested by `PdfDocument_Create_NewDocument_HasValidHeaderAndNoHeaderIssue`.

**PdfDocument_Save_CreatedDocument_ReopensEmpty**: a created document saves to a file with one revision, no pages,
and header version 1.7. This scenario is tested by `PdfDocument_Save_CreatedDocument_ReopensEmpty`.

**PdfDocument_AddObject_NewObject_NumberedPastFileAndSaved** (boundary): a file declaring `/Size 20` numbers its
first new object 20, which resolves at once and is saved when referenced. This scenario is tested by
`PdfDocument_AddObject_NewObject_NumberedPastFileAndSaved`.

**PdfDocument_AddObject_MaximumObjectNumberInFile_ThrowsInvalidOperationException** (boundary): a hand-written classic
file holds object number `int.MaxValue` and declares `/Size 2147483648`; adding an object throws
`InvalidOperationException` instead of receiving a number below the highest one, and an incremental save after an edit
to that object throws `InvalidOperationException` with nothing written to the stream. This scenario is tested by
`PdfDocument_AddObject_MaximumObjectNumberInFile_ThrowsInvalidOperationException`.

**PdfDocument_SetObject_ReplacedObject_TakesPrecedence**: a replaced page is loaded in place of the file's page, a
stale generation is null, the page list is rebuilt with the new media box, and object 0 and null values are refused.
This scenario is tested by `PdfDocument_SetObject_ReplacedObject_TakesPrecedence`.

**PdfDocument_Save_TargetKinds_WriteSameFullSave**: saving to a stream, a temporary file, and an array gives the same
bytes, the stream stays open, and an edit made to a loaded page is written. This scenario is tested by
`PdfDocument_Save_TargetKinds_WriteSameFullSave`.

**PdfDocument_Save_InvalidArguments_ThrowArgumentExceptions** (error path): a null stream or path, an empty path, a
read-only stream, and object streams with a classic table are refused and nothing is written. This scenario is tested
by `PdfDocument_Save_InvalidArguments_ThrowArgumentExceptions`.

**PdfDocument_Save_StreamNotAtStart_ThrowsArgumentException** (error path): a memory stream already holding three bytes
and positioned after them is refused with `ArgumentException` naming `output` for both a full and an incremental save of
an edited document, and the stream keeps its length and position. This scenario is tested by
`PdfDocument_Save_StreamNotAtStart_ThrowsArgumentException`.

**PdfDocument_Save_Incremental_AppendsChangedObjects**: an edited page is the only object of the update, the output
starts with the original bytes, the result's offsets match the reopened second revision, and the document in memory
still has one revision. This scenario is tested by `PdfDocument_Save_Incremental_AppendsChangedObjects`.

**PdfDocument_Save_IncrementalWithoutChanges_WritesOriginal** (boundary): after reading the pages, content, and
information, an incremental save writes the original bytes and reports no new revision. This scenario is tested by
`PdfDocument_Save_IncrementalWithoutChanges_WritesOriginal`.

**PdfDocument_Save_Refusals_ThrowDocumentedExceptions** (error path): incremental saves of a created and a repaired
document throw `InvalidOperationException`; incremental and plain full saves of an encrypted document throw
`PdfUnsupportedFeatureException`; a requested decrypted copy opens unencrypted. This scenario is tested by
`PdfDocument_Save_Refusals_ThrowDocumentedExceptions`.

**PdfDocument_Version_Set_WritesHeaderOrCatalogVersion**: version 1.4 set on a created document is its saved header
version; version 2.0 set on an opened 1.7 file is written to the catalog and is the effective version of the
incremental update. This scenario is tested by `PdfDocument_Version_Set_WritesHeaderOrCatalogVersion`.

**PdfDocument_Version_InvalidOrLowered_RefusedOrCatalogVersionRemoved** (error path): lowering a raised version
removes the catalog version; 1.8, 2.1, 3.0, 1.7.0, and null are refused. This scenario is tested by
`PdfDocument_Version_InvalidOrLowered_RefusedOrCatalogVersionRemoved`.

**PdfDocument_Info_FirstChange_AddsInformationDictionary**: reading the information of a created document does not
add `/Info`; setting the title adds the dictionary as an object named by the trailer, and the saved file reports the
title. This scenario is tested by `PdfDocument_Info_FirstChange_AddsInformationDictionary`.

**PdfDocument_Info_DirectDictionary_PromotedOnFirstChange** (boundary): a file whose trailer holds `/Info` directly
reports its title, and an incremental save after only reading writes the original bytes; setting the author makes
`/Info` a reference to the same dictionary, and both a full and an incremental save read back with the title and the
author, the update as a second revision. This scenario is tested by
`PdfDocument_Info_DirectDictionary_PromotedOnFirstChange`.

**PdfDocument_Info_DictionaryOnlyChange_AddsInformationDictionary**: a custom entry set directly in the information
dictionary of a created document makes the trailer name the dictionary at once as an object of the document, and the
saved file has the entry. This scenario is tested by `PdfDocument_Info_DictionaryOnlyChange_AddsInformationDictionary`.

**PdfDocument_Info_DirectDictionaryOnlyChange_PromotedAndSavedIncrementally** (boundary): a custom entry set directly in
an information dictionary held in the trailer is written by an incremental save as a new revision whose trailer refers
to the information object, which has the existing title and the new entry. This scenario is tested by
`PdfDocument_Info_DirectDictionaryOnlyChange_PromotedAndSavedIncrementally`.

**PdfDocument_PageOperations_CreatedDocument_EditsPageList**: Letter and A4 pages are added, A5 inserted first and
moved last, A4 removed, and the first page given content; the document and its saved copy have Letter (with content)
then A5, and the root counts two pages. This scenario is tested by
`PdfDocument_PageOperations_CreatedDocument_EditsPageList`.

**PdfDocument_PageOperations_InvalidIndexes_ThrowArgumentOutOfRangeException** (error path): insertions at -1 and 2,
removal at 1, and a move to 1 of a one-page document are refused, and the page count is unchanged. This scenario is
tested by `PdfDocument_PageOperations_InvalidIndexes_ThrowArgumentOutOfRangeException`.

**PdfDocument_ImportPages_OtherDocument_InsertsCopies**: pages 2 and 0 of a three-page source are inserted before the
target's page, and the whole source appended; the content reads C, A, T, A, B, C, the returned pages have the new
positions, and importing no pages returns an empty list. This scenario is tested by
`PdfDocument_ImportPages_OtherDocument_InsertsCopies`.

**PdfDocument_ImportPages_InvalidArguments_Throw** (error path): a null source or index list, the same document, a
source index or insertion position out of range, a disposed source, and a null document to append are refused, and
the target stays empty. This scenario is tested by `PdfDocument_ImportPages_InvalidArguments_Throw`.

**PdfOptions_Defaults_AreSharedInstancesWithDocumentedValuesAndValidateWhenSet**: the open, save, embedded file, import,
structure read, and logical reading options each have one shared default instance with the documented values, and an
import position, a structure limit, a coverage threshold, or a text length outside its range is refused when it is set.
This scenario is tested by `PdfOptions_Defaults_AreSharedInstancesWithDocumentedValuesAndValidateWhenSet`.

**PageFeatureEditor_Import_NullOptions_UsesDefaults** (boundary): `ImportPages` and `AppendDocument` take null options
as the defaults and import the pages. This scenario is tested by
`PageFeatureEditor_Import_NullOptions_UsesDefaults`.

**PageFeatureEditor_RemovePage_Structure_PrunesEmptiedElementsAndKeepsOthersUsable**: removing a page through
`PdfDocument.RemovePage` removes its structure content, and moving a page changes nothing in the structure. This
scenario is tested by `PageFeatureEditor_RemovePage_Structure_PrunesEmptiedElementsAndKeepsOthersUsable`; the other
features of a removed page and of an import are covered by the scenarios of *PageFeatureEditor*.

**PdfDocument_CreateFormXObject_Values_AddedWhenFinished**: a form created with a bounding box, a scaling matrix, and
a knockout group reports them, a form created without them reports the identity matrix and no group, and only the
finished form has a reference to a form stream of the document. This scenario is tested by
`PdfDocument_CreateFormXObject_Values_AddedWhenFinished`.

**PdfDocument_CreateFormXObject_Disposed_ThrowsObjectDisposedException** (error path): a disposed document refuses to
create a form. This scenario is tested by `PdfDocument_CreateFormXObject_Disposed_ThrowsObjectDisposedException`.

**PdfDocument_ResourceReuse_SameResourcesOnPages_OneObjectEach**: the same font, image, and graphics state drawn on a
page and, after adding a page rebuilt the page list, on a second page are the same objects in both pages' resources.
This scenario is tested by `PdfDocument_ResourceReuse_SameResourcesOnPages_OneObjectEach`.

**PdfDocument_ResourceReuse_DisposedDocument_ThrowsObjectDisposedException** (error path): after disposal, a builder
obtained before cannot register a new font, and another cannot finish its content, which stays unfinished. This
scenario is tested by `PdfDocument_ResourceReuse_DisposedDocument_ThrowsObjectDisposedException`.

**PdfDocument_Save_EmbeddedFont_CompletesFontObjects**: the font program of an embedded font is an empty placeholder
before a full save, and the subset of the glyphs shown in the document and in the saved file afterwards. This scenario
is tested by `PdfDocument_Save_EmbeddedFont_CompletesFontObjects`.

**PdfDocument_Save_MoreTextAfterSave_SameObjectsLargerSubset**: two incremental saves of an opened file, with more text
drawn between them, write the font program under the same object number, the second as a larger subset under a new
name. This scenario is tested by `PdfDocument_Save_MoreTextAfterSave_SameObjectsLargerSubset`.

**PdfDocument_Save_IncrementalRefused_FontsNotCompleted** (error path): a refused incremental save of a created
document leaves the font program placeholder empty. This scenario is tested by
`PdfDocument_Save_IncrementalRefused_FontsNotCompleted`.

**PdfDocument_ImportPages_SourceWithEmbeddedFont_CopiesCompletedFont**: importing a page of a document that was never
saved copies the completed subset of its embedded font. This scenario is tested by
`PdfDocument_ImportPages_SourceWithEmbeddedFont_CopiesCompletedFont`.

**PdfDocument_GetXmpMetadata_PlainAndFlateStreams_ReturnsText**: a hand-written file's plain and Flate-compressed XMP
stream with non-ASCII text reads as the stored text. This scenario is tested by
`PdfDocument_GetXmpMetadata_PlainAndFlateStreams_ReturnsText`.

**PdfDocument_GetXmpMetadata_ByteOrderMarks_Decoded** (boundary): UTF-8, UTF-16BE, UTF-16LE, UTF-32BE, and UTF-32LE
data with their byte order marks read as the same text without the mark. This scenario is tested by
`PdfDocument_GetXmpMetadata_ByteOrderMarks_Decoded`.

**PdfDocument_GetXmpMetadata_MissingOrNotStream_ReturnsNull** (boundary): no `/Metadata`, and a dictionary in its
place, give no text and no XML document. This scenario is tested by
`PdfDocument_GetXmpMetadata_MissingOrNotStream_ReturnsNull`.

**PdfDocument_GetXmpMetadataDocument_WellFormed_Parsed**: a packet parses with its two processing instructions and the
title element. This scenario is tested by `PdfDocument_GetXmpMetadataDocument_WellFormed_Parsed`.

**PdfDocument_GetXmpMetadataDocument_MalformedOrDtd_ThrowsPdfFormatException** (error path): an unclosed element and a
DTD with an entity read as text but are refused when parsed. This scenario is tested by
`PdfDocument_GetXmpMetadataDocument_MalformedOrDtd_ThrowsPdfFormatException`.

**PdfDocument_SetXmpMetadata_SaveAndReopen_UncompressedStream**: metadata saved with stream compression on is in the
file as plain UTF-8, typed `/Metadata` `/XML` without a filter, and reads back. This scenario is tested by
`PdfDocument_SetXmpMetadata_SaveAndReopen_UncompressedStream`.

**PdfDocument_SetXmpMetadata_Replaced_OnlyCurrentStreamSaved**: metadata set twice saves only the second. This
scenario is tested by `PdfDocument_SetXmpMetadata_Replaced_OnlyCurrentStreamSaved`.

**PdfDocument_SetXmpMetadata_IncrementalSave_NewRevisionHasMetadata**: metadata replaced on an opened file is saved
after the unchanged original bytes in a second revision. This scenario is tested by
`PdfDocument_SetXmpMetadata_IncrementalSave_NewRevisionHasMetadata`.

**PdfDocument_SetXmpMetadata_XDocument_Written**: an XML document is written without a declaration, starting with
its packet instruction, and parses back to the same root. This scenario is tested by
`PdfDocument_SetXmpMetadata_XDocument_Written`.

**PdfDocument_SetXmpMetadata_InvalidArguments_Refused** (error path): null text and documents, an unclosed element, a
DTD in text, a document with a document type, and a document with a control character are refused and leave no
`/Metadata`. This scenario is tested by
`PdfDocument_SetXmpMetadata_InvalidArguments_Refused`.

**PdfDocument_RemoveXmpMetadata_SaveAndReopen_Absent**: removing twice leaves no metadata in memory or after saving.
This scenario is tested by `PdfDocument_RemoveXmpMetadata_SaveAndReopen_Absent`.

**PdfDocument_XmpMetadata_Disposed_ThrowObjectDisposedException** (error path): every metadata member refuses a
disposed document. This scenario is tested by `PdfDocument_XmpMetadata_Disposed_ThrowObjectDisposedException`.

**PdfDocument_FindNamedDestination_NameAndStringForms_BothPlaces**: names and strings find a destination that is only
in `/Dests` and one that is only in the name tree; an unknown name and a number find nothing. This scenario is tested
by `PdfDocument_FindNamedDestination_NameAndStringForms_BothPlaces`.

**PdfDocument_StructureBuilder_FirstAccessAndSave_AddsNothingUntilElementBegun**: the structure builder is created on
first access without adding a structure tree root or mark information; after an element is begun and ended, a full save
writes the root with its parent tree. This scenario is tested by
`PdfDocument_StructureBuilder_FirstAccessAndSave_AddsNothingUntilElementBegun`.

**PdfDocument_Save_StructureElementOpen_RefusedThenIncrementalSaveCompletesStructure** (error path): full and
incremental saves are refused while an element is open, and an incremental save of an opened document completes the
structure once it has ended. This scenario is tested by
`PdfDocument_Save_StructureElementOpen_RefusedThenIncrementalSaveCompletesStructure`.

**PdfDocument_Save_StructureSavedTwice_DoesNotGrowFile** (boundary): saving a structured document repeatedly yields
files of the same size. This scenario is tested by `PdfDocument_Save_StructureSavedTwice_DoesNotGrowFile`.

**PdfDocument_FindPageIndex_AfterPageEdit_FollowsNewOrder**: the last of three pages is found at index 2, then at 0
after it is moved to the front; an unrelated dictionary is not found. This scenario is tested by
`PdfDocument_FindPageIndex_AfterPageEdit_FollowsNewOrder`.

**PdfDocument_Pages_DamagedTree_DoesNotThrowAndRecordsIssues** (error path): a tree listing a page, a dangling
reference, its own root, and a second page gives two pages and, in tree order, a `PageTreeCycle` issue for object 2 and
a `SkippedPageTreeNode` issue with count 1. This scenario is tested by
`PdfDocument_Pages_DamagedTree_DoesNotThrowAndRecordsIssues`.

**PdfDocument_Pages_MissingPageTree_EmptyAndRecordsPageAccessFailure** (error path): a catalog without `/Pages` has no
pages, `PageCount` is 0 without an exception, and one `PageAccessFailure` issue is reported. This scenario is tested
by `PdfDocument_Pages_MissingPageTree_EmptyAndRecordsPageAccessFailure`.

**PdfDocument_Issues_CleanDocument_Empty**: a well-formed document has no issues, before and after `ValidatePages`.
This scenario is tested by `PdfDocument_Issues_CleanDocument_Empty`.

**PdfDocument_Issues_TruncatedFileLosesEveryPage_ReportsNoneRecoverable** (error path): a valid file whose page tree is
at the start and whose only page is last, cut to 256 bytes, is repaired, has no pages and `DeclaredPageCount` 1, and
reports one `PagesNotRecoverable` error with the code `pages.none-recoverable`, the root as object, count 1, and the
context `declaredCount` and `kidCount`, next to the `SkippedPageTreeNode` warning; opening with `ValidatePages` gives
the same. This scenario is tested by `PdfDocument_Issues_TruncatedFileLosesEveryPage_ReportsNoneRecoverable`.

**PdfDocument_Issues_EmptyOrUnrecoverableTree_ReportsOnlyLostPages** (boundary, error path): eleven page trees without
a readable page: empty ones (`/Kids []` with a count of 0 or none, and a count of 0 without kids) have no issue;
a declared count of 3 without kids, kids that are dangling or point at the root with a count of 0, none, or an invalid
one (negative, real, string, beyond `int`) have the error issue, and `DeclaredPageCount` is the count or null. This
scenario is tested by `PdfDocument_Issues_EmptyOrUnrecoverableTree_ReportsOnlyLostPages`.

**PdfDocument_DeclaredPageCount_IntactAndEditedDocuments_FollowsRoot**: an intact file declares as many pages as it has
and has no lost-page issue; a new document declares 0, then 2 after two pages are added, with no issue. This scenario
is tested by `PdfDocument_DeclaredPageCount_IntactAndEditedDocuments_FollowsRoot`.

**PdfDocument_DeclaredPageCount_DisposedOrNoPageTree_ThrowsOrIsNull** (error path): a catalog without a page tree has a
null declared count and, next to its `PageAccessFailure`, the lost-page error; a disposed document throws
`ObjectDisposedException`. This scenario is tested by
`PdfDocument_DeclaredPageCount_DisposedOrNoPageTree_ThrowsOrIsNull`.

**PdfDocument_Issues_FileCutBeforePageTree_ReportsNoneRecoverableWithNullDeclaredCount** (error path): a text file cut
just before its page tree object (the catalog is readable, `/Pages` leads nowhere) is repaired, has no pages, a null
`DeclaredPageCount`, a `PageAccessFailure` issue, and one `PagesNotRecoverable` error with no count. This scenario is
tested by `PdfDocument_Issues_FileCutBeforePageTree_ReportsNoneRecoverableWithNullDeclaredCount`.

**PdfDocument_Issues_EveryCutOfTextFile_ZeroPagesAlwaysReportNoneRecoverable** (boundary, error path): a text file cut
to every length from 0 to one byte short of its size; every cut that opens and has no pages has exactly one
`pages.none-recoverable` error, with a null declared count when the page access failed, and every cut with a page has
none. This scenario is tested by `PdfDocument_Issues_EveryCutOfTextFile_ZeroPagesAlwaysReportNoneRecoverable`.

**PdfDocument_Issues_DamagedDocuments_MessagesReadCleanly**: the issue messages of files with damaged contents, no
page tree, a dangling kid, a repaired duplicate object, and the text file cut at every third length all start with a
capital letter, end with a period, have no doubled space and no placeholder left in them, and repeat no phrase of three
words. This scenario is tested by `PdfDocument_Issues_DamagedDocuments_MessagesReadCleanly`.

**PdfDocument_Issues_RepairedWithReplacedObject_ReportsReplacedObject**: a file without cross-reference data that
defines object 3 twice reports one `ReplacedObject` issue with the object and the two offsets. This scenario is tested
by `PdfDocument_Issues_RepairedWithReplacedObject_ReportsReplacedObject`.

**PdfDocument_Issues_ManyReplacedObjects_SummarizesBeyondTheCap** (boundary): 149 replacements give 100 individual
issues and one summary with count 49 and no object. This scenario is tested by
`PdfDocument_Issues_ManyReplacedObjects_SummarizesBeyondTheCap`.

**PdfDocument_Open_BadCountAndOverflowingGeneration_ReadsOnePage**: the file of the pdf.js `poppler-85140-0.pdf` shape
(a `/Count` of 213804087 and the generations 18446744073709551616 and 233245) has one page, keeps the declared count,
has no `pages.none-recoverable` issue, and has one `FileStructureRepaired` warning with the code
`format.generation-clamped` for each of objects 3 and 4, with the generation as written in the context. This scenario is
tested by `PdfDocument_Open_BadCountAndOverflowingGeneration_ReadsOnePage`.

**PdfDocument_Issues_LazyClamp_InvalidatesSnapshot**: with a sound table, the issues read first hold the clamp of the
page only; after the object that the tree does not reach is loaded, the next read holds both clamps, and a repeated
read returns the same list. This scenario is tested by `PdfDocument_Issues_LazyClamp_InvalidatesSnapshot`.

**PdfDocument_Pages_BadRootFile_ReportsCatalogFallbackAndOnePage**: the file whose root is an information-like
dictionary (the shape of `issue9418.pdf`) has one page, object 2 as the root and the catalog, no page access failure,
and one `FileStructureRepaired` warning with the code `format.root-fallback`, object 2 as its object, and the context
`fallback` `catalog` and `declaredRoot` `1 0 R`. This scenario is tested by
`PdfDocument_Pages_BadRootFile_ReportsCatalogFallbackAndOnePage`.

**PdfDocument_Open_OnlyThePageTreeTop_ReadsPageWithMadeCatalogAndSavesIt**: a file with only the top of a page tree
reads its page, names the made catalog in the trailer with an object number of its own so that `Catalog` is that object,
reports the `page-tree-root` fallback with object 3, and a full save of it opens with the page and no fallback issue.
This scenario is tested by `PdfDocument_Open_OnlyThePageTreeTop_ReadsPageWithMadeCatalogAndSavesIt`.

**PdfDocument_Open_RootWithoutPagesAndNoAlternative_KeepsPageAccessFailure** (boundary): a file with a catalog without
pages and nothing better opens with no page, not repaired, with the `page.access-failure` and `pages.none-recoverable`
issues as before and no fallback issue. This scenario is tested by
`PdfDocument_Open_RootWithoutPagesAndNoAlternative_KeepsPageAccessFailure`.

**PdfDocument_Open_DirectRootDictionary_ReadsPageAndReportsOnlyTheHeader** (boundary): the file shaped like
`issue9105_other.pdf` (a direct root dictionary, a page inside `/Kids`, and the header `%PDF-1.`) has its page and
exactly one issue, the invalid header version. This scenario is tested by
`PdfDocument_Open_DirectRootDictionary_ReadsPageAndReportsOnlyTheHeader`.

**PdfDocument_Issues_TrailersDisagreeOnEncrypt_ReportsConflictingTrailers** (error path): a file without
cross-reference data whose first trailer names `/Encrypt` and whose newest trailer for the same root does not is read as
plain and reports one `ConflictingTrailers` warning whose context says the encryption was `ignored`. This scenario is
tested by `PdfDocument_Issues_TrailersDisagreeOnEncrypt_ReportsConflictingTrailers`.

**PdfDocument_ValidatePages_DanglingAndNonStreamContents_RecordsInvalidPageContents** (error path): a page listing a
stream, a dangling reference, and a dictionary, and a page with a dangling `/Contents`, give three
`InvalidPageContents` issues with page index, object, and entry position; `Issues` has none before the check. This
scenario is tested by `PdfDocument_ValidatePages_DanglingAndNonStreamContents_RecordsInvalidPageContents`.

**PdfDocument_ValidatePages_Idempotent**: validating twice returns the same issues and `Issues` holds them once. This
scenario is tested by `PdfDocument_ValidatePages_Idempotent`.

**PdfDocument_ValidatePages_ManyDamagedEntries_CappedWithLimitIssue** (boundary): 1005 dangling entries give 1000
issues and an `IssueLimitReached` issue naming `PageContentIssues`. This scenario is tested by
`PdfDocument_ValidatePages_ManyDamagedEntries_CappedWithLimitIssue`.

**PdfDocument_Open_ValidatePagesOption_IssuesAvailable**: opening from a path, an array, memory, and a stream with
`ValidatePages` set makes the content issues available at once. This scenario is tested by
`PdfDocument_Open_ValidatePagesOption_IssuesAvailable`.

**PdfDocument_Open_DefaultOptionsOrNull_NoValidation** (boundary): default options and null options (which mean the
defaults) leave the content check to the caller. This scenario is tested by
`PdfDocument_Open_DefaultOptionsOrNull_NoValidation`.

**PdfDocument_Open_PasswordOnlyCallShapes_StillBind** (boundary): `Open(path)`, `Open(path, null)`,
`Open(path, password: null)`, `Open(array, null)`, `Open(memory, null)`, `Open(stream)`, `Open(stream, null)`,
`Open(stream, password: null)`, and the method groups converted to `Func<Stream, string?, PdfDocument>` and
`Func<string, string?, PdfDocument>` compile unambiguously and open the document. This scenario is tested by
`PdfDocument_Open_PasswordOnlyCallShapes_StillBind`.

**PdfDocument_Open_ShareMemoryStreamBufferOption_SharesOnlyWhenSet**: with `ShareMemoryStreamBuffer` set (and
`ValidatePages`), a growable memory stream is read in place (a change in its buffer is seen), with default options it
is copied, the default of the option is false, and the stream stays open at its position. This scenario is tested by
`PdfDocument_Open_ShareMemoryStreamBufferOption_SharesOnlyWhenSet`.

**PdfOpenOptions_Limits_Defaults_AreTheLibraryLimits**: the default options hold the documented limits (16,777,216
values, 512 MiB, 4 GiB, 512 MiB, 8,388,608 entries), setting one limit leaves the others, and options with different
limits are unequal. This scenario is tested by `PdfOpenOptions_Limits_Defaults_AreTheLibraryLimits`.

**PdfOpenOptions_Limits_OutOfRange_ThrowsArgumentOutOfRangeException** (boundary, error path): for each of the five
limits the smallest and the largest documented value are accepted, and one below and above them, and the extremes of
`long`, throw `ArgumentOutOfRangeException` (five cases). This scenario is tested by
`PdfOpenOptions_Limits_OutOfRange_ThrowsArgumentOutOfRangeException`.

**PdfDocument_Open_ParsedValueLimit_HostChoosesWhatOpens** (boundary): a document whose catalog holds 1000 numbers is
refused with `PdfFormatException` under a limit of 500 values, and opens under a limit of 5000 and under the default,
from a path, an array, memory, and a stream (four cases). This scenario is tested by
`PdfDocument_Open_ParsedValueLimit_HostChoosesWhatOpens`.

**PdfDocument_Open_ObjectStreamLimits_HostChoosesWhatOpens** (boundary): a document whose catalog is in an object stream
opens with the defaults and with no cache, and is refused with a one-stream limit of 10 bytes and with a total decode
limit of 0. This scenario is tested by `PdfDocument_Open_ObjectStreamLimits_HostChoosesWhatOpens`.

**PdfDocument_Open_CrossReferenceEntryLimit_RepairsWhenExceeded** (boundary): a file whose table has four entries is
repaired under an entry limit of 3, read from its table under a limit of 4 and under the default, and all three read the
page. This scenario is tested by `PdfDocument_Open_CrossReferenceEntryLimit_RepairsWhenExceeded`.

**PdfDocument_Issues_AfterSetObject_WalkedAgain**: replacing the page tree root discards the page list and the content
check; the new tree's skipped kid is reported. This scenario is tested by
`PdfDocument_Issues_AfterSetObject_WalkedAgain`.

**PdfDocument_Issues_AfterPageEdit_WalksTreeAgain**: after a page is added the issues are found by walking the edited
tree and are empty. This scenario is tested by `PdfDocument_Issues_AfterPageEdit_WalksTreeAgain`.

**PdfDocument_Issues_Disposed_ThrowsObjectDisposedException** (error path): `Issues` and `ValidatePages` throw after
disposal. This scenario is tested by `PdfDocument_Issues_Disposed_ThrowsObjectDisposedException`.

**PdfIssueKind_DocumentKinds_HaveExplicitValues**: the five kinds added for document-level issues have the
values 11 to 15; the kinds added later keep their values, and `EncryptionUnreadable` is 29, has the code
`encryption.unreadable`, and an issue of the kind has that code by default. This scenario is tested by
`PdfIssueKind_DocumentKinds_HaveExplicitValues`.

**PdfDocument_Save_TaggedPage_WritesBookkeepingEntries**: a created document with the language `de-DE` and one
tagged page with an identified paragraph, saved and opened again, has a parent tree whose key 0 holds one element, the
next key 1, an identifier tree, the page's `/StructParents` 0 and `/Tabs /S`, and the catalog's `/Lang`. This scenario
is tested by `PdfDocument_Save_TaggedPage_WritesBookkeepingEntries`; the builder's own scenarios (a test of the
*StructureWriting* subsystem, `PdfStructureBuilder_Complete_Save_WritesBookkeepingEntries`) verify the entries in more
detail.

**PdfDocument_Save_TaggedPagesSavedTwice_ReusesTreeObjects** (boundary): a document of 40 tagged pages with
identified paragraphs, so that both trees have several nodes, keeps the same parent tree and identifier tree root
references after a second and a third save, and the saved size does not change. This scenario is tested by
`PdfDocument_Save_TaggedPagesSavedTwice_ReusesTreeObjects`.

**PdfOptionalContent_Document_NoProperties_IsNotPresentButNeverNull** and
**PdfOptionalContent_Document_CachedAndDisposed_ThrowsAfterDispose** (boundary, error path): the optional content of a
document is never null; without `/OCProperties`, or when the entry is not a dictionary, it is not present (`IsPresent`
is false), has no groups and no issues, and shows everything; it is the same instance on every access,
and throws `ObjectDisposedException` after disposal. These scenarios are tested by
`PdfOptionalContent_Document_NoProperties_IsNotPresentButNeverNull` and
`PdfOptionalContent_Document_CachedAndDisposed_ThrowsAfterDispose`, tests of the *PdfOptionalContent* unit.

**PdfDocument_Form_Lazy_NotPresentWithoutAcroForm**, **PdfForm_NoAcroForm_FormIsNotPresent**,
**PdfForm_Cached_SameInstanceOnSecondAccess**, and **PdfForm_DisposedDocument_ThrowsObjectDisposedException** (boundary,
error path): the form of a document is never null; without `/AcroForm`, or when the entry is not a dictionary, it is not
present (`IsPresent` is false) and has no fields and no issues; it is read on first
access, is the same instance on every access (not following a later catalog edit), and throws `ObjectDisposedException`
after disposal. These scenarios are tested by the tests of the same names, which belong to the *PdfDocument* and
*PdfForm* units.

**PdfDocument_EmbeddedFiles_Lazy_EmptyAndCached**, **PdfEmbeddedFiles_NoNames_Empty**, and
**PdfEmbeddedFiles_Cached_SameInstance** (boundary, error path): the embedded files of a created document are an empty
collection (never null), those of a file with an attachment are read on first access and are the same instance on every
access, and the member throws `ObjectDisposedException` after disposal. These scenarios are tested by the tests of the
same names, which belong to the *PdfDocument* and *PdfEmbeddedFiles* units.

**PdfDocument_Language_CatalogLang_TextOrNull** (boundary, error path): the language of a document is the catalog's
`/Lang` text, also written as UTF-16, and null when the entry is absent, empty, a number, or a reference to a missing
object; the member throws `ObjectDisposedException` after disposal. This scenario is tested by
`PdfDocument_Language_CatalogLang_TextOrNull`.

**PdfDocument_Language_Set_WritesAndRemovesCatalogEntry**: setting the language writes the catalog's `/Lang` as a text
string and reads back, null removes the entry, and a disposed document refuses the change. This scenario is tested by
`PdfDocument_Language_Set_WritesAndRemovesCatalogEntry`.

**PdfLinearization_Property_CachedAndDisposed_SameInstanceThenThrows**,
**PdfLinearization_Detection_OrdinaryAndCreatedAndLaterObject_ReadsAsNotLinearized**, and
**PdfLinearization_Updates_IncrementalSave_NotValidAfterwards** (boundary, error path): the linearization member is the
same instance on every access, null for a created document, an ordinary file, and a file whose parameter-like dictionary
is not the first object, unchanged in the document that was saved incrementally (which keeps the linearization of the
file it was opened from), and throws `ObjectDisposedException` after disposal. These scenarios are tested by the tests
of the same names, which belong to the *PdfLinearization* unit.

**PdfViewerPreferences_Read_NoDictionary_NotPresentAndEverythingNull**,
**PdfViewerPreferences_LiveView_RawEditsAfterFirstRead_Seen**, and
**PdfViewerPreferences_Disposed_EveryMember_ThrowsObjectDisposed** (boundary, error path): the viewer preferences member
is never null and is the same instance on every access, present or not (a document without the dictionary reads as not
present with every value null), it is a live view (a catalog edit after the first read is seen), and it throws
`ObjectDisposedException` after disposal. These scenarios are tested by the tests of the same names, which belong to the
*PdfViewerPreferences* unit.

**PdfDocument_PageLayoutMode_ReadEntries_DefaultsAndEveryName**,
**PdfDocument_PageLayoutMode_UnusableValue_ReadsAsDefault**, and
**PdfDocument_PageLayoutMode_Set_WritesExplicitNameAndSaves** (boundary, error path): the page layout and the page mode
read their defaults (a single page, no panel) for a missing entry and for an unknown name, a number, a string, the PDF
null object, and a missing object, read every name, write the explicit name (the default included), keep it through a
full and an incremental save, refuse a value that is not a member, and throw `ObjectDisposedException` after disposal.
These scenarios are tested by the tests of the same names, which belong to the *PdfViewerPreferences* unit.

**PdfPageLabels_GetLabel_OutOfRangeCachedAndDisposed_ThrowsAndCaches** and
**PdfPageLabels_Default_NoLabels_DecimalPageNumbers** (boundary, error path): the page labels member is the same
instance on every access, never null (not present, `IsPresent` false, with no ranges and no issues, for a document
without a label tree), and throws `ObjectDisposedException` after disposal; the label of a page index outside the pages
is refused, with and without labels, and without labels the labels are the decimal page numbers. These scenarios are
tested by the tests of the same names, which belong to the *PdfPageLabels* unit.

**PdfOutline_Document_NoOutlineOrBadRoot_EmptyAndCached** and
**PdfOutline_Document_DisposedAndConcurrent_ThrowsAndSharesInstance** (boundary, error path): the outline member is the
same instance on every access and on eight concurrent first accesses, is never null (empty for a document without an
outline or with an `/Outlines` that is not a dictionary), and throws `ObjectDisposedException` after disposal. These
scenarios are tested by the tests of the same names, which belong to the *PdfOutline* unit.

**PdfDocument_GetXmpInfo_Metadata_ReadsEachCallAndThrowsWhenDisposed** and
**PdfDocument_GetXmpInfo_SetXmpMetadata_ReadBack** (boundary, error path): the typed XMP member gives a new object on
each call from the stream of the XMP text member, reads metadata written with `SetXmpMetadata`, and throws
`ObjectDisposedException` after disposal. These scenarios are tested by the tests of the same names.

**PdfDocument_Open_BrotliStreams_ReadsPageAndContent**: a document made of a Brotli cross-reference stream, a Brotli
object stream, and a Brotli content stream opens with one page and the decoded content, and the same document without
its cross-reference stream opens through the repair scan (two cases). This scenario is tested by
`PdfDocument_Open_BrotliStreams_ReadsPageAndContent`.

**PdfDocument_Open_BrotliContentDamaged_ReadsPrefixWithoutFailing** (error path): a content stream that is Brotli data
cut in half yields a non-empty prefix of the original without an exception. This scenario is tested by
`PdfDocument_Open_BrotliContentDamaged_ReadsPrefixWithoutFailing`.

**PdfDocument_Open_BrotliContentBeyondLimit_ThrowsLimitError** (boundary, error path): 4 MiB of zeros stored as a Brotli
content stream are refused with the code `limit.decoded-size` when the content is read with a limit of 1 MiB. This
scenario is tested by `PdfDocument_Open_BrotliContentBeyondLimit_ThrowsLimitError`.

**PdfDocument_Open_EncryptUnreadable_ReportsPagesAndIssue** (error path): a file with a dangling `/Encrypt` opens with
its page and the page size; `Issues` has one `EncryptionUnreadable` issue with severity `Error`, the code
`encryption.unreadable`, and a `reason`; the document is encrypted with no details; the content is refused with the same
code, `ValidatePages` reports an `InvalidPageContents` issue, and a string of the information dictionary is as stored.
This scenario is tested by `PdfDocument_Open_EncryptUnreadable_ReportsPagesAndIssue`.

**PdfDocument_Save_EncryptUnreadable_IsRefused** (error path): a full save, a full save with `RemoveEncryption`, and an
incremental save of that document are all refused with `PdfUnsupportedFeatureException` and the code
`encryption.unsupported-write`. This scenario is tested by `PdfDocument_Save_EncryptUnreadable_IsRefused`.

**PdfDocument_Open_EfOpenWithoutPassword_OpensAndReportsNotAuthenticated**: a document that encrypts only its embedded
file with a crypt filter whose `/AuthEvent` is `/EFOpen` (strings and streams in the clear) opens without a password
with one page, readable content, the encryption details `StreamMethod` `None` and `EmbeddedFileMethod` `AesV3`, and the
credential `NotAuthenticated`; opening it with a wrong password throws `PdfPasswordException`. This scenario is tested
by `PdfDocument_Open_EfOpenWithoutPassword_OpensAndReportsNotAuthenticated`.

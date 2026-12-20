### PdfEmbeddedFiles

#### Verification Approach

The `PdfEmbeddedFiles` unit is verified with unit tests in `Document/PdfEmbeddedFilesTests.cs` (the document member also
in `Document/PdfDocumentTests.cs`) and, for writing, in `Document/PdfEmbeddedFileBuilderTests.cs`, which embeds files
through the document and checks them with the reader, an MD5 digest computed in the test, and the raw dictionaries. Each
reading test opens a hand-written document from the `EmbeddedFileTestFile` helper,
whose catalog entries, file specifications, annotations, and pages (objects 3 and up) are written in PDF syntax by the
independent `PdfTestFileBuilder`, with the embedded file streams added by the helper (stored plain, or compressed with
`PdfStream.Create` and `FlateDecode`), so the entry that produces each expected value is visible in the test and no
PdfKit writer is involved in the structure under test. Expected values are hand-evaluated: the names (a UTF-16 name
written as hexadecimal digits), the dates (`D:20250607080910+02'00'` is 8:09:10 at an offset of two hours), the checksum
(the MD5 digest of `hello world`, an independent constant), and the relationships. The encrypted document is built with
the independent `PdfTestEncryptor`. Damaged and hostile structures are produced directly: a name tree whose kids list
the root and a leaf twice, an associated files array that lists one file 1,001 times, a name tree of 10,001 distinct
files, a specification without `/EF`, with a string, and with an `/EF` that points to a missing object, damaged
parameters, and a name of 5,000 characters. The tests that cut the files and the associated entries at their bounds
check the bound against the internal constants, which the tests of this repository may read. The annotation scan,
portfolio schema, sort key, and collection item bounds are exercised by generated documents too (a page of 1,000,001
annotation entries, a schema of 1,001 fields, a key of 5,000 characters, and a collection item of 101 entries). The
bound of 1,048,576 name tree entries is the bound of `NameTreeReader.ReadAll`, which its own tests prove with small
budgets.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The files of a flat and of a branching name tree are listed in tree order with their names and keys; a file reached
  in the name tree and the catalog's associated files is listed once with both sources.
- A file attachment annotation gives its file with the page index and the annotation of the page; other annotations are
  ignored; the associated files of the catalog and of a page are listed with their relationships.
- The name is the decoded Unicode name, else the plain name, else the tree key; a repeated key lists both files.
- The description, media type, relationship, size, dates, checksum, and collection item are read, and entries that are
  not valid read as absent with one issue each.
- The data is decoded only on request, through the stream's filters, afresh on each call, as an array or a read-only
  stream, within the default or the caller's limit; an invalid limit is refused; the decrypted data of an encrypted
  document is returned; the checksum is verified when it is an MD5 digest and not otherwise.
- The portfolio description is read with its schema in order, its view, its initial document, and its sort keys, and is
  absent without a `/Collection`.
- Cycles, the number of files, the associated files per array, and the length of names are bounded and reported;
  specifications without an embedded stream are skipped and reported; nothing throws for malformed data.
- Files embedded through the builder read back with their name, media type, description, size, dates, verified MD5
  checksum, data, relationship, page, and places; they are listed at once and after saving; they are merged with the
  attachments of a saved file in full and incremental saves, written as a balanced tree beyond 32 files with the objects
  reused; and invalid names and options are refused without a change.

#### Test Scenarios

**PdfEmbeddedFiles_NameTree_FlatAndKids_ListedInOrder**: a tree whose root has two leaves with three files and a flat
tree with one give the files in tree order with their names, keys, name tree source, and stream identifier; `Find` finds
by name and refuses null; nothing is reported. This scenario is tested by
`PdfEmbeddedFiles_NameTree_FlatAndKids_ListedInOrder`.

**PdfEmbeddedFiles_Names_UfPreferredOverF_Decoded**: a specification with both names gives the decoded UTF-16 Unicode
name, one with only `/F` that name, and one with neither its tree key. This scenario is tested by
`PdfEmbeddedFiles_Names_UfPreferredOverF_Decoded`.

**PdfEmbeddedFiles_Annotations_FileAttachment_PageAndAnnotation**: on the second page a text annotation is ignored and a
file attachment gives its file with the annotation source, page index 1, no tree key, the dictionary of the page's own
annotation, its description, and its bytes. This scenario is tested by
`PdfEmbeddedFiles_Annotations_FileAttachment_PageAndAnnotation`.

**PdfEmbeddedFiles_Associated_CatalogAndPage_ListedOnce**: a file in the name tree and the catalog's `/AF` is listed
once with both flags and no page, and a page's associated file is listed with its page index and relationship, in the
documented order. This scenario is tested by `PdfEmbeddedFiles_Associated_CatalogAndPage_ListedOnce`.

**PdfEmbeddedFiles_Properties_DescSizeDatesChecksumMediaRelationship**: a file with every descriptive entry gives its
description, the media type with the escaped slash decoded, the relationship, the stated and stored size, the dates (one
with an offset), the lowercase checksum, the collection item with a string, a number, a name, and a prefixed nested
item, and no issue. This scenario is tested by `PdfEmbeddedFiles_Properties_DescSizeDatesChecksumMediaRelationship`.

**PdfEmbeddedFiles_GetBytes_FlateDecoded**, **PdfEmbeddedFiles_GetBytes_MaxBytesExceeded_Throws** (boundary, error
path), **PdfEmbeddedFiles_OpenRead_ReadsDecodedBytes**: a compressed file decodes to the bytes written, each call into a
new array, and is stored smaller; a limit of 100 refuses a 1,000-byte file with `PdfFormatException`, 2,000 allows it,
and a negative limit and one over the maximum array length are refused; the stream is read-only and seekable and holds
the bytes. These scenarios are tested by the tests of the same names.

**PdfEmbeddedFiles_VerifyCheckSum_MatchesAndMismatches**: matching data gives true, other data under the same checksum
false, a file without a checksum and one with a four-byte checksum null. This scenario is tested by
`PdfEmbeddedFiles_VerifyCheckSum_MatchesAndMismatches`.

**PdfEmbeddedFiles_EncryptedDocument_BytesDecrypted**: in an RC4 encrypted document the name and the data of a file are
the decrypted ones. This scenario is tested by `PdfEmbeddedFiles_EncryptedDocument_BytesDecrypted`.

**PdfEmbeddedFiles_Portfolio_SchemaAndViewRead**: a collection with an initial document, the tile view, three fields
(two ordered, one hidden), a field that is not a dictionary, and a two-key sort gives the schema in order with the
defaults of the entries that are absent, the sort keys, the collection's dictionary, and one issue; a bare collection
has the details view and nothing else. This scenario is tested by `PdfEmbeddedFiles_Portfolio_SchemaAndViewRead`.

**PdfEmbeddedFiles_NoEmbeddedStream_SkippedWithIssue** (error path): a specification without `/EF`, a string, and an
`/EF` that points to a missing object are skipped with one defect each that says why while the good file is listed, and
the snapshot is not truncated. This scenario is tested by `PdfEmbeddedFiles_NoEmbeddedStream_SkippedWithIssue`.

**PdfEmbeddedFiles_NameTreeCycle_Terminates** (error path): kids that list the root and a leaf twice give the file once
without issues. This scenario is tested by `PdfEmbeddedFiles_NameTreeCycle_Terminates`.

**PdfEmbeddedFiles_TooManyEntries_Truncated_LimitIssue**, **PdfEmbeddedFiles_TooManyFiles_ListedUpToLimit** (boundary):
an `/AF` array that lists one file 1,001 times gives the file and one limit issue named `EmbeddedFileAssociated` with
the value 1,000 and the snapshot truncated; a name tree of 10,001 distinct files lists 10,000 and reports the limit
`EmbeddedFiles`. These scenarios are tested by the tests of the same names.

**PdfEmbeddedFiles_NameTree_DeeperThanLimit_ReportsDepthLimitNotEntryLimit** (boundary): a name tree whose file lies 33
levels below the root gives one `LimitReached` issue named `EmbeddedFileTreeDepth` with the value 32 (not
`EmbeddedFileEntries` and not the value 1,048,576), the truncated flag, and no files. This scenario is tested by
`PdfEmbeddedFiles_NameTree_DeeperThanLimit_ReportsDepthLimitNotEntryLimit`.

**PdfEmbeddedFiles_DamagedParams_WarnsAndNull** (error path): a date that cannot be parsed, a date that is a number, a
negative size, and a checksum that is not a string read as absent with one defect each, and the checksum is not
verified. This scenario is tested by `PdfEmbeddedFiles_DamagedParams_WarnsAndNull`.

**PdfEmbeddedFiles_Files_EfOpenWithoutPassword_ListsNoFilesAndReportsLocked** (error path): a document that encrypts
only its embedded file with a crypt filter whose `/AuthEvent` is `/EFOpen`, opened without a password, lists no file and
has one `EmbeddedFileDefect` issue with the code `encryption.password-required` that says the file is encrypted and the
document was opened without a password; the credential is `NotAuthenticated`. This scenario is tested by
`PdfEmbeddedFiles_Files_EfOpenWithoutPassword_ListsNoFilesAndReportsLocked`.

**PdfEmbeddedFiles_Files_EfOpenWithDanglingEntry_ReportsLockedOnlyForTheEncryptedFile** (error path): in the same kind
of document, a second file specification whose `/EF` entry names an object that does not exist is not reported as
locked: only the specification whose stream raised the deferred password condition has the code
`encryption.password-required`, and the other keeps the issue for an embedded file with no stream (external or broken).
This scenario is tested by `PdfEmbeddedFiles_Files_EfOpenWithDanglingEntry_ReportsLockedOnlyForTheEncryptedFile`.

**PdfEmbeddedFiles_Files_EfOpenWithPassword_ReadsPlainBytes**: the same document opened with the user password lists the
file `note.txt` with no issue, returns its plain bytes, and reports the user password credential. This scenario is
tested by `PdfEmbeddedFiles_Files_EfOpenWithPassword_ReadsPlainBytes`.

**PdfEmbeddedFiles_DuplicateKeysAndLongNames_ReportedAndCut** (boundary): a key listed twice with different files lists
both with the shared key and one defect; a name of 5,000 characters is cut to 4,096 with one defect. This scenario is
tested by `PdfEmbeddedFiles_DuplicateKeysAndLongNames_ReportedAndCut`.

**PdfEmbeddedFiles_AnnotationScanBeyondLimit_StoppedAndReported**,
**PdfEmbeddedFiles_PortfolioBounds_FieldsAndKeysCutAndReported**,
**PdfEmbeddedFiles_CollectionItemBeyondLimit_CutAndReported** (boundary): a page that lists 1,000,001 annotation entries
before a file attachment lists no file and reports the limit `EmbeddedFileAnnotationScan` with the snapshot truncated; a
schema of 1,001 fields keeps 1,000 and reports `PortfolioSchemaFields`, and a schema field key and a sort key of 5,000
characters are cut to 4,096 with a defect; a collection item of 101 entries keeps 100 with one defect. These scenarios
are tested by the tests of the same names.

**PdfEmbeddedFiles_NoNames_Empty** (boundary), **PdfEmbeddedFiles_Cached_SameInstance**,
**PdfDocument_EmbeddedFiles_Lazy_EmptyAndCached** (error path): a document that embeds nothing has an empty list that
can be enumerated and indexed only in range, no portfolio, no issues, and no truncation; the snapshot is the same
instance on every access; a created document has an empty one and the member throws `ObjectDisposedException` after
disposal. These scenarios are tested by the tests of the same names.

**PdfEmbeddedFileBuilder_Add_Attachments_RoundTripEveryEntry**: a Markdown source with a media type, a description, two
dates, and the relationship `Source`, a plain binary attachment, and a file with a Unicode name associated with the
second page as `Supplement` are embedded; the reopened document lists them with the name, media type, description, size,
dates (equal instants), a checksum equal to the MD5 digest computed in the test, a verified checksum, the data, the
compressed size below the data size, the relationship, the page index, and the sources `NameTree` and `Associated`; the
raw specification has `/Type /Filespec`, `/F` in ASCII (`Caf_-__.txt`) and `/UF` as the Unicode text, the stream has
`/Type /EmbeddedFile` and `FlateDecode`, the saved bytes contain the media type with its slash escaped as `#2F`, the
catalog and the second page each have one associated file, and nothing is reported. This scenario is tested by
`PdfEmbeddedFileBuilder_Add_Attachments_RoundTripEveryEntry`.

**PdfEmbeddedFileBuilder_Complete_ReadBeforeSave_ListsFilesAndSavesReuseTreeObjects**: 40 files are listed by the
document before any save; a 41st gives a new snapshot with 41 files and the same tree shape, and saving again adds only
the new file's two objects. This scenario is tested by
`PdfEmbeddedFileBuilder_Complete_ReadBeforeSave_ListsFilesAndSavesReuseTreeObjects`.

**PdfEmbeddedFileBuilder_Complete_FailedMerge_RetriedByNextSave** (error path): a file is added over an existing tree
with more pairs than the reader follows; the save throws `InvalidOperationException`, and after the tree is removed the
next save writes the file. This scenario is tested by `PdfEmbeddedFileBuilder_Complete_FailedMerge_RetriedByNextSave`.

**PdfEmbeddedFileBuilder_Add_ManyFiles_BalancedTreeAllListed** (boundary): 70 files are written as a root of `/Kids`,
all are listed with their data, and nothing is reported. This scenario is tested by
`PdfEmbeddedFileBuilder_Add_ManyFiles_BalancedTreeAllListed`.

**PdfEmbeddedFileBuilder_Complete_ExistingAttachments_MergedInFullAndIncrementalSaves**: a saved file with the
associated attachment `old.txt` gets an associated XML schema file and a plain attachment, in a full save and in an
incremental update; both results list the three files with their relationships and data, have two entries in the
catalog's associated files, and report nothing, and the update starts with the original bytes. This scenario is tested
by `PdfEmbeddedFileBuilder_Complete_ExistingAttachments_MergedInFullAndIncrementalSaves`.

**PdfEmbeddedFileBuilder_Complete_SavedRepeatedly_EachFileListedOnce**: a file is added to a saved document and saved,
another is added and saved again, in a full and an incremental variant; the result lists `old.txt`, `one.txt`, and
`two.txt` once each and reports nothing. This scenario is tested by
`PdfEmbeddedFileBuilder_Complete_SavedRepeatedly_EachFileListedOnce`.

**PdfEmbeddedFileBuilder_Add_ExistingFilesAtLimit_Refused** (boundary, error path): a saved document with 10,000
attachments refuses a new file through a new builder with `InvalidOperationException` before any stream or
specification object is created, and still lists 10,000 files. This scenario is tested by
`PdfEmbeddedFileBuilder_Add_ExistingFilesAtLimit_Refused`.

**PdfEmbeddedFileBuilder_Add_ExistingFilesBelowLimit_CountedWithAddedFiles** (boundary): in a saved document with 9,998
attachments two files (with a save between them) are accepted and a third is refused; the saved result lists exactly
10,000 files once each and reports nothing. This scenario is tested by
`PdfEmbeddedFileBuilder_Add_ExistingFilesBelowLimit_CountedWithAddedFiles`.

**PdfEmbeddedFileBuilder_Add_EmptyAndIncompressibleData_RoundTrip** (boundary): an empty file and 300 KiB of
pseudo-random bytes read back with sizes 0 and 307,200, the same data, and verified checksums. This scenario is tested
by `PdfEmbeddedFileBuilder_Add_EmptyAndIncompressibleData_RoundTrip`.

**PdfEmbeddedFileBuilder_Add_Relationships_WrittenAsStandardNames**: one file for each of the eight relationships is
read back with the name of the standard, the catalog lists all eight as associated files, and a builder that is obtained
and never used leaves no names dictionary and no associated files. This scenario is tested by
`PdfEmbeddedFileBuilder_Add_Relationships_WrittenAsStandardNames`.

**PdfEmbeddedFileBuilder_Add_InvalidArguments_Throw** (error path): a name that is already an attachment (also when it
is in a saved file), a null, empty, control-character, and 4,097-character name, seven media types that are not
`type/subtype`, a description of 65,537 characters, an undefined relationship, a page association without a
relationship, and a page of another document are refused with the documented exceptions, nothing is added (one file, no
associated files), and the builder of a disposed document throws `ObjectDisposedException`. This scenario is tested by
`PdfEmbeddedFileBuilder_Add_InvalidArguments_Throw`.

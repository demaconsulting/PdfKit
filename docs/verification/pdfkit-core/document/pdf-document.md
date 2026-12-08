### PdfDocument

#### Verification Approach

The `PdfDocument` unit is verified with unit tests in `Document/PdfDocumentTests.cs`. The document is a facade over
the object store and the page tree, so the tests use real file bytes from the independent `PdfTestFileBuilder` and
the fixtures, and the real store and page tree; nothing is mocked. `PdfRevision` is verified through the revisions
of files whose section offsets the builder records.

#### Test Environment

The file tests write a temporary file under the system temporary folder and delete it; otherwise N/A - standard test
environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every `Open` overload reads the document; the stream is read from its position and left open; the file is
  released; an array and memory are shared without copying; invalid arguments and a missing file are reported.
- Header and catalog versions combine as specified; a catalog version that cannot be loaded is ignored; junk before
  the header is tolerated; data without a valid header is refused with `PdfFormatException`.
- Revisions match the builder's offsets and kinds; a repaired document has none.
- Objects, references, typed resolution, and cycles behave as specified; pages and information are cached.
- Every member throws `ObjectDisposedException` after disposal.

#### Test Scenarios

**PdfDocument_Open_Stream_ReadsFromPositionAndLeavesStreamOpen**: a file after a consumed prefix is read from the
stream's position, and the stream remains usable. This scenario is tested by
`PdfDocument_Open_Stream_ReadsFromPositionAndLeavesStreamOpen`.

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

**PdfDocument_Open_MissingOrInvalidHeader_ThrowsPdfFormatException** (error path): empty data, another format, and
headers without a valid version are refused. This scenario is tested by
`PdfDocument_Open_MissingOrInvalidHeader_ThrowsPdfFormatException`.

**PdfDocument_TrailerAndCatalog_Read_ReturnDictionaries**: the trailer names the catalog, which is the cached first
object. This scenario is tested by `PdfDocument_TrailerAndCatalog_Read_ReturnDictionaries`.

**PdfDocument_Revisions_IncrementalUpdates_DescribesEachRevision**: a classic original, a cross-reference stream
update, and a hybrid update give three revisions with the builder's offsets, kinds, hybrid offset, end offsets, and
`/Prev` links. This scenario is tested by `PdfDocument_Revisions_IncrementalUpdates_DescribesEachRevision`.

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

**PdfDocument_Dispose_Members_ThrowObjectDisposedException** (error path): after two calls to `Dispose`, every member
throws. This scenario is tested by `PdfDocument_Dispose_Members_ThrowObjectDisposedException`.

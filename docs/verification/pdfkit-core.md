# System Verification Design

This document describes the system-level verification strategy for PdfKitCore, the
`DemaConsulting.PdfKit.Core` library.

## Verification Approach

The PdfKitCore system is verified through system-level tests that exercise the library as a whole from the
perspective of a consumer. Each test uses only the public API: it opens a complete PDF file with `PdfDocument.Open`
and asserts on what the document, its pages, its information, and its objects report, or on the exception thrown.
The tests make no assumptions about internal implementation details, and no mocking or stubbing is used: the entire
integrated system (Document, Objects, Parsing, Filters, and Security subsystems and the PdfException unit) is
exercised as a real caller would use it.

System tests reside in `PdfKitCoreTests.cs` within the `DemaConsulting.PdfKit.Core.Tests` project. Their input files
are:

- **Hand-authored fixtures** imported from the CanvasNet test suite (same owner, MIT; see `Fixtures/README.md`):
  classic, cross-reference stream, hybrid, and object-stream files, damaged files, page trees, and filtered content.
- **pypdf fixtures**: seven encrypted files generated with Python pypdf, a separate implementation, covering the
  Standard security handler revisions 2 to 6; they are cross-implementation evidence for decryption.
- **Built files**: files written by the independent `PdfTestFileBuilder` test helper for incremental updates,
  versions, object model content, resources, document information, and image streams.

Robustness is verified by opening every truncation of three fixtures and requiring that only PDF exceptions occur,
and by timeouts on the tests whose input could make a careless reader loop.

## Test Environment

- **Framework**: xUnit v3 running on Microsoft.Testing.Platform under the .NET SDK
- **Execution**: `dotnet test` invoked by `build.ps1` and the CI pipeline, on every target framework (`net8.0` to
  `net11.0`) and on Windows, Linux, and macOS
- **Dependencies**: No external services, databases, or network access required
- **Files**: The fixtures are embedded resources of the test assembly; the file path test writes a temporary file
  under the system temporary folder and deletes it
- **Isolation**: Each test opens its own documents; no shared state between tests

## Acceptance Criteria

A system-level test run passes when every scenario below passes on every target framework and platform without an
exception beyond those explicitly asserted. Any unexpected exception, wrong exception type, wrong value, or exceeded
timeout constitutes a failure.

## Test Scenarios

### Opening: From a Byte Array

**Test**: `PdfKitCore_Open_ByteArray_ReportsPageCount`

Opens the classic single-page fixture from a byte array and asserts one page. This test is also the platform evidence
for every operating system and runtime.

### Opening: From a Stream

**Test**: `PdfKitCore_Open_Stream_ReadsDocumentAndLeavesStreamOpen`

Opens the three-page fixture from a memory stream, disposes the document, and asserts three pages and that the stream
is still open and readable by its owner.

### Opening: From a File Path

**Test**: `PdfKitCore_Open_FilePath_ReadsDocumentWithoutLockingFile`

Opens a temporary copy of the two-content-stream fixture by path, overwrites the file while the document is open, and
asserts that the document still reads its content from memory.

### Opening: From Shared Memory

**Test**: `PdfKitCore_Open_ReadOnlyMemory_SharesBuffer`

Opens two documents over one `ReadOnlyMemory<byte>` holding the object-stream fixture and asserts that both read the
compressed page.

### Disposal: Further Use Refused

**Test**: `PdfKitCore_Dispose_OpenDocument_RejectsFurtherUse`

Disposes a document and asserts that document members and page content throw `ObjectDisposedException`.

### Version: Raised by the Catalog

**Test**: `PdfKitCore_Version_CatalogVersionInUpdate_RaisesVersion`

Opens a PDF 1.4 file whose incremental update sets the catalog version to 1.7 and asserts both versions.

### Object Model: Typed Objects and References

**Test**: `PdfKitCore_ObjectModel_CatalogEntries_ResolveToTypedObjects`

Resolves a dictionary of every object type reached from the catalog, follows its reference, and asserts each type and
value.

### Text Strings: Every Encoding

**Test**: `PdfKitCore_TextStrings_InfoEncodings_DecodesText`

Reads UTF-16, UTF-8, and PDFDocEncoding information strings and asserts the decoded text.

### Cross-Reference: Every Section Kind

**Test**: `PdfKitCore_CrossReference_SectionKinds_OpensWithoutRepair`

Opens the classic, cross-reference stream, and hybrid fixtures and asserts one page each, without repair.

### Incremental Updates: Newest Version

**Test**: `PdfKitCore_IncrementalUpdates_ChangedTitle_ReadsNewestVersion`

Opens a file whose title object is replaced by two updates, the second with a cross-reference stream, and asserts
the newest title.

### Revisions: Offsets of Each Revision

**Test**: `PdfKitCore_Revisions_UpdatedFile_ReportsEachRevision`

Opens a file with an original and two updates and asserts the cross-reference offsets, end offsets, and kinds that
the builder recorded.

### Object Streams: Compressed Page

**Test**: `PdfKitCore_ObjectStreams_CompressedPage_ReadsPage`

Opens the object-stream fixture and asserts the compressed page dictionary and its identifier.

### Repair: Damaged Files

**Test**: `PdfKitCore_Repair_DamagedFiles_OpensAsRepaired`

Opens the fixtures without cross-reference data, with stream noise, and with a compressed page and no
cross-reference data, and asserts that each is repaired with one page.

### Stream Decoding: Filtered Content

**Test**: `PdfKitCore_StreamDecoding_FilteredContent_DecodesContent`

Decodes the page content of the ASCII85, ASCIIHex, LZW, and RunLength fixtures and asserts the filled rectangle.

### Image Filters: Passed Through

**Test**: `PdfKitCore_ImageFilterPassThrough_JpegImage_ReturnsUndecodedImageData`

Decodes an image stream with an ASCIIHex then DCT filter chain and asserts the JPEG bytes, the remaining DCT filter,
and that full decoding is refused with `PdfUnsupportedFeatureException`.

### Decryption: User Password

**Test**: `PdfKitCore_Decryption_UserPassword_DecryptsContentAndInfo`

Opens each of the seven pypdf fixtures with its user password (none for the empty password) and asserts encryption,
the plain content, and the producer.

### Decryption: Owner Password

**Test**: `PdfKitCore_Decryption_OwnerPassword_DecryptsContent`

Opens each of the seven pypdf fixtures with the owner password and asserts the plain content.

### Wrong Password

**Test**: `PdfKitCore_WrongPassword_EncryptedFile_ThrowsPdfPasswordException`

Opens an AES-128 fixture with a wrong password and without a password, and asserts `PdfPasswordException`, which is a
`PdfException`.

### Unsupported Encryption

**Test**: `PdfKitCore_UnsupportedEncryption_PublicKeyHandler_ThrowsPdfUnsupportedFeatureException`

Opens the fixture encrypted for the public-key handler and asserts `PdfUnsupportedFeatureException`.

### Pages: Document Order

**Test**: `PdfKitCore_Pages_MultiPageDocument_ListsPagesInOrder`

Lists the three pages of the mixed fixture and asserts their indexes and object numbers.

### Page Geometry: Inherited and Own Values

**Test**: `PdfKitCore_PageGeometry_InheritedAndOwnValues_ReportsEffectiveGeometry`

Asserts the own and inherited media boxes, the crop box, and the rotations of the three pages.

### Page Resources: Inherited Resources

**Test**: `PdfKitCore_PageResources_InheritedResources_ReportsResources`

Reads a font through the resources a page inherits from its page tree and asserts its base font.

### Page Content: Joined Streams

**Test**: `PdfKitCore_PageContent_ContentsArray_JoinsStreams`

Asserts that two content streams are joined with a line feed and that a page without contents is empty.

### Document Information: Every Entry

**Test**: `PdfKitCore_DocumentInfo_InfoDictionary_ReportsEntries`

Reads an information dictionary with every standard entry and asserts the six texts and the two dates with offsets.

### Malformed Input: Not a Document

**Test**: `PdfKitCore_MalformedInput_NotADocument_ThrowsPdfFormatException`

Opens empty data, a text file, a header with only an end marker, and a truncated catalog, and asserts
`PdfFormatException`.

### Malformed Input: Truncated Files

**Test**: `PdfKitCore_MalformedInput_TruncatedFiles_ThrowOnlyPdfExceptions`

Opens every truncation of the hybrid, object-stream, and AES-128 fixtures, reads the information, pages, and content
of whatever opens, and asserts that no exception other than a `PdfException` occurs, within the timeout.

### Malformed Input: Cyclic Page Tree

**Test**: `PdfKitCore_MalformedInput_CyclicPageTree_ReturnsWithoutHanging`

Counts the pages of the cyclic page tree fixture within the timeout and asserts zero.

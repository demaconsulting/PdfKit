# System Verification Design

This document describes the system-level verification strategy for PdfKitCore, the
`DemaConsulting.PdfKit.Core` library.

## Verification Approach

The PdfKitCore system is verified through system-level tests that exercise the library as a whole from the perspective
of a consumer. Each test uses only the public API: it opens a complete PDF file with `PdfDocument.Open`, or creates one
with `PdfDocument.Create`, edits and saves it where the scenario requires, and asserts on what the document, its pages,
its information, and its objects report, or on the exception thrown. Saved output is verified by opening it again with
the library's own reader: the reading scenarios below establish that reader against independent fixtures, so a value
that reads back equal was written correctly. The tests make no assumptions about internal implementation details, and no
mocking or stubbing is used: the entire integrated system (Document, Objects, Parsing, Filters, Security, Writing,
Fonts, Images, Content, Interpretation, Extraction, Structure, and StructureWriting subsystems and the PdfException
unit) is exercised as a real caller would use it.

System tests reside in `PdfKitCoreTests.cs` within the `DemaConsulting.PdfKit.Core.Tests` project. Their input files
are:

- **Hand-authored fixtures** imported from the CanvasNet test suite (same owner, MIT; see `Fixtures/README.md`):
  classic, cross-reference stream, hybrid, and object-stream files, damaged files, page trees, and filtered content.
- **pypdf fixtures**: seven encrypted files generated with Python pypdf, a separate implementation, covering the
  Standard security handler revisions 2 to 6; they are cross-implementation evidence for decryption.
- **Built files**: files written by the independent `PdfTestFileBuilder` test helper for incremental updates,
  versions, object model content, resources, document information, and image streams.
- **Generated images**: JPEG marker streams from the `TestJpegBuilder` test helper and PNG files from the
  independent `TestPngWriter` test helper, which has its own CRC-32, Adam7 pass extraction, and row filters, and
  extracts with its own chunk walk the PNG image data expected to be embedded. Embedded PNG image data is decoded
  again through the library's reading filters (Flate and the PNG predictors) and compared with the samples written.
- **Built content**: documents created and drawn with the content builder, saved, and reopened; their decoded content
  streams are compared with the exact operator text, and their resources and font, image, and form dictionaries are
  read back through the object model.
- **Font fixtures**: the unmodified OFL fonts Open Sans Regular (TrueType outlines) and Source Sans 3 Regular (CFF
  outlines), a two-face collection assembled from them at run time, and synthetic fonts from the `SyntheticFontBuilder`
  test helper for kerning, embedding permissions, and malformed data. The embedded-font tests reside in
  `PdfKitCoreTests.EmbeddedFonts.cs`. Saved font programs are checked with the independent `SfntTestReader` (table and
  file checksums, glyph count, and glyph lengths) and, for whole fonts, read back with `PdfEmbeddedFont.Load`; saved
  ToUnicode maps are parsed with the independent `ToUnicodeTestParser`, and the string operands of the content are
  read with a parser in the test, so the drawn text is reconstructed without the library's code.
- **Content operations**: documents built and saved with the content builder, and files with malformed content from
  `PdfTestFileBuilder`, are read back as content operations; the tests reside in `PdfKitCoreTests.Extraction.cs` and
  compare operations value by value (operator, operand types, and values) with the `ContentOperationText` test helper.
- **Font decoding**: documents built and saved with the content builder, and a hand-written file from
  `PdfTestFileBuilder`, have their page fonts loaded with `PdfDocumentFont` and their shown strings decoded through the
  page's own content operations; the expected text is the text written, and the tests reside in
  `PdfKitCoreTests.Extraction.cs`.
- **Content interpretation**: a hand-written file from `PdfTestFileBuilder` with a form, a Type 3 font, optional
  content, and an inline image, a document built and saved with the content builder and edited with a custom operator,
  and a hand-written hostile file (deeply nested and fanned-out forms, deep nesting of states and marked content, and a
  self-showing Type 3 glyph) are interpreted into a recording device or an application-style device; expected
  positions are computed by hand from ISO 32000-2 §8 and §9. The tests reside in `PdfKitCoreTests.Extraction.cs`.
- **Extraction**: documents built and saved with the content builder (standard fonts, embedded TrueType and CFF subsets,
  a shaped glyph run, a marked replacement-text span, PNG, pixel, and JPEG images, and cropped and rotated pages) and
  the ten CanvasNet extraction fixtures under `Fixtures/canvasnet/` (files of another producer, MIT, see
  `Fixtures/README.md`) are extracted with the text and image extractors; expected text is the text written or shown,
  and expected positions and display-space bounds are computed by hand from the fonts' widths and the page geometry. The
  tests reside in `PdfKitCoreTests.Extraction.cs`. Their results were also compared by hand with PyMuPDF, pdfplumber,
  and pypdf outside the suite (identical text; identical horizontal positions; vertical extents differ only by each
  tool's choice of font ascent and descent). The extraction diagnostics scenario extracts a hand-written damaged page
  and the cancellation scenario uses a token that is cancelled before the call, so neither depends on timing; the
  deterministic cancellation of a run in progress is verified by the unit and subsystem tests.
- **Metadata and annotations**: XMP metadata in a hand-written cross-reference stream file and set on built documents
  (saved in full and incrementally), and annotations and links added as low-level objects (the writer of review
  annotations has its own scenario below) to built documents with text, saved, and reopened; expected values are the
  entries written, the page indexes of the targets, and display rectangles compared with the extracted letters. The
  tests reside in `PdfKitCoreTests.Annotations.cs`.
- **Review annotations**: a tagged, PDF/UA-identified one-page document with a paragraph in an embedded font, to which a
  note with a popup, a reply, free text, and the four text markups are added through the public page methods, saved,
  and reopened; expected values are the entries written, the word the markups mark (taken from the saved text), and the
  empty report of the PDF/UA checker. The test resides in `PdfKitCoreTests.ReviewAnnotations.cs`.
- **Optional content, clips, and hidden content**: hand-written one-page files from the `OptionalContentTestFile` helper
  (written in PDF syntax by the independent `PdfTestFileBuilder`, so each entry is visible in the test), opened with
  `PdfDocument`: a layered file with three layers and two configurations, a page with layers, forms, and images, a page
  with clips, and a page that looks like a scan with an invisible text layer. Expected values are the hand-evaluated
  truth tables of the policies and expressions, the clip bounds computed by hand from the rectangles written, and the
  counts of the glyphs written. The tests reside in `PdfKitCoreTests.OptionalContent.cs`.
- **Forms**: a hand-written two-page application form from the `FormTestFile` helper (written in PDF syntax by the
  independent `PdfTestFileBuilder`, so each entry is visible in the test), opened with `PdfDocument`. Expected values
  are the field names, values, export values, and rectangles written. The test resides in `PdfKitCoreTests.Forms.cs`.
- **Embedded files**: a hand-written file from the `EmbeddedFileTestFile` helper (written in PDF syntax by the
  independent `PdfTestFileBuilder`, so each entry is visible in the test) with a compressed attachment in the name
  tree, opened with `PdfDocument`. Expected values are the name, description, media type, size, and bytes written. The
  test resides in `PdfKitCoreTests.EmbeddedFiles.cs`.
- **Page labels and typed metadata**: hand-written files from the `PageLabelTestFile` and `XmpTestPackets` helpers
  (written in PDF syntax and XML text by the independent `PdfTestFileBuilder`, so each entry is visible in the test),
  opened with `PdfDocument`: a book with Roman front matter and a decimal body, and a PDF/A-2b file with element-form
  metadata. Expected values are the labels and the properties written. The tests reside in
  `PdfKitCoreTests.Metadata.cs`.
- **Outline**: a hand-written three-page file from the `PdfTestFileBuilder` (written in PDF syntax, so each outline
  entry is visible in the test), opened with `PdfDocument`: a chapter with a section under it and a chapter that names a
  destination. Expected values are the titles, levels, and pages written. The test resides in
  `PdfKitCoreTests.Metadata.cs`.
- **Font inventory**: documents made with the content builder (an embedded synthetic font, and Helvetica) and saved, and
  a hand-written file with a Type 3 font from the `FontInventoryTestFile` helper (PDF syntax written by the independent
  `PdfTestFileBuilder`), opened with `PdfDocument`. Expected values are the names, the embedding, and the pages written.
  The test resides in `PdfKitCoreTests.DocumentInspection.cs`.
- **JavaScript inventory**: a document made with PdfKit and saved, and hand-written files from the `JavaScriptTestFile`
  helper (PDF syntax written by the independent `PdfTestFileBuilder`) with an open action script, a form field script,
  and a ring of actions, opened with `PdfDocument`. Expected values are the locations, triggers, field names, and
  sources written. The test resides in `PdfKitCoreTests.DocumentInspection.cs`.
- **Linearization**: linearized files written by the `LinearizedTestFile` helper (a real two-section layout in PDF
  syntax written independently of the PdfKit writer, as a classic table and as cross-reference streams), a document made
  with PdfKit, and the documents saved from the linearized file by PdfKit in full and incrementally, opened with
  `PdfDocument`. Expected values are the validity and the reasons it is lost. The test resides in
  `PdfKitCoreTests.DocumentInspection.cs`.
- **Viewer preferences, page layout, and page mode**: documents made with PdfKit (an outline, the information title, and
  the settings set through `PdfDocument.ViewerPreferences`, `PageMode`, and `PageLayout`; a plain document; and a tagged
  document completed by the structure builder), saved and reopened with `PdfDocument`, and a hand-written file from the
  `ViewerPreferencesTestFile` helper with unusable entries (PDF syntax written by the independent `PdfTestFileBuilder`).
  Expected values are the settings written, the defaults, and the one issue the damaged entry gives. The test resides in
  `PdfKitCoreTests.DocumentInspection.cs`.
- **Annotation appearances and annotation text**: hand-written one-page files from the `AppearanceTestFile` helper
  (written in PDF syntax by the independent `PdfTestFileBuilder`), opened with `PdfDocument`: check boxes in each state,
  a button whose state comes from its field's value, a stamp with a form turned by a quarter turn, and a page with text
  and a filled text field. Expected values are the states, the hand-computed matrices, and the letters, texts, and tags
  written. The tests reside in `PdfKitCoreTests.Forms.cs`.
- **Tagged structure**: tagged documents built and saved with the content builder (marked content with MCIDs, artifacts,
  a form XObject with its own MCIDs, and images), their structure tree added as low-level objects with the
  `TestStructureBuilder` test helper, independent of the structure writer so that the reader is verified on its own, and
  reopened; and hand-written hostile files from the
  `TaggedTestFile` helper (cycles, shared elements, 10,000 levels of nesting, and a role-map cycle). Expected values are
  the elements, types, attributes, and text written. The tests reside in `PdfKitCoreTests.Structure.cs`.
- **Tagged writing**: documents built only with the public API, `PdfDocument.StructureBuilder`, the `Tag` and `Artifact`
  members of the content builder, and `PdfPage.AddLinkAnnotation`, saved, reopened, and read back with the structure
  reader and the logical reading order, so that the round trip is the verification: what the caller says about the
  structure is what the reader returns. Incremental updates are applied to a saved tagged document and compared with
  its original bytes. Expected values are the elements, types, attributes, identifiers, text, artifacts, and keys
  written. The tests reside in `PdfKitCoreTests.StructureWriting.cs`; no hand-written files are needed.
- **Architecture**: the source files of the library (read as text, with no compiler) and the compiled assembly
  (read by reflection). The layering test compares the dependencies between the source folders with the layers and the
  accepted upward dependencies and cycles listed in the test; a checker test runs the same scan on a few generated
  source files with a known back edge and a known cycle; the namespace and tier-mark tests read the public types and
  the attributes of the assembly. The tests reside in `PdfKitCoreTests.Architecture.cs`, with the scan in the
  `FolderDependencyGraph` test helper.
- **Raw object graph**: documents created and saved with the public API, opened again, edited through `Catalog`,
  `Trailer`, `GetObject`, `AddObject`, `SetObject`, and `PdfContentOperation.Serialize`, saved in full and as
  incremental updates, and compared with the original bytes; revisions are cut at their end offset and opened. A table
  resolver of the test helpers stands in for a document where only the resolver contract is verified. The tests reside
  in `PdfKitCoreTests.RawObjectGraph.cs`; no hand-written files are needed.
Robustness is verified by opening every truncation of three fixtures and requiring that only PDF exceptions occur,
and by timeouts on the tests whose input could make a careless reader loop.

## Test Environment

- **Framework**: xUnit v3 running on Microsoft.Testing.Platform under the .NET SDK
- **Execution**: `dotnet test` invoked by `build.ps1` and the CI pipeline, on every target framework (`net10.0` and
  `net11.0`) and on Windows, Linux, and macOS
- **Dependencies**: No external services, databases, or network access required
- **Files**: The fixtures are embedded resources of the test assembly; the file path tests write a temporary file
  in a scratch folder that FileScope's `ScratchDirectory` creates under the system temporary folder and deletes (the
  test project references FileScope for this only; the library does not)
- **Isolation**: Each test opens its own documents; no shared state between tests

## Acceptance Criteria

A system-level test run passes when every scenario below passes on every target framework and platform without an
exception beyond those explicitly asserted. Any unexpected exception, wrong exception type, wrong value, or exceeded
timeout constitutes a failure.

## Test Scenarios

### Opening: From a Byte Array

**Test**: `PdfKitCore_Open_ByteArray_ReportsPageCount`

Opens the classic single-page fixture from a byte array and asserts one page. This test is also the platform evidence
for every operating system and runtime, together with *Saving: Created Document Reopens* below.

### Opening: From a Stream

**Test**: `PdfKitCore_Open_Stream_ReadsDocumentAndLeavesStreamOpen`

Opens the three-page fixture from a memory stream, disposes the document, and asserts three pages and that the stream
is still open and readable by its owner.

### Open: Shared Buffer

**Test**: `PdfKitCore_Open_SharedBuffer_UsesMemoryStreamBufferWithoutCopy`

Opens a growable memory stream twice, copying and sharing, changes a string in the stream's buffer, and asserts that the
copying document kept the original text while the shared document reads the stream's buffer.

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

### Revision Objects: Objects of Each Revision

**Test**: `PdfKitCore_RevisionObjects_UpdatedFile_ListsObjectsPerRevision`

Opens a file with an original and two updates (one adding an object, one rewriting one) and asserts the objects each
revision defines, in object number order.

### Object Streams: Compressed Page

**Test**: `PdfKitCore_ObjectStreams_CompressedPage_ReadsPage`

Opens the object-stream fixture and asserts the compressed page dictionary and its identifier.

### Repair: Damaged Files

**Test**: `PdfKitCore_Repair_DamagedFiles_OpensAsRepaired`

Opens the fixtures without cross-reference data, with stream noise, and with a compressed page and no
cross-reference data, and asserts that each is repaired with one page.

### Repair: Older Trailer Encrypt

**Test**: `PdfKitCore_Repair_OlderTrailerEncrypt_ReadsPlainContent`

Opens the verbatim repro of the issue (no cross-reference data, a first trailer naming `/Encrypt`, a last trailer
without it) and asserts that the document is repaired, is not encrypted, has one page, and returns the content
`10 10 40 40 re f` rather than garbage.

### Repair: Wrong Offsets and a Later Trailer Without Encrypt

**Test**: `PdfKitCore_Repair_WrongOffsetsAndLaterTrailerWithoutEncrypt_ReadsPlainContent`

Opens the verbatim 774-byte repro of the issue (a readable cross-reference table with wrong offsets, a trailer naming
`/Encrypt`, and a bare trailer for the same root after `%%EOF`) and asserts that the document is repaired, is not
encrypted, returns the content `10 10 40 40 re f`, and reports a `ConflictingTrailers` issue.

### Repair: Wrong Offset of the Content and a Later Trailer Without Encrypt

**Test**: `PdfKitCore_Repair_WrongOffsetOfContentAndLaterTrailerWithoutEncrypt_ReadsPlainContent`

Opens the same file with every offset right except the content stream's, so the catalog and the encryption dictionary
load at their offsets, and asserts that the document is still repaired, not encrypted, returns the content
`10 10 40 40 re f` rather than garbage, and reports a `ConflictingTrailers` issue.

### Repair: Unusable Length With a False Endstream

**Test**: `PdfKitCore_Repair_UnusableLengthWithFalseEndstream_KeepsPageContent`

Opens the issue's 396-byte repro with an indirect length that resolves to nothing usable, and the same file with a
direct length beyond the data; in both, object 4 holds a false `endstream` and a decoy `3 0 obj`, and the test asserts
one page with the content `10 10 40 40 re f` and no `ReplacedObject` issue.

### Repair: Glued Endstream After a False Endstream

**Test**: `PdfKitCore_Repair_GluedEndstreamAfterFalseEndstream_KeepsPageContent`

Opens the issue's S3b repro (direct `/Length 9999`, a false `endstream`, a decoy `7 0 obj`, and a real `endstream` glued
to the data (the keyword follows the data with no whitespace between them) and the variant without the decoy object,
where the page content object has a duplicate `/Length` key; asserts one page with the content `10 10 40 40 re f` and no
`ReplacedObject` issue.

### Repair: Long Run of Unclosed Parentheses

**Test**: `PdfKitCore_Repair_LongUnterminatedStringRun_OpensWithPage`

Opens a valid head followed by 200,000 `(` (and, in a second case, 200,000 `(a` pairs) and no cross-reference data and
asserts that the document is repaired with one page and its content; the linear scan work itself is verified by the
`CrossReferenceRepair` unit tests, not by a time limit.

### Repair: Decoy Object Text

**Test**: `PdfKitCore_Repair_DecoyObjectText_KeepsPageContent`

Opens the issue's repro table rows (a header named inside another object, a commented header, nothing appended, and a
`3 0 % c` / `obj` header) and asserts that each keeps one page with the content `10 10 40 40 re f`.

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

### Error Codes

**Test**: `PdfKitCore_ErrorCodes_Failures_CarryStableCodes`

Opens an AES-128 fixture with a wrong password and without one, the public-key fixture, and a file with a header and
nothing to read, and asserts the codes `encryption.password-incorrect`, `encryption.password-required`,
`encryption.unsupported-handler`, and `format.xref-invalid`, the scheme (`Standard`, `/V 4`, `/R 4`) on the password
exceptions, and a feature name on the unsupported-feature exception.

### Unsupported Encryption

**Test**: `PdfKitCore_UnsupportedEncryption_PublicKeyHandler_ThrowsPdfUnsupportedFeatureException`

Opens the fixture encrypted for the public-key handler and asserts `PdfUnsupportedFeatureException`.

### Encryption Details: Algorithm, Permissions, and Credential

**Tests**: `PdfKitCore_EncryptionInfo_EncryptedFixture_ReportsDetails`,
`PdfKitCore_EncryptionInfo_UnencryptedDocument_IsNull`,
`PdfKitCore_EncryptionInfo_PermissionsAndEncryptMetadataFalse_AreReported`, and
`PdfKitCore_EncryptionInfo_DisposedDocument_ThrowsObjectDisposedException`

Opens the pypdf fixtures (RC4-40, RC4-128, AES-128, AES-256 revisions 5 and 6, and the empty user password) with a user,
owner, or empty password and asserts the handler name, algorithm, key length, credential, and encrypted metadata;
asserts null for an unencrypted fixture and a created document; builds documents with chosen permissions and
`/EncryptMetadata false` and asserts the decoded flags, the signed raw value, and the metadata flag; and asserts
`ObjectDisposedException` after disposal.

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

### Lenient Opening: Real-World Defects

**Test**: `PdfKitCore_LenientOpening_RealWorldDefects_OpenWithIssues`

Opens files that have the defects found in real-world documents (a missing header, a header without a minor version,
generation numbers out of range, a trailer root that is not the catalog, a file with only the top of a page tree, and a
direct root dictionary)
and asserts that each has at least one page and a `FileStructureRepaired` issue with the code of its defect.

### Brotli Streams: Page Content and PDF/A

**Test**: `PdfKitCore_BrotliStreams_Document_ReadsPageContentAndFlagsPdfA`

Opens a document whose object stream, cross-reference stream, and page content use `/BrotliDecode`, asserts one page
and the decoded content text, and asserts that the PDF/A check reports a `ForbiddenFilter` issue that names the filter.

### Unreadable Encryption: Pages and Issue

**Test**: `PdfKitCore_UnreadableEncryption_Document_OpensWithIssue`

Opens a file with no cross-reference data whose `/Encrypt` names an object that cannot be parsed (the shape of the
pdf.js file `PDFBOX-4352-0.pdf`) and asserts one page with its width, an `EncryptionUnreadable` error issue with the
code `encryption.unreadable`, a document that is encrypted without details, a `PdfFormatException` when the page content
is read, and a `PdfUnsupportedFeatureException` when the document is saved.

### Embedded File Authentication: EFOpen

**Test**: `PdfKitCore_EmbeddedFileAuthentication_EfOpenDocument_OpensAndLocksFiles`

Opens a document that encrypts only its embedded file with a crypt filter whose `/AuthEvent` is `/EFOpen` (the shape of
the pdf.js file `auth-event-ef-open.pdf`) without a password and asserts one page, the credential
`NotAuthenticated`, no listed file, and an `EmbeddedFileDefect` issue with the code `encryption.password-required`;
opened with the user password, the file is listed and its plain bytes are returned.

### Malformed Input: Truncated Files

**Test**: `PdfKitCore_MalformedInput_TruncatedFiles_ThrowOnlyPdfExceptions`

Opens every truncation of the hybrid, object-stream, and AES-128 fixtures, reads the information, pages, and content
of whatever opens, and asserts that no exception other than a `PdfException` occurs, within the timeout.

### Malformed Input: Cyclic Page Tree

**Test**: `PdfKitCore_MalformedInput_CyclicPageTree_ReturnsWithoutHanging`

Counts the pages of the cyclic page tree fixture within the timeout and asserts zero.

### Document Issues: Damage Reported

**Test**: `PdfKitCore_DocumentIssues_DamagedFiles_ReportedAsIssues`

Opens the cyclic page tree fixture and asserts that its issues contain a page tree cycle; opens a page whose `/Contents`
names a missing object and asserts that it has no issues until the pages are validated, then exactly one invalid page
contents issue naming page 0 and object 9, and that the page's user unit is 2.

### Creating: Empty Document

**Test**: `PdfKitCore_CreateDocument_NewDocument_SavesEmptyDocument`

Creates a document, saves it, opens the result, and asserts zero pages, version 1.7, and no repair.

### Saving: Created Document Reopens

**Test**: `PdfKitCore_Save_CreatedDocument_ReopensWithSamePages`

Creates a document with a Letter page and an A4 page built through the object model, saves it with the default
options (compressed streams), and asserts the media boxes and content after reopening. Because compression uses the
platform's compressor, this test is also the platform evidence for writing on every operating system and runtime.

### Saving: Stream, File, and Array

**Test**: `PdfKitCore_SaveDocument_StreamFileAndArray_ReadBackSameDocument`

Opens the three-page fixture, adds an object referenced from the catalog, saves it to a stream, a temporary file, and
a byte array, and asserts that each copy has the same media boxes, rotations, and added object.

### Serialization: Edge Values

**Test**: `PdfKitCore_SerializeObjects_EdgeValues_ReadBackEqual`

Saves a dictionary holding a name with a space, `#`, `/`, parentheses, and non-ASCII bytes, the largest integer,
literal and hexadecimal strings with parentheses, a backslash, CR, LF, NUL, and high bytes, the reals 1e-7 and 1e20,
and nested containers, and asserts every value after reopening and that the reals are written as `0.0000001` and
`100000000000000000000.0` without exponents.

### Save Formats: Every Combination

**Test**: `PdfKitCore_SaveFormats_AllCombinations_ReadBack`

Saves the two-content-stream fixture with a classic table and with a cross-reference stream, the latter with and
without object streams, each with compression on and off, and asserts the section kind, no repair, and the content.

### Compact Save: Unreachable Objects and Large Numbers

**Test**: `PdfKitCore_CompactSave_UnreachableAndLargeNumbers_WrittenDensely`

Adds an unreachable object and a reachable object numbered 1,000,000, and asserts that the full save numbers its
objects 1 to N without the unreachable one and still resolves the value, while an incremental save keeps number
1,000,000.

### File Identifier: Successive Saves

**Test**: `PdfKitCore_FileIdentifier_SuccessiveSaves_KeepPermanentPart`

Saves a created document, reopens and edits it, saves it in full and incrementally, and asserts that both keep the
first identifier part and change the second.

### Editing Objects: Add, Replace, and Nested Edit

**Test**: `PdfKitCore_EditObjects_AddReplaceAndNestedEdit_Saved`

Replaces the content stream of the LZW fixture, adds an object referenced from the page dictionary, and asserts both
edits after an incremental and a full save.

### Document Information: Set and Remove

**Test**: `PdfKitCore_EditDocumentInfo_AllProperties_Saved`

Sets every information property, including non-Latin text and dates with offsets, removes the keywords, saves, and
asserts every value after reopening.

### Version: Set

**Test**: `PdfKitCore_SetVersion_CreatedDocument_SavedWithVersion`

Sets version 2.0 on a created document and asserts the header and effective versions of the saved file.

### Incremental Save: New Revision

**Test**: `PdfKitCore_IncrementalSave_ChangedDocument_AppendsRevision`

Changes the title of the classic and the cross-reference stream fixtures, adds an object, saves incrementally, and
asserts that the output starts with the original bytes, has one more revision at the reported cross-reference offset
and of the original's kind, shows the edits, and opens without repair.

### Encrypted Documents: Refused Unless Decrypted Copy

**Test**: `PdfKitCore_SaveEncrypted_EncryptedDocument_RefusedUnlessDecryptedCopy`

Asserts that the AES-128 fixture cannot be saved in full or incrementally without a request, and that a requested
decrypted copy opens without a password with the original content.

### Written Positions: Patched Placeholders

**Test**: `PdfKitCore_WrittenPositions_PatchedPlaceholders_ReadBack`

Tracks a zero-filled hexadecimal string and an array of ten-digit integers in an incremental save, asserts the bytes
at their reported positions, overwrites them with values of the same length, and asserts that the patched file opens
without repair and reads the patched values.

### Encoded Streams: Every Encoder

**Test**: `PdfKitCore_EncodeStreams_EncodedContent_DecodesAfterSave`

Creates pages whose content is encoded with FlateDecode, ASCIIHexDecode, ASCII85Decode, and an ASCII85-over-Flate
chain, saves, and asserts that every page decodes to the original content.

### Pages: Insert, Move, and Remove

**Test**: `PdfKitCore_EditPages_InsertMoveRemove_SavedWithEffectiveAttributes`

Moves the only page of a rotated, smaller subtree to the front, inserts an A4 page, removes another page, saves, and
asserts the media boxes and rotations in order, that the emptied subtree was removed, and that the root counts three
pages.

### Page Geometry: Set

**Test**: `PdfKitCore_EditPageGeometry_AllSetters_Saved`

Sets the media box, crop box, and rotation of a new A4 page and asserts them after saving.

### Page Content: Replace and Append

**Test**: `PdfKitCore_EditPageContent_ReplaceAndAppend_Saved`

Replaces the LZW fixture's content, appends to it, saves incrementally, and asserts the joined content.

### Import: Merge Documents

**Test**: `PdfKitCore_ImportPages_MergeDocuments_SharedResourcesCopiedOnce`

Appends the three-page fixture to a created document, imports the two pages of a source that share a font in
separate calls at the front and the end, saves, and asserts five pages in order with their geometry and content and
one shared font.

### Import Features: Outlines, Forms, and Structure Follow Imported and Removed Pages

**Test**: `PdfKitCore_ImportFeatures_OutlinesFormsStructure_FollowImportedAndRemovedPages`

Builds a three-page source with outline items (one leading to each page, one with a child), a form with a text field
on the first page and a radio group on the first and second pages, and tagged content on every page, and a target with
its own outline item, field, and tagged page. Imports the first and second source pages with the default options, saves
and reopens. Asserts that the outline lists the target's own item first, then the imported items with explicit
destinations to the page copies and without the item of the third page; that the form holds the target's field and the
imported fields (a name the target used renamed with a suffix); and that the structure tree holds the target's own
elements and the imported ones, which the reader finds for the imported pages. Removes an imported page, saves and
reopens, and asserts that its outline item, widgets, and structure content are gone and the other pages keep theirs.

### Import Features: Signed Signature Field Imported Empty

**Test**: `PdfKitCore_ImportFeatures_SignedSignatureField_ImportedEmpty`

Imports a page whose widget belongs to a signature field with a value and an appearance into a created document, saves
and reopens. Asserts that the field is in the target's form, still of type `/Sig`, and has neither `/V` nor `/AP`.

### No Crypt Filters: Pages Imported from an Encrypted Document

**Test**: `PdfKitCore_NoCryptFilters_PagesImportedFromEncryptedSource_SavedWithoutCryptFilters`

Builds an AES-128 (version 4) encrypted single-page file whose content streams name crypt filters,
`[/Crypt /FlateDecode]` with `[<</Name /StdCF>> null]` and `/Crypt` with `<</Name /Identity>>`, each once directly
and once through indirect `/Filter` (and `/DecodeParms`) objects, opens it with the
user password, and imports its page into a created document saved in full with a classic table, a created document
saved in full with a cross-reference stream and object streams, and the unencrypted classic fixture saved
incrementally. For each save, asserts that the bytes contain neither `/Crypt` nor `/StdCF`, that the file reopens
unencrypted, and that the imported page's content decodes to the source's content.

### No Crypt Filters: Decrypted Copy with Indirect Filters

**Test**: `PdfKitCore_NoCryptFilters_DecryptedCopyWithIndirectFilters_SavedWithoutCryptFilters`

Opens the same encrypted file (crypt filters named directly and through indirect `/Filter` and `/DecodeParms`
objects) with the user password and writes a decrypted full copy (`RemoveEncryption`). Asserts that the bytes contain
neither `/Crypt`, `/StdCF`, nor `/Encrypt`, that the copy reopens unencrypted, and that its page content equals the
source's content.

### Standard Fonts: All 14 with Names and Metrics

**Test**: `PdfKitCore_StandardFonts_All14_ProvideNamesAndMetrics`

Gets every standard font by name and asserts the 14 PostScript names in order, an ascent above the descent for each
font, and Adobe's values for Helvetica's cap height (718), Times-Roman's x-height (450), Courier-BoldOblique's fixed
pitch, and Helvetica-Oblique's negative italic angle.

### Text Encoding: Text and Symbolic Fonts

**Test**: `PdfKitCore_TextEncoding_TextAndSymbolicFonts_EncodeSubstituteOrReject`

Encodes “Naïve” – €1 in Times-Italic, Ω and α in Symbol, and a scissors dingbat in ZapfDingbats, and asserts their
WinAnsi and built-in codes; asserts that a CJK character becomes a question mark in Helvetica by default and is
rejected with `ArgumentException` when rejection is selected.

### Text Measurement: Helvetica and Times-Roman

**Test**: `PdfKitCore_TextMeasurement_HelveticaAndTimes_MatchAdobeMetrics`

Measures "AVATAR" in Helvetica at 10 points as 40.01 points, and 36.11 points with kerning (the A-V, V-A, A-T, and T-A
pairs of the AFM file), and asserts a Times-Roman line height of 9 points at 10 points.

### Kerning API: All Font Kinds Agree

**Test**: `PdfKitCore_KerningApi_AllFontKinds_AdvancesMeasuredAndDrawnAgree`

Draws "AVATAR To Wave Typography" with kerning in Helvetica, Times-Roman, Courier, Open Sans (no kerning data), and
Source Sans 3 (CFF with `GPOS` kerning), saves and reopens the document, and asserts for these fonts, Symbol, and a
synthetic `kern`-table font that the advances sum to the measured width with and without kerning and that the pair
values sum to their difference; that the pair values of Helvetica (A V −70) and Source Sans 3 (T o −66, by character
and by glyph ID) are as expected and that Courier and Symbol are never kerned; that Courier and Open Sans are written
with `Tj` and the others with `TJ`; that the extracted letters lie one advance apart; and that the extracted text is
the original text for every font, without added spaces.

### Third-Party Notices: Font Data

**Test**: `PdfKitCore_ThirdPartyNotices_FontData_NoticesEmbeddedInLibrary`

Reads and decompresses the embedded resources of the library assembly and asserts that Adobe's AFM notice and the
Adobe Glyph List's copyright and BSD license text are present.

### Compact Font Data: Compressed and Unmodified

**Test**: `PdfKitCore_CompactFontData_EmbeddedData_CompressedAndUnmodified`

Finds the 17 font data resources of the library assembly, asserts that their stored size is at most a third of their
decompressed size, and asserts that the decompressed `Helvetica.afm` and `MustRead.html` have the SHA-256 checksums
recorded in the provenance README when the files were imported.

### JPEG Images: Gray, RGB, and CMYK

**Test**: `PdfKitCore_JpegImages_GrayRgbCmyk_ReportSizeAndColorSpace`

Creates images from a baseline gray JPEG, a progressive RGB JPEG read from a stream, and an Adobe CMYK JPEG, and
asserts their sizes, 8 bits per component, the DeviceGray, DeviceRGB, and DeviceCMYK color spaces, and no alpha.

### PNG Images: Gray, RGB, and Palette Embedded Unchanged

**Test**: `PdfKitCore_PngImages_GrayRgbPalette_EmbeddedUnchangedAndDecodable`

Creates images from a 1-bit gray PNG with a key color, a 16-bit RGB PNG with its data in three chunks, and a 4-bit
palette PNG whose entry 0 is transparent, draws them, saves, and reopens. Asserts each bit depth and color space
(Indexed for the palette PNG) and the color key masks; that each saved image stream holds the PNG image data unchanged
with `/FlateDecode` and `/DecodeParms` (`/Predictor 15`, the samples per pixel, the bit depth, and the width); that the
masks are `[1 1]` on the gray key and `[0 0]` on the palette index; and that decoding each saved stream through the
library's own Flate and PNG predictor reading path gives the samples written.

### PNG Images Needing Decoding: Alpha, Interlace, or Palette Alpha

**Test**: `PdfKitCore_PngImagesNeedingDecoding_AlphaInterlaceOrPaletteAlpha_ThrowUnsupported`

Asserts that an RGBA PNG, a gray-and-alpha PNG, an interlaced gray PNG, and a palette PNG with a half-transparent
entry each throw `PdfUnsupportedFeatureException` with the code of its variant (`image.png-alpha`,
`image.png-interlaced`, or `image.png-palette-transparency`) and a message that names `FromPixels`, and that the
documented fallback,
the RGBA PNG's known samples passed as an RGB buffer with a separate alpha buffer, gives an 8-bit RGB image with
alpha.

### Pixel Images: Gray, RGB, and RGBA

**Test**: `PdfKitCore_PixelImages_GrayRgbRgba_ReportColorSpaceAndAlpha`

Creates images from 2 × 2 Gray8, Rgb24, opaque Rgba32, and translucent Rgba32 buffers, and from a Gray8 buffer with
a translucent separate alpha buffer and an Rgb24 buffer with an opaque one, and asserts 8 bits per component,
DeviceGray or DeviceRGB, and alpha for the translucent buffers only.

### JPEG 2000 Images: JP2 Files and Codestreams

**Test**: `PdfKitCore_Jpeg2000Images_Jp2AndCodestream_ReportHeaderAndAlpha`

Creates images from a gray JP2 file, an RGB JP2 file with a declared alpha channel read from a stream, and a 10-bit CMYK
codestream, and asserts their sizes, depths, DeviceGray, DeviceRGB, and DeviceCMYK color spaces, and alpha for the
second only; a two-component codestream throws `PdfUnsupportedFeatureException` with `image.jpeg2000-unsupported`.

### TIFF Images: CCITT Group 3 and Group 4

**Test**: `PdfKitCore_TiffImages_CcittGroup3And4_EmbedStripsWithDecodeParameters`

Creates images from a big-endian Group 4 TIFF file and a Group 3 file with fill bits, draws them, saves and reopens the
document, and asserts bilevel DeviceGray images over the unchanged strips with the `CCITTFaxDecode` filter and the
decode parameters of the tags (`/K -1` and `/Columns`; `/EncodedByteAlign true`); a PackBits TIFF throws
`PdfUnsupportedFeatureException` with `image.tiff-unsupported`.

### Export Images: Files With Unchanged Data

**Test**: `PdfKitCore_ExportImages_EmbeddedImages_FilesWithUnchangedData`

Builds a document with a PNG, a JPEG, a JPEG 2000 file, a CCITT TIFF file, and a pixel image, saves and reopens it, and
exports every image: the first four become `.png`, `.jpg`, `.jp2`, and `.tif` files whose compressed data (the `IDAT`
payload, the JPEG and JP2 file, and the TIFF strip) is identical to the original's, and the pixel image is refused with
`export.needs-decode`.

### Invalid Images: Corrupt or Unsupported Data

**Test**: `PdfKitCore_InvalidImages_CorruptOrUnsupported_ThrowDocumentedExceptions`

Asserts that a PNG with a damaged CRC throws `PdfFormatException` with an offset, a JPEG cut off before its scan
throws `PdfFormatException`, a lossless JPEG throws `PdfUnsupportedFeatureException`, and a pixel buffer of the
wrong length throws `ArgumentException`.

### Draw Graphics: Shapes and Colors

**Test**: `PdfKitCore_DrawGraphics_ShapesAndColors_SavedAndReopened`

Draws on a new page a clip, a translated and rotated coordinate system, every line parameter, an RGB-stroked rounded
rectangle, a CMYK ellipse, and a gray path of a line and a curve, then saves and reopens the document. Asserts that the
decoded content starts with the exact clip, transformation, and line operators and contains the closing of the rounded
rectangle, the ellipse's first point, and the filled and stroked path.

### Draw Graphics: Appended to an Existing Page

**Test**: `PdfKitCore_DrawGraphics_AppendToExistingPage_IsolatedAndSavedIncrementally`

Appends a red and then a blue rectangle to the page of a fixture whose content is LZW-encoded and saves
incrementally. Asserts that the content reads `q`, the original content, `Q`, and each rectangle's operators in its own
`q` … `Q`, so the second append did not wrap the content again.

### Draw Text: Standard Fonts with Kerning

**Test**: `PdfKitCore_DrawText_StandardFontsKerned_SavedWithFontDictionaries`

Shows kerned Helvetica text with a euro sign, Times-BoldItalic text with an accented letter, Symbol Greek letters and
a less-or-equal sign, and ZapfDingbats symbols, then saves and reopens. Asserts the TJ array with Adobe's kerning values
(70, 80, 120, 120), the WinAnsi, Symbol, and ZapfDingbats codes in the content, and font dictionaries of subtype Type1
with the PostScript names and `/Encoding /WinAnsiEncoding` for the text fonts only.

### Draw Images: JPEG, PNG, and Pixels

**Test**: `PdfKitCore_DrawImages_JpegPngAndPixels_SavedAsImageXObjects`

Places a JPEG, a 2-bit palette PNG whose entry 0 is transparent, and a translucent RGBA pixel buffer in rectangles
and saves. Asserts the `q cm Do Q` placements, the JPEG XObject's original bytes with `/DCTDecode`, the PNG XObject's
Indexed color space, unchanged image data, color key mask on index 0, and palette indices when decoded, and the pixel
XObject's RGB samples and DeviceGray soft mask holding the alpha.

### Content Resources: Shared Across Pages and Existing Names

**Test**: `PdfKitCore_ContentResources_SharedAcrossPagesAndExistingNames_SavedOnce`

Draws the same font, image, and graphics state on a page of an opened file that already uses `/F1` and `/Im1`, and on
two new pages, then saves. Asserts that the existing page gained `/F2` and `/Im2` and kept its own resources, and that
the new pages name the same font, image, and graphics state objects as `/F1`, `/Im1`, and `/GS1`.

### Transparency: Opacity, Blend Mode, and Group

**Test**: `PdfKitCore_Transparency_OpacityBlendModeAndGroup_Saved`

Draws an isolated RGB transparency group form under a graphics state with fill opacity 0.25, stroke opacity 0.75, and
the Multiply blend mode, then saves. Asserts the content and the saved `/ExtGState` and `/Group` dictionaries.

### Draw Soft Masks: Alpha, Luminosity, and None Read Back, Shared, Checked for PDF/A

**Tests**: `PdfKitCore_DrawSoftMasks_AlphaLuminosityAndNone_RoundTripReportsSoftMasks`,
`PdfKitCore_DrawSoftMasks_MaskOnTwoPages_OneGroupFormPerDocument`,
`PdfKitCore_DrawSoftMasks_PdfA_SoftMaskAllowedInPart2And3AndFlaggedInPart1`,
`PdfKitCore_DrawSoftMasks_UntaggedDrawingRefused_MaskGroupNotGuarded`,
`PdfKitCore_DrawSoftMasks_MisuseRefused_PageUnchanged`, and
`PdfKitCore_DrawSoftMasks_FailedGroupCallback_LeavesNothingInIncrementalSave` (in `PdfKitCoreTests.Shading.cs`)

The first test fills a square under an alpha mask whose group paints a circle, under a luminosity mask in DeviceRGB with
a white backdrop on a translated coordinate system, after the clearing mask, and after the `Q` that ends a mask; saves
and reopens; and runs the page and the mask groups through `PdfContentInterpreter`. It asserts the subtype, the
transform (the translation of the state that applied the mask), and the backdrop `1 1 1` of each mask, null where no
mask is in effect, the isolated transparency groups with `/CS` for the luminosity mask only, and, running each group
form, the circle (bounds 10 to 90) and the filled square with the callback's color. The second applies one mask on two
pages and asserts the callback ran once and both pages' masks refer to the same group object. The third builds PDF/A-1,
PDF/A-2, and PDF/A-3 documents with masks and asserts that `PdfAChecker` reports nothing for parts 2 and 3 and, for part
1, one `ForbiddenFeature` issue for the graphics state soft mask and one for the transparency group, and nothing for a
PDF/A-1 document that only clears the mask. The fourth refuses untagged page drawing in a document with the throwing
handling while a mask group fills a shape without being refused, and the fifth asserts that a null state, a failing
callback, and a state in a path are refused and leave the page with only the calls that worked. The sixth opens a saved
document from bytes, applies a mask whose group draws an image and a shading and then throws, and asserts that an
incremental save writes neither the image nor the shading (it is as long as the save of a control document that never
saw the call), that a retry with a mask that works succeeds, and that the full save opens with its `/ExtGState`.

### Draw Gradients: Axial, Radial, Fill and Stroke Colors, Stop Opacity Read Back, Checked for PDF/A and PDF/UA

**Tests**: `PdfKitCore_DrawGradients_AxialAndRadial_RoundTripReportsShadingEvents`,
`PdfKitCore_DrawGradients_FillAndStrokeShading_RoundTripReportsPatternColorSpaceAndShadingPattern`,
`PdfKitCore_DrawGradients_StopOpacity_RoundTripReportsLuminositySoftMaskWithGrayShadingGroup`,
`PdfKitCore_DrawGradients_PdfA_StopOpacityAllowedInPart2And3AndFlaggedInPart1`,
`PdfKitCore_DrawGradients_PdfUa_ArtifactAndTaggedScopes_NoUntaggedIssues`,
`PdfKitCore_DrawGradients_SavedTwice_ReopenedDocumentParsesPaintContent`, and
`PdfKitCore_DrawGradients_MisuseRefused_PageUnchanged` (in `PdfKitCoreTests.Shading.cs`)

The first test paints a three-stop axial gradient that does not extend at its start and a gray radial gradient, each
clipped to a rectangle, then saves, reopens, and runs the page through `PdfContentInterpreter`. It asserts the two
shading events (resource names, shading types, color spaces, coordinates, and extension) and, loading the written
functions with `PdfFunction` and evaluating them, the stop colors and the interpolation. The second sets a shading as
fill and stroke color with a matrix and asserts the pattern color space of both colors, the shared pattern
dictionary (type 2, matrix, shading), and the plain color of a later fill. The third paints a gradient that fades out
and asserts the luminosity soft mask of the shading event, a group whose gray shading has the same axis and a function
that gives the opacities, and no mask for the path painted afterwards. The fourth builds PDF/A-1, PDF/A-2, and PDF/A-3
documents with gradients and asserts that `PdfAChecker` reports nothing for parts 2 and 3 and for the opaque PDF/A-1
document (also with pattern colors), and for the PDF/A-1 document with stop opacity one `ForbiddenFeature` issue for the
graphics state soft mask and one for the transparency group. The fifth paints gradients in an artifact and in a tagged
figure of a document that refuses untagged drawing and asserts that the shading events are inside the artifact and the
marked content with an MCID, and that the PDF/UA checker reports no untagged content. The sixth saves a document twice
and asserts equal sizes and the same shading events after reopening, and the seventh asserts that a null shading,
stop opacity as a color, and a shading in a path are refused and leave the page with only the calls that worked.

### Draw Patterns: Tiling Patterns Read Back, Nested Resources, Checked for PDF/A and PDF/UA

**Tests**: `PdfKitCore_DrawPatterns_TilingFill_RoundTripReportsTilingPatternStream`,
`PdfKitCore_DrawPatterns_CellWithGradientMaskAndNestedPattern_RoundTripResolvesResources`,
`PdfKitCore_DrawPatterns_PdfA_AllowedInEveryPart`,
`PdfKitCore_DrawPatterns_PdfUa_ArtifactAndTaggedScopes_NoUntaggedIssues`,
`PdfKitCore_DrawPatterns_MisuseRefused_PageUnchanged`, and
`PdfKitCore_DrawPatterns_FailedCellCallback_LeavesNothingInIncrementalOrFullSave` (in `PdfKitCoreTests.Shading.cs`)

The first test fills and strokes a rectangle with a pattern that has steps and a matrix, placed by a translation, saves,
reopens, and runs the page through `PdfContentInterpreter`. It asserts the pattern color space of both colors, the one
pattern stream they share (type 1, paint type 1, tiling type 1, bounding box, steps, the matrix of the pattern followed
by the translation, and the resources), the plain color of a later fill, and, running the cell as a form, the rectangle
the callback drew. The second uses a cell that clips a gradient with stop opacity, fills under a soft mask, and fills
with another pattern, and asserts that the cell's own resources (not the page's) hold the shading, the graphics state,
and the nested pattern and that running the cell reports the shading event, the mask, and the nested pattern color. The
third builds PDF/A-1, PDF/A-2, and PDF/A-3 documents with a hatch and dots that have a gradient in the cell and asserts
that `PdfAChecker` reports nothing for any part. The fourth paints with a pattern in an artifact and in a tagged figure
of a document that refuses untagged drawing, asserts that painting outside both is refused after choosing the pattern is
not, that the paths are inside the artifact and the marked content with an MCID, and that the PDF/UA checker reports no
untagged content. The fifth asserts that a null pattern, a pattern in a path, and a cell that uses its own pattern are
refused and leave the page with only the calls that worked and no pattern resources. The sixth opens a saved document
from bytes, fills with a pattern whose cell draws an image and a shading and then throws, and asserts that an
incremental save writes neither (it is as long as the save of a control document that never saw the call), that a retry
with a cell that works is written, and that the full save, which has a gap in the object numbers, opens with the pattern
in the resources of its page.

### Marked Content: Tags, Properties, and MCIDs

**Test**: `PdfKitCore_MarkedContent_TagsPropertiesAndMcid_Saved`

Marks a rectangle as an artifact with a property list, and text with an MCID and with a tag, then saves. Asserts the
exact `BDC`, `BMC`, and `EMC` sequences in the decoded content.

### Form XObjects: One Form on Two Pages

**Test**: `PdfKitCore_FormXObjects_FormOnTwoPages_SavedOnceWithResources`

Draws a scaled form with an image and text and paints it on two pages, then saves. Asserts that both pages name the
same form object, its `/BBox`, `/Matrix`, own font and image resources, and content.

### Content Validation: Misuse Refused

**Test**: `PdfKitCore_ContentValidation_MisuseRefused_PageUnchanged`

Asserts that a path operator in a text object, text without a font, `q` in a text object, a non-finite spacing, a null
font, finishing inside a text object, and `Q` without `q` throw the documented exceptions, and that the page has no
content before and after saving.

### Embedded Fonts: TrueType, CFF, and a Collection Face

**Test**: `PdfKitCore_EmbeddedFonts_TrueTypeCffAndCollection_LoadNamesAndMetrics`

Loads Open Sans from bytes, Source Sans 3 from a stream, and face 1 of the two-face collection from a file. Asserts the
PostScript names, outline formats, glyph counts, and units per em of each, the face count 2, Open Sans's typographic
ascent, descent, cap height, and x-height in glyph space units, and that the collection face has the metrics of the
standalone Source Sans 3.

### Embedded Font Text: Encoding, Measuring, and Kerning

**Test**: `PdfKitCore_EmbeddedFontText_OpenSans_EncodesMeasuresAndKerns`

Encodes "Aé€" with Open Sans into the glyph IDs 36, 171, and 539 and measures it as the sum of the rounded advance
widths; a CJK character Open Sans lacks becomes `.notdef` or is rejected naming it. With the synthetic font, measures
kerned "AV", encodes an emoji beyond the Basic Multilingual Plane as one two-byte code, and draws kerned "AVA", saved
as a `TJ` array of two-byte codes and the negated pair adjustments.

### Embedded Font Text: GPOS Kerning

**Test**: `PdfKitCore_EmbeddedFontText_GposKerning_MeasuredAndDrawnConsistently`

Loads a synthetic font with both a `kern` table and a GPOS kern feature (A V in a format 1 subtable, V B in a format 2
subtable), measures "AVB" with and without kerning, and draws it kerned and saved. Asserts that the width shrinks by
exactly the GPOS pairs and that the `TJ` array holds those two negated adjustments and not the `kern` table's.

### Font Subsetting: One Font on Two Pages

**Test**: `PdfKitCore_FontSubsetting_TwoPagesOneFont_SharedSubsetValidAndReopened`

Shows Open Sans text on two pages, saves, and reopens. Asserts that both pages refer to one Type0 font with Identity-H
encoding and a `TAG+OpenSans-Regular` name, a CIDFontType2 descendant with an identity CID-to-GID map, `/W` entries for
exactly `.notdef` and the glyphs shown with the font's widths, and a `/FontFile2` with a matching `/Length1` that is a
valid font program (checksums, alignment) of 135 glyphs whose only non-empty glyphs are the glyphs shown and Ä's
dieresis component.

### Font Subsetting: Font Added in an Incremental Update

**Test**: `PdfKitCore_FontSubsetting_IncrementalUpdate_FontAddedAsSubset`

Appends Open Sans text to the page of an existing file and saves incrementally. Asserts the unchanged original bytes,
one more revision, a tagged subset name, a valid font program of 540 glyphs holding the euro sign, `/W` entries for the
glyphs shown, and that the result opens without repair.

### Font Subsetting: No-Subsetting Fonts Embedded Whole

**Test**: `PdfKitCore_FontSubsetting_NoSubsetFlag_EmbeddedWhole`

Shows text with a synthetic CFF font and a synthetic TrueType font whose embedding permissions forbid subsetting.
Asserts a CIDFontType0 descendant whose `/FontFile3` of subtype OpenType holds the original `CFF ` table and reads back
as the 3-glyph font under a Type0 name ending in `-Identity-H` without a tag, and a whole untagged CIDFontType2 program
of 9 glyphs that reads back and encodes as the original.

### Font Subsetting: CFF Font Embedded as a Small CID-Keyed Subset

**Test**: `PdfKitCore_FontSubsetting_CffFont_EmbedsSmallCidKeyedSubset`

Shows one line of text with Source Sans 3, saves, and reopens. Asserts that the whole document is under 30 percent of
the size of the font file (about 3 percent), a `TAG+SourceSans3-Regular` CIDFontType0 with a `/FontFile3` of subtype
CIDFontType0C and no CID-to-GID map, a bare CID-keyed CFF program (read with an independent test reader) with the name
of the CIDFont, an identity charset, the original charstrings of the glyphs shown, `/W` entries equal to the font's
widths, and the text read back through ToUnicode.

### Font Subsetting: CFF Subset in a PDF/A and PDF/UA Document

**Test**: `PdfKitCore_FontSubsetting_CffFont_PdfAndPdfUaCheckersPass`

Builds a tagged one-page document with Source Sans 3 text, a title, and a language, enables PDF/UA and PDF/A-3a, saves,
and reopens. Asserts the CIDFontType0C subset program and that `PdfAChecker` and `PdfUaChecker` report no issues.

### Extractable Text: ToUnicode Maps Back to the Text

**Test**: `PdfKitCore_ExtractableText_StringsAndGlyphRuns_ToUnicodeMapsBack`

Shows German text with the euro sign and parentheses in Open Sans and kerned text with an emoji in the synthetic font,
and on a third page a glyph run in a second instance of the synthetic font: "AV" as one ligature glyph, "A" with a
combining dieresis as two glyphs of one cluster (the mark moved and raised), and an emoji. It then saves and reopens.
Decodes the two-byte codes of every string operand through the saved ToUnicode map of the page's font, requiring an
entry for every code shown (the non-first glyphs of a cluster map to no text), and asserts that each page's text comes
back unchanged.

### Glyph Runs: Shaped Run Positioned and Mapped Back

**Test**: `PdfKitCore_GlyphRuns_ShapedRun_PositionsAndClustersSaved`

Shows "office Å" in Open Sans as a shaped run at 12 points: o, f with its advance reduced by 30, the fi ligature
(U+FB01), c, e, space, A, and a combining ring above that advances 0, moved left by 20 and raised by 60 units, with
the glyph IDs taken from the font's character map. It then saves and reopens, and asserts that the content holds a
`/Span <</ActualText <FEFF…>>> BDC` span with the run's text in UTF-16BE around
`[(o f) 30 (fi c e space A)] TJ`, `0.72 Ts`, `[20 (ring) -20] TJ`, and `0 Ts` with the two-byte glyph codes, that the
`/W` array has the font's width for every glyph shown, that the ToUnicode map gives the ligature "fi" and A
"A" with the combining ring and the ring glyph (the cluster's second glyph) an empty destination, and that the text
decoded with an entry required for every code shown is exactly "office Å" with the combining ring.

### Font Licensing: Restricted and Bitmap-Only Fonts Refused

**Test**: `PdfKitCore_FontLicensing_RestrictedOrBitmapOnly_ThrowsLicenseException`

Asserts that fonts marked for Restricted License embedding and for Bitmap embedding only throw
`PdfFontLicenseException`, a `PdfException`, reporting their permissions, and that restricted fonts that also permit
Preview and Print or Editable embedding load.

### Invalid Fonts: Malformed or Unsupported

**Test**: `PdfKitCore_InvalidFonts_MalformedOrUnsupported_ThrowDocumentedExceptions`

Asserts that a truncated Open Sans, data that is not a font, and a composite glyph chain nested deeper than the limit
throw `PdfFormatException`, and that CFF2 data, a CID-keyed CFF font, and a WOFF2 font throw
`PdfUnsupportedFeatureException`.

### Parse Content: Built Page in Content Order

**Test**: `PdfKitCore_ParseContent_BuiltPage_OperationsInContentOrder`

Draws a red rectangle, text, and a form with a line on a page, saves, and reopens. Asserts the page's operations in
content order (`rg`, `re`, `f`, `BT`, `Tf`, `Td`, `Tj`, `ET`, `q`, `cm`, `Do`, `Q`) with typed operands, no issues,
and the form XObject's own operations parsed from its compressed stream.

### Parse Content: Malformed Content Read Around Defects

**Test**: `PdfKitCore_ParseContent_MalformedContent_IssuesReportedAndRestParsed`

Opens a file whose content holds a stray parenthesis, an unknown operator, an unfiltered inline image whose data
holds `EI`, and trailing operands. Asserts every valid operation, the unknown operator with its operands, the exact
image data, and one syntax error and one dropped-operands issue.

### Edit Content Operations: Remove an Operation

**Test**: `PdfKitCore_EditContentOperations_RemoveOperation_SavedAndReopened`

Fills two rectangles on a saved page, reopens it, removes the second rectangle and its fill from the page's
operations, stores the list, saves, and reopens. Asserts that the saved page's operations equal the edited list and
fill one rectangle.

### Decode Fonts: Saved Document Text Decodes Through Page Fonts

**Test**: `PdfKitCore_DecodeFonts_SavedDocument_TextDecodesThroughPageFonts`

Shows Latin text with Helvetica, Greek with Symbol, and kerned text with an embedded Open Sans subset on a page, saves,
and reopens. Loads each font the page's `Tf` operators select from its resources and decodes every shown string code by
code. Asserts the decoded text equals the text written, in content order.

### Decode Fonts: Hand-Written Composite, Differences, and Type 3 Fonts

**Test**: `PdfKitCore_DecodeFonts_HandWrittenFonts_CMapDifferencesAndType3`

Opens a hand-written file with a Type0 font whose embedded CMap mixes one- and two-byte codes and whose ToUnicode map
has a destination array with a ligature and a surrogate pair, a Type 1 font with `/Differences` over MacRomanEncoding,
and a Type 3 font whose glyph is named `g41`. Asserts the decoded text, the composite font's CIDs and widths from `/W`
and `/DW`, and the Type 3 glyph procedure and width scaled by its font matrix.

### Decode Fonts: Embedded Programs Select Glyphs and Give Built-In Encodings

**Test**: `PdfKitCore_DecodeFonts_EmbeddedPrograms_GlyphsAndBuiltInEncodings`

Opens a hand-written file with a symbolic TrueType font whose embedded program maps 0xF041 through its (3, 0)
character map and the same glyph from U+0056 through its (3, 1) map, a symbolic Type 1 font whose embedded program's
cleartext encoding names code 0x31 `H`, and a Type0 font over a CIDFontType0 with a CID-keyed CFF program mapping CIDs
100 to 102 to glyphs 1 to 3. Asserts the decoded text (V, H, and the replacement character for the CID, which is not
text), the TrueType glyph ID, the CFF glyphs of CIDs 101 and 5, and no warnings.

### Font Details: Saved Document Fonts

**Test**: `PdfKitCore_FontDetails_SavedDocument_ReportsDescriptorProgramAndWidths`

Shows text with Open Sans and Courier on a saved page and reopens it. Asserts the embedded font's kind, subset-tagged
name, descriptor font name, TrueType program (its sfnt version), glyph ID, and width, Courier's standard font and AFM
width, no program for Courier, and no warnings for either font.

### Interpret Content: Foreign File Events in Page Space

**Test**: `PdfKitCore_InterpretContent_ForeignFile_EventsInPageSpace`

Interprets a hand-written page that draws a form scaled by 2 with Courier text inside an optional content group named
by `/Properties`, a Type 3 glyph whose procedure fills a square, a half-transparent inline image, and a red square.
Asserts the text and page-space origins of the form's glyphs (Courier's AFM width doubled), their optional content
properties and location path (operation 3 of the form drawn by operation 3), the Type 3 glyph and its procedure's
square at (10, 150) to (30, 170) in a Type 3 glyph scope, the inline image's expanded color space, data, and fill alpha,
the square's fill color, and no issues.

### Content Devices: Custom Device Receives Only Overridden Events

**Test**: `PdfKitCore_ContentDevices_CustomDevice_ReceivesOnlyOverriddenEvents`

Interprets a saved page with Helvetica text and a form, edited to end with a custom operator, through a device that
overrides only the glyph and operation events. Asserts the text and every operation in content order with its location
path, the form's operations under the index of its `Do`, and the custom operator passed through last.

### Interpretation Limits: Hostile Flate Content Skipped

**Test**: `PdfKitCore_InterpretationLimits_HostileFlateContent_SkippedWithinDefaultLimit`

Interprets a page whose Flate content stream (about 80 KiB) inflates to 80 MiB of spaces with the default options.
Asserts that nothing throws, no operation runs, and the only issue is `UnreadableContent`, because the content exceeds
the default 64 MiB content limit (lowered from 256 MiB).

### Interpretation Limits: Hostile File Bounded and Reported

**Test**: `PdfKitCore_InterpretationLimits_HostileFile_BoundedAndReported`

Interprets a hand-written page that nests 300 states and 300 marked-content sequences, draws a chain of 40 forms, shows
a Type 3 glyph whose procedure shows itself, and draws six levels of forms that each draw the next ten times, with an
operation limit of 100,000. A second page draws two levels of forms that each draw the next ten times, the leaf showing
1,000 glyphs (100,000 glyphs), interpreted and text-extracted with a glyph limit of 10,000. Asserts no exception, 32
nested forms run, exactly 100,000 operations, every begun content run ended, the state and marked-content depth limits
reported once each, the recursion depth and recursive form issues, and the operation limit reported last; on the second
page exactly 10,000 glyphs, the limit reported once, every begun content run ended, and 10,000 extracted letters marked
truncated. A third page draws two levels of forms that each draw the next ten times (100 leaf runs); the leaf paints an
image XObject, an inline image, a shading, and a rectangle, shows ten glyphs of a font whose ToUnicode CMap maps their
code to 300 characters, holds an empty span with a 300-character replacement, a stray parenthesis, and an unknown
operator. It is interpreted with an image limit of 50, a shading limit of 20, a path segment limit of 30, an issue limit
of 5, and the default options, and text-extracted with a text length limit of 10,000. Asserts exactly 50 images, 20
shadings, and 30 path segments, each run stopped by one `OperationLimitReached` naming its limit with every begun
content run ended; with the defaults the run completes, the syntax error and the font's defect reported once and the
unknown operator 100 times; with the issue limit, six issues ending with `IssueLimitReached` while all 100 paths are
painted; and the extracted letters' text cut to 256 characters, the text truncated within 300 of the limit and marked. A
fourth page draws two levels of forms that each draw the next ten times (100 leaf runs); the leaf paints an inline image
of 203 parameters, sets a dash array of 1,024 elements and one of 1,025, applies a graphics state whose dash array has
1,025 elements and whose line width is 2, strokes a line, draws a form by a 256-character name, draws a Flate form that
draws another (each holding 3,000 moves), and draws a Flate form that decodes to 200,000 spaces. Interpreted with a
parsed content limit of 20,000 units and a decoded content limit of 100,000 bytes, it gives 100 inline images sharing
one parameter dictionary and 100 lines sharing one 1,024-element dash pattern at width 2; 201 operand mismatches (the
long dash array and the long name on each run, the graphics state's long dash once); the first Flate form run 100 times,
the second skipped 100 times naming `MaxContentValues` and the spaces form 100 times naming `MaxContentBytes`; and no
limit stopping the run. Listed with the defaults, the 100 images share one dictionary. A fifth page shows AB with 50
distinct fonts sharing one Flate ToUnicode CMap whose bfchar block maps A to X and B to Y around 2,000,000 integer
operands (about 4 MB decoded), and with a font holding its own copy. Interpreted with a font limit of 6 MiB, the 50
fonts show XY (the shared CMap decoded once, the mappings around the flood kept) and the copy, which does not fit,
shows AB with one issue naming `MaxFontBytes`; text extraction with the defaults gives XY 51 times; and image
extraction completes with no images.

### Extract Text: Standard and Embedded Fonts

**Test**: `PdfKitCore_ExtractText_BuiltDocument_StandardAndEmbeddedFonts`

Extracts a saved page showing Times-Roman "Total:", Open Sans text with U+00FC, U+00DF, and the euro sign, and
Source Sans 3 "fine". Asserts the plain text joined in content order without anything inserted, one letter per
character, the font names and size, every origin inside its glyph box, the display-space top of the first letter
measured from the top of the page, and advancing origins.

### Extract Text: Files of Another Producer

**Test**: `PdfKitCore_ExtractText_OtherProducerFiles_TextExtracted`

Extracts the CanvasNet fixtures with an embedded Type 1 program, standard fonts without programs (Type 1 and TrueType),
simple and Identity-H TrueType fonts embedding Open Sans, combined vector, text, and image content, and malformed
content. Asserts the plain text ("A", "HO", or empty), one letter per character, and glyph boxes of positive height.

### Extract Text: Composite Font Positions from Widths

**Test**: `PdfKitCore_ExtractText_OtherProducerCompositeFont_PositionsFromWidths`

Extracts the Identity-H fixture and asserts "H" at (10, 20), "O" at x 52 (the `/W` width 700 at 60 points), and their
CIDs 1 and 2.

### Extract Text: Remove a Letter's Operation

**Test**: `PdfKitCore_ExtractText_RemoveLetterOperation_SavedAndReopenedWithoutIt`

Extracts a saved page showing "Keep" and "Drop", takes the location of the letter "D", removes the operation at its
index from the page's operations, stores them, saves, and reopens. Asserts that the location is at the page level and
names a `Tj`, and that the reopened page extracts as "Keep".

### ActualText: Glyph Run and Marked Span

**Test**: `PdfKitCore_ActualText_GlyphRunAndMarkedSpan_ReplacementTextOnce`

Extracts a saved page with a shaped Open Sans glyph run ("office Å" with the fi ligature and a combining ring) and
Helvetica "hy-" inside a span whose replacement is "hy". Asserts the plain text with each replacement once, one letter
per glyph in two numbered spans, the ligature letter's own text "fi" and the hyphen kept on the letters, and the
glyphs' own text when replacement text is not applied.

### Optional Content: Layered File

**Test**: `PdfKitCore_OptionalContent_LayeredFile_GroupsConfigurationsAndAnnotations`

Opens a hand-written file with three layers (one off by default, one that prints, one that never prints), a default
and an alternate configuration with a display order, and a note annotation in the off layer, and a file without layers.
Asserts the group names, the usage print states, the default states, the configuration names and order, no issues, the
annotation's reference, and no optional content for the plain file.

### Optional Content Evaluation: Groups, Membership, and Expressions

**Test**: `PdfKitCore_OptionalContentEvaluation_LayeredFile_GroupsMembershipAndExpressions`

Evaluates the layered file's groups for viewing, printing, and an alternate configuration, the four membership
policies over an on and an off layer, an expression that holds for viewing and not for printing, and a malformed
expression. Asserts the hand-evaluated truth tables, that the malformed expression is visible and gives one issue of
the optional content kind, and that nothing else is reported.

### Form: Filled File

**Test**: `PdfKitCore_Form_FilledFile_FieldsValuesAndWidgets`

Opens a hand-written two-page application form with a text field, a checked and an unchecked check box, an editable
combo box with export and display pairs, a radio group whose states index `/Opt`, a multiple selection list, a push
button, and a signed signature field, and a file without a form. Asserts the eight fields in tree order, the counts
(five filled, one signed), the form-level default appearance and signature flags, no issues, the text and maximum
length, the export values of the check box and of the radio group, the selected export and display values, the pages
and rectangle of the widgets, the push button caption, the signature, and no form for the plain file.

### Embedded Files: Attached File Listed and Extracted

**Test**: `PdfKitCore_EmbeddedFiles_AttachedFile_ListedAndExtracted`

Opens a hand-written document with a `FlateDecode` compressed XML invoice in the embedded-files name tree (with a
description, a media type written as `application#2Fxml`, the relationship `Data`, and a stated size) and a file without
attachments. Asserts the file found by name with its description, media type, relationship, and size, the name tree as
its only source, the decoded bytes equal to the bytes written (also through `OpenRead`), a limit of ten bytes refused
with `PdfFormatException`, no issues, and an empty list for the plain file.

### Page Labels: Roman Then Decimal Resolved Both Ways

**Test**: `PdfKitCore_PageLabels_RomanThenDecimal_ResolvedBothWays`

Opens a hand-written six-page document whose labels are lowercase Roman numerals for the first two pages and decimal
numbers from the third, and one without labels. Asserts the labels `i ii 1 2 3 4` read from the pages, the label `2`
found at index 3 and `ii` at index 1, the decimal labels `1 2`, and no page label snapshot for the plain document.

### Outline: Bookmarks Read as a Table of Contents

**Test**: `PdfKitCore_Outline_Bookmarks_TitlesLevelsAndPages`

Opens a hand-written three-page document whose outline has the chapter `Introduction` (open, bold, red, leading to page
1 through an explicit destination) with the section `Background` under it (a go-to action to page 2), and the chapter
`Findings` (a named destination for page 3). Asserts the titles in document order, the levels `0 1 0`, the pages
`0 1 2`, two top-level items and three in all, the open, bold, and red first chapter, and no issues.

### Font Inventory: Standard and Embedded Fonts Against the All-Embedded Assertion

**Test**: `PdfKitCore_FontInventory_StandardAndEmbeddedFonts_AllEmbeddedAssertion`

Creates a document drawn with an embedded synthetic font only, a second document that adds a page drawn with Helvetica,
and a hand-written file whose only font is a Type 3 font; saves and reopens the created documents. Asserts that the
embedded-only document and the Type 3 file are all embedded and not truncated, and that the mixed document is not: the
one font that is not embedded is Helvetica, a standard 14 font used by the second page only, with no issues.

### JavaScript Inventory: Scripts Found, Clean Document Empty, Ring of Actions Ends

**Test**: `PdfKitCore_JavaScriptInventory_DocumentWithScripts_NotEmptyAndCleanDocumentEmpty`

Creates a document drawn with Helvetica, saves it, and reopens it; writes a file whose open action runs a script and
whose form field runs a keystroke script, and a file whose two actions follow each other in a ring. Asserts that the
saved document has an empty inventory that is not truncated (the assertion "no JavaScript" passes), that the file with
scripts is not empty and lists the open action script (no trigger) and the field's keystroke script (trigger `K`, field
`amount`) with their sources, and that the ring is read to its end with each script once and no truncation.

### Linearization: Valid Until Updated

**Test**: `PdfKitCore_Linearization_FastWebViewDocument_ValidUntilUpdated`

Writes a linearized file as another producer would (a classic table and a cross-reference stream variant) and creates
and saves a document with PdfKit. Opens the first file, edits its title, and saves an incremental update and a full copy
of it. Asserts that both linearized files are valid fast web views whose recorded page count is the real one, that the
updated file is not valid and says why (a later revision and a length that no longer matches), and that the full copy
and the document made with PdfKit are not linearized.

### Viewer Preferences: Title and Bookmarks Read and Written

**Test**: `PdfKitCore_ViewerPreferences_TitleAndBookmarks_ReadAndWritten`

Builds a document with an outline and the information title and sets the title display, the bookmarks page mode, a
one-column layout, and a visible toolbar through the viewer settings; builds a plain document and a tagged document
completed by the structure builder; writes a file whose page mode and layout are unusable, whose title display is a
string, and whose reading direction is valid. Saves and reopens the three built documents. Asserts that the configured
document passes the assertions "the title is shown" and "the bookmarks open" with the other settings and no issues, that
the plain document fails both without being damaged, that the tagged document shows its title through the API and the
PDF/UA check agrees with it for both documents, and that the damaged file reads the defaults, null for the string, the
valid direction, and exactly one metadata issue.

### Outline Writing: Nested Bookmarks Read Back After Full and Incremental Save

**Test**: `PdfKitCore_OutlineWriting_NestedBookmarks_ReadBackAfterFullAndIncrementalSave`

Creates a three-page document and writes an outline with the open chapter `Chapter 1`, the section `Section 1.1` under
it (a position view of page 2), and the bold chapter `Chapter 2`; saves and reopens; then appends the bookmark
`Appendix` to the reopened file in an incremental update. Asserts the titles `Chapter 1`, `Section 1.1`, `Chapter 2`,
the levels `0 1 0`, the pages `0 1 2`, the open and bold flags, the appended outline `Chapter 1`, `Chapter 2`,
`Appendix`, that the original bytes are unchanged at the start of the update, and no issues.

### Named Destinations: Tagged Links Resolve and Pass the PDF/UA Checker

**Test**: `PdfKitCore_NamedDestinations_TaggedLinks_ResolveAndPassPdfUaChecker`

Creates a tagged, PDF/UA-identified two-page document: a contents page with a link element whose link annotation leads
to the name `chapter-1` (tagged with its annotation reference), a chapter page with a heading, the name registered for
the chapter page at (72, 760), and an outline item that names it. Saves, reopens, and asserts that the link's
destination has the name, page index 1, and the position (72, 760), that the outline item leads to page 1, that the link
annotation maps back to its link element, and that the PDF/UA checker reports nothing.

### Review Annotations: Tagged Review Thread Reads Back and Passes the PDF/UA Checker

**Test**: `PdfKitCore_ReviewAnnotations_TaggedReviewThread_ReadBackAndPassPdfUaChecker`

Creates a tagged, PDF/UA-identified page with the paragraph "Reviewed text" in an embedded font, takes the letters of
the first word from a saved copy, and adds a `Comment` note with a popup, a reply to it, a centered free text annotation
in the embedded font, and a highlight, underline, strikeout, and squiggly underline over the word, each by a named
author with a fixed creation date and each attached to an `Annot` structure element. Saves and reopens, and asserts the
note's text, author, icon, and date, its popup, its one reply, the free text's author and justification, the four markup
subtypes in order, that each markup marks the text "Reviewed", and that the PDF/UA checker reports nothing.

### Page Labels Writing: Front Matter, Body, and Appendix Read Back and Replaced Incrementally

**Test**: `PdfKitCore_PageLabelsWriting_FrontMatterBodyAppendix_ReadBackAndReplacedIncrementally`

Creates an eight-page document and sets the labels lowercase Roman numerals for the first two pages, decimal numbers
from the third page, and uppercase letters with the prefix `Appendix ` for the last page; saves and reopens; then
replaces the labels with decimal numbers from the first page in an incremental update. Asserts the labels
`i ii 1 2 3 4 5 Appendix A` read from the pages, the label `5` found at index 6, the labels `1` to `8` after the update,
that the original bytes are unchanged at the start of the update, and no page label issues.

### Embedded File Writing: Markdown Source as an Associated File, Read Back and Extended Incrementally

**Test**: `PdfKitCore_EmbeddedFileWriting_MarkdownSourceAssociatedFile_ReadBackAndAddedIncrementally`

Creates a one-page document that embeds `guide.md` as an associated file (media type `text/markdown`, a description, a
modification date, the relationship `Source`); saves and reopens; reads the embedded files; then attaches `data.csv`
(media type `text/csv`, relationship `Data`) to the reopened file in an incremental update. Asserts the name, media
type, relationship, description, modification date, size, data, and verified checksum of the first file, one entry in
the catalog's associated files before the update and two after it, both files with verified checksums after the update,
that the original bytes are unchanged at the start of the update, and no issues.

### PDF/A-3 Output: Tagged Report with Its Source, Identified and Checked

**Test**: `PdfKitCore_PdfAOutput_TaggedReportWithSource_IdentifiedAndChecked`

Creates a tagged one-page report (an embedded font, a paragraph, a language, an author, the PDF/UA-1 title), enables
PDF/A-3a, embeds `report.md` as a `Source` associated file, saves, and reopens. Asserts conformance `A` with part 3 and
PDF/UA part 1, one `GTS_PDFA1` output intent, the associated file with the relationship `Source`, and no issue from
`PdfAChecker` or `PdfUaChecker`. The checkers report common violations only; the veraPDF validation of the
output is the next scenario.

### PDF/A-3 and PDF/UA-1 Output: Sample Documents Validated with veraPDF

**Tests**: `VeraPdf_PdfA3a_Compliant`, `VeraPdf_PdfUa1_Compliant`, `VeraPdf_PdfA3b_Compliant`,
`VeraPdf_PdfA3u_Compliant`, `VeraPdf_PdfA2b_Compliant`, `VeraPdf_PdfA2u_Compliant`, `VeraPdf_PdfA2a_Compliant`,
`VeraPdf_PdfA2b_PdfAAttachment_Compliant`, `VeraPdf_PdfA2b_PdfA1Attachment_Compliant`, `VeraPdf_PdfA1b_Compliant`,
`VeraPdf_PdfA1a_Compliant`, `VeraPdf_PdfA4_Compliant`, `VeraPdf_PdfA4e_Compliant`, `VeraPdf_PdfA4f_Compliant`,
`VeraPdf_PdfA4_JavaScript_Compliant`, `VeraPdf_PdfA4_PdfAAttachment_Compliant`, `VeraPdf_PdfA4f_EmptyTree_Compliant`,
`VeraPdf_PdfA3b_Paint_Compliant`, `VeraPdf_PdfA2b_Paint_Compliant`, and `VeraPdf_PdfA1b_Paint_Compliant`
(FileAssert tests of
`.fileassert.yaml`, tagged `verapdf`)

The sample generator `tools/DemaConsulting.PdfKit.Samples`, which uses the public API of PdfKitCore only, writes a
tagged PDF/A-3a document with PDF/UA-1 (headings, paragraphs, a table with header cells, figures with an alternate
description, a list, a link to a named destination, a text note and a highlight, an outline, page labels, a TrueType and
a CFF font subset, JPEG, PNG, and pixel images, and the Markdown source as a `Source` associated file), and an untagged
PDF/A-3b and an untagged PDF/A-3u document with the same kinds of fonts, images, annotations, and attachment. It also
writes PDF/A-4, PDF/A-2, and PDF/A-1 samples: PdfKit writes PDF/A-3 only, so each is a PDF/A-3 document that is saved,
opened again, and given the identification of the part in its XMP metadata, with the content of the part (no attachment
other than a PDF/A one for PDF/A-2 and PDF/A-4 and none for PDF/A-1; for PDF/A-1 also a PDF 1.4 header, no review
annotation and no soft mask, which need transparency, and a `/CIDSet` in each subset CID font; for PDF/A-4 a PDF 2.0
header, `pdfaid:rev` 2020, and no information dictionary): an untagged 2b and 2u, a tagged 2a, a 2b with a PDF/A-2b
document attached, a 2b with a PDF/A-1b document attached, an untagged 1b, a tagged 1a, a 4, a 4e, a 4f with the
Markdown source attached, a 4f with an empty `/EmbeddedFiles` name tree, a 4 with JavaScript, and a 4 with a PDF/A-4
document attached. The paint samples (a 3b, a 2b, and a 1b) are the untagged sample with content that only
`PdfContentBuilder` paints beyond flat colors: luminosity and alpha soft masks (a DeviceGray group, a DeviceRGB group
over a white backdrop, and a group that paints a circle), a cleared mask (`/SMask /None`), and axial and radial
gradients (DeviceRGB and DeviceGray, painted with `sh` under a clip, as fill and stroke colors with a matrix, and, in
the 3b and 2b samples, with stop opacity, which is a soft mask), and tiling patterns (a hatch used as fill and stroke
color and dots that have a gradient in the cell, in every paint sample, because patterns are allowed in PDF/A-1); the
1b paint sample has the opaque gradients, the patterns, and the cleared mask only, because PDF/A-1 forbids the other
masks. The tagged sample also has a gradient banner in an artifact, a figure filled with a gradient, and a hatched
figure, so the PDF/A-3a with PDF/UA-1 and the PDF/A-1a validations cover the shading and pattern operators in artifact
and tagged scopes. On the Ubuntu leg of the Build job veraPDF 1.30.4 validates the PDF/A-3a document with the
profiles PDF/A-3a and PDF/UA-1, the others with the profile of their level, and writes XML reports. FileAssert asserts
that each report names its profile, states `isCompliant="true"`, and has no failed rule, no failed check, and no file
that failed to parse. The negative controls (see the veraPDF OTS verification) show that veraPDF rejects a PDF/A-3b file
that PdfKit writes with a standard font that is not embedded (`VeraPdf_NonCompliant_Detected`), PDF/A-2b files with an
attachment that is not PDF/A (`VeraPdf_PdfA2b_Attachment_Detected`, rule 6.8-5), an open action that runs JavaScript
(`VeraPdf_PdfA2b_JavaScript_Detected`, rule 6.5.1-1), and a PDF 2.0 header (`VeraPdf_PdfA2b_Pdf20Header_Detected`, rule
6.1.2-1), PDF/A-1 files that are untagged at level A (`VeraPdf_PdfA1a_Untagged_Detected`) or have a soft mask, a blend
mode and alpha, a transparency group, optional content, an embedded file, an information title that differs from the XMP
title, a cross-reference stream, or the LZW filter (the `VeraPdf_PdfA1b_..._Detected` tests, rules 6.4-2, 6.4-4 to
6.4-6, 6.4-3, 6.1.13-1, 6.1.11-1 and 6.1.11-2, 6.7.3-2, 6.1.4-3, and 6.1.10-1), a PDF/A-1 file whose graphics state has
a soft mask written by `PdfContentBuilder` (`VeraPdf_PdfA1b_SoftMaskState_Detected`, rule 6.4-1; the checker of the
library also reports the transparency group of the mask, which veraPDF 1.30 does not report for a form group), and
PDF/A-4 files that keep the information dictionary (`VeraPdf_PdfA4_InformationDictionary_Detected`, rules 6.1.3-4 and
6.1.3-5), have no `pdfaid:rev` (`VeraPdf_PdfA4_RevisionMissing_Detected`, rule 6.7.3-5), have a PDF 1.7 header
(`VeraPdf_PdfA4_Header17_Detected`, rule 6.1.2-1), have an attachment that is not PDF/A
(`VeraPdf_PdfA4_Attachment_Detected`, rule 6.9-3), are level F without an `/EmbeddedFiles` entry
(`VeraPdf_PdfA4f_AttachmentMissing_Detected`, and `VeraPdf_PdfA4f_AssociatedOnly_Detected` when the only file is an
associated file, rule 6.9-5), have a null `/UF` (`VeraPdf_PdfA4f_NullFileName_Detected`, rule 6.9-2), have a page action
with the key `O` (`VeraPdf_PdfA4_AdditionalActions_Detected`, rule 6.6.3-1), or have an open action of an unknown type
(`VeraPdf_PdfA4_UnknownAction_Detected`, rule 6.6.1-1, and `VeraPdf_PdfA2b_UnknownAction_Detected`, rule 6.5.1-1), and a
PDF/A-3b file with DeviceCMYK shadings under the sRGB output intent (`VeraPdf_PdfA3b_CmykShading_Detected`, rule
6.2.4.3-3, the only rule that fails; the checker of the library reports it as `DeviceColorSpace`). The
checker of the library gives the matching verdict on the same documents, built in memory (see the verification of the
`PdfAChecker` unit). The scenarios run in the build only where the veraPDF Docker image runs, and can be run locally as
described in the veraPDF OTS design.

### PDF/A Checking: Claimed Levels, Unsupported Claims, and Sample Verdicts

**Tests**: `PdfKitCore_PdfAChecker_ClaimedLevels_ValidatedPerPart`,
`PdfKitCore_PdfAChecker_ClaimedPart4Levels_ValidatedPerLevel`,
`PdfKitCore_PdfAChecker_UnsupportedOrMissingClaim_NeverEmpty`,
`PdfKitCore_PdfAChecker_SampleVerdicts_MatchVeraPdfRules`,
`PdfKitCore_PdfAChecker_Part1Basis_RejectsJpxAndObjectStreamsThatVeraPdfDoesNot`, and
`PdfKitCore_PdfAChecker_DeviceColors_BuilderShadingInCmyk_ReportedAndRgbIsNot`

Through the public API, a report document (embedded font, a highlight, a link, an outline, page labels, and tags for
level A; without the highlight for PDF/A-1) is saved and reopened with the claim of each of the levels 1a, 1b, 2a, 2b,
2u, 3a, 3b, and 3u: `PdfAChecker.Check` reports nothing as claimed and as that level, the claim maps to the level with
`TryGetConformance`, and checking against another part reports the mismatch; the same document for PDF/A-4 (PDF 2.0, no
information dictionary, `pdfaid:rev` 2020) is checked as 4, 4e, and 4f, where another level of the part is a mismatch.
Files without metadata or without a claim report the missing identification, files that claim parts 5 and 9 report
exactly one unsupported issue with the code `pdfa.unsupported-conformance`, and a clean document that is checked against
each level of the enumeration is never reported as unsupported, so that an empty result is never a document that was not
checked. The fourth test builds, in memory, the documents that mirror the samples of the build and asserts the checker
verdict that matches the rule veraPDF reports for the sample (every sample of the build, the new CMYK shading negative
control included). The fifth builds a PDF/A-1 file with a JPEG 2000 image and one saved with a cross-reference stream
and object streams and asserts that the checker rejects them for PDF/A-1 and accepts them for PDF/A-2, the two rules
that veraPDF 1.30 does not report on their own. The sixth writes CMYK and RGB shadings with the builder into PDF/A-3b
documents (the builder has no PDF/A color policy), saves and reopens them, and asserts that the checker reports one
`DeviceColorSpace` issue for the CMYK document, naming both uses, and none for the RGB one.

### Typed Metadata: PDF/A File Read Through Typed Accessors

**Test**: `PdfKitCore_XmpInfo_PdfAFile_TypedAccessors`

Opens a hand-written file with an element-form XMP packet (a PDF/A-2u claim, a title, two creators, a date, a creator
tool, a producer) and the catalog language `en-US`, and one whose metadata is not XML. Asserts the identification
`PDF/A-2u`, the title, tool, producer, creators, and date, the language, no issues, and for the damaged file an
information that is not well-formed with issues and no exception.

### Annotation Appearance: Widget States Selected and Mapped

**Test**: `PdfKitCore_AnnotationAppearance_WidgetStates_SelectedAndMapped`

Opens a hand-written file with a checked and an unchecked check box that have states, a check box that has only a field
value, and a stamp whose form is turned 90 degrees. Asserts the states Yes, Off, and Yes, that the missing rollover
appearance is the normal one flagged as a fallback, and that the stamp's page map is the hand-computed matrix that puts
the form's right end at the top of its rectangle.

### Annotation Text: Filled Form Opt-In

**Test**: `PdfKitCore_ExtractAnnotationText_FilledForm_OptInTaggedLetters`

Extracts a page with the text "Name:" and a text field named "applicant.name" with the appearance "Ann", by default and
with every annotation kind selected. Asserts that by default only "Name:" is extracted with no annotation text, and with
the option the text is "Name:" and "Ann" on separate lines, the letters of "Ann" are tagged with the field name, the
first lies at the hand-computed box in the widget's rectangle, and one entry has the field name, the text, and the
source Appearance.

### Text Under a Region: Highlight and Link on a Rotated Page

**Test**: `PdfKitCore_TextUnderRegion_HighlightAndLink_QuotedFromRotatedPage`

Builds a page rotated 90 degrees with the sentence "Quote this phrase now", adds a highlight over "this phrase" and a
link with a web address over "now" as low-level annotations, saves, reopens, and extracts the text. Asserts the
highlight quotes "this phrase", the link label and address make `[now](https://example.com/now)`, and the display-space
region of the highlight selects the same letters.

### Interpret Optional Content: Flagged and Skipped

**Test**: `PdfKitCore_InterpretOptionalContent_LayeredPage_FlaggedAndSkipped`

Runs a page with a glyph, a path, and a clip in the off layer, a glyph in the on layer, and an image whose own entry
names the off layer, three times: by default, for printing, and with hidden content skipped. Asserts the flags of each
event kind, that printing shows the layer that prints, and that skipping delivers the visible glyph and the clip but no
path or image.

### Clip Tracking: Bounds in the State

**Test**: `PdfKitCore_ClipTracking_ClippedPage_BoundsInState`

Runs a page with nested clips, a clip saved and restored, a form with a bounding box, text, an image outside the clip,
and a clip with no area. Asserts the clip bounds of each path event (the intersection, the saved clip, the restored
clip, the form's box inside the clip), the empty clip, the clipped-out flags of the far glyph and the image, and that
the glyph inside the clip is not clipped out.

### Hidden Content: Scanned and Layered Page

**Test**: `PdfKitCore_HiddenContent_ScannedAndLayeredPage_FlaggedCountedAndExcluded`

Extracts a page that looks like a scan: an image, an invisible text layer ("scanned words"), visible text, text in the
off layer, and clipped text. Asserts the counts of 13 invisible, 6 optional content, and 7 clipped glyphs (26 hidden),
the full text by default with no issue, the same text with one `HiddenText` issue of 26 glyphs when marking, only the
visible text when excluding, and that the scanned image is not hidden.

### Hidden Content: Painted Disguises

**Test**: `PdfKitCore_HiddenContent_PaintedDisguises_FlaggedCountedAndExcluded`

Extracts a page with a heading, injected white text on the white page ("white words", 11 glyphs), text under a later
white box ("covered", 7 glyphs), tiny text (0.4 points, 4 glyphs), and white text on a black band. Asserts the counts
per reason (11 same color, 7 occluded, 4 below the minimum size; 22 hidden), the full text by default with no issue, one
`HiddenText` issue that names the three reasons when marking, and only the heading and the band text when excluding.

### Extract Images: Built and Other Producer Files

**Test**: `PdfKitCore_Functions_SeparationImage_TintTransformEvaluatedToAlternate`

Opens a one-page file whose image has a separation color space with a PostScript calculator tint transform, converts a
full tint and an empty tint to CMYK with `TryToAlternate`, and loads a shading-style array of two functions. Asserts the
components `[0 0 0 1]` and `[0 0 0 0]` and a list of two functions.

**Test**: `PdfKitCore_ExtractImages_BuiltAndOtherProducerFiles_PlacementAndData`

Lists the images of a saved page with an RGB PNG, transparent pixels, and a JPEG (asking for undrawn images too), and
of the CanvasNet image and combined fixtures. Asserts three drawn images, the PNG's bounds and its samples after the
Flate filter and PNG predictor, the soft mask of the transparent pixels, the JPEG's exact bytes, and for the fixtures
the bounds (10, 10)–(70, 70) and (100, 10)–(160, 70), the size, bits, and color space, 12 bytes of decoded samples, and
the display bounds (10, 30, 60, 60).

### Display Space: Rotated Pages

**Test**: `PdfKitCore_DisplaySpace_RotatedPages_TopLeftOriginAfterRotation`

Reads the display geometry of the CanvasNet page of 200 by 100 points rotated by 90 degrees (100 by 200 displayed, the
page-space origin at the top left) and extracts a letter from a saved page cropped to 300 by 400 and rotated by 180
degrees. Asserts the letter's display bounds mirrored in both axes and its baseline direction of 180 degrees.

### Extraction Diagnostics: Malformed and CID Page Reports Its Issues

**Test**: `PdfKitCore_ExtractionDiagnostics_MalformedAndCidPage_IssuesReported`

Extracts a hand-written page that shows a known glyph, three glyphs of an Identity-H font without a ToUnicode map, and
an unknown operator, with the default options and again with a text length limit of 2. Asserts an unmapped glyph count
of 3 with letters that tell the mapped glyph from the three that are not, a `ContentOperation` issue at operation 6, one
`UnmappedGlyphs` issue with count 3 and font name `CidFont`, and a result that is not truncated; and that the cut result
is truncated and holds a `LimitReached` issue naming `MaxTextLength` and the value 2.

### Text Quality: Ligatures, Private Use Characters, and Normalization

**Test**: `PdfKitCore_TextQuality_LigaturePrivateUseAndNormalization_ReportedAndApplied`

Extracts a hand-written page that shows the codes A, B, and C of a font whose ToUnicode map gives a ligature, a private
use character, and a letter with a combining accent, with the default options and with ligature expansion and form KC.
Asserts that the default text is exactly what the font maps, that one private use glyph is counted and reported by one
`PrivateUseCharacters` issue, and that the normalized text is "fi", the private use character, and the composed letter
with the same count.

**Test**: `PdfKitCore_TextQuality_WrittenPrivateUseFont_CountedUnlessReplacementApplied`

Writes, through the public API only, a page with a Helvetica font whose ToUnicode map gives the code B the private use
character U+E000, one plain B and one B inside a marked-content sequence with `/ActualText`. Asserts that with the
replacement text applied (the default) the private use count is 1 and the text holds the replacement, that with
`ApplyActualText` false the count is 2, and that both letters report the private use character.

### Cancellation: Extraction and Structure Reading Honor the Token

**Test**: `PdfKitCore_Cancellation_ExtractText_Honored`

Calls the text and image extraction of a page with text and an image, the structure tree read, and the logical
structure read of the document and of the page with a token that is already cancelled, and again with a token that is
not. Asserts that each cancelled call throws `OperationCanceledException`, and that the same calls with the live token
extract the text "Hi", list the one image, and read a tree that is not present.

### XMP Metadata: File from Another Producer

**Test**: `PdfKitCore_XmpMetadata_OtherProducerFile_ReadAsTextAndXml`

Opens a hand-written file with a cross-reference stream whose catalog names a Flate-compressed XMP packet with
non-ASCII text. Asserts the text equals the stored packet and the parsed XML gives the element's text.

### Edit XMP Metadata: Set, Replace, and Remove

**Test**: `PdfKitCore_EditXmpMetadata_SetReplaceRemove_SavedAndReopened`

Sets metadata on a built document with text and saves it; reopens it, replaces the metadata with an XML document
through an incremental save, and removes it with a full save. Asserts the first packet is stored as plain UTF-8 in the
file and reads back, the incremental update adds a revision with the replacement, the removed metadata is gone, and the
page text is unaffected.

### Custom Document Properties: PDF/A-3b Document

**Test**: `PdfKitCore_CustomProperties_PdfA3bDocument_InfoAndXmpRoundTripAndChecked`

Builds a PDF/A-3b document with a custom Info entry and two custom XMP properties in a private namespace (one with a
given description), saves it, reopens it, removes one property with an incremental update, and reopens that. Asserts the
Info entry and both properties read back, the PDF/A checker finds nothing in the first file, the update keeps the
original bytes, the removed property and its declaration are gone while the other stays, the identification is still
`PDF/A-3b`, and the checker still finds nothing.

### Annotations: Built Document Saved and Reopened

**Test**: `PdfKitCore_Annotations_BuiltDocument_SavedAndReopened`

Builds a page rotated by 90 degrees with text, adds as low-level objects a highlight over the extracted letters (with
QuadPoints in the order most producers write, author, text, and date), its popup, a reply, a vendor-specific
annotation, and a number in `/Annots`, then saves and reopens. Asserts four typed annotations and one reported entry,
the highlight's display rectangle containing every letter's display bounds and equal to its quadrilateral's display
bounds, its entries, and the popup, parent, and reply relationships.

### Links: Destinations Resolved After Reopening

**Test**: `PdfKitCore_Links_BuiltDocument_DestinationsResolvedAfterReopen`

Builds a three-page document with named destinations in `/Dests` and in a name tree with two limited kids, and links
with a URI, an explicit `XYZ` go-to, named destinations of both forms (one through a `/D` dictionary), a remote go-to,
and a launch action; saves and reopens. Asserts the URI, every destination's page index, view type, and parameters,
and the remote and launch file names and destination as written.

### Structure Tree: Built Tagged Document Saved and Reopened

**Test**: `PdfKitCore_StructureTree_BuiltTaggedDocument_SavedAndReopened`

Builds a two-page report whose title is written as a producer type role-mapped to `H1`, a figure with an alternate
description, and a table cell with a column span on the second page, with an ID tree, and saves and reopens it. Asserts
the document is tagged and its tree usable, the standard types in tree order, the heading level, the description, the
inherited language and page, the span, the lookup by identifier, two content references, and no issues.

### Structure Content: Letters, Images, and Annotations Linked

**Test**: `PdfKitCore_StructureContent_LettersImagesAnnotationsLinked`

Builds two pages: a header artifact, a paragraph continued from page 1 to page 2, a link with its annotation, and a
figure image, with a parent tree entry for the annotation; saves and reopens. Asserts the paragraph's text on each page,
the link's text and annotation, the figure's image, the artifact's text, full text coverage, and the way back from a
letter and from the annotation to their elements, through the content and through the parent tree.

### Logical Reading Order: Types and Text a Converter Needs

**Test**: `PdfKitCore_LogicalReadingOrder_MarkdownRelevantTypesAndText`

Builds two pages with a header artifact, a title, a paragraph continued across the pages, a section heading, a list
item, a table row, and a figure; saves and reopens; reads the logical structure and writes an outline from it as a
converter would. Asserts the outline `# Guide`, `Tagged PDF keeps order.`, `## Usage`, `- Read it`, `| Pages | 2 |`,
and `![Diagram]`, the paragraph's two pages, a usable and complete result, and full text coverage.

### Structure Usability: Untagged, Suspect, and Tagged

**Test**: `PdfKitCore_StructureUsability_UntaggedSuspectAndTagged`

Builds the same one-paragraph page without structure, with structure flagged as suspect, and with good structure.
Asserts that only the last tree and logical reading are usable, while the suspect document still claims to be tagged.

### Structure Limits: Hostile Tree Bounded

**Test**: `PdfKitCore_StructureLimits_HostileTree_Bounded`

Reads a hand-written tree with an element that lists itself, an element shared by two parents, a role-map cycle, and
a chain of 10,000 nested elements. Asserts the tree is cut at the default depth of 256 (259 elements), truncated and
unusable, and that the cycle, sharing, role-map cycle, and depth are reported.

### Tagged Writing: Untagged Content Allowed, Reported, or Refused

**Test**: `PdfKitCore_StructureWriting_UntaggedContent_AllowReportThrow_HandledAsChosen`

Draws a line of text outside any tag on a page under each of the three handlings of untagged content. Asserts that the
default is to allow it, that allowing it leaves no issue, that reporting it records one `UntaggedContent` issue with
page index 0, and that refusing it throws for the untagged text while text inside a tag and inside an artifact is drawn.

### Tagged Writing: Table Across Pages Reads Back as One Table

**Test**: `PdfKitCore_StructureWriting_TableAcrossPages_ReadsBackAsOneTable`

Builds a two-page document with the untagged content guard set to refuse: a heading and a table whose header and first
row are on page 1, its second row and the header row repeated as an artifact on page 2, and running headers and footers
as pagination artifacts. Saves and reopens it. Asserts one `Table` with three rows whose cells span both pages, a
tagged and usable structure without issues, no unreferenced letters, the text `Name` once in the document's text, the
heading and footer text absent from it, the artifacts of page 2 typed header, layout, and footer, the repeated header
row among them, and the column scope of the header cell.

### Tagged Writing: Headings, List, Figure, and Link Round Trip

**Test**: `PdfKitCore_StructureWriting_HeadingsListFigureLink_RoundTrip`

Builds a one-page document identified as PDF/UA with the title `Guide`, the language `en-US`, and a class `Wide`: a
heading with an identifier and the class, a decimal list with a label and a body, a figure with an alternate description
and a bounding box, and a paragraph with a link whose annotation is added to the link element. Saves and reopens it.
Asserts the standard types in order, the description, box, list numbering, placement of the class, and language of the
elements, the lookup of the heading by identifier, the link's marked-content and object references, the way back from
the annotation to the link element and the element's annotation, the link text, a usable tree without issues, full
text and image coverage, the tab order following the structure, and nothing for the PDF/UA checker to report.

### Tagged Writing: Form XObject Content Linked Through Its Stream

**Test**: `PdfKitCore_StructureWriting_FormXObjectContent_LinkedThroughStream`

Builds a form whose paragraph is tagged in the form's own content builder and paints it once on a page, with the
untagged content guard set to refuse. Saves and reopens it. Asserts the paragraph's one marked-content reference names
the form's stream and the page, is not in page content, is found again from the form's stream and identifier, gives the
text `From a form`, leaves no letter unreferenced, and the tree is usable.

### Tagged Writing: Custom Type With Role Map

**Test**: `PdfKitCore_StructureWriting_CustomTypeWithRoleMap_ReadsBackAsStandardType`

Builds a document with a `Callout` element of the caller's own type, mapped to `Div`, holding a second such element
whose content is tagged. Saves and reopens it. Asserts the role map maps `Callout` to `Div`, both elements read back
with the type `Callout` and the standard type `Div`, and the page's content carries the tag `/Callout <</MCID 0>> BDC`.

### Tagged Writing: Incremental Append Keeps the Original

**Test**: `PdfKitCore_StructureWriting_IncrementalAppend_KeepsOriginalAndAddsPage`

Saves a tagged one-page document, opens it again, adds a second page with a tagged section and paragraph, and saves
incrementally. Asserts the original bytes are a prefix of the result, there are two revisions, the elements in order
are `Document`, `P`, `Sect`, `P`, the next parent tree key is 2, each page's text is linked to its own element, and the
tree is usable without issues.

### Tagged Writing: Many Pages Saved Twice

**Test**: `PdfKitCore_StructureWriting_ManyPagesSavedTwice_ParentTreeComplete`

Builds 70 pages with one tagged paragraph each, saves the document twice, and reads the second save. Asserts the next
parent tree key is 70, every page's first marked content leads through the parent tree to a paragraph, the 70 paragraphs
are distinct, and there are no issues.

### Tagged Writing: PDF/UA Checker Reports Common Problems

**Test**: `PdfKitCore_StructureWriting_PdfUaChecker_ReportsCommonProblems`

Builds a document with a tagged figure without a description, a table cell directly under the document, and untagged
text, with no language, title, or PDF/UA identification. Saves, reopens, and runs the checker. Asserts it reports
untagged content, a missing alternate description, the table structure problem, the missing language, title, and
identification, and does not report the document as not tagged.

### Internal Layering: Source Folders Depend on Lower Layers Only

**Test**: `PdfKitCore_Architecture_SourceFolders_DependOnLowerLayersOnly`

Reads the source files of the library, finds which source folder names a type of which other folder, and compares the
result with the layers (the foundation first, then the readers and writers, then the document, content, and
interpretation folders, then the extraction and structure folders). Asserts that every folder has a layer, that the only
dependencies on a higher layer are the five accepted ones, that none of them has become unused, and that the only
folders that depend on each other are the two accepted groups.

### Internal Layering: The Check Finds a Back Edge and a Cycle

**Test**: `PdfKitCore_Architecture_Checker_ReportsBackEdgeAndCycle`

Writes a few source files with a known dependency on a higher layer and a known cycle between two folders of one layer,
with the names of other types only in comments, strings, and a nested type. Asserts that the scan reports the back edge
and the cycle, and no dependency for the other names, so that the layering test cannot pass by finding nothing.

### Flat Public Namespaces: Folder Namespaces Hold Only Internal Types

**Test**: `PdfKitCore_PublicNamespaces_FolderNamespaces_ContainOnlyInternalTypes`

Lists the public types of the assembly. Asserts that each is in the root namespace or in the object model namespace
(and that the object model namespace has some), so the namespaces of the source folders hold only internal types.

### Low-Level Object Access: The Contract Holds

**Tests**: `PdfKitCore_RawObjectGraph_SetObject_ReplacedStreamSurvivesFullAndIncrementalSave`,
`PdfKitCore_RawObjectGraph_CatalogEditInPlace_WrittenByIncrementalSave`,
`PdfKitCore_RawObjectGraph_GetObject_SameInstanceEveryCallAndNullForMissing`,
`PdfKitCore_RawObjectGraph_AddObject_ReachabilityDecidesWhatAFullSaveWrites`,
`PdfKitCore_RawObjectGraph_SerializeEditedOperations_ReplaceFormXObjectContent`,
`PdfKitCore_RawObjectGraph_Trailer_CustomEntryIsNotPersisted`,
`PdfKitCore_RawObjectGraph_FormSnapshot_RawEditAppearsAfterSaveAndOpen`,
`PdfKitCore_RawObjectGraph_RevisionEndOffset_SlicesTheDocumentAsItWas`, and
`PdfKitCore_RawObjectGraph_CustomResolver_DecodesStreamWithIndirectFilter`

Each test is one guarantee of the contract that the documentation of the raw object members states, using the public API
only. A replaced stream is what a full save and an incremental update hold, and the update keeps the original bytes. An
edit in place to the catalog is saved without a further call. The document returns the same instance for an object
number and the null object for one it lacks. An object nothing refers to is dropped by a full save and written by an
incremental save, and a stream stored directly in a dictionary is refused by the save. The operations of a form XObject
are parsed, edited, serialized, and stored in place of the stream, and the saved form keeps its dictionary. A custom
trailer entry is not written back. A form that was read once does not follow a raw edit of the catalog, and the saved
file shows it. The end offset of a revision cuts the original file out of an update, and the cut opens as the document
of that revision. A resolver over an in-memory table decodes a stream whose filter is an indirect object.

### Tracked Object Positions: Ranges in Full and Incremental Saves

**Tests**: `PdfKitCore_RawObjectGraph_TrackedObjects_RangesInFullAndIncrementalSaves`,
`PdfKitCore_RawObjectGraph_TrackedObjects_UnchangedDocumentIncrementalSave_ReportsNothing`, and
`PdfKitCore_WrittenPositions_PatchedPlaceholders_ReadBack`

Tracks a placeholder reachable from the catalog and a value that is never written. Asserts that a full save and an
incremental save each report one range whose bytes are the written placeholder, that the range of an update lies in the
new bytes, that the value that was not written has no range, and that an update of an unchanged document writes no
revision and reports no range for a tracked catalog. Patching the reported ranges with values of equal length reads
back as the patched values.

### Builder Completion Beside Raw Edits: A Save Completes the Builder

**Test**: `PdfKitCore_RawObjectGraph_OutlineBuilder_CompletedBySaveBesideRawCatalogEdit`

Adds a bookmark through the outline builder and edits another catalog entry directly, then saves with no further call.
Asserts that the reopened file has the `/Outlines` entry and the bookmark, and the raw edit.

### No Experimental Tier: No Public Member Carries a Tier Mark

**Test**: `PdfKitCore_PublicApi_NoExperimentalOrObsoleteTier_Found`

Reads the attributes of every exported type of the assembly and of every public or protected member of those types.
Asserts that none carries the experimental or the obsolete attribute, so a public member is stable and documented, and
anything else is internal.

### Optional Features: Absent Models Are Never Null

**Tests**: `PdfDocument_OptionalFeatures_Absent_NeverNullWithIsPresentFalse`, `PdfForm_NoAcroForm_FormIsNotPresent`,
and `PdfOptionalContent_Document_NoProperties_IsNotPresentButNeverNull` (unit tests of the document, form, and optional
content units that verify this system requirement)

Reads the form, page labels, and optional content of a created document and of documents whose catalogs have no entry
or an entry of the wrong type, and of documents that have a form and page labels. Asserts that none is null, that
`IsPresent` is false for the absent ones and true for the present ones, that the absent ones have no fields, ranges,
groups, or issues, that an absent optional content shows everything, and that the encryption and XMP information of a
document stay null when absent.

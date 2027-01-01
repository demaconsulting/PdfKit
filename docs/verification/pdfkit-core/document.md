## Document

### Verification Approach

The `Document` subsystem is verified with integration tests in `Document/DocumentSubsystemTests.cs`. Each test drives
the subsystem through its entry points, `PdfDocument.Open` and `PdfDocument.Create`, edits and saves the document where
the scenario requires, and asserts on what the document, its pages, and its information report. The object store, change
tracker, page tree, pages, information, and date units are real, and so are the Parsing, Filters, Security, Writing, and
Objects subsystems below them; nothing is mocked. Saved output is opened again through the subsystem's own reading path,
which the reading scenarios verify against independent fixtures; the import scenario also counts the objects of the
saved file with the `ParsedPdf` test helper, which reads it with the Parsing subsystem.

The input files come from three sources: the hand-authored fixtures imported from CanvasNet (cross-reference kinds,
damaged files, page trees, filtered content), the seven pypdf-encrypted fixtures, which were produced by a separate
implementation (see `Fixtures/README.md`), and files built by the independent `PdfTestFileBuilder` for incremental
updates, versions, and document information, and for a file with compressed XMP metadata and annotations of every
kind on a cropped and rotated page, with named destinations in a `/Dests` dictionary and a name tree with kids.

The writing of trees, link annotations, and structure at save is not exercised by `Document/DocumentSubsystemTests.cs`.
Its subsystem-level evidence is the integration tests of the *StructureWriting* subsystem, in
`StructureWriting/StructureWritingSubsystemTests.cs`, listed in the last scenarios below. Their documents are built with
the structure builder, content builders, pages, a link annotation, and a tagged form, saved by this subsystem, and read
back with the *Structure* subsystem's reader, so they exercise the internal `TreeWriter` (the parent tree and the ID
tree), `PdfPage.AddLinkAnnotation`, and the completion of the structure by the saves of `PdfDocument`. The unit tests
of `TreeWriter`, `PdfPage`, and `PdfDocument` (through the structure builder tests) verify the details.

### Test Environment

The test that opens a file by path writes a temporary file in a FileScope `ScratchDirectory` under the system temporary
folder, which deletes it afterwards; otherwise N/A - standard test environment.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- A page's crop box mapped by a rotation is described by a quadrilateral that keeps its corners in order, with the
  rotated box as its bounds.
- Every page of a file with mixed boxes and rotations, one of them cropped and rotated by editing and saved, maps its
  crop box to the display rectangle from the origin with its displayed size.
- Review annotations added to a page read back through the typed readers (the marked text of a highlight, its popup, the
  replies, and the review state) and are appended to an opened document by an incremental update that keeps the original
  bytes.
- Content built on a page is appended isolated in `q` and `Q` or replaces the old content, gives a page that inherits
  its resources its own resources without changing the inherited ones, and a form created by the document is saved once
  for every page that paints it.
- A file opens identically from a stream, a path, an array, and memory, and the stream stays open.
- Classic, cross-reference stream, hybrid, and object-stream files show their page with its geometry, without repair.
- Header and catalog versions, the trailer, the catalog, and objects are reported; missing objects are null.
- Page geometry, content (each standard filter, arrays, blank pages), and document information are reported.
- Every pypdf fixture opens with its user password and decrypts its content and producer.
- Damaged fixtures open as repaired; an incremental update shows its newest page and every revision.
- A cyclic page tree ends without hanging; a page whose content starts a chain of 5000 streams with indirect lengths
  is read without exhausting the stack; a disposed document refuses its content.
- A created document saves to an empty document; every kind of fixture saved in full in every format reads back with
  the same pages, geometry, and content.
- Incremental saves keep the original bytes and append a section of the original's kind in its offset convention,
  rewrite compressed objects as plain objects, and write only edited objects; the documented refusals apply.
- Embedded fonts are written completed for the glyphs shown by full saves, incremental saves, and page imports.
- Added and replaced objects, information, and versions are written by the saves, including edits of information
  held directly in the trailer.
- Pages inserted, moved out of their subtree, and removed keep their effective attributes after saving, with correct
  counts and no empty nodes; page geometry and content edits are saved; pages imported in separate calls share one
  copy of their common font, links to pages that were not imported are removed, and only the needed objects are
  written; pages imported from an encrypted document name no crypt filter, in memory or after an incremental save.
- Pages imported with the default options bring the outline items that lead to them, the form fields whose widgets
  are on them, and the tagged structure of their content, which a reader finds again after saving; removing a page
  takes its outline items, widgets, and structure content with it.
- Content built repeatedly on a page wraps its existing content once and isolates each appended part, without changing
  another page that shares its content array, after a full and an incremental save.
- A page whose content is split over two streams is read as one list of operations without issues, and the edited list
  is saved incrementally as one content stream that reads back as the edited operations.
- Compressed XMP metadata reads as the stored text and parses; replaced metadata survives an incremental save as plain
  text after the original bytes, and removed metadata is gone after a further save.
- A file's annotations are read by type with one malformed entry reported, placed in display space on a cropped and
  rotated page, with their entries, oriented quadrilaterals, and popup, parent, and reply relationships.
- Its links give the URI, an explicit destination, named destinations from `/Dests` and from the name tree resolved to
  page indexes and views, and remote and launch files as written.
- A page label number tree with kids, a repeated kid, and a kid listing the root is read completely through the
  document's objects, and a small budget cuts the read and reports it.
- A document built with elements, pages, a link annotation, and a tagged form, saved, has its trees written by
  `TreeWriter` and read back by the structure reader with every content reference and the link found, and an
  identifier removed between two saves leaves no stale entry in the ID tree (evidence from the *StructureWriting*
  subsystem tests).
- An incremental update of a tagged document keeps the original bytes and appends the structure of a new page, read
  back with the original's (evidence from the *StructureWriting* subsystem tests).
- A document with several kinds of damage opens and reads, and its issues name the skipped page tree kid, the cycle,
  the dangling page content, and the replaced object, tree issues first and repair issues last.
- The appearance of widgets and free text annotations is selected by state and mapped into their rectangles, a turned
  form included.
- A highlight and a link give the text of the page under them, without the letters of annotation appearances.
- The fonts a document's pages use are listed with their embedding and pages, through the page tree, resources, and
  forms, and a saved copy lists the same fonts.
- The JavaScript a document carries is listed with its location, trigger, page, field name, and source, through the
  catalog, the name tree, the pages, the annotations, and the form, and a saved copy lists the same scripts.
- Whether a file is linearized is reported with the recorded parameters and whether the linearization still holds,
  through the file reader, the revisions, and saving: a linearized file is valid with two revisions, an incremental
  update of it is a later revision that makes it not valid, and a full save of it is not linearized.
- The viewer preferences, the page layout, and the page mode are read and written through the catalog, the change
  tracking, and saving: edits to an indirect preferences dictionary and to the layout are saved by a full save and by an
  incremental update that keeps the original revision, and read back with the outline and the page mode untouched.

### Test Scenarios

**DocumentSubsystem_Open_AllSources_ReadSameDocument**: the three-page fixture opens from a stream, a temporary file,
an array, and memory with the same pages, and the stream stays open. This scenario is tested by
`DocumentSubsystem_Open_AllSources_ReadSameDocument`.

**DocumentSubsystem_ObjectAccess_CatalogAndReferences_ResolvesObjects**: the trailer leads to the catalog, the catalog
to the cached page tree, and a missing number to the null object. This scenario is tested by
`DocumentSubsystem_ObjectAccess_CatalogAndReferences_ResolvesObjects`.

**DocumentSubsystem_Version_HeaderAndCatalog_ReportsEffectiveVersion**: a 1.3 header with a 2.0 catalog version
reports both, with 2.0 as the effective version. This scenario is tested by
`DocumentSubsystem_Version_HeaderAndCatalog_ReportsEffectiveVersion`.

**DocumentSubsystem_ReadPages_CrossReferenceKinds_FindsPage**: the classic, cross-reference stream, hybrid, and
object-stream fixtures each show one page with the expected media box and one revision, without repair. This scenario
is tested by `DocumentSubsystem_ReadPages_CrossReferenceKinds_FindsPage`.

**DocumentSubsystem_PageGeometry_MixedPages_ReportsEffectiveGeometry**: the three-page fixture reports own and
inherited media boxes, rotations 0, 90, and 180, and crop boxes equal to the media boxes. This scenario is tested by
`DocumentSubsystem_PageGeometry_MixedPages_ReportsEffectiveGeometry`.

**DocumentSubsystem_PageContent_FilteredStreams_DecodesContent**: the ASCII85, ASCIIHex, LZW, and RunLength fixtures
decode to the same content. This scenario is tested by `DocumentSubsystem_PageContent_FilteredStreams_DecodesContent`.

**DocumentSubsystem_PageContent_ArrayAndBlankPage_JoinsOrIsEmpty** (boundary): two content streams are joined with a
line feed, and a page without contents is empty. This scenario is tested by
`DocumentSubsystem_PageContent_ArrayAndBlankPage_JoinsOrIsEmpty`.

**DocumentSubsystem_DocumentInfo_InfoDictionary_ReportsTextAndDates**: a UTF-16 title, a literal author, an indirect
producer, and both dates are reported. This scenario is tested by
`DocumentSubsystem_DocumentInfo_InfoDictionary_ReportsTextAndDates`.

**DocumentSubsystem_Decryption_PypdfFixtures_DecryptsContentAndInfo**: each of the seven pypdf fixtures (revisions 2
to 6, including an empty and a non-ASCII password) opens with its user password and decrypts its content and
producer. This scenario is tested by `DocumentSubsystem_Decryption_PypdfFixtures_DecryptsContentAndInfo`.

**DocumentSubsystem_Encryption_PypdfFixtures_ReportsDetailsAndCredential**: an RC4-40 fixture opened with its user
password, an AES-128 fixture opened with its owner password, and an unencrypted fixture report their algorithm, key
length, and credential, or no details. This scenario is tested by
`DocumentSubsystem_Encryption_PypdfFixtures_ReportsDetailsAndCredential`.

**DocumentSubsystem_Repair_DamagedFixtures_FindsPages** (error path): the fixtures without cross-reference data, with
stream noise, and with a compressed page and no cross-reference data open as repaired with their page. This scenario
is tested by `DocumentSubsystem_Repair_DamagedFixtures_FindsPages`.

**DocumentSubsystem_IncrementalUpdate_ReplacedPage_ReadsNewestVersion**: an update that replaces a page shows the new
rotation and content, and both revisions end where the builder ended them. This scenario is tested by
`DocumentSubsystem_IncrementalUpdate_ReplacedPage_ReadsNewestVersion`.

**DocumentSubsystem_RevisionObjects_IncrementalUpdate_ListsChangedObjects**: a page rotated and an object added on an
opened file, saved incrementally and reopened, give a second revision that lists exactly the page and the added object
and frees nothing. This scenario is tested by `DocumentSubsystem_RevisionObjects_IncrementalUpdate_ListsChangedObjects`.

**DocumentSubsystem_MalformedInput_CyclicPageTree_EndsWalk** (error path): the cyclic page tree fixture yields no
pages within the timeout. This scenario is tested by `DocumentSubsystem_MalformedInput_CyclicPageTree_EndsWalk`.

**DocumentSubsystem_Diagnostics_DamagedDocument_ReportsIssuesWithoutThrowing** (error path): a file without
cross-reference data that defines page 3 twice, lists its own root and a missing object as kids, and gives the page a
dangling `/Contents`, opened with page validation, reads one page and reports a cycle, a skipped node, an invalid page
content entry, and a replaced object, in that order. This scenario is tested by
`DocumentSubsystem_Diagnostics_DamagedDocument_ReportsIssuesWithoutThrowing`.

**DocumentSubsystem_MalformedInput_IndirectLengthChain_ReadsContent** (error path): a page whose content stream starts a
chain of 5000 streams, each with its `/Length` referring to the next, returns the content of the first stream within
the timeout instead of overflowing the stack. This scenario is tested by
`DocumentSubsystem_MalformedInput_IndirectLengthChain_ReadsContent`.

**DocumentSubsystem_Disposal_DocumentAndPages_RefuseContentAccess** (error path): after disposal the page geometry is
still readable, while page content and object access throw `ObjectDisposedException`. This scenario is tested by
`DocumentSubsystem_Disposal_DocumentAndPages_RefuseContentAccess`.

**DocumentSubsystem_Create_SavedAndReopened_IsEmptyDocument**: a created document saved with a classic table and with
a cross-reference stream opens as a catalog without pages and without repair. This scenario is tested by
`DocumentSubsystem_Create_SavedAndReopened_IsEmptyDocument`.

**DocumentSubsystem_Save_FixtureFullSaves_ReopenWithSamePages**: the classic, cross-reference stream, hybrid,
object-stream, three-page, two-content-stream, and LZW fixtures are each saved with the default options, without
compression, with a cross-reference stream and object streams, and with an uncompressed cross-reference stream; every
copy opens without repair with the same media boxes, crop boxes, rotations, and decoded content. This scenario is
tested by `DocumentSubsystem_Save_FixtureFullSaves_ReopenWithSamePages`.

**DocumentSubsystem_IncrementalSave_ObjectStreamOriginal_AppendsStreamSection**: the compressed page of the
object-stream fixture is edited; the update starts with the original bytes, adds a cross-reference stream revision,
and shows the edit without repair. This scenario is tested by
`DocumentSubsystem_IncrementalSave_ObjectStreamOriginal_AppendsStreamSection`.

**DocumentSubsystem_IncrementalSave_HybridAndJunkPrefixedOriginals_ReopenWithoutRepair** (boundary): the hybrid
fixture's update is a classic section, and the update of the classic fixture behind junk follows its header-relative
offsets; both open without repair with two revisions and the edit. This scenario is tested by
`DocumentSubsystem_IncrementalSave_HybridAndJunkPrefixedOriginals_ReopenWithoutRepair`.

**DocumentSubsystem_SaveRefusals_UnsupportedSaves_Refused** (error path): incremental saves of a created and a
repaired document throw `InvalidOperationException`; incremental and plain full saves of the RC4 fixture throw
`PdfUnsupportedFeatureException`; a requested decrypted copy has the decrypted content. This scenario is tested by
`DocumentSubsystem_SaveRefusals_UnsupportedSaves_Refused`.

**DocumentSubsystem_EditObjects_AddedAndReplacedObjects_Saved**: a page replaced with `SetObject`, referring to a
content stream added with `AddObject`, is shown by a full and an incremental save. This scenario is tested by
`DocumentSubsystem_EditObjects_AddedAndReplacedObjects_Saved`.

**DocumentSubsystem_ChangeTracking_NestedEdit_OnlyEditedObjectWritten**: after every object is read, an entry added to
a font dictionary nested in a page's direct resources makes the page the only object of the update. This scenario is
tested by `DocumentSubsystem_ChangeTracking_NestedEdit_OnlyEditedObjectWritten`.

**DocumentSubsystem_EditDocumentInfo_SetAndRemove_Saved**: a title with a non-Latin character and a creation date are
added to a fixture without information and saved incrementally; an author is set and a subject set and removed on a
created document saved in full; all read back as set. This scenario is tested by
`DocumentSubsystem_EditDocumentInfo_SetAndRemove_Saved`.

**DocumentSubsystem_EditDocumentInfo_DirectInfoDictionary_Saved** (boundary): a cross-reference stream file whose
trailer holds the title and producer directly keeps both in an unedited full save, as an object; after setting the
author, a full save and an incremental save (a second revision, not repaired) both read back with all three entries.
This scenario is tested by `DocumentSubsystem_EditDocumentInfo_DirectInfoDictionary_Saved`.

**DocumentSubsystem_SetVersion_CreatedAndOpened_SavedVersion**: version 1.5 is the header of a saved created
document; version 2.0 set on a 1.7 fixture is the effective version of its incremental update, whose header stays
1.7. This scenario is tested by `DocumentSubsystem_SetVersion_CreatedAndOpened_SavedVersion`.

**DocumentSubsystem_EditPages_TwoLevelTree_KeepsEffectiveAttributes**: in a two-level tree, page 10 (300 by 400,
rotated 90, a Courier font inherited from node 3) is moved behind page 12 in node 4, page 12 is removed, and an A5 page
inserted first; after a full save the moved page has the same media box, rotation, and font, the root counts three
pages, and every node has kids and a matching count. This scenario is tested by
`DocumentSubsystem_EditPages_TwoLevelTree_KeepsEffectiveAttributes`.

**DocumentSubsystem_EditPageGeometry_SetValues_SavedIncrementally**: the second page of the three-page fixture gets a
fractional media box, a crop box, and rotation -90; the incremental update shows them (rotation 270) and leaves the
first page unchanged. This scenario is tested by `DocumentSubsystem_EditPageGeometry_SetValues_SavedIncrementally`.

**DocumentSubsystem_EditPageContent_SetAndAppend_Saved**: content appended to the two-stream fixture page and content
set on a new page are read back from a full and an incremental save. This scenario is tested by
`DocumentSubsystem_EditPageContent_SetAndAppend_Saved`.

**DocumentSubsystem_ContentOperations_EditedList_SavedIncrementally**: the operations of the two-stream fixture page,
wrapped in `q` and `Q` and stored, are saved incrementally; the saved page has one content stream whose operations are
`q`, the original operations, and `Q`. This scenario is tested by
`DocumentSubsystem_ContentOperations_EditedList_SavedIncrementally`.

**DocumentSubsystem_ImportPages_SharedFont_CopiedOnce**: the two pages of a source that share a font are imported in
separate calls; both refer to one font, the saved file holds exactly one font dictionary and seven objects (catalog,
root, two pages, font, two content streams), and the link to the third source page is removed. This scenario is
tested by `DocumentSubsystem_ImportPages_SharedFont_CopiedOnce`.

**DocumentSubsystem_ImportPages_EncryptedSource_CopiesWithoutCryptFilters**: the page of an AES-128 (version 4)
encrypted file built with `PdfTestFileBuilder` and `PdfTestEncryptor`, whose content streams name
`[/Crypt /FlateDecode]` with `[<</Name /StdCF>> null]` and `/Crypt` with `<</Name /Identity>>`, each once directly
and once through indirect `/Filter` (and `/DecodeParms`) objects, is imported into the
unencrypted classic fixture; the four copied content streams name no crypt filter and have no decode parameters, and
the incremental save keeps the original bytes, contains neither `/Crypt`, `/StdCF`, nor `/Encrypt`, reopens
unencrypted with two revisions, and the imported page's content decodes to the source's content. This scenario is
tested by `DocumentSubsystem_ImportPages_EncryptedSource_CopiesWithoutCryptFilters`.

**DocumentSubsystem_ImportPages_OutlinesFormsStructure_FollowPages**: pages of a source that has outline items, a form
with fields, and a tagged structure tree are imported into a target with its own outline, form, and structure; after
saving and reading back, the target's outline lists its own items followed by the items of the imported pages (an item
that led to a page that was not imported is absent), the form lists its own fields and the imported fields of the
imported pages (a name the target used is renamed), and the structure tree holds the target's own elements followed by
the imported ones, found by the reader for the imported pages. This scenario is tested by
`DocumentSubsystem_ImportPages_OutlinesFormsStructure_FollowPages`.

**DocumentSubsystem_RemovePage_OutlinesFormsStructure_Removed**: a page that has outline items, widgets, and tagged
content is removed from a document; after saving and reading back, the outline items that led to it are gone, its
widgets and the fields left empty are gone from the form, and its structure content and the elements left empty are
gone from the structure tree, while the other pages keep theirs. This scenario is tested by
`DocumentSubsystem_RemovePage_OutlinesFormsStructure_Removed`.

**DocumentSubsystem_BuildPageContent_AppendAndReplace_SavedIncrementally**: two pages of a built file inherit `/F1` from
their parent; text in a new font appended to the first page reads `q`, the old content, `Q`, and the new text with `/F2`
in its own `q` … `Q`, the first page has its own `/Font` with `/F1` and `/F2` while the second still inherits only
`/F1`, and the second page's replaced content is only the new rectangle, after an incremental save. This scenario is
tested by `DocumentSubsystem_BuildPageContent_AppendAndReplace_SavedIncrementally`.

**DocumentSubsystem_BuildPageContent_SharedContentsRepeatedAppends_IsolatedPerPage**: two pages of an opened file name
the same indirect `/Contents` array; three rectangles built on the first page read `q`, the old content, `Q`, and each
rectangle in its own `q` … `Q`, while the second page still reads only the old content, after both a full and an
incremental save. This scenario is tested by
`DocumentSubsystem_BuildPageContent_SharedContentsRepeatedAppends_IsolatedPerPage`.

**DocumentSubsystem_BuildPageContent_SharedIndirectResources_OtherPageUnchanged**: two pages of an opened file name the
same indirect `/Resources` dictionary, whose `/Font` is indirect too; a graphics state and Helvetica text built on the
first page give it its own resources with `/F1`, `/F2`, and `/ExtGState` after an incremental save, while the second
page still names the shared dictionary holding only `/F1`, and the update rewrites neither shared dictionary. This
scenario is tested by `DocumentSubsystem_BuildPageContent_SharedIndirectResources_OtherPageUnchanged`.

**DocumentSubsystem_CreateForms_FormPaintedOnTwoPages_SavedOnce**: a form with Times-Italic text, created by the
document and painted on two pages, is saved as one form object that both pages name `/Fm1`, with its text content.
This scenario is tested by `DocumentSubsystem_CreateForms_FormPaintedOnTwoPages_SavedOnce`.

**DocumentSubsystem_CompleteFontsOnSave_FullIncrementalAndImport_WriteCompletedFonts**: the synthetic embedded font is
drawn on a created page and on a page of an opened fixture; the full save, the incremental save, and the copy imported
into another document each hold a font program that is the subset of the glyphs shown with it. This scenario is
tested by `DocumentSubsystem_CompleteFontsOnSave_FullIncrementalAndImport_WriteCompletedFonts`.

**DocumentSubsystem_Quadrilateral_RotatedPageBox**: a 200 by 100 page's crop box turned by 90 degrees keeps its
corners in order at (0, 0), (0, 200), (-100, 200), and (-100, 0), with bounds (-100, 0) to (0, 200). This scenario is
tested by `DocumentSubsystem_Quadrilateral_RotatedPageBox`.

**DocumentSubsystem_DisplaySpace_MixedRotations_EachPageFromTopLeft**: every page of the mixed media box and rotation
fixture, its first page cropped to (10, 20, 110, 220) and rotated by 270 degrees, saved, and reopened, has the displayed
width and height of its crop box (swapped for quarter turns) and maps the crop box to the display rectangle from the
origin; the edited page shows its upper-right crop corner at the origin. This scenario is tested by
`DocumentSubsystem_DisplaySpace_MixedRotations_EachPageFromTopLeft`.

**DocumentSubsystem_ReadXmp_HandWrittenFile_TextAndXml**: the hand-written annotated file's Flate-compressed metadata
reads as the stored packet and parses to its element's text. This scenario is tested by
`DocumentSubsystem_ReadXmp_HandWrittenFile_TextAndXml`.

**DocumentSubsystem_WriteXmp_IncrementalSaveThenRemove_Persisted**: replaced metadata is saved incrementally after the
unchanged original bytes as plain text, reads back after reopening, and is absent after removing it and saving in
full. This scenario is tested by `DocumentSubsystem_WriteXmp_IncrementalSaveThenRemove_Persisted`.

**DocumentSubsystem_Annotations_HandWrittenFile_TypedPlacedAndLinked** (error path included): nine annotations (six
links, a highlight, its popup, and a reply note) are typed and the string entry is reported; the first link's
rectangle on the page cropped to (36, 36, 576, 756) and rotated by 90 degrees is displayed at (664, 36) with size 20 by
100; the highlight's author, text, date with offset, oriented quadrilateral, popup, and reply are read. This scenario is
tested by `DocumentSubsystem_Annotations_HandWrittenFile_TypedPlacedAndLinked`.

**DocumentSubsystem_Links_HandWrittenFile_ActionsAndDestinationsResolved**: the URI, the explicit `XYZ` destination on
page 2, the `/Dests` name `chap1` (`Fit`, page 2), the name tree string `sec-b` in the second kid (`FitH` 500, page 2,
through a `/D` dictionary), the remote file `other.pdf` with its raw destination, and the launch file `run.bat`. This
scenario is tested by `DocumentSubsystem_Links_HandWrittenFile_ActionsAndDestinationsResolved`.

**DocumentSubsystem_NumberTrees_HandWrittenTree_LookupBounded** (boundary): the `/PageLabels` tree of a hand-written
file, a root with two kids (the second listed twice and listing the root again), gives keys 0, 3, and 9 with key 3's
style `/D` read through the document; a budget of two tree entries gives fewer keys and reports truncation. This
scenario is tested by `DocumentSubsystem_NumberTrees_HandWrittenTree_LookupBounded`.

**StructureWritingSubsystem_BuiltDocument_ReaderFindsElementsContentAndLinks**: a created document with a paragraph, a
link, and a note that is a tagged form is saved and reopened; the parent tree, the page and form entries, and the link
annotation written by this subsystem lead the structure reader to every element and content reference, the form's note
text and the link's annotation are found, no letter or annotation is unreferenced, and the PDF/UA checker reports
nothing. This scenario exercises the writing of the trees, the link annotation, and the structure at save, and is
tested by `StructureWritingSubsystem_BuiltDocument_ReaderFindsElementsContentAndLinks`, a test of the *StructureWriting*
subsystem.

**StructureWritingSubsystem_IdsRemovedBetweenSaves_IdTreeShrinksInPlace** (boundary): 100 identified elements are saved,
then all but ten identifiers are removed and the document is saved again; the root of the ID tree changes, the first
root object is emptied, the remaining identifiers are found by the reader, and the removed ones are not. This scenario
exercises the writing of the ID tree on repeated saves and is tested by
`StructureWritingSubsystem_IdsRemovedBetweenSaves_IdTreeShrinksInPlace`, a test of the *StructureWriting* subsystem.

**StructureWritingSubsystem_IncrementalSave_KeepsOriginalBytes**: a tagged original is opened, a page with a second
paragraph is added, and the document is saved incrementally; the output starts with the original bytes, has two pages
and two top-level elements with the next parent tree key 2, and the second page's content resolves to its element. This
scenario exercises the structure at an incremental save and is tested by
`StructureWritingSubsystem_IncrementalSave_KeepsOriginalBytes`, a test of the *StructureWriting* subsystem.

**DocumentSubsystem_OptionalContent_LayeredDocument_ReadAndEvaluated**: a document with a layer that is on, one that is
off by default but prints, and one that never prints, a default and an alternate configuration with a display order, and
a note annotation in the printing layer reads the three groups, the order, and the alternate configuration without
issues; the groups' default states are on, off, and on; printing turns the second on and the third off; a membership
dictionary (`AllOn` over the first two groups) and an expression (`And` of the first group and `Not` of the second) are
evaluated for viewing and printing with the hand-computed results; the annotation is hidden when viewing and visible
when printing. This scenario is tested by `DocumentSubsystem_OptionalContent_LayeredDocument_ReadAndEvaluated`.

**DocumentSubsystem_Form_FilledDocument_Read**: a two-page document with a person group (a text field and a check box
that inherit the group's type), a radio group whose states index `/Opt`, a multiple selection list, and a signed
signature field, with a form-level default appearance and `/NeedAppearances`, reads the six fields in tree order, the
inherited default appearance, the counts (four filled, one signed), the text, the check box and radio export values, and
the selected export and display values; the widgets know their pages (from `/P` and from the annotation scan), the
display rectangle of the text field's widget is the hand-computed one, and the widget gives the page's annotation. This
scenario is tested by `DocumentSubsystem_Form_FilledDocument_Read`.

**DocumentSubsystem_EmbeddedFiles_Document_Read**: a document with a compressed attachment in the name tree, a file
attachment annotation on the second page, an associated file in the catalog's `/AF`, and a portfolio collection with
one schema field lists the three files in the documented order (tree, annotation, associated) with their sources; the
annotation's file has the page index 1, the associated file its `Data` relationship, the attachment its description, its
decoded bytes, and a matching MD5 checksum; the portfolio has the tile view and its field; and nothing is reported. This
scenario is tested by `DocumentSubsystem_EmbeddedFiles_Document_Read`.

**DocumentSubsystem_PageLabelsAndXmp_Document_Read**: a document of three pages with lowercase Roman numbering from the
first page and prefixed decimal numbering (`Ch-` from 7) from the second, the catalog language `en-GB`, and PDF/A-2b
metadata with a title gives the labels `i`, `Ch-7`, and `Ch-8`, the page of `Ch-8` as index 2, no page label
issues, the language, the identification `PDF/A-2b`, the title, and no metadata issues. This scenario is tested by
`DocumentSubsystem_PageLabelsAndXmp_Document_Read`.

**DocumentSubsystem_Outline_HandWrittenFile_TitlesLevelsAndDestinations**: a hand-written two-page document whose
outline has a chapter titled with a UTF-16 string (`Café`) with a section under it, a chapter that names a destination
in `/Dests`, and a section whose `/Next` lists the first chapter again gives the titles `Café`, `Section`, and `End`,
the levels `0 1 0`, the pages `0 1 1`, the name `end` of the third item's destination, and one `MetadataDefect` for the
repeat, with the truncated flag not set. This scenario is tested by
`DocumentSubsystem_Outline_HandWrittenFile_TitlesLevelsAndDestinations`.

**DocumentSubsystem_OutlineWriting_BuilderSavedFullAppendedAndReplaced_ReadsBack**: a two-page document with a bookmark
`First` that has a child `First child` is saved. A copy of the saved file gets a second bookmark `Second` (a position
view of page 2) through the outline builder and is saved as an incremental update; another copy has its outline
replaced by the bookmark `Only` and is saved in full. The appended file lists `First` and `Second` with the pages `0 1`,
keeps the child of `First`, and has no outline issues; the replaced file lists only `Only`. This scenario is tested by
`DocumentSubsystem_OutlineWriting_BuilderSavedFullAppendedAndReplaced_ReadsBack`.

**DocumentSubsystem_FontInventory_MixedFonts_ReportsMissingEmbeddingWithPages**: a hand-written three-page document
(written in PDF syntax by the `FontInventoryTestFile` helper) whose pages 0 and 1 use Helvetica, whose page 1 also draws
a form that uses an embedded subset TrueType font, and whose page 2 uses that font directly, is read with
`PdfFontInventory.Read`. The inventory is not all embedded; the only font that is not embedded is Helvetica, used by the
pages 0 and 1; the embedded font is used by the pages 1 and 2. A full save of the document, opened again, gives the same
names, kinds, flags, and pages. This scenario is tested by
`DocumentSubsystem_FontInventory_MixedFonts_ReportsMissingEmbeddingWithPages`.

**DocumentSubsystem_JavaScriptInventory_AllLocations_ListedWithTriggers**: a hand-written one-page document (written in
PDF syntax by the `JavaScriptTestFile` helper) with a script in the name tree, the open action, the catalog's `/AA`, the
page's `/AA`, a link's `/A`, a text field merged with its widget (`/AA` `K`), and a form field that no page lists (`/AA`
`C`) is read with `PdfJavaScriptInventory.Read`. All seven location kinds are found, seven scripts in the order name
tree, open action, catalog action, page action, link, widget, and loose field; the widget's field name is `total` and
the loose field's is `loose`; there are no issues and no truncation. A full save of the document, opened again, gives
the same locations, triggers, names, pages, field names, and sources. This scenario is tested by
`DocumentSubsystem_JavaScriptInventory_AllLocations_ListedWithTriggers`.

**DocumentSubsystem_Linearization_LinearizedFileAndIncrementalUpdate_ValidThenInvalid**: a linearized file (written by
the `LinearizedTestFile` helper) is opened and read as a valid linearization with two revisions and the page count of
the document; its title is edited and the document is saved incrementally and in full. The incremental update, opened
again, has three revisions, reports a later revision, and is not valid, and keeps the edited title; the full save is not
linearized and keeps the title. This scenario is tested by
`DocumentSubsystem_Linearization_LinearizedFileAndIncrementalUpdate_ValidThenInvalid`.

**DocumentSubsystem_CustomProperties_SetSaveIncrementalRemove_Persisted**: two XMP properties set on a created document
with an Info entry are saved; an opened copy changes one and removes the other in an incremental update, and that file
removes the last one in another. Each update keeps the bytes before it and adds one revision, every state reads its own
values, and the Info entry is untouched. This scenario is tested by
`DocumentSubsystem_CustomProperties_SetSaveIncrementalRemove_Persisted`.
**DocumentSubsystem_ViewerPreferences_WrittenAndSaved_ReadBackFullAndIncremental**: a file written independently with an
indirect preferences dictionary (title display false, reading direction left to right), an outline with one item, and
the page mode `UseOutlines` is opened and read; the title display is set true, the direction is removed, the print
scaling is set, and the layout is set to two columns with the right column first; the document is saved incrementally
and in full. The update keeps the original bytes and has two revisions; both saved files read the title display true, no
direction, the print scaling, the layout, the unchanged page mode and outline item, and no issues; the original file
still reads the title display false and the default layout. This scenario is tested by
`DocumentSubsystem_ViewerPreferences_WrittenAndSaved_ReadBackFullAndIncremental`.

**DocumentSubsystem_NamedDestinations_MergedSavedAndLargeTree_FoundByLinksAndOutline**: a two-page file with the name
`old` gets the name `new` (page 2), a link to `new`, and an outline item that names `old` in an incremental update; a
second document registers 70 names. The reopened update resolves the link to page index 1 and the outline item to page
index 0, and the 70 names are written as a tree with `/Kids` whose every name is found by the document's lookup. This
scenario is tested by `DocumentSubsystem_NamedDestinations_MergedSavedAndLargeTree_FoundByLinksAndOutline`.

**DocumentSubsystem_ReviewAnnotations_HighlightNoteAndStates_ReadBackAndAppendedIncrementally**: a page with the line
"Reviewed text here" gets a highlight with a popup over the letters of the word "Reviewed" (the quadrilaterals of the
extracted letters) and a note that replies to it; the saved file is reopened and an `Accepted` state change by another
author is added in an incremental update. The reopened update has two revisions and starts with the original bytes; the
highlight marks the text "Reviewed" in the new page and in the page it was added to, has its popup, lists the note and
the state change as replies, and resolves the review state `Accepted` by the author of the change. This scenario is
tested by `DocumentSubsystem_ReviewAnnotations_HighlightNoteAndStates_ReadBackAndAppendedIncrementally`.

**DocumentSubsystem_PageLabelsWriting_SetReplacedAndRemoved_PagesReportLabels**: a hand-written six-page file labeled
`i`, `ii`, `1` to `4` has its labels replaced by uppercase Roman numerals from the first page and decimal labels with
the prefix `p` from the fifth page with the first number 10; the pages report `I II III IV p10 p11` in the document at
once, in a full save, and in an incremental update; after the labels are removed and the file is saved, the pages report
`1` to `6` and there are no page labels. This scenario is tested by
`DocumentSubsystem_PageLabelsWriting_SetReplacedAndRemoved_PagesReportLabels`.

**DocumentSubsystem_EmbeddedFileWriting_AttachmentsAndAssociatedFiles_ListedAndMerged**: a one-page file with the
attachment `first.txt` gets, through the document, an associated Markdown source for the catalog and an associated file
for page 1 (relationship `Alternative`); the embedded files are listed as three at once, before saving, and, after a
full save and after an incremental update, with the relationships `Source` and none, the page index 0 of the page file,
the data, verified checksums, and no issues, and the update starts with the original bytes. This scenario is tested by
`DocumentSubsystem_EmbeddedFileWriting_AttachmentsAndAssociatedFiles_ListedAndMerged`.

**DocumentSubsystem_PdfAOutput_TaggedDocumentWithSource_WrittenAndChecked**: a tagged document with a title, a language,
and an author, enabled for PDF/UA-1 and PDF/A-3a with an embedded Markdown source as a `Source` associated file, is
saved and reopened: the identification reads part 3, conformance `A`, and the PDF/UA part 1, the single associated file
has the relationship `Source`, the catalog has one output intent, and the PDF/A and PDF/UA checkers report nothing. This
scenario is tested by `DocumentSubsystem_PdfAOutput_TaggedDocumentWithSource_WrittenAndChecked`.

**DocumentSubsystem_PdfAChecker_LevelsOfParts_ClaimedAndExplicitChecked**: a document written as PDF/A-3 is given the
claim of each of the levels 1a, 1b, 2a, 2b, 2u, 3a, 3b, 3u, 4, 4e, and 4f (PDF/A-4 with a PDF 2.0 header, `pdfaid:rev`
2020, no information dictionary, and level F with an attached file), saved, and reopened; it reports nothing as claimed
and as the level named, before and after the save, the claim maps back to the level, and a claim of a part that this
version does not check (PDF/A-9) is reported as unsupported. This scenario is tested by
`DocumentSubsystem_PdfAChecker_LevelsOfParts_ClaimedAndExplicitChecked`.

**DocumentSubsystem_AnnotationAppearance_WidgetAndFreeText_SelectedAndMapped**: a check box in the state Yes, a text
field with one appearance stream, and a free text note whose 200 by 40 form is turned 90 degrees give the state Yes, a
pure translation to (100, 580), and a page map that sends the form's corners (0, 0) and (200, 40) to (340, 300) and
(300, 500), the corners of the note's rectangle. This scenario is tested by
`DocumentSubsystem_AnnotationAppearance_WidgetAndFreeText_SelectedAndMapped`.

**DocumentSubsystem_AnnotationText_HighlightAndLink_MarkedAndLinkText**: a page with "Hello" and "World" on two lines,
a highlight with a quadrilateral over "World", a link with a rectangle over "Hello", and a stamp whose appearance draws
"Stamp" over "Hello", extracted with stamps selected, give "World" and "Hello": the stamp's letters are in the page text
but not in the quotes. This scenario is tested by `DocumentSubsystem_AnnotationText_HighlightAndLink_MarkedAndLinkText`.

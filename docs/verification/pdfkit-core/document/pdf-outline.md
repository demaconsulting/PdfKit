### PdfOutline

#### Verification Approach

The `PdfOutline` unit is verified with unit tests in `Document/PdfOutlineTests.cs` (reading) and
`Document/PdfOutlineBuilderTests.cs` (writing). Each reading test creates a document with
`PdfDocument.Create` (through the `AnnotationTestFile` helper) and writes the outline as low-level objects into its
catalog, so the entries that produce each expected title, level, and target are visible in the test and no PdfKit
writer is involved in the structure under test. Links (`/First`, `/Next`, `/Parent`) are set by a small helper in the
test, and the cyclic and broken structures are written directly: an item that lists itself or an earlier item as its
sibling, a child list that leads back to an ancestor, a `/First` that is a number, and a `/Next` that names an object
that does not exist. Titles are written as PDFDocEncoding bytes and as UTF-16BE with a byte order mark. The bounds are
checked against the internal constants, which the tests of this repository may read: a chain of 70 nested items, a list
of 100,001 items, and a title of 5,000 characters. The document-level property is covered in the same tests: the cached
instance, concurrent first access from eight tasks, and the disposed document.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A nested outline gives the top-level items in order, their children, their levels, the open state, and a walk in
  pre-order; a document without an outline, and one whose `/Outlines` is not a dictionary, have an empty outline.
- Titles are decoded from UTF-16 and PDFDocEncoding; a missing or wrongly typed title is empty and a long title is cut,
  each reported once.
- The destination of an item is read from `/Dest` (explicit or named) or a go-to action, an item with a URI action or
  with nothing has none, and a name that is not found is unresolved.
- The color and style are read; undefined style bits are dropped and a color that is not three numbers is null.
- A cycle, a repeated item, and links that lead to nothing end their list with one issue each, without throwing, and the
  items read before are kept.
- Items beyond 100,000 and levels beyond 64 are not read and are reported as limits with the truncated flag set.
- The property returns one instance, also under concurrent first access, and throws `ObjectDisposedException` after
  disposal.
- The outline builder writes nested items that the reader reads back with the same titles, levels, destinations, states,
  colors, and styles; the links and counts follow ISO 32000-2 §12.3.3; an existing outline is appended to (in full and
  incremental saves) or replaced when asked; an unused builder writes nothing; and invalid items are refused.

#### Test Scenarios

The writing scenarios are listed after the reading scenarios. The builder tests are in
`Document/PdfOutlineBuilderTests.cs` and write through the public builder, then check the result with the reader of a
reopened document and with the raw dictionaries for the entries the reader does not expose.

**PdfOutline_Document_NoOutlineOrBadRoot_EmptyAndCached**: a document without `/Outlines` has an empty outline (the
same instance on every access, no issues) and one whose `/Outlines` is a number has an empty outline and one
`MetadataDefect`. This scenario is tested by `PdfOutline_Document_NoOutlineOrBadRoot_EmptyAndCached`.

**PdfOutline_Items_NestedTree_LevelsChildrenAndPreOrder**: an outline of two top-level items with three levels
(`A`, `A1`, `A2`, `A2a`, `B`, `B1`) gives the top level, the children, the levels `0 1 1 2 0 1`, the pre-order of every
item and of one subtree, the open state from `/Count`, the item dictionary, and an out-of-range index is refused. This
scenario is tested by `PdfOutline_Items_NestedTree_LevelsChildrenAndPreOrder`.

**PdfOutline_Titles_Utf16AndPdfDocEncoding_Decoded**: a title written as UTF-16BE with a byte order mark reads as the
text it encodes, and one written with the PDFDocEncoding byte 0x80 reads with a bullet. This scenario is tested by
`PdfOutline_Titles_Utf16AndPdfDocEncoding_Decoded`.

**PdfOutline_Destinations_ExplicitNamedAndActions_Resolved**: an explicit `XYZ` destination, a name found in `/Dests`, a
name not found, a go-to action, a URI action, and an item with neither give the page, the view, the name, an
unresolved destination, the destination of the action, an action without a destination, and no action or destination.
This scenario is tested by `PdfOutline_Destinations_ExplicitNamedAndActions_Resolved`.

**PdfOutline_Style_ColorAndFlags_Read** (boundary): a red bold italic item, one with undefined style bits, one with a
text `/F`, and colors of two numbers and with a name give the color, the defined bits only, and null. This scenario is
tested by `PdfOutline_Style_ColorAndFlags_Read`.

**PdfOutline_Links_CyclesAndBrokenChains_EndWithIssues** (error path): a child list that leads back to the first item,
a `/First` that is a number, and a `/Next` that names a missing object keep every item read, report the repeat and the
broken links as two distinct defects, and do not set the truncated flag. This scenario is tested by
`PdfOutline_Links_CyclesAndBrokenChains_EndWithIssues`.

**PdfOutline_Links_SelfReference_ReadOnce** (boundary): an item whose `/Next` is itself is read once with one issue.
This scenario is tested by `PdfOutline_Links_SelfReference_ReadOnce`.

**PdfOutline_Titles_MissingOrTooLong_EmptyOrCutWithIssue** (boundary): items without a title, with a number as the
title, and with a title of 5,000 characters give empty titles and one of 4,096 characters, with two distinct issues.
This scenario is tested by `PdfOutline_Titles_MissingOrTooLong_EmptyOrCutWithIssue`.

**PdfOutline_Bounds_TooDeep_TruncatedWithLimitIssue**, **PdfOutline_Bounds_TooManyItems_TruncatedWithLimitIssue**
(boundary): a chain of 70 nested items gives 64 items (levels 0 to 63), the truncated flag, and one `LimitReached`
issue named `OutlineDepth`; 100,001 top-level items give 100,000 and one `LimitReached` issue named `OutlineItems`.
These scenarios are tested by the tests of the same names.

**PdfOutline_Document_DisposedAndConcurrent_ThrowsAndSharesInstance** (error path): eight concurrent first accesses
return one instance, and the property throws `ObjectDisposedException` after disposal. This scenario is tested by
`PdfOutline_Document_DisposedAndConcurrent_ThrowsAndSharesInstance`.

**PdfOutlineBuilder_Add_NestedItems_RoundTrip**: a three-page document gets an outline with an open chapter, a section
with a position view and magnification, a section with a UTF-16 title (`Café – 概要`), a fit width view, a bold
italic style, and an RGB color, and a chapter with a named destination and a child with a fit rectangle view; the saved
and reopened document gives the titles, levels, pages, kinds, positions, open states, color, style, the unresolved named
destination with its name, five items in all, and no issues. This scenario is tested by
`PdfOutlineBuilder_Add_NestedItems_RoundTrip`.

**PdfOutlineBuilder_Complete_LinksAndCounts_FollowSpecification**: an outline of `A` (open) with `A1` (open, two
children) and `A2`, and `B` (closed) with two children gives, in the raw dictionaries of the reopened file, the root
count 6, the counts 4 for `A`, 2 for `A1`, and -2 for `B`, no count for the leaf `A2`, and the `/First`, `/Last`,
`/Next`, `/Prev`, and `/Parent` links in both directions. This scenario is tested by
`PdfOutlineBuilder_Complete_LinksAndCounts_FollowSpecification`.

**PdfOutlineBuilder_Complete_Titles_UseTextStringEncoding**: the title `Plain Café` is stored in PDFDocEncoding (no byte
order mark) and `概要` as UTF-16BE with the byte order mark, and both decode back. This scenario is tested by
`PdfOutlineBuilder_Complete_Titles_UseTextStringEncoding`.

**PdfOutlineBuilder_Complete_ReadAndSaveAgain_ReusesObjectsAndShowsChanges**: reading the outline of the document writes
the builder's items; opening the parent and reading again shows the change at once with a new snapshot, and saving twice
gives files whose sizes differ by only the sign of one count, so the objects were reused. This scenario is tested by
`PdfOutlineBuilder_Complete_ReadAndSaveAgain_ReusesObjectsAndShowsChanges`.

**PdfOutlineBuilder_Complete_ExistingOutline_AppendsInFullAndIncrementalSaves**: a saved file with two top-level items
(one with a child) gets two more, one with a child, in a full save and in an incremental update; both results list the
four items in order with the pages, the children, the root count 6, and the links around the join, and the incremental
update starts with the original bytes. This scenario is tested by
`PdfOutlineBuilder_Complete_ExistingOutline_AppendsInFullAndIncrementalSaves`.

**PdfOutlineBuilder_Complete_AppendedAndSavedRepeatedly_EveryItemWrittenOnce**: a saved file with two top-level items is
opened, `Three` is appended and the document saved, `Four` is appended and saved again, and then a child is added to the
already written `Three` and `Five` (with a child) is appended before the last save, in a full and an incremental
variant; the result lists the five items once and in order with the children, the root count 8 and total count 8, and
the `/Prev` and `/Next` chain from `/First` visits exactly the five items and ends at the root's `/Last`, so no item is
orphaned or listed twice. This scenario is tested by
`PdfOutlineBuilder_Complete_AppendedAndSavedRepeatedly_EveryItemWrittenOnce`.

**PdfOutlineBuilder_Complete_FreshOutlineSavedRepeatedly_EveryItemWrittenOnce**: for a document without an outline and
for one whose outline is replaced, an item is saved, then a second item and a child of the first are added and the
document is saved again; the result lists `A` with its child and `B` once with the count 3. This scenario is tested by
`PdfOutlineBuilder_Complete_FreshOutlineSavedRepeatedly_EveryItemWrittenOnce` (both modes).

**PdfOutlineBuilder_Complete_ReadBetweenAppends_EveryItemListedOnce**: items are appended to an existing outline with a
read of the document's outline after each; the reads list `Old, A` and then `Old, A, B`, with the total count 3. This
scenario is tested by `PdfOutlineBuilder_Complete_ReadBetweenAppends_EveryItemListedOnce`.

**PdfOutlineBuilder_ReplaceExisting_ReplacesOrRemovesOutline**: with `ReplaceExisting` set, a new item replaces the
saved outline, and with no items the outline is removed from the catalog. This scenario is tested by
`PdfOutlineBuilder_ReplaceExisting_ReplacesOrRemovesOutline`.

**PdfOutlineBuilder_Complete_NoItems_WritesNothing** (boundary): a builder obtained and never used leaves no `/Outlines`
entry after the outline is read and the document is saved. This scenario is tested by
`PdfOutlineBuilder_Complete_NoItems_WritesNothing`.

**PdfOutlineBuilder_Add_InvalidArguments_Throw** (error path): a null title or destination, a title of 4,097
characters, a destination page of another document, undefined style bits (as an argument and as a property), and a gray
color are refused; a chain of 64 levels is accepted and the 65th level is refused; and the builder of a disposed
document throws `ObjectDisposedException`. This scenario is tested by `PdfOutlineBuilder_Add_InvalidArguments_Throw`.

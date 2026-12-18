### PdfJavaScriptInventory

#### Verification Approach

The `PdfJavaScriptInventory` unit is verified with unit tests in `Document/PdfJavaScriptInventoryTests.cs`. Each test
writes a whole PDF file in PDF syntax with the `JavaScriptTestFile` helper, which uses the independent
`PdfTestFileBuilder`: the catalog (with the entries a test gives it: `/Names`, `/OpenAction`, `/AA`, and `/AcroForm`),
the page tree, the pages (from object 100000), and the objects a test numbers freely below that (action dictionaries,
`/JS` streams, annotations, and form fields), so the entry that decides each expected location, trigger, page, field
name, or source is visible in the test and no PdfKit writer is involved in the structure under test. Expected values are
hand-evaluated from the file: the literal strings and streams written, the keys of the additional-actions dictionaries,
and the order in which the read meets the places (the name tree, the open action, the catalog's additional actions, then
each page's additional actions and annotations, then the form fields).

Damaged and hostile structures are produced directly: an action that is a number or an array, an `/AA` that is a number,
an `/Annots` entry that is a number, an `/Annots` value that is a number, a JavaScript action without source or with an
integer source, a `/JS` stream with an invalid hexadecimal filter, a chain of two actions that follow each other, a
`/Next` array that lists itself, a 100,000-character stream that compresses to a few hundred bytes (a decompression bomb
for a small source limit), and a field with 1,001 widgets (one more than the form reader keeps). The documents made with
PdfKit (`PdfDocument.Create`) prove that a generated document has no JavaScript, and an edit of an opened document
proves that the inventory is read afresh. A consistency test compares the inventory with the `ForbiddenAction` issues of
`PdfAChecker`.

The subsystem and system scenarios are in the *Document* and *PdfKitCore* verification documents.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Scripts are found in the name tree (also with kids), the open action (a destination is not a script), the catalog's
  additional actions, the pages' additional actions, the actions and additional actions of annotations of any subtype,
  and the additional actions of form fields, each with its location, trigger (as stored), page index, and field name.
- A field merged with its widget that a page lists is listed once, as an annotation with the page index and the full
  field name; the additional actions of a parent field or of a field no page lists are form field actions.
- Chains are followed along `/Next` (one action or an array, to any depth) through actions of other kinds, the scripts
  after the first are chained, and a cycle ends with one defect.
- The source is decoded as a text string from a string or a stream (UTF-16, UTF-8, PDFDocEncoding, filters), cut at
  `MaxSourceLength` without splitting a surrogate pair and flagged, and a stream beyond the byte limit is not decoded.
- Only JavaScript actions are listed; a `/JS` entry makes an action JavaScript whatever its type says.
- Damaged entries are skipped or listed with an empty source with one JavaScript defect each, without throwing; limits
  report a limit-reached issue named after the option and set the truncated flag, and an inventory that is empty and
  truncated is not a proof of no JavaScript.
- The inventory is read again on each call; a cancelled token and invalid arguments throw the documented exceptions.
- The inventory agrees with `PdfAChecker` on whether a document has JavaScript.

#### Test Scenarios

**PdfJavaScriptInventory_Read_NoJavaScript_EmptyAndNotTruncated**: a page with a link whose action is a URI action, and
a document created with PdfKit, give an empty inventory that is not truncated and has no issues. This scenario is tested
by `PdfJavaScriptInventory_Read_NoJavaScript_EmptyAndNotTruncated`.

**PdfJavaScriptInventory_Read_DocumentLocations_ListedWithNamesAndTriggers**: a name tree with a direct name and a kid,
an open action, and a catalog `/AA` with `WC` and `WS` give five scripts in the order name tree, open action, `WC`,
`WS`, with the names `first` and `second`, the triggers `WC` and `WS`, the object identifiers of the actions, no chain
flags, no truncation, and no issues. This scenario is tested by
`PdfJavaScriptInventory_Read_DocumentLocations_ListedWithNamesAndTriggers`.

**PdfJavaScriptInventory_Read_OpenActionDestinationAndDirectAction_HandledAsDocumented**: an open action that is a
destination array gives no script and no issue; an open action that is a direct dictionary gives one script without an
object identifier. This scenario is tested by
`PdfJavaScriptInventory_Read_OpenActionDestinationAndDirectAction_HandledAsDocumented`.

**PdfJavaScriptInventory_Read_PageAdditionalActions_ListedWithPageIndexAndTrigger**: the second of two pages has `/AA`
with `O` and `C`; two scripts with the page index 1 and the triggers `O` and `C` are listed. This scenario is tested by
`PdfJavaScriptInventory_Read_PageAdditionalActions_ListedWithPageIndexAndTrigger`.

**PdfJavaScriptInventory_Read_AnnotationActions_ListedWithPageIndex**: a link with `/A`, a text annotation with `/AA`
keys `E` and `X`, and a link on the second page give four scripts with the locations `AnnotationAction`,
`AnnotationAdditionalAction` (twice), and `AnnotationAction`, the page indexes 0, 0, 0, 1, and no field names. This
scenario is tested by `PdfJavaScriptInventory_Read_AnnotationActions_ListedWithPageIndex`.

**PdfJavaScriptInventory_Read_MergedFieldAndWidget_ListedOnceAsAnnotationWithFieldName**: a text field merged with its
widget, listed in `/Fields` and twice in the page's `/Annots`, with an `/A` and an `/AA` with `K` and `F`, gives three
scripts, each once, on page 0 with the field name `price`, and no field-level duplicates. This scenario is tested by
`PdfJavaScriptInventory_Read_MergedFieldAndWidget_ListedOnceAsAnnotationWithFieldName`.

**PdfJavaScriptInventory_Read_FieldsWithoutPageAnnotation_ListedAsFormFieldActions**: a parent field with an `/AA` `V`
and a child widget on the page with `/AA` `K`, and a second field that no page lists with `/AA` `C`, give the page's
annotation script first (field name `parent.child`), then the two form field actions (`parent` with `V` and `orphan`
with `C`, no page index). This scenario is tested by
`PdfJavaScriptInventory_Read_FieldsWithoutPageAnnotation_ListedAsFormFieldActions`.

**PdfJavaScriptInventory_Read_SourceFromStringsAndStreams_DecodedAsText**: five link actions whose source is a UTF-16
hex string, a plain stream, a Flate stream, a UTF-8 stream with a byte order mark and a non-ASCII letter, and a literal
string with escaped parentheses, a backslash, and an octal escape for the copyright sign, give the five decoded texts,
none truncated and no issues. This scenario is tested by
`PdfJavaScriptInventory_Read_SourceFromStringsAndStreams_DecodedAsText`.

**PdfJavaScriptInventory_Read_NextChain_FollowedAndMarkedChained**: a script action whose `/Next` is a URI action whose
`/Next` is a script action gives two scripts (the URI action is not listed); the second is chained, both have the
annotation location, and their object identifiers are those of the actions. This scenario is tested by
`PdfJavaScriptInventory_Read_NextChain_FollowedAndMarkedChained`.

**PdfJavaScriptInventory_Read_NextArrays_BranchesFollowedInOrderAndSelfReferenceEnds**: an action whose `/Next` is an
array of two scripts gives the three scripts in order, and a page action whose `/Next` is an indirect array that lists
itself and a script gives the action and the script once, without looping; there are no issues. This scenario is tested
by `PdfJavaScriptInventory_Read_NextArrays_BranchesFollowedInOrderAndSelfReferenceEnds`.

**PdfJavaScriptInventory_Read_NextCycle_EndsAndIsReported** (error path): two actions that are each other's `/Next` give
each once and one `JavaScriptDefect` warning with the code `javascript.defect` that says the chain returns to an action
it visited. This scenario is tested by `PdfJavaScriptInventory_Read_NextCycle_EndsAndIsReported`.

**PdfJavaScriptInventory_Read_SharedAction_ListedForEachPlace**: one action referenced by two links, with the first link
listed again by a second page, gives two scripts, one for each link. This scenario is tested by
`PdfJavaScriptInventory_Read_SharedAction_ListedForEachPlace`.

**PdfJavaScriptInventory_Read_OtherActions_NotListedButJsEntryIs**: links with URI, launch, go-to, named, and
submit-form actions give nothing, and a link whose URI action also has a `/JS` entry gives one script. This scenario is
tested by `PdfJavaScriptInventory_Read_OtherActions_NotListedButJsEntryIs`.

**PdfJavaScriptInventory_Read_ActionsWithoutReadableSource_ListedWithDefects** (error path): JavaScript actions without
`/JS`, with an integer `/JS`, and with a `/JS` stream whose filter is invalid hexadecimal are all listed with an empty
source that is not truncated, with three distinct defect warnings and no truncation. This scenario is tested by
`PdfJavaScriptInventory_Read_ActionsWithoutReadableSource_ListedWithDefects`.

**PdfJavaScriptInventory_Read_DamagedEntries_SkippedWithWarnings** (error path): links whose `/A` is an integer or an
array, an `/Annots` array with an integer entry, an `/AA` that is an integer on a link and on a page, and an `/Annots`
value that is an integer give nothing and five distinct warnings (the two `/AA` damages share one message); the
inventory is empty and not truncated. This scenario is tested by
`PdfJavaScriptInventory_Read_DamagedEntries_SkippedWithWarnings`.

**PdfJavaScriptInventory_Read_MaxScripts_StopsAndReportsLimit** (boundary): three scripts with the limit 2 list the
first two, set the truncated flag, and report one `LimitReached` issue named `MaxScripts` with the value 2; with the
limit 3 all three are listed with no issue. This scenario is tested by
`PdfJavaScriptInventory_Read_MaxScripts_StopsAndReportsLimit`.

**PdfJavaScriptInventory_Read_MaxSourceLength_CutsStringsAndFlagsThem** (boundary): a ten-character string with the
limit 4 is cut to four characters, flagged, and reported as one `LimitReached` issue named `MaxSourceLength`; with the
limit 10 it is whole and not flagged; a UTF-16 string of `A`, an emoji (a surrogate pair), and `B` with the limit 2
keeps only `A`, because the pair is not split. This scenario is tested by
`PdfJavaScriptInventory_Read_MaxSourceLength_CutsStringsAndFlagsThem`.

**PdfJavaScriptInventory_Read_MaxSourceLength_StreamsCutOrSkipped** (boundary): with the limit 4 (19 bytes), a ten-byte
stream is cut to four characters and a compressed stream of 100,000 characters is not decoded: its source is empty and
flagged, and one `MaxSourceLength` limit issue is reported. This scenario is tested by
`PdfJavaScriptInventory_Read_MaxSourceLength_StreamsCutOrSkipped`.

**PdfJavaScriptInventory_Read_ZeroMaxSourceLength_DetectsWithoutSource** (boundary): with the limit 0 two scripts are
listed without source; the one that has source is flagged and the one with an empty source is not. This scenario is
tested by `PdfJavaScriptInventory_Read_ZeroMaxSourceLength_DetectsWithoutSource`.

**PdfJavaScriptInventory_Read_MaxNodes_EmptyButTruncatedIsInconclusive** (boundary): a page with two links without
actions and a third with a script, read with a budget of 2 nodes, gives an empty, truncated inventory with one
`LimitReached` issue named `MaxNodes` with the value 2; the default budget finds the script. This scenario is tested by
`PdfJavaScriptInventory_Read_MaxNodes_EmptyButTruncatedIsInconclusive`.

**PdfJavaScriptInventory_Read_MaxNodes_BoundsTheNameTreeRead** (boundary): a name tree of ten scripts read with a budget
of 1 node gives an empty, truncated inventory with one limit issue named `MaxNodes` with the value 1 (the tree itself
is not read past the budget); a budget of 4 lists fewer than ten scripts and is truncated; the default budget lists all
ten and is not truncated. This scenario is tested by `PdfJavaScriptInventory_Read_MaxNodes_BoundsTheNameTreeRead`.

**PdfJavaScriptInventory_Read_TruncatedForm_PropagatesTruncation**: a field with 1,001 widgets makes the form truncated;
the inventory is empty, truncated, and has one `LimitReached` issue named after the form's limit, `FormWidgets`. This
scenario is tested by `PdfJavaScriptInventory_Read_TruncatedForm_PropagatesTruncation`.

**PdfJavaScriptInventory_Read_AfterEdit_SeesTheEdit**: a clean document is read, an open action that runs a script is
added to its catalog, and the second read lists the script. This scenario is tested by
`PdfJavaScriptInventory_Read_AfterEdit_SeesTheEdit`.

**PdfJavaScriptInventory_Read_AgreesWithPdfAChecker**: a document with a script on a link has a non-empty inventory and
a `ForbiddenAction` issue of `PdfAChecker`; a document whose link has a URI action has an empty inventory and no
JavaScript issue of the checker. This scenario is tested by `PdfJavaScriptInventory_Read_AgreesWithPdfAChecker`.

**PdfJavaScriptInventory_Read_ListContract_IndexerEnumeratorAndToString**: a one-script inventory has the count 1, the
indexer, the generic and the non-generic enumerators, the description `PageAdditionalAction O (page 1)`, and refuses the
indexes 1 and -1 with `ArgumentOutOfRangeException`. This scenario is tested by
`PdfJavaScriptInventory_Read_ListContract_IndexerEnumeratorAndToString`.

**PdfJavaScriptInventory_Read_CancelledToken_ThrowsOperationCanceled** (error path): a token that is already cancelled
ends the read with `OperationCanceledException`. This scenario is tested by
`PdfJavaScriptInventory_Read_CancelledToken_ThrowsOperationCanceled`. Cancellation during the read (for each page and
every 256 nodes) shares the poll of the same budget code and is not tested separately, because a deterministic mid-read
cancellation needs a hook that the unit deliberately does not have.

**PdfJavaScriptInventory_Read_ArgumentsAndOptions_Validated** (error path): a null document gives
`ArgumentNullException`, a disposed document `ObjectDisposedException`, an option of 0 for `MaxScripts` or `MaxNodes` or
-1 for `MaxSourceLength` `ArgumentOutOfRangeException`; the defaults are 1,000, 32,768, and 1,048,576. This scenario is
tested by `PdfJavaScriptInventory_Read_ArgumentsAndOptions_Validated`.

**PdfIssueKind_DocumentKinds_HaveExplicitValues**: the issue kind `JavaScriptDefect` has the explicit value 27, its code
is `javascript.defect`, and an issue of the kind has that code by default. This scenario is tested by
`PdfIssueKind_DocumentKinds_HaveExplicitValues`.

### PdfViewerPreferences

#### Verification Approach

The `PdfViewerPreferences` unit (with the viewer-settings members of `PdfDocument`) is verified with unit tests in
`Document/PdfViewerPreferencesTests.cs`. Most tests write a whole one-page PDF file in PDF syntax with the
`ViewerPreferencesTestFile` helper, which uses the independent `PdfTestFileBuilder`: the catalog (with the entries a
test gives it: `/ViewerPreferences`, `/PageLayout`, and `/PageMode`), the page tree, one page, and the objects a test
numbers from 5 (an indirect dictionary or an indirect value), so the entry that decides each expected value is visible
in the test and no PdfKit writer is involved in the structure under test. Expected values are hand-evaluated from the
file: the names and numbers written, the one-based page numbers converted to zero-based ranges, and the order of the
issues (the order of the properties).

Damaged structures are produced directly: a boolean written as a number or a string, an unknown name, a name where an
integer belongs, a number of copies of 0, a real number of copies (3.0, accepted), page ranges with an odd count, a page
number below 1, a range that runs backwards, a string element, a name instead of an array, and 10,001 pairs (one more
than the bound) beside exactly 10,000 (accepted), an `/Enforce` that is a name, a `/ViewerPreferences` that is a number,
the PDF null object, and a reference to a missing object, and a layout and mode that are unknown names, numbers,
strings, the PDF null object, and missing objects.

Writing is verified by setting every property of a created document, saving in full, and reading the saved file (the
stored names, integers, and arrays are asserted on the reopened file, then the values through the API). The incremental
save is verified on a file with a direct dictionary and on one with an indirect dictionary: the original bytes are a
prefix of the update, one revision is added, the edits are in the updated file, and the original file still reads its
own values. The PDF/UA interplay is verified in the *PdfUaChecker* and *PdfStructureBuilder* unit tests (the check
follows the API and raw edits; the builder's value is read through the API after a save, an explicit false is replaced
unless the option is off, and turning the option off restores the earlier value).

The subsystem and system scenarios are in the *Document* and *PdfKitCore* verification documents.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A document without the dictionary reads as not present with every preference null and no issue, and merely reading
  does not add the dictionary; the same instance is returned every time.
- Every boolean, every name of every enumerated entry, the number of copies, the page ranges (zero-based), and the
  enforce array read as written, including an indirect dictionary and indirect values.
- An entry that is present but unusable reads as null with one `MetadataDefect` warning that names it, in property
  order; the PDF null object and an absent entry give none; a catalog entry that is not a dictionary is one issue and
  not present; nothing throws.
- Every property written on a created document is read back after a full save, with the specified names and types; an
  incremental save persists edits to a direct and to an indirect dictionary, keeps the original bytes, and adds one
  revision; null removes the entry and an emptied dictionary and never creates one.
- Page ranges are written as one-based pairs in the given order, an invalid set is refused with `ArgumentException` and
  changes nothing, and null removes the entry; the enforce setter changes only the print scaling name.
- An enumeration value that is not a member and a number of copies below 1 are refused with
  `ArgumentOutOfRangeException` and change nothing; every member throws `ObjectDisposedException` once the document is
  disposed.
- The view is live: a raw edit made after the first read, and a property set, are seen at once.
- The page layout and the page mode read every name, read the defaults for everything unusable, write the explicit name
  (the default included), keep it through full and incremental saves, and refuse a value that is not a member.

#### Test Scenarios

**PdfViewerPreferences_Read_NoDictionary_NotPresentAndEverythingNull**: a document without the dictionary has a view
that is never null and is the same instance on every access, is not present, has no dictionary, null for every
property, no issues, and no `/ViewerPreferences` entry in the catalog afterwards. This scenario is tested by
`PdfViewerPreferences_Read_NoDictionary_NotPresentAndEverythingNull`.

**PdfViewerPreferences_Read_BooleanEntries_ReadStoredValues**: seven boolean entries written alternately true and false
read as written, with no issues. This scenario is tested by `PdfViewerPreferences_Read_BooleanEntries_ReadStoredValues`.

**PdfViewerPreferences_Read_EnumeratedEntries_ReadEveryValue**: each name of `/NonFullScreenPageMode`, `/Direction`,
`/PrintScaling`, and `/Duplex`, and each of the five box names in each of the four box entries, reads as its enumeration
value, with no issues. This scenario is tested by `PdfViewerPreferences_Read_EnumeratedEntries_ReadEveryValue`.

**PdfViewerPreferences_Read_CopiesRangesAndEnforce_ReadStoredValues**: `/NumCopies 3.0` reads as 3; the ranges
`[1 3 5 6 0 R]` (the last page an indirect integer 9) read as the zero-based ranges 0-2 and 4-8; an enforce array that
holds another name and `/PrintScaling` reads true, and one that holds only another name reads false; an empty range
array reads as an empty list. This scenario is tested by
`PdfViewerPreferences_Read_CopiesRangesAndEnforce_ReadStoredValues`.

**PdfViewerPreferences_Read_IndirectDictionaryAndValues_Resolved**: an indirect dictionary whose values are indirect
reads, and the dictionary the view gives is the object the catalog's reference leads to. This scenario is tested by
`PdfViewerPreferences_Read_IndirectDictionaryAndValues_Resolved`.

**PdfViewerPreferences_Tolerance_WrongTypesAndUnknownNames_NullWithOneIssueEach** (error path): twelve entries, eight of
them unusable (a number and a string where a boolean belongs, an unknown name, a number where a name belongs, an unknown
box name, ranges of an odd count, zero copies, and an enforce that is a name), plus the PDF null object, two usable
values, and a custom key, read as null where unusable and as written elsewhere; the issues are eight `MetadataDefect`
warnings in
property order that name their entries, and the null object and the custom key give none. This scenario is tested by
`PdfViewerPreferences_Tolerance_WrongTypesAndUnknownNames_NullWithOneIssueEach`.

**PdfViewerPreferences_Tolerance_MalformedPageRanges_ReadAsNullWithIssue** (boundary, error path): ranges with an odd
count, a page 0, a pair that runs backwards, a string element, a name instead of an array, an odd count of three, and
10,001 pairs read as null with one issue each; exactly 10,000 pairs read with no issue. This scenario is tested by
`PdfViewerPreferences_Tolerance_MalformedPageRanges_ReadAsNullWithIssue`.

**PdfViewerPreferences_Tolerance_EntryNotADictionary_NotPresent** (error path): a catalog entry that is a number is not
present, reads null, and gives one issue that says it is not a dictionary; the PDF null object and a reference to a
missing object are not present and give no issue. This scenario is tested by
`PdfViewerPreferences_Tolerance_EntryNotADictionary_NotPresent`.

**PdfViewerPreferences_LiveView_RawEditsAfterFirstRead_Seen**: after a first read with no dictionary, a dictionary put
into the catalog directly is seen, an edit of it is seen, and a property set shows in the dictionary the catalog holds.
This scenario is tested by `PdfViewerPreferences_LiveView_RawEditsAfterFirstRead_Seen`.

**PdfViewerPreferences_Write_EveryProperty_FullSaveReadsBack**: every property set on a created document is written by a
full save: the stored names (`UseOC`, `R2L`, `DuplexFlipLongEdge`), the integer copies, the one-based range pairs
(`1 1 3 6`), and the enforce array are asserted on the reopened file, then every value reads back with no issues. This
scenario is tested by `PdfViewerPreferences_Write_EveryProperty_FullSaveReadsBack`.

**PdfViewerPreferences_Write_IncrementalSave_PersistsEditsToDirectAndIndirectDictionary**: for a direct and for an
indirect dictionary, one entry is changed, one added, and one removed, and an incremental update is saved: the original
bytes are a prefix, one revision is added, the edits read back, the dictionary is still direct or indirect, and the
original file still reads its own values. This scenario is tested by
`PdfViewerPreferences_Write_IncrementalSave_PersistsEditsToDirectAndIndirectDictionary`.

**PdfViewerPreferences_Write_NoUsableDictionary_CreatesDirectDictionary**: a property set on a document with no
dictionary, and on one whose entry is a number, creates a direct dictionary, and an incremental update reads it back
without issues. This scenario is tested by `PdfViewerPreferences_Write_NoUsableDictionary_CreatesDirectDictionary`.

**PdfViewerPreferences_Write_Null_RemovesEntryAndEmptyDictionary**: null removes one of two entries and keeps the
dictionary, then removes the last and the dictionary with it (direct and indirect), never creates the dictionary on a
document without one, and removing an absent entry leaves the others alone. This scenario is tested by
`PdfViewerPreferences_Write_Null_RemovesEntryAndEmptyDictionary`.

**PdfViewerPreferences_PageRanges_SetAndValidate_WritesPairsAndRefusesInvalid** (boundary, error path): two ranges are
written as the one-based pairs `1 3 6 6` and read back as the same ranges, each call returning a new list; an empty
list, a null range, a negative index, a range that runs backwards, and 10,001 ranges are refused with
`ArgumentException` and leave the earlier value; the largest index (`int.MaxValue`, stored as the page number
2,147,483,648) is written without overflow and reads back as the same range; null removes the entry
and the dictionary. This scenario is tested by
`PdfViewerPreferences_PageRanges_SetAndValidate_WritesPairsAndRefusesInvalid`.

**PdfViewerPreferences_GetPrintPageRanges_LargestPageNumber_ReadsAndBeyondIsMalformed** (boundary): a stored range
`[1 2147483648]` reads as the zero-based range 0 to `int.MaxValue`; `[1 2147483649]` reads as null with an issue. This
scenario is tested by `PdfViewerPreferences_GetPrintPageRanges_LargestPageNumber_ReadsAndBeyondIsMalformed`.

**PdfViewerPreferences_Enforce_Set_ChangesOnlyThePrintScalingName**: true adds the name once and keeps another name,
false removes it, null removes it and keeps the other name; from an array that holds only the print scaling, false
leaves an empty array that reads false and null removes the array and keeps the other preference; from nothing, true
writes the array, null removes the dictionary again, and false writes an empty array. This scenario is tested by
`PdfViewerPreferences_Enforce_Set_ChangesOnlyThePrintScalingName`.

**PdfViewerPreferences_Write_InvalidValues_RefusedAndDocumentUnchanged** (error path): every enumerated property refuses
the value 99 (and -1 for a box), and the number of copies refuses 0 and -3, with `ArgumentOutOfRangeException`; the
document has no dictionary afterwards; 1 copy is accepted. This scenario is tested by
`PdfViewerPreferences_Write_InvalidValues_RefusedAndDocumentUnchanged`.

**PdfViewerPreferences_Disposed_EveryMember_ThrowsObjectDisposed** (error path): after the document is disposed, the
property of the document, the layout and mode (read and set), and every member of a view taken earlier throw
`ObjectDisposedException`. This scenario is tested by `PdfViewerPreferences_Disposed_EveryMember_ThrowsObjectDisposed`.

**PdfDocument_PageLayoutMode_ReadEntries_DefaultsAndEveryName**: a document without the entries reads a single page and
no panel and still has neither entry in the catalog; every layout name and every mode name reads as its value, and an
indirect name reads. This scenario is tested by `PdfDocument_PageLayoutMode_ReadEntries_DefaultsAndEveryName`.

**PdfDocument_PageLayoutMode_UnusableValue_ReadsAsDefault** (error path): an unknown name, a number, a string, the PDF
null object, and a reference to a missing object read as the defaults for both entries. This scenario is tested by
`PdfDocument_PageLayoutMode_UnusableValue_ReadsAsDefault`.

**PdfDocument_PageLayoutMode_Set_WritesExplicitNameAndSaves**: setting the layout and the mode of a created and of an
opened document stores the explicit names (the default `UseNone` included), a full save and an incremental update read
them back, and a value that is not a member is refused and changes nothing. This scenario is tested by
`PdfDocument_PageLayoutMode_Set_WritesExplicitNameAndSaves`.

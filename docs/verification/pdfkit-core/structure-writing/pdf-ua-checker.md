### PdfUaChecker

#### Verification Approach

The `PdfUaChecker` unit is verified with unit tests in `StructureWriting/PdfUaCheckerTests.cs`, which also exercise the
PDF/UA metadata helper the checker reads with. Documents are built and saved with the structure builder and opened
again, so the checker reads what a consumer reads; the *Structure* subsystem reads them back and is a documented
dependency. The writing of `pdfuaid:part` and `dc:title` by the internal `PdfUaMetadata` is verified by the
`PdfStructureBuilder` unit tests, which call it through `EnablePdfUa`.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A document that is not tagged is reported as such, with the document-level problems and no structural ones; a null
  document is refused.
- A clean document reports nothing, and each document-level entry (language, title, title display, identification) is
  checked on its own.
- Link annotations outside the structure and pages whose tab order does not follow the structure are reported; an
  annotation in the structure with the tab order is not.
- Table rows and cells outside their parents and figures and formulas without a description are reported; properly
  nested tables and described figures are not.
- Text in fonts that are not embedded and text that shows the `.notdef` glyph are reported; text in an embedded font
  that has its characters is not.
- Annotations without a description are reported; annotations with `/Contents` or an alternate description are not.
- Lists with misplaced children, headings that start below `H1`, skip a level, or mix `H` with `H1` to `H6`, tables
  with header cells without a scope or rows of unequal width are reported; well-formed ones are not.
- A structure tree marked as suspect is reported as unreliable.

#### Test Scenarios

**PdfUaChecker_Check_UntaggedDocument_ReportsNotTagged** (error path): a plain document with text reports, in order,
a missing language, missing title, title display not set, missing identification, and not tagged, and no structural
problem; a null document is refused. This scenario is tested by `PdfUaChecker_Check_UntaggedDocument_ReportsNotTagged`.

**PdfUaChecker_Check_DocumentLevelEntries_ReportedOneByOne**: a document with a language, the PDF/UA identification
and title, and a tagged paragraph reports nothing; the same document with the title display turned off reports only
the missing display preference; a document with a language and a title only in the information dictionary reports no
missing title but a missing identification. This scenario is tested by
`PdfUaChecker_Check_DocumentLevelEntries_ReportedOneByOne`.

**PdfUaChecker_Check_DisplayTitle_ReadThroughViewerPreferences_FollowsTheApi** (boundary, error path): a document that
has the title preference reports nothing; after the viewer preferences were read once, setting the value to false and
removing it with the API report the missing display preference, and true clears it; a raw catalog edit that replaces the
dictionary with a name value (not a boolean) reports it, an indirect dictionary with true clears it, and removing the
dictionary reports it again. This scenario is tested by
`PdfUaChecker_Check_DisplayTitle_ReadThroughViewerPreferences_FollowsTheApi`.

**PdfUaChecker_Check_PdfUaPartNotOne_ReportsMissingIdentification** (error path): XMP metadata stating `pdfuaid:part` 2,
an empty part, or the attribute value `two` still reports a missing identification, while part 1 as an element and as an
attribute does not. This scenario is tested by `PdfUaChecker_Check_PdfUaPartNotOne_ReportsMissingIdentification`.

**PdfUaChecker_Check_UnreadableInformationDictionary_ReportsMissingTitle** (error path): an information dictionary
with a hexadecimal string that holds a character that is not a digit cannot be read, counts as absent, and the check
completes with a missing title. This scenario is tested by
`PdfUaChecker_Check_UnreadableInformationDictionary_ReportsMissingTitle`.

**PdfUaChecker_Check_Annotations_ReportedUnlessStructured**: a link annotation that is not in the structure on a page
whose tab order does not follow the structure is reported as unreferenced and for its tab order; the same link held by
a link element with the default tab order is reported for neither. This scenario is tested by
`PdfUaChecker_Check_Annotations_ReportedUnlessStructured`.

**PdfUaChecker_Check_ElementRules_TablesFiguresFormulas**: a row and a cell outside a table or row give two table
structure issues, and a bare figure and a bare formula give two missing description issues; a table with a section, a
row, and a cell, a figure with an alternate description, and a formula with replacement text give neither. This
scenario is tested by `PdfUaChecker_Check_ElementRules_TablesFiguresFormulas`.

**PdfUaChecker_Check_Fonts_ReportsFontsThatAreNotEmbedded**: the same tagged page drawn with Helvetica reports one
font-not-embedded issue naming the font on page 0, drawn with an embedded font it reports none. This scenario is tested
by `PdfUaChecker_Check_Fonts_ReportsFontsThatAreNotEmbedded`.

**PdfUaChecker_Check_MissingCharacter_ReportsNotdefGlyph** (error path): text with a private use character that the
embedded font lacks reports one `.notdef` issue; text the font can show reports none. This scenario is tested by
`PdfUaChecker_Check_MissingCharacter_ReportsNotdefGlyph`.

**PdfUaChecker_Check_LinkDescription_ReportedUnlessGiven**: a link in the structure without `/Contents` and without an
alternate description is reported; a link with contents, and a link whose element has an alternate description, are
not. This scenario is tested by `PdfUaChecker_Check_LinkDescription_ReportedUnlessGiven`.

**PdfUaChecker_Check_ListRules_ReportsMisplacedChildren**: a list holding a paragraph and a list item holding a
paragraph give two list structure issues; a list with a caption, an item with a label and a body, and a nested list give
none. This scenario is tested by `PdfUaChecker_Check_ListRules_ReportsMisplacedChildren`.

**PdfUaChecker_Check_HeadingRules_ReportsStartSkipAndMix**: `H2` then `H4` give two heading issues (wrong start and a
skipped level), `H1 H2 H2 H3 H1 H2` none, and `H1` with a plain `H` one (mixed). This scenario is tested by
`PdfUaChecker_Check_HeadingRules_ReportsStartSkipAndMix`.

**PdfUaChecker_Check_TableColumns_ReportsIrregularRows**: rows of two and one cells are reported, as are a row span
whose next row repeats its column; a row span that the next row's single cell completes and a column span that fills the
row are not. This scenario is tested by `PdfUaChecker_Check_TableColumns_ReportsIrregularRows`.

**PdfUaChecker_Check_TableHeaders_ReportsHeadersWithoutScope**: a header cell without scope next to a data cell without
headers is reported; a scope on the header cell, or headers of the data cell that resolve to a header cell, satisfy the
check; an unresolved identifier, or one that resolves to a data cell or a paragraph, does not. This scenario is tested
by `PdfUaChecker_Check_TableHeaders_ReportsHeadersWithoutScope`.

**PdfUaChecker_Check_SuspectStructure_ReportsUnreliable** (error path): tagged content whose mark information has
`/Suspects true` is reported as an unreliable structure. This scenario is tested by
`PdfUaChecker_Check_SuspectStructure_ReportsUnreliable`.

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

**PdfUaChecker_Check_PdfUaPartNotOne_ReportsMissingIdentification** (error path): XMP metadata stating `pdfuaid:part` 2,
an empty part, or the attribute value `two` still reports a missing identification, while part 1 as an element and as an
attribute does not. This scenario is tested by `PdfUaChecker_Check_PdfUaPartNotOne_ReportsMissingIdentification`.

**PdfUaChecker_Check_Annotations_ReportedUnlessStructured**: a link annotation that is not in the structure on a page
whose tab order does not follow the structure is reported as unreferenced and for its tab order; the same link held by
a link element with the default tab order is reported for neither. This scenario is tested by
`PdfUaChecker_Check_Annotations_ReportedUnlessStructured`.

**PdfUaChecker_Check_ElementRules_TablesFiguresFormulas**: a row and a cell outside a table or row give two table
structure issues, and a bare figure and a bare formula give two missing description issues; a table with a section, a
row, and a cell, a figure with an alternate description, and a formula with replacement text give neither. This
scenario is tested by `PdfUaChecker_Check_ElementRules_TablesFiguresFormulas`.

**PdfUaChecker_Check_SuspectStructure_ReportsUnreliable** (error path): tagged content whose mark information has
`/Suspects true` is reported as an unreliable structure. This scenario is tested by
`PdfUaChecker_Check_SuspectStructure_ReportsUnreliable`.

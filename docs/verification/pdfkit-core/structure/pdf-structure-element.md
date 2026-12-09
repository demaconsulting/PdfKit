### PdfStructureElement

#### Verification Approach

The `PdfStructureElement` unit is verified with unit tests in `Structure/PdfStructureElementTests.cs`. Elements and
references are created by reading hand-written tagged documents (`TaggedTestFile`) with `PdfStructureTree`, their only
producer; documents are opened with the *Document* subsystem. Nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The text properties are read, including shared and UTF-16 strings; absent ones are null.
- Languages and pages are inherited from the nearest ancestor (languages finally from the catalog).
- Kids are typed in order with their parents and positions; marked-content references give their stream and owner.
- Standard types come from the role map with heading levels; PDF 2.0 namespaces and their role maps are read.

#### Test Scenarios

**PdfStructureElement_Properties_IdTitleAltActualTextExpansion**: a `Figure` with identifier, title, an alternate
description shared through a reference with a second `Figure`, UTF-16 replacement text, and expansion gives each; a
bare `Span` gives nulls; the dictionary is the document's object. This scenario is tested by
`PdfStructureElement_Properties_IdTitleAltActualTextExpansion`.

**PdfStructureElement_Language_InheritedFromAncestorsAndCatalog**: own `de-DE`, inherited `de-DE`, own `fr`, and the
catalog's `en-US`. This scenario is tested by `PdfStructureElement_Language_InheritedFromAncestorsAndCatalog`.

**PdfStructureElement_Page_InheritedByKids**: pages inherited by an element and its MCID, a second element's own page
inherited by its MCID, and an MCR's own page. This scenario is tested by `PdfStructureElement_Page_InheritedByKids`.

**PdfStructureElement_Kids_McidMcrObjr_Typed**: an element, MCID 3, an MCR without `/Type`, and an OBJR to an
annotation in order with parents, positions, and descriptions. This scenario is tested by
`PdfStructureElement_Kids_McidMcrObjr_Typed`.

**PdfStructureElement_MarkedContentReference_StmAndStmOwn**: an MCR into a form with a widget owner gives the stream,
its identifier, and its owner. This scenario is tested by `PdfStructureElement_MarkedContentReference_StmAndStmOwn`.

**PdfStructureElement_StandardType_RoleMappedWithHeadingLevel**: `Heading2` is `H2` level 2, `Para` is `P`, a cycle and
an unknown type have none (the cycle reported once for two elements), `H` has no level. This scenario is tested by
`PdfStructureElement_StandardType_RoleMappedWithHeadingLevel`.

**PdfStructureElement_Namespace_Pdf2Read**: the root's two namespaces are listed and shared by identity; `H7` in the
PDF 2.0 namespace is standard with level 7; `Chapter` maps to `Sect` through its namespace; `Title` without a
namespace is not standard. This scenario is tested by `PdfStructureElement_Namespace_Pdf2Read`.

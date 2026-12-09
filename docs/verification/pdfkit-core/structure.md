## Structure

### Verification Approach

The `Structure` subsystem is verified with integration tests in `Structure/StructureSubsystemTests.cs`. Each test
drives the subsystem through its public interface, `PdfStructureTree.Read` and the objects it returns, with the real
units (PdfStructureTree, PdfStructureElement, PdfStructureAttribute, and StructureRoleMap); nothing is mocked. Tagged
documents are built with the *Content* subsystem's builder and the *Fonts* subsystem's standard fonts, their structure
added through the object model by the `TestStructureBuilder` test helper, saved, and reopened with the *Document*
subsystem, or written by hand with the `TaggedTestFile` helper over the independent `PdfTestFileBuilder`. These are
the subsystem's documented dependencies and are used as they are. Hostile trees are small files whose structure
repeats or nests cheaply; the tests assert results and issues, never timing.

### Test Environment

N/A - standard test environment; all inputs are created in memory.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- A built tagged document read after saving is tagged and usable; its producer types resolve through the role map
  with heading levels; class and own attributes combine; languages are inherited from the elements and the catalog;
  elements are found by identifier and through the parent tree.
- A hostile file with a cyclic element, a shared element, a role-map cycle, and 10,000 levels of nesting is read to
  256 levels with every defect reported, the tree truncated and unusable; a small node budget stops the read early and
  is reported; a missing parent tree gives no reverse lookups.

### Test Scenarios

**StructureSubsystem_RoleMapAttributesLanguage_Resolved**: a built page whose `/Heading1` sequence has MCID 0, a
structure tree mapping `Heading1` to `H1` and `Cell` to `TD`, a `Sect` in `de-DE` holding the heading (identifier
`h-1`), a `Cell` with class `Wide` (`/ColSpan 2`) and own `/RowSpan 3`, an ID tree, a parent tree, and the catalog
language `en-US`, saved and reopened: the tree is tagged and usable; the heading is `H1` level 1 in `de-DE`, found by
identifier and by the page's MCID 0; the cell is `TD` in `en-US` spanning 3 by 2 with class `Wide`; there are no
issues. This scenario is tested by `StructureSubsystem_RoleMapAttributesLanguage_Resolved`.

**StructureSubsystem_HostileTrees_BoundedAndReported** (boundary, error path): a root listing a `Sect` that lists
itself, a `Div` that lists the `Sect` again, an element of a role-map cycle, and a chain of 10,000 nested `Div`s:
cyclic, shared, role-map cycle, and depth issues are reported; 259 elements are read (3 and 256 of the chain); the tree
is truncated and unusable; with a budget of 50 nodes fewer than 50 elements are read and the limit is reported; the page
MCID has no element without a parent tree. This scenario is tested by
`StructureSubsystem_HostileTrees_BoundedAndReported`.

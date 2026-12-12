## Structure

### Verification Approach

The `Structure` subsystem is verified with integration tests in `Structure/StructureSubsystemTests.cs`. Each test drives
the subsystem through its public interface, `PdfStructureTree.Read`, `PdfStructureContent.Link`, and the objects they
return, with the real units (PdfStructureTree, PdfStructureElement, PdfStructureAttribute, StructureRoleMap, and
PdfStructureContent); nothing is mocked. Tagged documents are built with the *Content* subsystem's builder and the
*Fonts* subsystem's standard fonts, their structure added through the object model by the `TestStructureBuilder` test
helper, saved, and reopened with the *Document* subsystem, or written by hand with the `TaggedTestFile` helper over the
independent `PdfTestFileBuilder`; pages are extracted by the *Extraction* subsystem. These are the subsystem's
documented dependencies and are used as they are. Hostile trees are small files whose structure repeats or nests
cheaply; the tests assert results and issues, never timing.

### Test Environment

N/A - standard test environment; all inputs are created in memory.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- A built tagged document read after saving is tagged and usable; its producer types resolve through the role map
  with heading levels; class and own attributes combine; languages are inherited from the elements and the catalog;
  elements are found by identifier and through the parent tree.
- A built tagged page links its heading, paragraph, and figure to their letters and image, types its header artifact,
  and reports its untagged page number, with exact coverage counts.
- Content of a form XObject with its own MCIDs and an annotation are linked to their elements and back, through the
  references and through the parent tree.
- The logical reading order of a built document keeps every element type a converter needs in tree order with each
  leaf's text, the figure's image and description, and is usable.
- A page with untagged text is not usable while a tagged page is; the document's summed coverage decides the whole; an
  untagged document gives no elements and is not usable.
- A hostile file with a cyclic element, a shared element, a role-map cycle, and 10,000 levels of nesting is read to
  256 levels with every defect reported, the tree truncated and unusable; a small node budget stops the read early and
  is reported; a missing parent tree gives no reverse lookups; 100,000 references to one MCID share its content, which
  counts once.
- A cancelled token stops each entry point, the tree read, the content link, and the logical structure read of a
  document and of a page, with `OperationCanceledException`; the same calls with a token that is not cancelled report
  the issues of the page's content, the same for the linked content and the logical page, and read the text.

### Test Scenarios

**StructureSubsystem_RoleMapAttributesLanguage_Resolved**: a built page whose `/Heading1` sequence has MCID 0, a
structure tree mapping `Heading1` to `H1` and `Cell` to `TD`, a `Sect` in `de-DE` holding the heading (identifier
`h-1`), a `Cell` with class `Wide` (`/ColSpan 2`) and own `/RowSpan 3`, an ID tree, a parent tree, and the catalog
language `en-US`, saved and reopened: the tree is tagged and usable; the heading is `H1` level 1 in `de-DE`, found by
identifier and by the page's MCID 0; the cell is `TD` in `en-US` spanning 3 by 2 with class `Wide`; there are no
issues. This scenario is tested by `StructureSubsystem_RoleMapAttributesLanguage_Resolved`.

**StructureSubsystem_TaggedDocument_TreeLinkedToContent**: a built page with a `/Pagination /Header` artifact
"Report", an `H1` "Intro" (MCID 0), a `P` "Body" (MCID 1), a `Figure` image with an alternate description (MCID 2), and
an untagged page number "1", saved and reopened: the elements give "Intro", "Body", and the image, the root
"IntroBody"; the artifact is typed with the text "Report"; "1" is the one unreferenced letter; the coverage counts 16
letters (9 referenced, 6 artifact, 1 unreferenced), 1 referenced image, and 3 references. This scenario is tested by
`StructureSubsystem_TaggedDocument_TreeLinkedToContent`.

**StructureSubsystem_FormXObjectAndAnnotations_LinkedBothWays**: a built form whose MCID 0 shows "Note", drawn on a page
whose MCID 0 shows "Link", with a link annotation, an object reference to it, a marked-content reference into the form,
and a parent tree for the page, the form, and the annotation, saved and reopened: the elements give "Link" and "Note"
and the annotation; the first and last letters and the annotation find their elements through the content and the
tree; nothing is unreferenced. This scenario is tested by `StructureSubsystem_FormXObjectAndAnnotations_LinkedBothWays`.

**StructureSubsystem_LogicalOrder_TypesAndTextPreserved**: a built page whose ten leaf texts are drawn in reverse order
and a figure, under `H1`, `P`, `L`/`LI`/`Lbl`/`LBody`, `Table`/`TR`/`TH`/`TD`, `Note`, `Code`, `BlockQuote`, `Link`,
and `Figure` (with `/Alt (Logo)`), saved and reopened: the elements come in tree order with these standard types, the
heading has level 1, each leaf gives its text, the root gives them joined in tree order, the figure gives one image
item and its description, and the structure is usable. This scenario is tested by
`StructureSubsystem_LogicalOrder_TypesAndTextPreserved`.

**StructureSubsystem_Usability_FallbackDecision** (boundary): a built two-page document whose first page is tagged
("Tagged") and whose second has untagged text ("Untagged"): page 1 is usable, page 2 is not, the document at 6 of 14
letters is not although its tree is; reading page 2 alone gives no elements and is not usable; the same pages without
structure are not tagged, give no elements, and are not usable. This scenario is tested by
`StructureSubsystem_Usability_FallbackDecision`.

**StructureSubsystem_HostileTrees_BoundedAndReported** (boundary, error path): a root listing a `Sect` that lists
itself, a `Div` that lists the `Sect` again, an element of a role-map cycle, and a chain of 10,000 nested `Div`s:
cyclic, shared, role-map cycle, and depth issues are reported; 259 elements are read (3 and 256 of the chain); the tree
is truncated and unusable; with a budget of 50 nodes fewer than 50 elements are read and the limit is reported; the page
MCID has no element without a parent tree; a paragraph listing MCID 0 100,000 times gives "Shared" once, counts 100,000
references, and none is empty; its logical element has a single text item. This scenario is tested by
`StructureSubsystem_HostileTrees_BoundedAndReported`.

**StructureSubsystem_Cancellation_ReadAndLink** (error path): with a token that is already cancelled, `Read` of the
tree, `Link` of a page, `Read` of the logical structure, and `ReadPage` each throw `OperationCanceledException`; with a
token that is not cancelled, a page with an unknown operator reports a `ContentOperation` issue on its linked content,
the logical page reports the same messages, and the paragraph's text is "Hello". This scenario is tested by
`StructureSubsystem_Cancellation_ReadAndLink`.

**StructureSubsystem_Cancellation_DuringExtraction_Throws** (error path): a token that is cancelled while the content of
a page is being extracted (by a predefined CMap provider that the page's CJK font asks, which cancels the token) stops
`Link` of the page, `ReadPage`, and `Read` of the document, each with `OperationCanceledException`, after exactly one
request of the provider. This scenario is tested by `StructureSubsystem_Cancellation_DuringExtraction_Throws`.

**StructureSubsystem_ExtractionIssues_ImagePassOnlyDefectsKeptOnceAndUnmappedCounted**: a page with an unknown operator
before tagged text and another after it, linked with a text limit of 2, has the text limit once, the first operator
once although both passes met it, and the second operator, which only the image pass reached, once; a logical page that
draws a form with two glyphs of a CID font without ToUnicode counts 2 unmapped glyphs and reports one `UnmappedGlyphs`
issue with count 2. This scenario is tested by
`StructureSubsystem_ExtractionIssues_ImagePassOnlyDefectsKeptOnceAndUnmappedCounted`.

**StructureSubsystem_HiddenText_LogicalPagesCountHiddenGlyphs**: a tagged document whose first page shows tagged visible
text and two invisible glyphs has a logical page with a hidden glyph count of 2 and a count of 2 for the reason
invisible rendering mode; the second page has none. This scenario is tested by
`StructureSubsystem_HiddenText_LogicalPagesCountHiddenGlyphs`.

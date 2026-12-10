## StructureWriting

### Verification Approach

The `StructureWriting` subsystem is verified with integration tests in
`StructureWriting/StructureWritingSubsystemTests.cs`.
Each test drives the subsystem through its public interface, `PdfDocument.StructureBuilder`,
`PdfStructureElementBuilder`, and `PdfUaChecker`, with the real units (PdfStructureBuilder, PdfStructureElementBuilder,
StructureBookkeeper, and PdfUaChecker); nothing is mocked. Documents are built with the *Content* subsystem's content
builder, form XObjects, and standard fonts and the *Document* subsystem's pages, annotations, and tree writer, saved
(in full or incrementally) by the *Writing* subsystem, reopened with the *Document* subsystem, and read back with the
*Structure* subsystem's `PdfStructureTree` and `PdfStructureContent`, which is how a consumer sees them. These are the
subsystem's documented dependencies and are used as they are.

### Test Environment

N/A - standard test environment; all inputs are created in memory.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- A built document with a document, paragraph, link, and note, a link annotation attached to the link element, and a
  tagged form is usable after a save and reopening: the reader finds every element and all three content references,
  resolves the text of the form's content to its note, leaves no letter or annotation unreferenced, and the checker
  reports nothing.
- An ID tree of 100 identifiers shrinks in place when 90 are removed between saves: the remaining identifiers are
  found, the removed ones are not, and the first root object, no longer needed, is emptied.
- An incremental update of a tagged document keeps the original bytes, appends the new element to the root, continues
  the parent tree keys, and reads back with the original.
- Content drawn outside any tag or artifact is allowed, recorded, or refused as the caller chooses.
- Enabling PDF/UA writes the identification and title, the checker accepts the complete document, and it reports a
  document without the identification.
- The structure of imported pages, appended to an already tagged target through the builder's import support, is
  found by the reader for the imported pages after a save, together with the target's own elements.

### Test Scenarios

**StructureWritingSubsystem_BuiltDocument_ReaderFindsElementsContentAndLinks**: a document with language `en` and
PDF/UA enabled, a `Document` holding a `P` with a `Link` and a `Note`, the link's text tagged on a page with a link
annotation added to the link element, and the note's text tagged in a form XObject painted on the page, saved and
reopened: the tree is usable with three content references (the link's text, the annotation, and the form's content);
the note's text is "Form note"; no letter is unreferenced; no annotation is unreferenced; the checker finds nothing.
This scenario is tested by `StructureWritingSubsystem_BuiltDocument_ReaderFindsElementsContentAndLinks`.

**StructureWritingSubsystem_IdsRemovedBetweenSaves_IdTreeShrinksInPlace** (boundary): 100 identified elements saved,
then all but ten identifiers removed and the document saved and reopened: the root's `/IDTree` is a different object,
the first save's root object is emptied (null), `id-009` is found by identifier, and `id-010` and `id-099` are not. This
scenario is tested by `StructureWritingSubsystem_IdsRemovedBetweenSaves_IdTreeShrinksInPlace`.

**StructureWritingSubsystem_IncrementalSave_KeepsOriginalBytes**: a saved tagged document with one paragraph, opened,
given a second page with a second paragraph, and saved incrementally: the update starts with the original bytes, has
two pages, the root has two kids, the next parent tree key is 2, and the second page's MCID 0 finds a `P` element. This
scenario is tested by `StructureWritingSubsystem_IncrementalSave_KeepsOriginalBytes`.

**StructureWritingSubsystem_UntaggedContent_AllowReportThrow_HandledAsChosen**: text drawn outside any tag under the
allow handling leaves no record; under the report handling one issue of kind `UntaggedContent` with page index 0 is
recorded for the content builder; under the throw handling text inside a tag and inside an artifact is drawn and
untagged text is refused with an `InvalidOperationException`. This scenario is tested by
`StructureWritingSubsystem_UntaggedContent_AllowReportThrow_HandledAsChosen`.

**StructureWritingSubsystem_PdfUa_IdentificationWrittenAndCheckerReportsProblems**: a document with language `en`,
PDF/UA enabled with a title, and one tagged paragraph, saved and reopened: the XMP metadata holds the `pdfuaid:part`
identification and the title, the information dictionary agrees, and the checker reports nothing; the same document with
the title only in the information dictionary and no identification is reported as missing the PDF/UA identification.
This scenario is tested by `StructureWritingSubsystem_PdfUa_IdentificationWrittenAndCheckerReportsProblems`.

**StructureWritingSubsystem_ImportedStructure_AppendedToTaggedTarget_ReaderFindsElements**: a tagged target (a
`Document` with a paragraph on its page) and a tagged source page are saved, the source page is imported into the
target with the
default options, and the target is saved and reopened: the structure tree holds the target's own elements followed by
the imported ones, the reader finds the imported page's marked content under the imported elements, the parent tree
keys of the imported page do not collide with the target's, and the tree is usable. This scenario is tested by
`StructureWritingSubsystem_ImportedStructure_AppendedToTaggedTarget_ReaderFindsElements`.

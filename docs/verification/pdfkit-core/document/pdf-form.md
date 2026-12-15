### PdfForm

#### Verification Approach

The `PdfForm` unit is verified with unit tests in `Document/PdfFormTests.cs` (the document member also in
`Document/PdfDocumentTests.cs`). Each test opens a hand-written document from the `FormTestFile` helper, whose catalog
`/AcroForm`, field and widget objects (numbers 10 and up), and pages (objects 3 and up) are written in PDF syntax by the
independent `PdfTestFileBuilder`, so the entry that produces each expected value is visible in the test and no PdfKit
writer is involved. Expected values are hand-evaluated from the standard: the qualified names of a small tree, the flag
bit positions, the on-states and export values of check boxes and of a radio group with and without `/Opt`, the
selections of a multiple selection list with export and display pairs, and the page and display rectangle of a widget (a
US Letter page, so the display `y` is 792 minus the page-space top). Damaged forms are produced directly: cycles, a
self-parent, a repeated root, a shared kid, a chain nested 70 levels, 10,001 fields, a kids array of 300,000 entries, a
value one character over the limit, 10,010 options, and entries of the wrong type and dangling references. The test that
cuts the depth, the field count, the entries, the value, and the options at their bounds checks the bound against the
internal constants, which the tests of this repository may read.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The field tree is listed depth first with the walked parents, children, and qualified names; roots and terminal fields
  are listed; a field is found by full name and a widget by object identifier.
- Fields are classified from the inherited type and flags; every defined flag bit is decoded and undefined and negative
  values keep their bits.
- Attributes are inherited from the nearest ancestor, overridden by the field, and fall back to the form.
- Text values decode from strings, UTF-16, and streams; choice fields give every selected export value and its display
  text; check boxes and radio buttons give the on-state, checked state, and export value, including `/Opt` indexes.
- Widgets give their pages (from `/P` or the annotation scan), rectangles, display rectangles, flags, captions, and
  annotations; the form-level entries and counts are read.
- Cycles, shared nodes, depth, field count, entries, value length, and option count are bounded and reported; malformed
  entries are skipped and reported; nothing throws except for a disposed document.

#### Test Scenarios

**PdfForm_NoAcroForm_FormIsNotPresent** (boundary): a catalog without `/AcroForm`, and one whose entry is an integer,
have a form that is not null and not present (`IsPresent` is false): it has no fields, no terminal fields, and no
issues, finds no field, and does not need appearances. This scenario is tested by `PdfForm_NoAcroForm_FormIsNotPresent`.

**PdfForm_EmptyFields_NoFields** (boundary): an empty `/Fields` array gives a form without fields, issues, or
truncation. This scenario is tested by `PdfForm_EmptyFields_NoFields`.

**PdfForm_Fields_TreeFlattened_ParentChildrenAndQualifiedNames**: a group with a merged field and widget and a nested
group give four fields in tree order with the walked parents, children, qualified names, roots, and terminal fields.
This scenario is tested by `PdfForm_Fields_TreeFlattened_ParentChildrenAndQualifiedNames`.

**PdfForm_PartialNameMissing_FullNameFromParents**: a nameless node with kids takes its parent's name, and a nameless
kid without kids is a widget. This scenario is tested by `PdfForm_PartialNameMissing_FullNameFromParents`.

**PdfForm_FieldTypes_ButtonsTextChoiceSignature_Classified**, **PdfForm_Button_Subtypes_PushCheckRadio**,
**PdfForm_Choice_ComboVersusList**, **PdfForm_UnknownOrMissingType_Unknown**: the type names `Tx`, `Btn`, `Ch`, and
`Sig`, the push and radio flags (the push flag winning), the combo flag, and an unknown or missing type give the
expected kinds and keep the raw name. These scenarios are tested by the tests of the same names.

**PdfForm_Flags_Decoded_AllDefinedBits**: every defined flag, `-1`, `-2147483648`, an out-of-range value, and four flags
read as the expected bits. This scenario is tested by `PdfForm_Flags_Decoded_AllDefinedBits`.

**PdfForm_Flags_RichTextAndRadiosInUnison_SameBit**: bit 26 is one bit for text fields and radio buttons. This scenario
is tested by `PdfForm_Flags_RichTextAndRadiosInUnison_SameBit`.

**PdfForm_Inheritance_FtFfVDvDaQOptMaxLen_FromAncestors**, **PdfForm_Inheritance_ChildOverridesParent**,
**PdfForm_DefaultAppearanceAndQuadding_FallBackToForm**: a kid receives every inheritable attribute from its parent;
its own entries (a zero included) override; the default appearance and quadding fall back to the form's, and an invalid
quadding is ignored. These scenarios are tested by the tests of the same names.

**PdfForm_TextValue_StringStreamAndUtf16_Decoded**, **PdfForm_DefaultValue_Read**,
**PdfForm_TooltipMappingNameMaxLen_Read**: values from a literal string, a UTF-16 hex string, and a stream; defaults
from a string and an array; the alternate name, mapping name, and maximum length, absent when negative. These scenarios
are tested by the tests of the same names.

**PdfForm_ChoiceMultiSelect_ArrayValue_SelectedValuesAndDisplay**,
**PdfForm_ChoiceOpt_ExportVersusDisplayPairs_Mapped**, **PdfForm_ComboEditable_ValueNotInOpt_Kept**: three selected
values of a multiple selection list with their display texts and an unlisted value; a combo box value mapped from export
to display with a malformed option reported; an edited value kept. These scenarios are tested by the tests of the same
names.

**PdfForm_Checkbox_OnStateFromAppearanceNames_ExportValue**, **PdfForm_Checkbox_AsOff_NotChecked**,
**PdfForm_Checkbox_AsAbsent_FallsBackToFieldValue**, **PdfForm_Radio_KidsWithAsAndOpt_ExportValueFromOptIndex**,
**PdfForm_Radio_NoOpt_StateNameIsExportValue**: on-states from the appearance names (also when `Off` is listed first),
checked and unchecked widgets and fields, widgets without `/AS`, a radio group whose states are indexes into `/Opt`,
and a group without `/Opt` whose value or whose widget says which button is on. These scenarios are tested by the tests
of the same names.

**PdfForm_Widgets_PageIndexRectangleFlagsAndCaptions_Read**: a push button on the second page gives its page, a
normalized rectangle, the display rectangle, flags, and captions. This scenario is tested by
`PdfForm_Widgets_PageIndexRectangleFlagsAndCaptions_Read`.

**PdfForm_Widget_PageFromAnnotsScan_WhenNoP** (boundary): a widget without `/P` is placed by the page that lists it; an
unlisted widget and one whose `/P` names no page have none. This scenario is tested by
`PdfForm_Widget_PageFromAnnotsScan_WhenNoP`.

**PdfForm_Widget_MergedFieldAndWidget_OneWidget**, **PdfForm_FindFieldAndFindWidget_Lookup**,
**PdfForm_Widget_GetAnnotation_ReturnsPageAnnotation**: a merged dictionary is one widget; fields are found by name
(the first of equal names) and widgets by object; a widget gives the page's annotation with the same dictionary. These
scenarios are tested by the tests of the same names.

**PdfForm_NeedAppearancesDaDrSigFlags_Read**, **PdfForm_FilledFieldCount_ExcludesButtonsAndSignatures**: the form-level
entries and their defaults; the filled and signed counts, with a leaf that inherits its group's value. These scenarios
are tested by the tests of the same names.

**PdfForm_KidsCycle_VisitedOnceAndReported** (error path), **PdfForm_SelfParentAndSharedKids_NoLoop** (error path): a
cycle, a field that is its own parent, a repeated root, and a shared kid give each field once and a defect issue per
repeat. These scenarios are tested by the tests of the same names.

**PdfForm_DepthBeyondLimit_TruncatedWithLimitIssue**, **PdfForm_FieldCountBeyondLimit_TruncatedWithLimitIssue**,
**PdfForm_HugeKidsArray_NotQueuedWhole**, **PdfForm_HugeOptAndValue_BoundedAndReported** (boundary): a chain of 70
levels is cut at 64, 10,001 fields at 10,000, a kids array of 300,000 entries at the entries bound with the issue list
bounded, and a value and an option list one and ten over their bounds are cut; each limit is reported by name with the
form marked truncated. These scenarios are tested by the tests of the same names.

**PdfForm_MalformedEntries_WrongTypesDanglingRefs_SkippedAndReported**, **PdfForm_FieldsNotArray_NoFieldsAndIssue**
(error path): roots that are dangling or of the wrong type, and a value, `/Opt`, `/Kids`, `/MaxLen`, and `/Ff` of the
wrong type, are skipped or read as absent with one defect each; a missing or non-array `/Fields` gives no fields and a
defect while the form-level entries are still read. These scenarios are tested by the tests of the same names.

**PdfForm_DisposedDocument_ThrowsObjectDisposedException** (error path), **PdfForm_Cached_SameInstanceOnSecondAccess**:
after the document is disposed the form property and a widget's page lookup throw `ObjectDisposedException` while the
snapshot's own data stays readable; the form is the same instance on every access and does not follow a later catalog
edit. These scenarios are tested by the tests of the same names.

**PdfDocument_Form_Lazy_NotPresentWithoutAcroForm** (boundary): a created document has a form that is not present (not
null, no fields), a file with a form gives a present form with its field, and the member throws after disposal. This
scenario is tested by `PdfDocument_Form_Lazy_NotPresentWithoutAcroForm`.

**PdfForm_HugeNameValue_CutAndReported** (boundary): a text field value and a check box state that are names one
character over 1 MiB are cut to it with one limit issue. This scenario is tested by
`PdfForm_HugeNameValue_CutAndReported`.

**PdfForm_LongNames_CutAndReported** (boundary): a partial name of 1,025 characters is cut to 1,024, and a chain of five
fields whose full name is over 4,096 characters has it cut to 4,096; the limits `FormNameLength` and
`FormFullNameLength` are reported. This scenario is tested by `PdfForm_LongNames_CutAndReported`.

**PdfForm_WidgetCountBeyondLimit_TruncatedWithLimitIssue** (boundary): a field with 1,001 widget kids keeps 1,000 and
reports `FormWidgets`. This scenario is tested by `PdfForm_WidgetCountBeyondLimit_TruncatedWithLimitIssue`.

**PdfForm_AnnotationScanBeyondLimit_StoppedAndReported** (boundary): a page that lists 1,000,000 junk annotations
before a widget stops the search for the page of the widget, which has none, and reports `FormAnnotationScan`. This
scenario is tested by `PdfForm_AnnotationScanBeyondLimit_StoppedAndReported`.

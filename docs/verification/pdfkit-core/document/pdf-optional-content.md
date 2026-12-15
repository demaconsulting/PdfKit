### PdfOptionalContent

#### Verification Approach

The `PdfOptionalContent` unit is verified with unit tests in `Document/PdfOptionalContentTests.cs`. Each test opens a
hand-written one-page document from the `OptionalContentTestFile` helper, whose catalog `/OCProperties` and group
objects (numbers 10, 11, and 12) are written in PDF syntax by the independent `PdfTestFileBuilder`, so the expected
effect of every entry is visible in the test and no PdfKit writer is involved. Membership dictionaries and visibility
expressions are parsed from PDF syntax (the library's object parser, a documented dependency) and evaluated against that
document. Expected values are hand-evaluated truth tables for the policies `AllOn`, `AnyOn`, `AnyOff`, and `AllOff` and
for `And`, `Or`, and `Not`, and the states each base state and list give each group. Damaged properties are produced
directly: a missing and a non-array `/OCGs`, entries that are missing, not dictionaries, or duplicates, a `/D` that is
not a dictionary, expressions with unknown operators and wrong operand counts, expressions deeper and wider than the
bounds, and a display order nested 40 levels deep.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Groups are read in order with names, intents (View by default), usage (typed and raw), and identifiers, and are found
  by reference and by the document's dictionary instance.
- The default configuration (or a synthesized one with every group on) and the alternate configurations give each group
  the state the base state and lists say, including `Unchanged`; the display order, radio button groups, locked groups,
  and list mode are read and not enforced.
- Automatic states apply for their event with the conjunction rule, are ignored for other events and unknown events and
  when switched off, and do not apply the zoom, language, and user categories.
- Visibility follows the group state; ignored intents, unknown and unreadable values are visible; the four policies and
  the three operators match their truth tables; an expression wins over groups and policy.
- Malformed and over-bound expressions are visible and reported once each; damaged properties are read as far as
  possible with issues of the optional content kind; the issue list is bounded; nothing throws except for a disposed
  document.

#### Test Scenarios

**PdfOptionalContent_Document_NoProperties_IsNotPresentButNeverNull** (boundary): a catalog without `/OCProperties`, and
one whose entry is an integer, have optional content that is not null and not present (`IsPresent` is false): it has no
groups and no issues, and `IsVisible` returns true for a membership dictionary and for null. This scenario is tested by
`PdfOptionalContent_Document_NoProperties_IsNotPresentButNeverNull`.

**PdfOptionalContent_Document_CachedAndDisposed_ThrowsAfterDispose** (error path): the snapshot is the same instance on
every access; after the document is disposed both the property and an evaluation throw `ObjectDisposedException`. This
scenario is tested by `PdfOptionalContent_Document_CachedAndDisposed_ThrowsAfterDispose`.

**PdfOptionalContent_Groups_NameIntentUsage_Read**: a group with every usage entry, one with two intents, and one with
nothing read their typed and raw values, identifiers, and defaults. This scenario is tested by
`PdfOptionalContent_Groups_NameIntentUsage_Read`.

**PdfOptionalContentGroup_HasIntent_All_MatchesAnyIntent**: a group with the intent All matches View, Design, and null.
This scenario is tested by `PdfOptionalContentGroup_HasIntent_All_MatchesAnyIntent`.

**PdfOptionalContent_DefaultConfiguration_BaseStateAndLists_GroupStates**: six configurations (empty, ON with an off
list, OFF, OFF with an on list, Unchanged with an off list, and an unknown base state) give the expected states of two
groups, in `IsOn`, `IsOnByDefault`, and `IsVisible`. This scenario is tested by
`PdfOptionalContent_DefaultConfiguration_BaseStateAndLists_GroupStates`.

**PdfOptionalContent_DefaultConfiguration_Missing_AllGroupsOn** (boundary): a document without `/D` has every group on
and no issue. This scenario is tested by `PdfOptionalContent_DefaultConfiguration_Missing_AllGroupsOn`.

**PdfOptionalContent_AlternateConfigurations_Context_SelectsStates**: an alternate configuration that starts from OFF
and one that is Unchanged decide the states when the context names them; a non-dictionary entry is skipped and reported.
This scenario is tested by `PdfOptionalContent_AlternateConfigurations_Context_SelectsStates`.

**PdfOptionalContent_IsVisible_UnknownOrMissingValue_Visible** (error path): null, an integer, a reference to a missing
object, an unlisted group, and an unrelated dictionary are visible. This scenario is tested by
`PdfOptionalContent_IsVisible_UnknownOrMissingValue_Visible`.

**PdfOptionalContent_FindGroup_ReferenceAndDictionary_FindsListedGroups**: a reference and the document's dictionary
find the same group; null, an unknown reference, and a copy of the dictionary find none; a null group is refused. This
scenario is tested by `PdfOptionalContent_FindGroup_ReferenceAndDictionary_FindsListedGroups`.

**PdfOptionalContent_IsVisible_IntentMismatch_IgnoredUnlessContextHasIntent**: a design-only group that is off is
visible for viewing and hidden when the context asks for the design intent. This scenario is tested by
`PdfOptionalContent_IsVisible_IntentMismatch_IgnoredUnlessContextHasIntent`.

**PdfOptionalContent_IsVisible_MembershipPolicy_TruthTable**: thirteen cases of the four policies and the default over
single groups, arrays, an empty array, and an array with non-group elements. This scenario is tested by
`PdfOptionalContent_IsVisible_MembershipPolicy_TruthTable`.

**PdfOptionalContent_IsVisible_MembershipWithoutListedGroups_Visible** (boundary): a membership dictionary without
groups, one over an unlisted group, and one recognized by its entries alone. This scenario is tested by
`PdfOptionalContent_IsVisible_MembershipWithoutListedGroups_Visible`.

**PdfOptionalContent_IsVisible_VisibilityExpression_TruthTable**: nine expressions of `And`, `Or`, and `Not`, nested,
give their hand-evaluated values with no issue. This scenario is tested by
`PdfOptionalContent_IsVisible_VisibilityExpression_TruthTable`.

**PdfOptionalContent_IsVisible_VisibilityExpressionAndGroups_ExpressionWins**: an expression that is not satisfied wins
over groups and a policy that would be. This scenario is tested by
`PdfOptionalContent_IsVisible_VisibilityExpressionAndGroups_ExpressionWins`.

**PdfOptionalContent_IsVisible_MalformedExpression_VisibleAndReported** (error path): seven malformed expressions are
visible and give exactly one issue however often they are evaluated. This scenario is tested by
`PdfOptionalContent_IsVisible_MalformedExpression_VisibleAndReported`.

**PdfOptionalContent_IsVisible_ExpressionBounds_VisibleAndReported** (boundary): a `Not` chain at the depth bound of 16
is evaluated; one level deeper, and an `Or` of 1,100 operands, are visible and reported, each issue naming its bound
(`MaxExpressionDepth` and `MaxExpressionNodes`) and value. This scenario is tested by
`PdfOptionalContent_IsVisible_ExpressionBounds_VisibleAndReported`.

**PdfOptionalContent_AutoStates_PrintEvent_UsageOverridesBaseState**: for the print event the usage print states
override the base states, the view event applies its own entry, an entry with an unknown event and one that is not a
dictionary change nothing, and the context can switch automatic states off. This scenario is tested by
`PdfOptionalContent_AutoStates_PrintEvent_UsageOverridesBaseState`.

**PdfOptionalContent_AutoStates_SeveralCategories_AllStatedMustBeOn**: a group that views on and prints off is off for
the categories View and Print, a group without usage keeps its state, and the Zoom category changes nothing. This
scenario is tested by `PdfOptionalContent_AutoStates_SeveralCategories_AllStatedMustBeOn`.

**PdfOptionalContent_Configuration_OrderRadioButtonsLocked_Read**: the order with a nested list, a label, and a labeled
list, the radio button groups, the locked groups, the list mode, the name, the creator, and the intents are read and
change no state. This scenario is tested by `PdfOptionalContent_Configuration_OrderRadioButtonsLocked_Read`.

**PdfOptionalContent_Configuration_DeepOrder_BoundedAndReported** (boundary): an order nested 40 levels is cut at 32
with one issue that names the depth limit. This scenario is tested by
`PdfOptionalContent_Configuration_DeepOrder_BoundedAndReported`.

**PdfOptionalContent_Reading_DamagedProperties_ReportedNotThrown** (error path): entries that are missing, integers, or
duplicates, a `/D` that is not a dictionary, a missing `/OCGs` array, list entries that are not groups, and a `/Configs`
that is not an array are reported as issues of the optional content kind and the good parts are kept. This scenario is
tested by `PdfOptionalContent_Reading_DamagedProperties_ReportedNotThrown`.

**PdfOptionalContent_Reading_ManyIssues_BoundedList** (boundary): 150 defects give 100 issues and one that says later
ones are not recorded. This scenario is tested by `PdfOptionalContent_Reading_ManyIssues_BoundedList`.

**PdfOptionalContent_IsVisible_MembershipBounds_VisibleAndReported** (boundary): an `AllOn` membership over 1,024
off groups is evaluated and hides the content; one over 1,025 is visible and gives one issue that names
`MaxMembershipGroups`. This scenario is tested by `PdfOptionalContent_IsVisible_MembershipBounds_VisibleAndReported`.

**PdfOptionalContent_Reading_GroupBound_CutAndReported** (boundary): a document that lists 100,001 groups has the first
100,000 read and one issue that names `MaxGroups`. This scenario is tested by
`PdfOptionalContent_Reading_GroupBound_CutAndReported`.

### PdfAProfile

#### Verification Approach

The `PdfAProfile` unit is verified with unit tests in `Document/PdfAProfileTests.cs`. The unit is internal and is a
table of data with two small functions, so the tests read the table and the functions through `InternalsVisibleTo` and
evaluate the expected values by hand from ISO 19005 and from the rules that veraPDF 1.30 applies (the rule table of the
design). The public mapping of a claim, `PdfAIdentification.TryGetConformance`, is verified with the same cases. The use
of the profile by the checker is verified by the tests of the `PdfAChecker` unit.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- There is one profile per member of `PdfAConformance`, in the order of the enumeration, and the part, the letter, and
  the names of each follow the member name; an undefined level is refused.
- The levels of PDF/A-1, PDF/A-2, and PDF/A-3 require tags for level A, Unicode for levels A and U, and a
  language for PDF/A-3a only, and share the header range 1.0 to 1.7, the extension schemas, the catalog additional
  action rule, and the allowed action types (the allow-list of veraPDF rule 6.5.1-1 for PDF/A-2 and PDF/A-3; PDF/A-1 has
  its own); PDF/A-2 and PDF/A-3 share ICC version 4, the page additional action rule, and
  the annotation allow-list; the three parts differ in what embedded files need.
- PDF/A-1 sets the content rules of PDF 1.4 (no transparency, optional content, embedded files, cross-reference streams,
  object streams, or JPEG 2000), the ICC version 2, the Info and XMP equivalence, the actions of form fields as
  forbidden, page additional actions as allowed, and the shorter action and annotation lists; PDF/A-2 and PDF/A-3 set
  none of these. The header range of PDF/A-1 stays 1.0 to 1.7: the PDF 1.4 basis is not a header rule.
- The levels of PDF/A-4 (4, 4e, and 4f) require no tags, Unicode, language, or extension schemas, set the header range
  2.0 to 2.9, the restricted information dictionary, the additional action keys E, X, D, U, Fo, and Bl, and the embedded
  file rules (file names, media type, relationship, no association; PDF/A-1, PDF/A-2, and PDF/A-4 attachments in the
  base level only; a required `/EmbeddedFiles` entry in level F only); they allow JavaScript (the allow-list of veraPDF
  rule 6.6.1-1), and differ by letter in the SetOCGState and GoTo3DView actions, the 3D and rich media annotations
  (level E), and the file attachment annotation (level F); the earlier parts set none of these rules.
- A claim maps to its profile when it is a valid level, to the base level of the part with a problem that names what the
  part allows when it is not, and to nothing for a part outside 1 to 4; a claim satisfies a level by the same part and
  an equal or stronger letter, or exactly in part 4.

#### Test Scenarios

**PdfAProfile_All_OneProfilePerLevel_IdentityFollowsName**: the profiles are in the order of the enumeration, and the
part, the letter, the part name, and the name of each follow the member name (A2b is part 2, letter B, `PDF/A-2`,
`PDF/A-2b`; A4 has no letter). This scenario is tested by `PdfAProfile_All_OneProfilePerLevel_IdentityFollowsName`.

**PdfAProfile_For_UndefinedLevel_Throws** (error path): the value 99 gives `ArgumentOutOfRangeException`. This scenario
is tested by `PdfAProfile_For_UndefinedLevel_Throws`.

**PdfAProfile_For_SupportedLevels_RequirementsByLetter**: for each of the six levels of PDF/A-2 and PDF/A-3 the flags
for tags, Unicode, and language follow the letter and the part, and the shared values are set (including the forbidden
allowed actions, which have GoToE but not SetState, NoOp, RichMediaExecute, or GoToDp). This scenario is tested
by `PdfAProfile_For_SupportedLevels_RequirementsByLetter`.

**PdfAProfile_For_Part1_RulesOfPdf14**: PDF/A-1a and PDF/A-1b require tags and Unicode by letter and no language, set
ICC version 2 and the Info and XMP equivalence, forbid transparency, cross-reference streams, object streams, JPEG 2000,
optional content, embedded files, and the actions of form fields and catalog additional actions, allow page additional
actions, do not allow GoToE and JavaScript but allow GoTo, and allow Text but not FileAttachment or Polygon annotations.
This scenario is tested by `PdfAProfile_For_Part1_RulesOfPdf14`.

**PdfAProfile_For_LaterParts_AllowWhatPart1Forbids**: PDF/A-2b and PDF/A-3b set none of the PDF/A-1 content rules and do
allow GoToE. This scenario is tested by `PdfAProfile_For_LaterParts_AllowWhatPart1Forbids`.

**PdfAProfile_For_EmbeddedFileRules_DifferByPart**: PDF/A-2 allows PDF/A-1 and PDF/A-2 attachments only and needs no
relationship, media type, or association; PDF/A-3 allows any format and needs all three. This scenario is tested by
`PdfAProfile_For_EmbeddedFileRules_DifferByPart`.

**PdfAProfile_For_Part4_RulesOfPdf20**: for each of 4, 4e, and 4f the shared values (the header range 2.0 to 2.9 with
its text, ICC version 4, no extension schemas, the restricted information dictionary, the additional action keys, no
transparency or optional content rule, JavaScript and rich media execution allowed, the file specification names, media
type, and relationship but no association) and the values that differ by letter (attachment parts 1, 2, and 4 in the
base level and none in E and F, the required name tree entry in F, FileAttachment in F, 3D and RichMedia in E,
SetOCGState and GoTo3DView allowed in E only) are set. This scenario is tested by `PdfAProfile_For_Part4_RulesOfPdf20`.

**PdfAProfile_For_EarlierParts_HaveNoPart4Rules**: PDF/A-1b, PDF/A-2b, and PDF/A-3b have no limit on the additional
action keys, no restriction of the information dictionary, no required embedded file, and the header maximum 1.7. This
scenario is tested by `PdfAProfile_For_EarlierParts_HaveNoPart4Rules`.

**PdfAProfile_For_AllowedActions_AreTheAllowListOfVeraPdf**: for each of the 10 levels of the four parts the allowed
action types are exactly the allow-list of veraPDF (6 types for PDF/A-1; 7 for PDF/A-2 and PDF/A-3; 10 for PDF/A-4 and
PDF/A-4f; 12 for PDF/A-4e), the clause is the one of the part (6.6.1 or 6.5.1), every allowed type is a known action
type, and the forbidden types (Launch, Sound, Movie, ResetForm, ImportData, Hide, SetState, NoOp, Rendition, and Trans)
are known and not allowed. This scenario is tested by `PdfAProfile_For_AllowedActions_AreTheAllowListOfVeraPdf`.

**PdfAProfile_Resolve_Claim_MapsToProfile**: 20 claims (each level of each part, a letter that the part does not have, a
lower-case letter, no letter, part 4 without or with another revision, and parts 0 and 5) map to the expected profile
and validity, and `TryGetConformance` agrees. This scenario is tested by `PdfAProfile_Resolve_Claim_MapsToProfile`.

**PdfAProfile_Resolve_InvalidClaims_ProblemNamesWhatIsAllowed** (error path): the problems for a letter `x` in part 3,
no letter in part 2, revision 2017 and no revision in part 4 have the exact documented texts, and a null claim is
refused. This scenario is tested by `PdfAProfile_Resolve_InvalidClaims_ProblemNamesWhatIsAllowed`.

**PdfAProfile_IsSatisfiedBy_Claim_ByPartAndLetter**: a stronger letter satisfies a weaker level of the same part, a
weaker letter, another part, an invalid claim, and an unknown part do not, and in part 4 only the exact letter with
revision 2020 satisfies. This scenario is tested by `PdfAProfile_IsSatisfiedBy_Claim_ByPartAndLetter`.

#### Requirements Coverage

- **`PdfKitCore-PdfAProfile-Levels`**: PdfAProfile_All_OneProfilePerLevel_IdentityFollowsName,
  PdfAProfile_For_UndefinedLevel_Throws, PdfAProfile_For_SupportedLevels_RequirementsByLetter,
  PdfAProfile_For_Part1_RulesOfPdf14, PdfAProfile_For_LaterParts_AllowWhatPart1Forbids,
  PdfAProfile_For_EmbeddedFileRules_DifferByPart, PdfAProfile_For_Part4_RulesOfPdf20,
  PdfAProfile_For_EarlierParts_HaveNoPart4Rules, PdfAProfile_For_AllowedActions_AreTheAllowListOfVeraPdf
- **`PdfKitCore-PdfAProfile-ClaimMapping`**: PdfAProfile_Resolve_Claim_MapsToProfile,
  PdfAProfile_Resolve_InvalidClaims_ProblemNamesWhatIsAllowed, PdfAProfile_IsSatisfiedBy_Claim_ByPartAndLetter

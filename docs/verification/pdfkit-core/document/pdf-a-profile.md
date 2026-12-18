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
- The supported levels (PDF/A-2 and PDF/A-3) require tags for level A, Unicode for levels A and U, and a language for
  PDF/A-3a only, and share the header range 1.0 to 1.7, ICC version 4, the extension schemas, the additional action
  rules, the forbidden actions, and the annotation allow-list; PDF/A-2 and PDF/A-3 differ in what embedded files need.
- The levels this version does not check are marked as not supported and carry no rule data.
- A claim maps to its profile when it is a valid level, to the base level of the part with a problem that names what the
  part allows when it is not, and to nothing for a part outside 1 to 4; a claim satisfies a level by the same part and
  an equal or stronger letter, or exactly in part 4.

#### Test Scenarios

**PdfAProfile_All_OneProfilePerLevel_IdentityFollowsName**: the profiles are in the order of the enumeration, and the
part, the letter, the part name, and the name of each follow the member name (A2b is part 2, letter B, `PDF/A-2`,
`PDF/A-2b`; A4 has no letter). This scenario is tested by `PdfAProfile_All_OneProfilePerLevel_IdentityFollowsName`.

**PdfAProfile_For_UndefinedLevel_Throws** (error path): the value 99 gives `ArgumentOutOfRangeException`. This scenario
is tested by `PdfAProfile_For_UndefinedLevel_Throws`.

**PdfAProfile_For_SupportedLevels_RequirementsByLetter**: for each of the six supported levels the flags for tags,
Unicode, and language follow the letter and the part, and the shared values are set. This scenario is tested by
`PdfAProfile_For_SupportedLevels_RequirementsByLetter`.

**PdfAProfile_For_EmbeddedFileRules_DifferByPart**: PDF/A-2 allows PDF/A-1 and PDF/A-2 attachments only and needs no
relationship, media type, or association; PDF/A-3 allows any format and needs all three. This scenario is tested by
`PdfAProfile_For_EmbeddedFileRules_DifferByPart`.

**PdfAProfile_For_UnsupportedLevels_MarkedAndWithoutRules**: the levels 1a, 1b, 4, 4e, and 4f are not supported and have
no forbidden actions and no allowed annotations. This scenario is tested by
`PdfAProfile_For_UnsupportedLevels_MarkedAndWithoutRules`.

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
  PdfAProfile_For_EmbeddedFileRules_DifferByPart, PdfAProfile_For_UnsupportedLevels_MarkedAndWithoutRules
- **`PdfKitCore-PdfAProfile-ClaimMapping`**: PdfAProfile_Resolve_Claim_MapsToProfile,
  PdfAProfile_Resolve_InvalidClaims_ProblemNamesWhatIsAllowed, PdfAProfile_IsSatisfiedBy_Claim_ByPartAndLetter

### PdfAChecker

#### Verification Approach

The `PdfAChecker` unit is verified with unit tests in `Document/PdfACheckerTests.cs` (the rules that every level of
PDF/A-2 and PDF/A-3 shares) and `Document/PdfACheckerPartsTests.cs` (the level model, the identification resolution, and
the rules that differ by part). A clean document is written with `EnablePdfA` and an embedded font, saved, and reopened;
each defect is introduced on its own, through the public object model before saving (when the writer does not repair it)
or on the reopened document, so each scenario shows the single entry that produces the expected issue. PdfKit writes
PDF/A-3 only, so a document of another part is the saved PDF/A-3 document with the identification in its XMP metadata
changed after it was reopened (`TestSupport/PdfATestDocuments.cs`); a reopened document does not rewrite the
identification. Forbidden content is added as objects the catalog reaches (a stream with the `LZWDecode` filter, a
stream with `/F`, action dictionaries, graphics states, an annotation dictionary, and catalog entries), because the
checker reads the object model, not the content. Expected counts are hand-evaluated from what each test adds. The rule
that only a level whose profile requires the equivalence applies to the information dictionary (PDF/A-1) is verified
through the internal `CheckRules` method with the profile of PDF/A-3b changed, because this version checks no part that
sets it.

The checker's verdicts are cross-checked with veraPDF 1.30 on the sample documents of the build (`.fileassert.yaml` and
the OTS verification of veraPDF): the table below maps each sample to the system test that checks the same document
built in memory and to the rule that veraPDF reports for the sample, so the checker and the validator are compared on
the same constructs. veraPDF is a validator and PdfKit a checker of a subset: the verdict that must agree is "compliant"
against "no issue", and, for a negative control, the rule that is broken. The checks that only PdfKit applies (the
language of PDF/A-3a, the output intent that is always required, the ban on the Crypt filter even with the Identity
filter) are PdfKit-verdict tests and are not asserted against veraPDF.

| Sample | Level | veraPDF (profile and result) | Checker verdict | System test case |
| --- | --- | --- | --- | --- |
| `pdfa-3b.pdf` | 3b | `3b`: compliant | no issue | `pdfa-3b` |
| `pdfa-3b-broken.pdf` | 3b | `3b`: rule 6.2.11.4.1 | `FontNotEmbedded` | `pdfa-3b-broken` |
| `pdfa-2b.pdf` | 2b | `2b`: compliant | no issue | `pdfa-2b` |
| `pdfa-2u.pdf` | 2u | `2u`: compliant | no issue | `pdfa-2u` |
| `pdfa-2a.pdf` | 2a | `2a`: compliant | no issue | `pdfa-2a` |
| `pdfa-2b-attachment-pdfa.pdf` | 2b | `2b`: compliant | no issue | `pdfa-2b-attachment-pdfa` |
| `pdfa-2b-attachment.pdf` | 2b | `2b`: rule 6.8-5 | `EmbeddedFileNotPdfA` | `pdfa-2b-attachment` |
| `pdfa-2b-javascript.pdf` | 2b | `2b`: rule 6.5.1-1 | `ForbiddenAction` | `pdfa-2b-javascript` |
| `pdfa-2b-pdf20.pdf` | 2b | `2b`: rule 6.1.2-1 | `VersionNotSupported` | `pdfa-2b-pdf20` |

The system test is `PdfKitCore_PdfAChecker_SampleVerdicts_MatchVeraPdfRules`. Where PdfKit differs from veraPDF it is
stricter, never more lenient on these samples: the checker enforces the language of PDF/A-3a, an output intent that is
always present, and the profile classes of the output intent, and the checker of this version does not check the content
rules that veraPDF does (colors, glyph widths, annotation appearances).

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A clean document of each level of PDF/A-2 and PDF/A-3 reports nothing, as claimed and as the level named, and a null
  document is refused; a document without PDF/A output reports the identification, the output intent, and the standard
  font.
- A claim that is not a valid level of its part is reported and the document is checked as the base level; a claim or a
  requested level that this version does not check (PDF/A-1, PDF/A-4, or a part that does not exist) gives exactly one
  `UnsupportedConformance` issue and no other, whatever else the document holds; an undefined level is refused.
- A requested level is compared with the claim: a stronger letter of the same part satisfies it, another part or a
  weaker letter does not, and the mismatch names both levels.
- Level A needs tags (and, for PDF/A-3a only, a language); levels B and U do not; Unicode mapping is needed at levels A
  and U of both parts.
- Each output intent defect is described, including two different direct profile streams and a scanner class or a
  version outside 2 and 4; schemas without descriptions are reported until described; each information entry that
  differs is reported, an empty entry included, and the same instant in another offset is not, by a profile that
  requires the equivalence; PDF/A-3 does not require it.
- Fonts without a program are reported at every level and fonts without a usable Unicode mapping (a missing, dangling,
  non-stream, or garbage `/ToUnicode`) at levels A and U only.
- Forbidden content, encryption, a header version outside 1.0 to 1.7, page additional actions, and annotation types that
  the part does not allow are reported once per kind; allowed named actions, allowed annotation types, and transparency
  are not.
- An embedded file without `/F` and `/UF` is reported for PDF/A-2 and PDF/A-3; only PDF/A-3 needs the relationship, the
  media type, and the association; a PDF/A-2 attachment that is not a PDF/A-1 or PDF/A-2 file that passes its check is
  reported with the reason, attachments nested deeper than 2 levels are reported, and a PDF/A-2 attachment that is a
  PDF/A-2 file that passes is accepted.

#### Test Scenarios

**PdfAChecker_Check_CleanDocument_ReportsNothing**: a document written with `EnablePdfA` reports nothing and a null
document is refused. This scenario is tested by `PdfAChecker_Check_CleanDocument_ReportsNothing`.

**PdfAChecker_Check_CleanDocumentOfSupportedLevel_ReportsNothing**: a clean document of each of the levels 2a, 2b, 2u,
3a, 3b, and 3u reports nothing against the level it claims and against the same level named explicitly. This scenario is
tested by `PdfAChecker_Check_CleanDocumentOfSupportedLevel_ReportsNothing`.

**PdfAChecker_Check_PlainDocument_ReportsMissingIdentificationIntentAndFont** (error path): a document drawn with
Helvetica reports, in order, the missing identification (no XMP), the missing output intent, and the font naming
Helvetica; metadata without `pdfaid:part` reports the missing identification with that reason. This scenario is tested
by `PdfAChecker_Check_PlainDocument_ReportsMissingIdentificationIntentAndFont`.

**PdfAChecker_Check_NoClaim_ReportsMissingIdentificationAndChecksAsPart3** (error path): a document that has XMP
metadata without a claim and no output intent reports the missing identification and then the missing output intent, so
it was also checked as PDF/A-3b. This scenario is tested by
`PdfAChecker_Check_NoClaim_ReportsMissingIdentificationAndChecksAsPart3`.

**PdfAChecker_Check_ClaimedLevel_SelectsTheRulesOfThePart**: the same document with a text attachment reports one
`EmbeddedFileNotPdfA` issue (code `pdfa.embedded-file-not-pdfa`, naming the file and the allowed parts) when it claims
PDF/A-2b and nothing when it claims PDF/A-3b. This scenario is tested by
`PdfAChecker_Check_ClaimedLevel_SelectsTheRulesOfThePart`.

**PdfAChecker_Check_ExplicitLevel_ComparedWithTheClaim**: a PDF/A-3b file checked as PDF/A-2b reports the mismatch with
the text "The XMP metadata claims PDF/A-3b; the document is checked as PDF/A-2b."; a 2u file passes as 2b and a 2a file
as 2u and 2b; a 2b file checked as 2u or 2a reports the mismatch; a file without a claim reports the missing
identification; a file that claims part 5 and is checked as PDF/A-3b reports the mismatch and not the unsupported issue;
and an undefined level is refused with `ArgumentOutOfRangeException`. This scenario is tested by
`PdfAChecker_Check_ExplicitLevel_ComparedWithTheClaim`.

**PdfAChecker_Check_InvalidLetterOfPart2_MismatchAndBaseLevelRules** (error path): a claim of PDF/A-2 with the
conformance `X`, and one without a conformance, report the mismatch (with the text that lists the letters of the part)
and then the rules of PDF/A-2b (a missing output intent). This scenario is tested by
`PdfAChecker_Check_InvalidLetterOfPart2_MismatchAndBaseLevelRules`.

**PdfAChecker_Check_UnsupportedLevel_ReportedAloneNeverEmpty** (error path): documents that claim PDF/A-1a, 1b, 4, 4e,
4f, and 5b each give exactly one `UnsupportedConformance` issue with the code `pdfa.unsupported-conformance` that names
the claim and says that no rule was applied. This scenario is tested by
`PdfAChecker_Check_UnsupportedLevel_ReportedAloneNeverEmpty`.

**PdfAChecker_Check_UnsupportedLevelRequested_ReportedAlone** (error path): each of the levels 1a, 1b, 4, 4e, and 4f,
requested for a clean PDF/A-3b document and for a document without a claim, gives exactly one `UnsupportedConformance`
issue that names the level. This scenario is tested by `PdfAChecker_Check_UnsupportedLevelRequested_ReportedAlone`.

**PdfAChecker_Check_InvalidClaimOfUnsupportedPart_ReportsClaimAndUnsupported** (error path): a claim of PDF/A-1 with the
conformance `U` reports the mismatch and the unsupported issue. This scenario is tested by
`PdfAChecker_Check_InvalidClaimOfUnsupportedPart_ReportsClaimAndUnsupported`.

**PdfAChecker_Check_FontsWithoutProgramOrUnicode_ReportedByLevel**: a font dictionary with neither a font program nor a
Unicode mapping is reported as not embedded at every level and as lacking a Unicode mapping at levels A and U only. This
scenario is tested by `PdfAChecker_Check_FontsWithoutProgramOrUnicode_ReportedByLevel`.

**PdfAChecker_Check_Part2Letters_TagsAndUnicode**: for PDF/A-2, an untagged document with a font that has no program and
no Unicode mapping reports not tagged at level A, the missing Unicode mapping at levels A and U, and the font at all
levels. This scenario is tested by `PdfAChecker_Check_Part2Letters_TagsAndUnicode`.

**PdfAChecker_Check_LevelA_NeedsTagsAndLanguage**: an untagged level A document reports not tagged and a missing
language, a level B document reports nothing, and a tagged level A document with a language reports nothing. This
scenario is tested by `PdfAChecker_Check_LevelA_NeedsTagsAndLanguage`.

**PdfAChecker_Check_LanguageOfLevelA_RequiredByPart3Only**: a tagged level A document without a language reports nothing
for PDF/A-2a and the missing language for PDF/A-3a. This scenario is tested by
`PdfAChecker_Check_LanguageOfLevelA_RequiredByPart3Only`.

**PdfAChecker_Check_WrongIdentification_ReportsUnsupportedOrMismatch** (error path): a claim of part 5 is reported as
the only issue, `UnsupportedConformance`, naming PDF/A-5b and the parts this version checks; a claim of part 3 with the
letter `x` is reported once as a mismatch with the offending value and the document is checked as PDF/A-3b. This
scenario is tested by `PdfAChecker_Check_WrongIdentification_ReportsUnsupportedOrMismatch`.

**PdfAChecker_Check_SchemasWithoutDescription_ReportedUntilDescribed**: metadata with the PDF/UA identification and a
private schema reports both namespaces; describing the private schema leaves only the PDF/UA one. This scenario is
tested by `PdfAChecker_Check_SchemasWithoutDescription_ReportedUntilDescribed`.

**PdfAChecker_Check_InformationDiffersFromMetadata_ReportedPerEntry**: with the profile of PDF/A-3b changed to require
the equivalence, the creation date in another offset is equal and a changed title, author, subject, and modification
date are four issues naming the entries; the standard check of PDF/A-3 reports none of them. This scenario is tested by
`PdfAChecker_Check_InformationDiffersFromMetadata_ReportedPerEntry`.

**PdfAChecker_Check_EmptyInformationEntry_ComparedWithMetadata** (boundary): with the same changed profile, an emptied
title that the XMP still names `Report` and an empty keywords entry that the XMP has nothing for are each reported,
while entries that the writer wrote empty (and the XMP has as empty properties) agree and report nothing. This scenario
is tested by `PdfAChecker_Check_EmptyInformationEntry_ComparedWithMetadata`.

**PdfAChecker_Check_UnreadableInformationDictionary_DoesNotThrow** (error path): well-formed XMP metadata with an
information dictionary that cannot be read (a hexadecimal string that holds a character that is not a digit) is checked
without an exception, the information entries are left out of the comparison, and the missing identification is
reported. This scenario is tested by `PdfAChecker_Check_UnreadableInformationDictionary_DoesNotThrow`.

**PdfAChecker_Check_UnusableToUnicode_ReportedMissing** (error path): at level A3u, fonts whose `/ToUnicode` is a
dangling reference, an integer, a stream of text that is not a CMap, or a CMap whose only mapping has an empty
destination are each reported as lacking a Unicode mapping, and a font with a valid CMap is not. This scenario is tested
by `PdfAChecker_Check_UnusableToUnicode_ReportedMissing`.

**PdfAChecker_Check_DirectProfiles_DistinguishedByIdentity** (error path): two output intents with different direct
profile streams are reported as different profiles, and with one direct stream shared by both they are not. This
scenario is tested by `PdfAChecker_Check_DirectProfiles_DistinguishedByIdentity`.

**PdfAChecker_Check_OutputIntents_ProblemsDescribed** (error path): no intent, an intent of another subtype, no
identifier, no profile, a profile of 13 bytes, a profile with `/N 1`, a profile stream without `/N`, and two different
profiles each give one issue with its reason. This scenario is tested by
`PdfAChecker_Check_OutputIntents_ProblemsDescribed`.

**PdfAChecker_Check_OutputIntentProfile_ClassAndVersion** (error path): for PDF/A-2 and PDF/A-3, a profile of the class
`scnr` is reported as not `mntr` or `prtr`, and a version 4 profile is accepted. This scenario is tested by
`PdfAChecker_Check_OutputIntentProfile_ClassAndVersion`.

**PdfAChecker_Check_EncryptionAndVersion_Reported** (error path): an encrypted file reports encryption and a document
saved as PDF 2.0 reports the unsupported version only. This scenario is tested by
`PdfAChecker_Check_EncryptionAndVersion_Reported`.

**PdfAChecker_Check_HeaderVersion_RangeOfThePart** (boundary): for PDF/A-2 and PDF/A-3 a header of PDF 1.4 reports
nothing and one of PDF 2.0 reports exactly the unsupported version with the text "The file header names PDF 2.0;
PDF/A-{n} needs PDF 1.0 to 1.7.". This scenario is tested by `PdfAChecker_Check_HeaderVersion_RangeOfThePart`.

**PdfAChecker_Check_ForbiddenContent_Reported** (error path): an LZW stream, a stream with `/F`, JavaScript, Launch, the
named actions `Print` (forbidden) and `NextPage` (allowed), a transfer function, a movie annotation, catalog additional
actions, `/NeedAppearances`, XFA, and `/AS` give the documented issues, with six feature issues, one LZW and one
external count of 1, and no issue for `NextPage` or for a `/TR2` of `Default`. This scenario is tested by
`PdfAChecker_Check_ForbiddenContent_Reported`.

**PdfAChecker_Check_PageAdditionalActions_Reported** (error path): for PDF/A-2 and PDF/A-3, two pages with `/AA` give
one `ForbiddenFeature` issue that counts them and names the part. This scenario is tested by
`PdfAChecker_Check_PageAdditionalActions_Reported`.

**PdfAChecker_Check_AnnotationTypes_AllowListEnforced** (error path): link, polygon, and file attachment annotations
listed by a page are accepted, an undefined type (`Mystery`) and a 3D annotation listed by a page and a sound annotation
found by its type entry are reported by name, an image dictionary with a subtype and no type, and an annotation without
a subtype, are not taken for annotations. This scenario is tested by
`PdfAChecker_Check_AnnotationTypes_AllowListEnforced`.

**PdfAChecker_Check_EmbeddedFilesAndTransparency_ReportsOnlyFiles**: an attachment without options reports that it has
no relationship, no media type, and no place in the associated files, while a complete associated file reports nothing,
and a graphics state with alpha and a blend mode is not reported. This scenario is tested by
`PdfAChecker_Check_EmbeddedFilesAndTransparency_ReportsOnlyFiles`.

**PdfAChecker_Check_FileSpecificationWithoutNames_Reported** (error path): for PDF/A-2 and PDF/A-3 a PDF attachment that
lost its `/UF` entry is reported with "has no /F and /UF in its file specification" and the ending that names what the
part needs (file specifications with `/F` and `/UF` for PDF/A-2, associated files for PDF/A-3). This scenario is tested
by `PdfAChecker_Check_FileSpecificationWithoutNames_Reported`.

**PdfAChecker_Check_AttachmentWithoutAssociation_ReportedOnlyForPart3**: a PDF/A-2 document whose PDF/A-2 attachment has
no relationship and no `/AF` entry reports nothing as PDF/A-2, and the mismatch and the missing association when it is
checked as PDF/A-3b. This scenario is tested by `PdfAChecker_Check_AttachmentWithoutAssociation_ReportedOnlyForPart3`.

**PdfAChecker_Check_Part2Attachments_AcceptedOnlyWhenPdfA** (error path): in one PDF/A-2b document, a PDF/A-2b and a
PDF/A-2u attachment are accepted, and each of these is reported once with its reason: a text file, a PDF/A-3b file, a
PDF without a claim, a damaged file that begins with `%PDF-`, a PDF/A-1b file (not checked in this version), a PDF/A-4
file, a PDF/A-5b file, a file with the invalid claim PDF/A-2x, and a PDF/A-2b file that has no output intent. This
scenario is tested by `PdfAChecker_Check_Part2Attachments_AcceptedOnlyWhenPdfA`.

**PdfAChecker_Check_NestedAttachments_CheckedToDepthTwo** (boundary): a PDF/A-2b file that holds a PDF/A-2b file that
holds a PDF/A-2b file is accepted, and one more level is reported as nested more than 2 levels deep. This scenario is
tested by `PdfAChecker_Check_NestedAttachments_CheckedToDepthTwo`.

**PdfAChecker_Issue_RecordEquality_ByValue**: records with equal members are equal and records of other kinds are not.
This scenario is tested by `PdfAChecker_Issue_RecordEquality_ByValue`.

**PdfKitCore_PdfAChecker_ClaimedLevels_ValidatedPerPart** (system): a report document of each of the six levels reports
nothing as claimed and as the level, the claim maps to the level, and a different part reports the mismatch. This
scenario is tested by `PdfKitCore_PdfAChecker_ClaimedLevels_ValidatedPerPart`.

**PdfKitCore_PdfAChecker_UnsupportedOrMissingClaim_NeverEmpty** (system): files without metadata or without a claim
report the missing identification; files that claim parts 1, 4, and 5 report one unsupported issue with the stable code;
a clean PDF/A-3b document is empty but is reported as unsupported for each of the five requested levels that are not
checked. This scenario is tested by `PdfKitCore_PdfAChecker_UnsupportedOrMissingClaim_NeverEmpty`.

**PdfKitCore_PdfAChecker_SampleVerdicts_MatchVeraPdfRules** (system): the table above, one case per sample. This
scenario is tested by `PdfKitCore_PdfAChecker_SampleVerdicts_MatchVeraPdfRules`.

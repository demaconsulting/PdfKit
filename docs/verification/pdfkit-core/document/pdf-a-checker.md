### PdfAChecker

#### Verification Approach

The `PdfAChecker` unit is verified with unit tests in `Document/PdfACheckerTests.cs`. A clean document is written with
`EnablePdfA` and an embedded font, saved, and reopened; each defect is introduced on its own, through the public object
model before saving (when the writer does not repair it) or on the reopened document, so each scenario shows the single
entry that produces the expected issue. Forbidden content is added as objects the catalog reaches (a stream with the
`LZWDecode` filter, a stream with `/F`, action dictionaries, graphics states, an annotation dictionary, and catalog
entries), because the checker reads the object model, not the content. Expected counts are hand-evaluated from what each
test adds. The checker's verdict on PdfKit's own output was compared with veraPDF 1.30.4 manually (see the verification
of the `PdfAOutput` unit): the validator accepts the document that the checker finds clean.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A clean PDF/A-3 document reports nothing and a null document is refused; a document without PDF/A output reports the
  identification, the output intent, and the standard font.
- A wrong part or conformance is reported; level A needs tags and a language, levels B and U do not.
- Each output intent defect is described, including two different direct profile streams; schemas without descriptions
  are reported until described; each information entry that differs is reported, an empty entry included, and the same
  instant in another offset is not.
- Fonts without a program are reported at every level and fonts without a usable Unicode mapping (a missing, dangling,
  non-stream, or garbage `/ToUnicode`) at levels A and U only.
- Forbidden content, encryption, and a header version after 1.7 are reported once per kind; allowed named actions and
  transparency are not.
- Embedded files that are not associated files are reported with what is missing.

#### Test Scenarios

**PdfAChecker_Check_CleanDocument_ReportsNothing**: a document written with `EnablePdfA` reports nothing and a null
document is refused. This scenario is tested by `PdfAChecker_Check_CleanDocument_ReportsNothing`.

**PdfAChecker_Check_PlainDocument_ReportsMissingIdentificationIntentAndFont** (error path): a document drawn with
Helvetica reports, in order, the missing identification (no XMP), the missing output intent, and the font naming
Helvetica; metadata without `pdfaid:part` reports the missing identification with that reason. This scenario is tested
by `PdfAChecker_Check_PlainDocument_ReportsMissingIdentificationIntentAndFont`.

**PdfAChecker_Check_FontsWithoutProgramOrUnicode_ReportedByLevel**: a font dictionary with neither a font program nor a
Unicode mapping is reported as not embedded at every level and as lacking a Unicode mapping at levels A and U only. This
scenario is tested by `PdfAChecker_Check_FontsWithoutProgramOrUnicode_ReportedByLevel`.

**PdfAChecker_Check_LevelA_NeedsTagsAndLanguage**: an untagged level A document reports not tagged and a missing
language, a level B document reports nothing, and a tagged level A document with a language reports nothing. This
scenario is tested by `PdfAChecker_Check_LevelA_NeedsTagsAndLanguage`.

**PdfAChecker_Check_WrongIdentification_ReportsMismatch** (error path): `pdfaid:part` 2 and the conformance `x` are each
reported once with the offending value. This scenario is tested by
`PdfAChecker_Check_WrongIdentification_ReportsMismatch`.

**PdfAChecker_Check_SchemasWithoutDescription_ReportedUntilDescribed**: metadata with the PDF/UA identification and a
private schema reports both namespaces; describing the private schema leaves only the PDF/UA one. This scenario is
tested by `PdfAChecker_Check_SchemasWithoutDescription_ReportedUntilDescribed`.

**PdfAChecker_Check_InformationDiffersFromMetadata_ReportedPerEntry**: the creation date in another offset is equal; a
changed title, author, subject, and modification date are four issues naming the entries. This scenario is tested by
`PdfAChecker_Check_InformationDiffersFromMetadata_ReportedPerEntry`.

**PdfAChecker_Check_EmptyInformationEntry_ComparedWithMetadata** (boundary): an emptied title that the XMP still names
`Report` is reported, while an empty keywords entry that the XMP has nothing for is not. This scenario is tested by
`PdfAChecker_Check_EmptyInformationEntry_ComparedWithMetadata`.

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

**PdfAChecker_Check_EncryptionAndVersion_Reported** (error path): an encrypted file reports encryption and a document
saved as PDF 2.0 reports the unsupported version only. This scenario is tested by
`PdfAChecker_Check_EncryptionAndVersion_Reported`.

**PdfAChecker_Check_ForbiddenContent_Reported** (error path): an LZW stream, a stream with `/F`, JavaScript, Launch, the
named actions `Print` (forbidden) and `NextPage` (allowed), a transfer function, a movie annotation, catalog additional
actions, `/NeedAppearances`, XFA, and `/AS` give the documented issues, with six feature issues, one LZW and one
external count of 1, and no issue for `NextPage` or for a `/TR2` of `Default`. This scenario is tested by
`PdfAChecker_Check_ForbiddenContent_Reported`.

**PdfAChecker_Check_EmbeddedFilesAndTransparency_ReportsOnlyFiles**: an attachment without options reports that it has
no relationship, no media type, and no place in the associated files, while a complete associated file reports nothing,
and a graphics state with alpha and a blend mode is not reported. This scenario is tested by
`PdfAChecker_Check_EmbeddedFilesAndTransparency_ReportsOnlyFiles`.

**PdfAChecker_Issue_RecordEquality_ByValue**: records with equal members are equal and records of other kinds are not.
This scenario is tested by `PdfAChecker_Issue_RecordEquality_ByValue`.

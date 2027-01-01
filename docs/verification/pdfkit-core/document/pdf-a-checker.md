### PdfAChecker

#### Verification Approach

The `PdfAChecker` unit is verified with unit tests in `Document/PdfACheckerTests.cs` (the rules that every level of
PDF/A-1, PDF/A-2, PDF/A-3, and PDF/A-4 shares), `Document/PdfACheckerPartsTests.cs` (the level model, the identification
resolution, and the rules that differ by part), `Document/PdfACheckerPart1Tests.cs` (the rules of PDF/A-1), and
`Document/PdfACheckerPart4Tests.cs` (the rules of PDF/A-4, 4e, and 4f), `Document/PdfACheckerActionTests.cs` (the action
types, an allow-list in every part), `Document/PdfACheckerDeviceColorsTests.cs` (the rule about device colors: a probe
matrix that was validated with veraPDF 1.30.4, default color spaces, CMYK and gray output intents, the page rules of
PDF/A-4, and damaged, looping, and oversized content), `Document/PdfACheckerDeviceColorsParityTests.cs` (the parity of
the scan with the interpreter-based scan it replaced, which `TestSupport/DeviceColorsOracle.cs` keeps as an oracle), and
`Document/PdfACheckerEmbeddedFilesTests.cs` (the
`/EmbeddedFiles` name tree of PDF/A-4f, the types of `/F` and `/UF`, an incomplete list of embedded files, and the
budget of the attachments that one check examines, through the internal `CheckWithAttachmentBudget` with small limits).
A clean document is written with `EnablePdfA` and an embedded font, saved, and reopened; each defect is introduced on
its own, through the public object model before saving (when the writer does not repair it) or on the reopened document,
so each scenario shows the single entry that produces the expected issue. PdfKit writes PDF/A-3 only, so a document of
another part is the saved PDF/A-3 document with the identification in its XMP metadata changed after it was reopened
(`TestSupport/PdfATestDocuments.cs`; for PDF/A-4 also the header version 2.0 set before the first save, `pdfaid:rev`
2020, and the information dictionary removed from the trailer, `ClaimingPart4`); a reopened document does not rewrite
the identification. Forbidden content is added as objects the catalog reaches (a stream with the `LZWDecode` filter, a
stream with `/F`, action dictionaries, graphics states, an annotation dictionary, and catalog entries), because the
checker reads the object model, not the content. Expected counts are hand-evaluated from what each test adds. The rule
that only a level whose profile requires the equivalence applies to the information dictionary (PDF/A-1) is verified for
PDF/A-1 itself and, through the internal `CheckRules` method with the profile of PDF/A-3b changed, for the per-entry
details (the PDF/A-3 profile does not apply the rule).

The checker's verdicts are cross-checked with veraPDF 1.30 on the sample documents of the build (`.fileassert.yaml` and
the OTS verification of veraPDF): the table below maps each sample to the rule that veraPDF reports for it and to the
checker verdict on the same document built in memory (the case of the system test below), so the checker and the
validator are compared on
the same constructs. veraPDF is a validator and PdfKit a checker of a subset: the verdict that must agree is "compliant"
against "no issue", and, for a negative control, the rule that is broken. The checks that only PdfKit applies (the
language of PDF/A-3a, the output intent that is always required, the ban on the Crypt filter even with the Identity
filter, and for PDF/A-1 the JPEG 2000 filter and object streams, which veraPDF 1.30 does not report) are PdfKit-verdict
tests and are not asserted against veraPDF; the system test
`PdfKitCore_PdfAChecker_Part1Basis_RejectsJpxAndObjectStreamsThatVeraPdfDoesNot` covers the two rules of PDF/A-1. The
rules that PdfKit applies to attachments that veraPDF validates completely (an attachment is a PDF/A file that passes
its check, within a bounded depth and a bounded budget of decoded bytes and attachments, and an incomplete list of
embedded files is reported) are PdfKit-verdict tests as well. For PDF/A-4f, PdfKit and veraPDF agree exactly: both ask
for the `/EmbeddedFiles` entry of the name dictionary and not for a file in it (6.9-5).

The device color rule (`DeviceColorSpace`) is verified against veraPDF in a second way: a probe program wrote about 100
small PDF/A documents with the public API (flat colors, shadings, tiling cells, forms, images, nested color spaces,
annotations, Type 3 fonts, default color spaces, CMYK and gray output intents, page-level intents, and blending
spaces), and veraPDF 1.30.4 and the checker were run on each for the profiles 1b, 3b, and 4. The verdicts agreed on
all of them (rule 6.2.3.3 for PDF/A-1 and 6.2.4.3 for the others), the two soft-mask group documents included (neither
veraPDF nor the checker reports them). The scenarios of
`Document/PdfACheckerDeviceColorsTests.cs` are those probes, with the verdict of veraPDF noted in the test.

The scan reads content with the lean scan mode of the content parser and no longer runs the interpreter, so its
equivalence to the interpreter-based scan that those probes validated is proven in a third way
(`Document/PdfACheckerDeviceColorsParityTests.cs`): the oracle, a device of the public `PdfContentInterpreter` that is a
copy of the old scan without its message text, and the scan run on the same document, and the places where they found
DeviceRGB and DeviceCMYK (what is used, in which kind of content) must be equal, not only the verdicts. The documents
are every probe of the device color tests, the default color space and page rule scenarios (as PDF/A-3 and as PDF/A-4),
the documents that mirror the 44 samples, about 90 probes of the operand rules, the text state (including a Type 3 font
that `Q` restores, which was validated with veraPDF 1.30.4: veraPDF examines the glyph procedures of a font that `Q`
restores before text is shown and not those of one that `Q` restores away), inline image abbreviations, and damaged
content, and 400 randomly generated documents (statements that use colors, patterns, shadings, images, forms, and Type 3
fonts mixed with statements that break the operand rules of the color operators and the syntax; the text operators and
`Tf` have well-formed operands there; the seeds repeat; a run of 30,000 seeds found
no difference but the one pinned by a test, before the operand rules of the text operators were aligned with veraPDF).
The oracle drops an operation whose operands do not match its signature, so
it cannot model veraPDF for the operands of the text operators and `Tf`, which veraPDF reads loosely: those cases are
explicit tests (`PdfACheckerDeviceColors_Type3TextOperands_AgreeWithVeraPdf`) whose verdicts were taken from veraPDF
1.30.4 with generated documents (a Type 3 font whose glyph procedure fills in DeviceCMYK, PDF/A-3b with an RGB output
intent): `Tj`, `TJ`, `'`, and `"` fail whatever the operands (an empty string or array, an array of numbers only, no
operand, too few operands for `"`), a `Tf` with more or other operands after the name still selects the font, a `Tf`
whose first operand is not a name (`5 /F1 12 Tf`) or a second `Tf` without operands clears it and passes, and a font
selected without any text shown passes. The 44 generated samples were also run through veraPDF 1.30.4 and the
checker again after the change: the verdicts agreed on all 44 and the rules matched the table below.

The cost of the scan was measured with a throwaway benchmark (not a test, and not committed): `PdfAChecker.Check` on
generated 200-page PDF/A-3b documents of text only, vector graphics only, and both (warm, after warm-up, median of 20 to
25 iterations), in fresh processes (cold, including JIT), and on the 44 samples, built against the library of `main`
(which reads no page content), of the branch before this change, and of the branch after it. The interpreter-based scan
took 1.2 to 1.4 ms per page warm (up to 4 ms when the machine was busy; 98 % in the interpreter, about half of that
garbage collection) and 0.55 to 0.75 s cold for 200 pages; the lean scan takes 0.02 ms per page for text, 0.075 ms for
vector graphics and for both, and 0.1 to 0.17 s cold, against 0.012 to 0.017 ms per page and 0.05 to 0.08 s for `main`.
On the 44 samples of two pages each the check takes about 0.2 to 0.3 ms more per document than on `main` (the scan
decodes the profile of the output intent once more for its color space, besides the content). The figures depend on the
machine; they are a reference for the order of magnitude and are not asserted by a test.

| Sample | Level | veraPDF (profile and result) | Checker verdict |
| --- | --- | --- | --- |
| `pdfa-3b.pdf` | 3b | `3b`: compliant | no issue |
| `pdfa-3u.pdf` | 3u | `3u`: compliant | no issue |
| `pdfa-3a-ua1.pdf` | 3a | `3a` and `ua1`: compliant | no issue |
| `pdfa-3b-broken.pdf` | 3b | `3b`: rule 6.2.11.4.1 | `FontNotEmbedded` |
| `pdfa-2b.pdf` | 2b | `2b`: compliant | no issue |
| `pdfa-2u.pdf` | 2u | `2u`: compliant | no issue |
| `pdfa-2a.pdf` | 2a | `2a`: compliant | no issue |
| `pdfa-2b-attachment-pdfa.pdf` | 2b | `2b`: compliant | no issue |
| `pdfa-2b-attachment-pdfa1.pdf` | 2b | `2b`: compliant | no issue |
| `pdfa-2b-attachment.pdf` | 2b | `2b`: rule 6.8-5 | `EmbeddedFileNotPdfA` |
| `pdfa-2b-javascript.pdf` | 2b | `2b`: rule 6.5.1-1 | `ForbiddenAction` |
| `pdfa-2b-pdf20.pdf` | 2b | `2b`: rule 6.1.2-1 | `VersionNotSupported` |
| `pdfa-1b.pdf` | 1b | `1b`: compliant | no issue |
| `pdfa-1a.pdf` | 1a | `1a`: compliant | no issue |
| `pdfa-1a-untagged.pdf` | 1a | `1a`: 6.8.2.2-1, 6.8.3.3-1 | `NotTagged` |
| `pdfa-1b-soft-mask.pdf` | 1b | `1b`: rule 6.4-2 | `ForbiddenFeature` (soft mask) |
| `pdfa-1b-alpha.pdf` | 1b | `1b`: 6.4-4, 6.4-5, 6.4-6 | 3 x `ForbiddenFeature` |
| `pdfa-1b-group.pdf` | 1b | `1b`: rule 6.4-3 | `ForbiddenFeature` (group) |
| `pdfa-1b-ocg.pdf` | 1b | `1b`: rule 6.1.13-1 | `ForbiddenFeature` |
| `pdfa-1b-attachment.pdf` | 1b | `1b`: 6.1.11-1, 6.1.11-2 | `ForbiddenFeature` (once) |
| `pdfa-1b-info.pdf` | 1b | `1b`: rule 6.7.3-2 | `InformationMismatch` |
| `pdfa-1b-cross-reference-stream.pdf` | 1b | `1b`: rule 6.1.4-3 | `ForbiddenFeature` |
| `pdfa-1b-lzw.pdf` | 1b | `1b`: rule 6.1.10-1 | `ForbiddenFilter` |
| `pdfa-4.pdf` | 4 | `4`: compliant | no issue |
| `pdfa-4e.pdf` | 4e | `4e`: compliant | no issue |
| `pdfa-4f.pdf` | 4f | `4f`: compliant | no issue |
| `pdfa-4-javascript.pdf` | 4 | `4`: compliant | no issue |
| `pdfa-4-attachment-pdfa.pdf` | 4 | `4`: compliant | no issue |
| `pdfa-4-info.pdf` | 4 | `4`: 6.1.3-4, 6.1.3-5 | 2 x `ForbiddenFeature` |
| `pdfa-4-rev-missing.pdf` | 4 | `4`: rule 6.7.3-5 | `IdentificationMismatch` |
| `pdfa-4-header-17.pdf` | 4 | `4`: rule 6.1.2-1 | `VersionNotSupported` |
| `pdfa-4-attachment.pdf` | 4 | `4`: rule 6.9-3 | `EmbeddedFileNotPdfA` |
| `pdfa-4f-attachment-missing.pdf` | 4f | `4f`: rule 6.9-5 | `EmbeddedFileNotAssociated` |
| `pdfa-4-additional-actions.pdf` | 4 | `4`: rule 6.6.3-1 | `ForbiddenFeature` |
| `pdfa-4f-empty-tree.pdf` | 4f | `4f`: compliant (an empty `/EmbeddedFiles` tree) | no issue |
| `pdfa-4f-associated-only.pdf` | 4f | `4f`: rule 6.9-5 (no name tree) | `EmbeddedFileNotAssociated` |
| `pdfa-4f-uf-null.pdf` | 4f | `4f`: rule 6.9-2 (`/UF` is null) | `EmbeddedFileNotAssociated` |
| `pdfa-4-action-unknown.pdf` | 4 | `4`: rule 6.6.1-1 (action type Bogus) | `ForbiddenAction` |
| `pdfa-2b-action-unknown.pdf` | 2b | `2b`: rule 6.5.1-1 (action type Bogus) | `ForbiddenAction` |
| `pdfa-3b-paint.pdf` | 3b | `3b`: compliant (soft masks, gradients, and tiling patterns, no page `/Group`) | no issue |
| `pdfa-2b-paint.pdf` | 2b | `2b`: compliant (soft masks, gradients, and tiling patterns, no page `/Group`) | no issue |
| `pdfa-1b-paint.pdf` | 1b | `1b`: compliant (opaque gradients, tiling patterns, `/SMask /None` only) | no issue |
| `pdfa-1b-paint-soft-mask.pdf` | 1b | `1b`: rule 6.4-1 (4 checks) | 2 x `ForbiddenFeature` (soft mask and group) |
| `pdfa-3b-paint-cmyk-shading.pdf` | 3b | `3b`: rule 6.2.4.3-3 only (CMYK shadings) | `DeviceColorSpace` (once) |

The system test is `PdfKitCore_PdfAChecker_SampleVerdicts_MatchVeraPdfRules`; its case has the name of the sample
without `.pdf`. Where PdfKit differs from veraPDF it is stricter, never more lenient on these samples (for
`pdfa-1b-paint-soft-mask` the checker also reports the transparency group of each mask group form, which veraPDF 1.30
does not report for a form group, so it has two issues for the one rule that veraPDF reports): the checker enforces the
language of PDF/A-3a, an output intent that is always present, the profile classes of the output intent, the JPEG 2000
filter and object streams of PDF/A-1, and the checker of this version does not check the content rules that veraPDF
does (color rules other than the device colors, glyph widths, the `/CIDSet` of subset CID fonts that PDF/A-1 needs, the
`.notdef` glyph and the optional content configuration names of PDF/A-4, and the syntax rules of the file).

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A clean document of each level of PDF/A-1, PDF/A-2, PDF/A-3, and PDF/A-4 reports nothing, as claimed and as the level
  named, and a null document is refused; a document without PDF/A output reports the identification, the output intent,
  and the standard font.
- A claim that is not a valid level of its part is reported and the document is checked as the base level; a claim of a
  part that does not exist gives exactly one `UnsupportedConformance` issue and no other, whatever else the document
  holds; every level of the enumeration can be requested; an undefined level is refused.
- A requested level is compared with the claim: a stronger letter of the same part satisfies it (not in PDF/A-4, where
  the letter must match), another part or a weaker letter does not, and the mismatch names both levels.
- Level A needs tags (and, for PDF/A-3a only, a language); levels B and U do not; PDF/A-4 needs neither; Unicode mapping
  is needed at levels A and U of parts 1 to 3.
- Each output intent defect is described, including two different direct profile streams and a scanner class or a
  version outside 2 and 4 (outside 2 for PDF/A-1); schemas without descriptions are reported until described; each
  information entry that differs is reported, an empty entry included, and the same instant in another offset is not, by
  a level that requires the equivalence (PDF/A-1); PDF/A-2 and PDF/A-3 do not require it.
- Fonts without a program are reported at every level and fonts without a usable Unicode mapping (a missing, dangling,
  non-stream, or garbage `/ToUnicode`) at levels A and U only.
- Forbidden content, encryption, a header version outside 1.0 to 1.7 (any header from `%PDF-1.0` to `%PDF-1.7` for
  PDF/A-1, whose PDF 1.4 basis is not a header rule), page additional actions (not for PDF/A-1), and annotation types
  that the part does not allow are reported once per kind; allowed named actions, allowed annotation types, and, for
  PDF/A-2 and PDF/A-3, transparency are not.
- For PDF/A-1, each kind of transparency, optional content, embedded files (once, however embedded), a cross-reference
  stream, object streams, the JPEG 2000 filter, the actions and annotation types that PDF 1.4 does not have, actions of
  form fields, and a second `dc:creator` are reported by name, and PDF/A-2 reports none of them.
- The action types of every part are an allow-list (as in veraPDF 6.6.1-1 and 6.5.1-1): a type that the part does not
  allow, an unknown type, and an action dictionary without `/S` are reported wherever the action is (the open action,
  an annotation, an additional action, a chained action, also long or looping chains), a structure element and a
  transparency group are not taken for actions, and the allowed types of each part are the veraPDF ones.
- An embedded file without the strings `/F` and `/UF` (null, missing, or of another type) is reported for PDF/A-2 and
  PDF/A-3; only PDF/A-3 needs the relationship, the
  media type, and the association; a PDF/A-2 attachment that is not a PDF/A-1 or PDF/A-2 file that passes its check is
  reported with the reason, attachments nested deeper than 2 levels are reported, and a PDF/A-2 attachment that is a
  PDF/A-1 or PDF/A-2 file that passes is accepted.
- For PDF/A-4, the header must be PDF 2.0; `pdfaid:rev` must be 2020 and the letter none, E, or F; the trailer has no
  information dictionary unless the catalog has `/PieceInfo`, and then only `/ModDate` (a date alone without
  `/PieceInfo` is reported); no extension schema is required; JavaScript is allowed; additional actions may have the
  keys E, X, D, U, Fo, and Bl only (the others are named once; a widget is not held to it); SetOCGState, GoTo3DView, 3D,
  and rich media are allowed in PDF/A-4e only and file attachment annotations in PDF/A-4f only; the base level allows
  only PDF/A-1, PDF/A-2, and PDF/A-4 attachments, levels E and F any format, and level F needs an `/EmbeddedFiles` entry
  in the name dictionary (an empty tree passes; a file that is only associated or attached by an annotation does not);
  the attachment details need the names, a media type, and a relationship but no `/AF` listing.
- An embedded file list that is cut short or lacks a file that could not be listed is reported (never passed) with the
  kind that fits the level, and one check examines at most 256 MiB of attachments and 1,000 attachments in all, nested
  ones included: each attachment that the budget kept from being verified is reported, so a document is never passed
  because its attachments were not examined.
- DeviceRGB and DeviceCMYK that content uses (flat colors, shadings, tiling cells also when only selected, forms, group
  color spaces, drawn and inline images, nested color spaces, annotation appearances, Type 3 glyph procedures) are
  reported once per space with the stable code, the clause of the part (6.2.3.3 for PDF/A-1, 6.2.4.3 otherwise), and the
  first places, when the output intent has another color space and no device-independent default color space is in the
  resources of the content; what nothing uses, an ICC alternate, and `DeviceGray` are not; a CMYK or gray output intent
  changes which space is reported; PDF/A-4 lets a page-level output intent (also when the catalog has none) and an
  ICC-based or calibrated blending space of the page decide, and its message names the intent that applied; a document
  without a usable output intent gets only the output intent issue (in PDF/A-4, a page without an output intent of its
  own or of the document is not scanned); and looping, damaged, and oversized content ends the scan without an exception
  and reports one incomplete-scan issue.

#### Test Scenarios

**PdfAChecker_Check_CleanDocument_ReportsNothing**: a document written with `EnablePdfA` reports nothing and a null
document is refused. This scenario is tested by `PdfAChecker_Check_CleanDocument_ReportsNothing`.

**PdfAChecker_Check_CleanDocumentOfSupportedLevel_ReportsNothing**: a clean document of each of the levels 1a, 1b, 2a,
2b, 2u, 3a, 3b, and 3u reports nothing against the level it claims and against the same level named explicitly. This
scenario is tested by `PdfAChecker_Check_CleanDocumentOfSupportedLevel_ReportsNothing`.

**PdfAChecker_Check_CleanDocumentOfPart4_ReportsNothing**: a clean document built for each of the levels 4, 4e, and 4f
(PDF 2.0, `pdfaid:rev` 2020, no information dictionary; level F with an attached text file) reports nothing against the
level it claims and against the same level named explicitly. This scenario is tested by
`PdfAChecker_Check_CleanDocumentOfPart4_ReportsNothing`.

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

**PdfAChecker_Check_UnsupportedPart_ReportedAloneNeverEmpty** (error path): documents that claim PDF/A-5b, PDF/A-5
(revision 2025), and PDF/A-9u each give exactly one `UnsupportedConformance` issue with the code
`pdfa.unsupported-conformance` that names the claim, lists the checked parts (PDF/A-1, PDF/A-2, PDF/A-3 and PDF/A-4),
and says that no rule was applied. This scenario is tested by
`PdfAChecker_Check_UnsupportedPart_ReportedAloneNeverEmpty`.

**PdfAChecker_Check_EveryLevelRequested_NeverUnsupported**: each member of `PdfAConformance`, requested for a clean
PDF/A-3b document and for a document without a claim, never gives the `UnsupportedConformance` issue, and a document
without a claim gives the missing identification. This scenario is tested by
`PdfAChecker_Check_EveryLevelRequested_NeverUnsupported`.

**PdfAChecker_Check_InvalidClaim_ReportsClaimAndChecksBaseLevel** (error path): a claim of PDF/A-1 with the conformance
`U` reports the mismatch with the text that lists the letters `A, B` and, as the document is checked as PDF/A-1b,
nothing else; a claim of part 5 with a letter reports only the unsupported issue. This scenario is tested by
`PdfAChecker_Check_InvalidClaim_ReportsClaimAndChecksBaseLevel`.

**PdfAChecker_Check_Part4HeaderVersion_MustBePdf20** (error path): a document of PDF/A-4 whose header names PDF 1.7
reports one `VersionNotSupported` issue with the text "The file header names PDF 1.7; PDF/A-4 needs PDF 2.0 (%PDF-2.n)."
(rule 6.1.2-1). This scenario is tested by `PdfAChecker_Check_Part4HeaderVersion_MustBePdf20`.

**PdfAChecker_Check_Part4Identification_RevisionAndLetter** (error path): a claim of PDF/A-4 without `pdfaid:rev`, with
`pdfaid:rev` 2017, and with the conformance `B` each report one `IdentificationMismatch` issue with the text that names
what the part needs (rule 6.7.3-5, and 6.7.3-3 for the letter), and the rules of the base level still run (a missing
output intent is reported after the mismatch). This scenario is tested by
`PdfAChecker_Check_Part4Identification_RevisionAndLetter`.

**PdfAChecker_Check_Part4ExplicitLevel_LetterMustMatchExactly**: a document that claims PDF/A-4f checked as PDF/A-4 or
PDF/A-4e reports the mismatch ("The XMP metadata claims PDF/A-4f; the document is checked as PDF/A-4."), and so does a
PDF/A-3b document checked as PDF/A-4. This scenario is tested by
`PdfAChecker_Check_Part4ExplicitLevel_LetterMustMatchExactly`.

**PdfAChecker_Check_Part4InformationDictionary_AbsentUnlessPieceInfoAndOnlyModDate** (error path): a trailer with an
information dictionary that has only `/ModDate` reports one issue (rule 6.1.3-4); one with `/ModDate` and `/Title`
reports two (rules 6.1.3-4 and 6.1.3-5, the second naming `/Title`); with `/PieceInfo` in the catalog the date alone is
accepted and the title is reported once; PDF/A-2 reports none of them. This scenario is tested by
`PdfAChecker_Check_Part4InformationDictionary_AbsentUnlessPieceInfoAndOnlyModDate`.

**PdfAChecker_Check_UndeclaredProperty_ReportedPerPropertyUntilDeclared**: a packet whose schema description declares
only `Value` and that uses `my:Attr` as an attribute, `my:Value`, `my:Other` twice, and `dc:unknown` reports exactly the
undeclared properties `my:Attr` and `my:Other` once each, in order of use, naming the namespace; the same packet with
only the declared property reports none, and PDF/A-4 reports none. This scenario is tested by
`PdfAChecker_Check_UndeclaredProperty_ReportedPerPropertyUntilDeclared`.
**PdfAChecker_Check_Part4PrivateSchema_NeedsNoExtensionSchema**: a property of a schema that PDF/A does not predefine
and nothing describes is reported as a missing extension schema for PDF/A-2 and PDF/A-3 and not for PDF/A-4. This
scenario is tested by `PdfAChecker_Check_Part4PrivateSchema_NeedsNoExtensionSchema`.

**PdfAChecker_Check_Part4Actions_JavaScriptAllowedOthersForbidden**: JavaScript in an open action and in a link action
is not reported for PDF/A-4 and is for PDF/A-2 and PDF/A-3; a RichMediaExecute action and a named navigation action
pass; a Launch action and a named action that is not navigation are reported by name. This scenario is tested by
`PdfAChecker_Check_Part4Actions_JavaScriptAllowedOthersForbidden`.

**PdfAChecker_Check_Part4Actions_SetOcgStateAndGoTo3DViewOnlyInLevelE**: SetOCGState and GoTo3DView actions are reported
for PDF/A-4 and PDF/A-4f by name and accepted for PDF/A-4e. This scenario is tested by
`PdfAChecker_Check_Part4Actions_SetOcgStateAndGoTo3DViewOnlyInLevelE`.

**PdfAChecker_Check_Part4AdditionalActions_OnlyTheAllowedKeys**: additional actions with the keys E, Fo, and Bl on a
page pass; the keys WC (catalog), O and C (page, named once together), PO (annotation), and PV (an indirect dictionary)
are reported with the allowed list; a widget annotation is not held to the limit; PDF/A-2 and PDF/A-3 forbid the entry
itself. This scenario is tested by `PdfAChecker_Check_Part4AdditionalActions_OnlyTheAllowedKeys`.

**PdfAChecker_Check_Part4AnnotationTypes_ByLevel**: a file attachment annotation is reported for the base level and E
and allowed for F; 3D and rich media annotations are allowed for E only; a projection annotation is allowed for all
three; sound, movie, and screen annotations are reported for all. This scenario is tested by
`PdfAChecker_Check_Part4AnnotationTypes_ByLevel`.

**PdfAChecker_Check_Part4Attachments_BaseLevelAllowsOnlyPdfA124** (error path): in the base level, PDF/A-1, PDF/A-2, and
PDF/A-4 attachments that pass their check are accepted, and a PDF/A-3 file, a file that is not a PDF, a file without a
claim, and a PDF/A-4 file that fails its check are each reported once with the reason and the allowed parts. This
scenario is tested by `PdfAChecker_Check_Part4Attachments_BaseLevelAllowsOnlyPdfA124`.

**PdfAChecker_Check_Part4Attachments_LevelsEAndFAllowAnyFormat**: a text attachment is reported for the base level and
accepted for levels E and F. This scenario is tested by `PdfAChecker_Check_Part4Attachments_LevelsEAndFAllowAnyFormat`.

**PdfAChecker_Check_Part4EmbeddedFiles_LevelFNeedsOneAndDetailsFollowThePart** (error path): level F without an
`/EmbeddedFiles` name tree reports the missing tree (rule 6.9-5), level E does not; an attachment of level F not listed
in `/AF` is accepted; one without `/AFRelationship` or without `/UF` is reported with what is missing. This scenario is
tested by `PdfAChecker_Check_Part4EmbeddedFiles_LevelFNeedsOneAndDetailsFollowThePart`.

**PdfAChecker_Check_Part4fEmbeddedFilesTree_OnlyTheNameTreeEntryCounts** (error path): level F with an empty name tree
and no file reports nothing (as veraPDF), and a document whose only file is in `/AF`, whose only file is attached by a
file attachment annotation, whose `/EmbeddedFiles` value is null, or that has no name dictionary each report the missing
tree once with the text "The catalog has no /EmbeddedFiles name tree in its name dictionary; PDF/A-4f needs one.". This
scenario is tested by `PdfAChecker_Check_Part4fEmbeddedFilesTree_OnlyTheNameTreeEntryCounts`.

**PdfAChecker_Check_FileSpecificationNames_MustBeStrings** (error path): for PDF/A-3 and PDF/A-4f an attachment whose
`/F` or `/UF` is null, missing, an integer, a name, or a reference to null is reported with "has no /F and /UF in its
file specification", and one whose `/F` is an empty string or whose `/UF` is a reference to a string is accepted, as
veraPDF rules 6.8-2 and 6.9-2 do. This scenario is tested by `PdfAChecker_Check_FileSpecificationNames_MustBeStrings`.

**PdfAChecker_Check_TruncatedEmbeddedFileList_IsReported** (error path): a catalog whose associated files array has
1,001 entries (the reader lists 1,000) is reported once for PDF/A-2 (`EmbeddedFileNotPdfA`), PDF/A-3, and PDF/A-4f
(`EmbeddedFileNotAssociated`) with "could not be checked completely", "the list was cut short", and the limit. This
scenario is tested by `PdfAChecker_Check_TruncatedEmbeddedFileList_IsReported`.

**PdfAChecker_Check_SkippedFileSpecification_IsReported** (error path): an associated file entry that names an external
file, is an integer, or is a dictionary whose `/EF` has no stream is reported once with the count of one for each
kind of level, and an entry that is null (a missing file specification, which hides no file) is not. This scenario is
tested by `PdfAChecker_Check_SkippedFileSpecification_IsReported`.

**PdfAChecker_Check_CompleteEmbeddedFileList_IsNotReported**: a document of PDF/A-2, PDF/A-3, or PDF/A-4f with a
complete list reports nothing. This scenario is tested by `PdfAChecker_Check_CompleteEmbeddedFileList_IsNotReported`.

**PdfAChecker_Check_AttachmentCountBudget_ReportsTheAttachmentsNotVerified** (boundary): with three PDF/A attachments, a
budget of three attachments reports nothing, a budget of one reports "2 embedded files were not verified" naming the
second, and a budget of none reports three. This scenario is tested by
`PdfAChecker_Check_AttachmentCountBudget_ReportsTheAttachmentsNotVerified`.

**PdfAChecker_Check_AttachmentByteBudget_FailsClosed** (boundary): with a byte budget for one attachment and 100 bytes
more, the second attachment is reported as larger than the 100 bytes that may still be decoded and the third as not
verified; a budget of 10 bytes reports the first and the other two; a budget for all three reports nothing. This
scenario is tested by `PdfAChecker_Check_AttachmentByteBudget_FailsClosed`.

**PdfAChecker_Check_NestedAttachments_ShareTheBudget** (boundary): a document that holds a PDF/A-2b file that holds
another one is clean with a budget of two attachments, and with a budget of one attachment, or of the bytes of the
first, the attachment that holds the other fails its check with the reason from the inner level. This scenario is
tested by `PdfAChecker_Check_NestedAttachments_ShareTheBudget`.

**PdfAChecker_Check_DefaultBudget_IsLargeEnoughForOrdinaryAttachments**: a document with 20 PDF/A attachments is clean
with the documented limits, and `CheckWithAttachmentBudget` refuses a null document. This scenario is tested by
`PdfAChecker_Check_DefaultBudget_IsLargeEnoughForOrdinaryAttachments`.

**PdfAChecker_Check_UnknownActionType_ReportedWhereverTheActionIs** (error path): an action with the type Bogus in the
open action, in a link annotation, as a chained action, as an additional action, and as an indirect object is reported
once, with the allowed types and the clause of the part, for 1b, 2b, 3b, 4, 4e, and 4f (veraPDF reports each of them
for rule 6.6.1-1 or 6.5.1-1). This scenario is tested by
`PdfAChecker_Check_UnknownActionType_ReportedWhereverTheActionIs`.

**PdfAChecker_Check_UnknownActionType_MessageNamesTheTypeTheAllowedTypesAndTheClause**: the exact messages for PDF/A-2
(seven allowed types, ISO 19005-2, 6.5.1) and PDF/A-4 (ten, ISO 19005-4, 6.6.1). This scenario is tested by
`PdfAChecker_Check_UnknownActionType_MessageNamesTheTypeTheAllowedTypesAndTheClause`.

**PdfAChecker_Check_ActionWithoutType_Reported** (error path): an action dictionary with only `/Type /Action`, one with
unrelated keys in a link annotation, and both together (counted as 2) are reported for each of the six levels. This
scenario is tested by `PdfAChecker_Check_ActionWithoutType_Reported`.

**PdfAChecker_Check_AllowedActionTypes_AcceptedAndForbiddenOnesKeepTheirMessage**: a chain that holds every allowed type
of the level reports nothing, the named action `Print` is reported as `Named Print`, and every known type that the level
does not allow is reported by name with "which PDF/A forbids". This scenario is tested by
`PdfAChecker_Check_AllowedActionTypes_AcceptedAndForbiddenOnesKeepTheirMessage`.

**PdfAChecker_Check_DictionariesThatAreNotActions_AreNotReported**: a structure element with an `/S` and attributes in
its `/A`, a dictionary with `/S /Document`, a transparency group, and a text annotation are not reported for any of the
six levels. This scenario is tested by `PdfAChecker_Check_DictionariesThatAreNotActions_AreNotReported`.

**PdfAChecker_Check_ActionChains_LoopsEndAndLongChainsAreFollowed** (boundary): an action that names itself as the next
one is reported as nothing, and a chain of 20,000 indirect actions that ends in an unknown type is followed without a
stack overflow and reports the type once. This scenario is tested by
`PdfAChecker_Check_ActionChains_LoopsEndAndLongChainsAreFollowed`.

**PdfAChecker_Check_TypesOfLaterParts_AreForbiddenNotUnknownInEarlierParts**: GoToE (PDF/A-1) and GoToDp (PDF/A-2) are
reported by name as forbidden actions, not as unknown types, and PDF/A-4 allows GoToDp. This scenario is tested by
`PdfAChecker_Check_TypesOfLaterParts_AreForbiddenNotUnknownInEarlierParts`.

**PdfAChecker_Check_Part1Header_IsAnyPdf1xVersionNotOnlyPdf14** (boundary): a PDF/A-1b file with the header `%PDF-1.0`,
`%PDF-1.3`, `%PDF-1.4`, `%PDF-1.5`, or `%PDF-1.7` reports nothing (veraPDF 1.30 accepts the same headers: its rule
6.1.2-1 asks for `%PDF-n.m`), and one with `%PDF-2.0` reports the unsupported version with the range 1.0 to 1.7. This
scenario is tested by `PdfAChecker_Check_Part1Header_IsAnyPdf1xVersionNotOnlyPdf14`.

**PdfAChecker_Check_Part4SharedRules_KeptAndDropped**: a PDF/A-4 document that is untagged, has a font without program
or Unicode mapping, a graphics state with alpha and a blend mode, and optional content reports only the font program.
This scenario is tested by `PdfAChecker_Check_Part4SharedRules_KeptAndDropped`.

**PdfAChecker_Check_Part4OptionalContentAutomaticState_Reported** (error path): an optional content configuration with
`/AS` is reported for PDF/A-4 as it is for the earlier parts. This scenario is tested by
`PdfAChecker_Check_Part4OptionalContentAutomaticState_Reported`.

**PdfAChecker_Check_FontsWithoutProgramOrUnicode_ReportedByLevel**: a font dictionary with neither a font program nor a
Unicode mapping is reported as not embedded at every level and as lacking a Unicode mapping at levels A and U only. This
scenario is tested by `PdfAChecker_Check_FontsWithoutProgramOrUnicode_ReportedByLevel`.

**PdfAChecker_Check_Letters_TagsAndUnicode**: for PDF/A-1 and PDF/A-2, an untagged document with a font that has no
program and no Unicode mapping reports not tagged at level A, the missing Unicode mapping at levels A and U, and the
font at all levels. This scenario is tested by `PdfAChecker_Check_Letters_TagsAndUnicode`.

**PdfAChecker_Check_LevelA_NeedsTagsAndLanguage**: an untagged level A document reports not tagged and a missing
language, a level B document reports nothing, and a tagged level A document with a language reports nothing. This
scenario is tested by `PdfAChecker_Check_LevelA_NeedsTagsAndLanguage`.

**PdfAChecker_Check_LanguageOfLevelA_RequiredByPart3Only**: a tagged level A document without a language reports nothing
for PDF/A-1a and PDF/A-2a and the missing language for PDF/A-3a. This scenario is tested by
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

**PdfAChecker_Check_Part1InformationEquivalence_TitleAndSingleCreator**: for PDF/A-1, a synchronized document is clean,
a changed information title is reported as not the same as `dc:title`, an author with two `dc:creator` entries is
reported with the count, and the same documents are clean as PDF/A-2. This scenario is tested by
`PdfAChecker_Check_Part1InformationEquivalence_TitleAndSingleCreator`.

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

**PdfAChecker_Check_Part1OutputIntentProfile_Version2Only** (error path): for PDF/A-1 a version 2 profile is accepted
and a version 4 profile is reported as "not 2", while PDF/A-2 accepts version 4. This scenario is tested by
`PdfAChecker_Check_Part1OutputIntentProfile_Version2Only`.

**PdfAChecker_Check_EncryptionAndVersion_Reported** (error path): an encrypted file reports encryption and a document
saved as PDF 2.0 reports the unsupported version only. This scenario is tested by
`PdfAChecker_Check_EncryptionAndVersion_Reported`.

**PdfAChecker_Check_NoHeader_ReportsVersionNotSupported** (error path): a conforming PDF/A-3b file reports nothing, and
the same file with the marker of its header spoiled (the offsets stay valid, so the file opens with an assumed version
1.4) reports exactly the unsupported version. This scenario is tested by
`PdfAChecker_Check_NoHeader_ReportsVersionNotSupported`.

**PdfAChecker_Check_HeaderVersion_RangeOfThePart** (boundary): for PDF/A-1, PDF/A-2, and PDF/A-3 a header of PDF 1.4
reports nothing and one of PDF 2.0 reports exactly the unsupported version with the text "The file header names PDF 2.0;
PDF/A-{n} needs PDF 1.0 to 1.7.". This scenario is tested by `PdfAChecker_Check_HeaderVersion_RangeOfThePart`.

**PdfAChecker_Check_ForbiddenContent_Reported** (error path): an LZW stream, a stream with `/F`, JavaScript, Launch, the
named actions `Print` (forbidden) and `NextPage` (allowed), a transfer function, a movie annotation, catalog additional
actions, `/NeedAppearances`, XFA, and `/AS` give the documented issues, with six feature issues, one LZW and one
external count of 1, and no issue for `NextPage` or for a `/TR2` of `Default`. This scenario is tested by
`PdfAChecker_Check_ForbiddenContent_Reported`.

**PdfAChecker_Check_BrotliStream_ReportsForbiddenFilterForEveryLevel** (error path): for PDF/A-1b, PDF/A-2b, PDF/A-3b,
and PDF/A-4 a stream with `/Filter /BrotliDecode` reached from the catalog gives exactly one `ForbiddenFilter` issue
whose message counts one stream that uses the BrotliDecode filter and does not mention LZWDecode. This scenario is
tested by `PdfAChecker_Check_BrotliStream_ReportsForbiddenFilterForEveryLevel`.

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
PDF without a claim, a damaged file that begins with `%PDF-`, a PDF/A-4 file, a PDF/A-5b file, a file with the invalid
claim PDF/A-2x, a PDF/A-1b file that fails its check (transparency or no output intent), and a PDF/A-2b file that has no
output intent; PDF/A-1b and PDF/A-1a attachments that pass their check are accepted. This scenario is tested by
`PdfAChecker_Check_Part2Attachments_AcceptedOnlyWhenPdfA`.

**PdfAChecker_Check_NestedAttachments_CheckedToDepthTwo** (boundary): a PDF/A-2b file that holds a PDF/A-2b file that
holds a PDF/A-2b file is accepted, and one more level is reported as nested more than 2 levels deep. This scenario is
tested by `PdfAChecker_Check_NestedAttachments_CheckedToDepthTwo`.

**PdfAChecker_Issue_RecordEquality_ByValue**: records with equal members are equal and records of other kinds are not.
This scenario is tested by `PdfAChecker_Issue_RecordEquality_ByValue`.

**PdfAChecker_Check_Part1Transparency_ReportedByKind**: for PDF/A-1, an image soft mask, a graphics state soft mask, a
blend mode (Multiply, and the first name of an array), a stroking alpha, a nonstroking alpha, the opacity of an
annotation, and a transparency group on a page and on a form each give one `ForbiddenFeature` issue with the text
"The document uses transparency ({kind}), which PDF/A-1 forbids."; PDF/A-2 reports none. This scenario is tested by
`PdfAChecker_Check_Part1Transparency_ReportedByKind`.

**PdfAChecker_Check_Part1AllowedTransparencyValues_NotReported** (boundary): the blend modes Normal and Compatible, the
alpha 1.0 and the integer 1, `/SMask /None`, and a group that is not a transparency group report nothing. This scenario
is tested by `PdfAChecker_Check_Part1AllowedTransparencyValues_NotReported`.

**PdfAChecker_Check_BuilderSoftMaskInPart1_ReportsSoftMaskAndGroup**: a PDF/A-1 document whose page applies a luminosity
mask and an alpha mask written by `PdfContentBuilder` gives exactly two `ForbiddenFeature` issues, one for the graphics
state soft mask and one for the transparency group of the mask group forms (one per kind), and a document that only
applies `PdfSoftMaskDefinition.None` reports nothing. This scenario is tested by
`PdfAChecker_Check_BuilderSoftMaskInPart1_ReportsSoftMaskAndGroup`.

**PdfAChecker_Check_BuilderSoftMaskInPart2And3_Passes**: PDF/A-2b and PDF/A-3b documents whose page applies an alpha
mask and a DeviceRGB luminosity mask report nothing, as claimed and as the level named, and the page has no `/Group`
(the output intent that PDF/A output adds is enough). This scenario is tested by
`PdfAChecker_Check_BuilderSoftMaskInPart2And3_Passes`.

**PdfAChecker_Check_Part1CrossReferenceAndObjectStreams_Reported**: a file saved with a cross-reference table is clean;
one with a cross-reference stream reports it alone; one with object streams reports the cross-reference stream and the
object streams in that order; PDF/A-2 reports neither. This scenario is tested by
`PdfAChecker_Check_Part1CrossReferenceAndObjectStreams_Reported`.

**PdfAChecker_Check_Part1Jpx_ReportedOnceWithCount**: two streams with the `JPXDecode` filter (one in a filter array)
give one `ForbiddenFilter` issue that counts them for PDF/A-1 and none for PDF/A-2. This scenario is tested by
`PdfAChecker_Check_Part1Jpx_ReportedOnceWithCount`.

**PdfAChecker_Check_Part1OptionalContent_ReportedInsteadOfAutomaticStates**: `/OCProperties` is one issue for PDF/A-1
with or without `/AS`, while PDF/A-2 accepts the same catalog entry and reports only the `/AS`. This scenario is tested
by `PdfAChecker_Check_Part1OptionalContent_ReportedInsteadOfAutomaticStates`.

**PdfAChecker_Check_Part1EmbeddedFiles_ReportedOnce**: an attachment, an empty `/EmbeddedFiles` name tree, and a file
specification with `/EF` each give the same single issue for PDF/A-1; PDF/A-2 judges the attachment by what it is; a
document without them is clean. This scenario is tested by `PdfAChecker_Check_Part1EmbeddedFiles_ReportedOnce`.

**PdfAChecker_Check_Part1Actions_AllowListEnforced**: GoTo, GoToR, Thread, URI, and SubmitForm are accepted for PDF/A-1,
PDF/A-2, and PDF/A-3; GoToE is reported for PDF/A-1 but not for PDF/A-2 or PDF/A-3; SetState, NoOp, RichMediaExecute,
GoToDp, Hide, JavaScript, Launch, and Rendition are reported by all three. This scenario is tested by
`PdfAChecker_Check_Part1Actions_AllowListEnforced`.

**PdfAChecker_Check_Part1NamedActions_PageNavigationOnly**: `NextPage` is accepted and `Print` is reported for PDF/A-1.
This scenario is tested by `PdfAChecker_Check_Part1NamedActions_PageNavigationOnly`.

**PdfAChecker_Check_Part1AdditionalActions_PageAllowedCatalogAndFieldsForbidden**: page additional actions are accepted
for PDF/A-1 and reported for PDF/A-2; catalog additional actions, a widget with `/A` or `/AA`, and a field with `/AA`
are reported for PDF/A-1 (the last three as one count); a widget without actions and, for PDF/A-2, a widget with `/A`
are not. This scenario is tested by `PdfAChecker_Check_Part1AdditionalActions_PageAllowedCatalogAndFieldsForbidden`.

**PdfAChecker_Check_Part1Annotations_PdfAnnotationTypesOfVersion14**: Text, Link, FreeText, Stamp, Ink, and Popup are
accepted for PDF/A-1; Polygon, PolyLine, Caret, FileAttachment, Watermark, and Redact are each reported by name; PDF/A-2
accepts all of them. This scenario is tested by `PdfAChecker_Check_Part1Annotations_PdfAnnotationTypesOfVersion14`.

**PdfAChecker_Check_ExplicitPart1_ComparedWithTheClaim**: a PDF/A-3b file checked as PDF/A-1b reports only the mismatch;
a PDF/A-1a file passes as PDF/A-1b and PDF/A-1a. This scenario is tested by
`PdfAChecker_Check_ExplicitPart1_ComparedWithTheClaim`.

**PdfKitCore_PdfAChecker_ClaimedLevels_ValidatedPerPart** (system): a report document of each of the eight levels
reports nothing as claimed and as the level, the claim maps to the level, and a different part reports the mismatch.
(PDF/A-1 documents have no review annotation, whose transparency PDF/A-1 forbids.) This scenario is tested by
`PdfKitCore_PdfAChecker_ClaimedLevels_ValidatedPerPart`.

**PdfKitCore_PdfAChecker_ClaimedPart4Levels_ValidatedPerLevel** (system): a report document of each of the levels 4, 4e,
and 4f (PDF 2.0, no information dictionary; level F with the attached Markdown source) reports nothing as claimed and as
the level, the claim maps to the level, and another level of part 4 reports the mismatch. This scenario is tested by
`PdfKitCore_PdfAChecker_ClaimedPart4Levels_ValidatedPerLevel`.

**PdfKitCore_PdfAChecker_UnsupportedOrMissingClaim_NeverEmpty** (system): files without metadata or without a claim
report the missing identification; files that claim parts 5 and 9 report one unsupported issue with the stable code; a
clean PDF/A-3b document is empty, and none of the levels of the enumeration, requested for it, is reported as not
checked. This scenario is tested by `PdfKitCore_PdfAChecker_UnsupportedOrMissingClaim_NeverEmpty`.

**PdfKitCore_PdfAChecker_SampleVerdicts_MatchVeraPdfRules** (system): the table above, one case per sample, with the
number of issues. This scenario is tested by `PdfKitCore_PdfAChecker_SampleVerdicts_MatchVeraPdfRules`.

**PdfKitCore_PdfAChecker_Part1Basis_RejectsJpxAndObjectStreamsThatVeraPdfDoesNot** (system): a JPEG 2000 image and a
file saved with a cross-reference stream and object streams are reported for PDF/A-1 (the JPEG 2000 filter alone; the
cross-reference stream and the object streams) and accepted for PDF/A-2, although veraPDF 1.30 reports neither the
filter nor the object streams on their own. This scenario is tested by
`PdfKitCore_PdfAChecker_Part1Basis_RejectsJpxAndObjectStreamsThatVeraPdfDoesNot`.

**PdfACheckerDeviceColors_CmykUnderRgbIntent_ReportedOnce**: each scenario of a list (flat fill and stroke, a color
space name, `sh`, a shading pattern also when never painted, tiling cells flat, with a shading, nested, two deep, and
selected but never painted, a form, the group color space of a form and of the page, a drawn, inline, and nested image,
indexed, separation, and DeviceN spaces, annotation appearances (normal, a state that is not selected, down, hidden, and
with a group), and a Type 3 glyph that is not shown, a Type 3 font that `Q` restores before the text is shown, and one
that a form that is drawn inherits) uses DeviceCMYK under the sRGB output intent and gives exactly one
`DeviceColorSpace` issue, with the code, the space, the clause of PDF/A-3, and the page; so do an inline image with
`/CS /CMYK` whose resources also hold an ICC-based RGB space called `CMYK` (the abbreviation wins, as in veraPDF) and
`/CMYK cs` when the resource `CMYK` is `DeviceCMYK`. This scenario is tested by
`PdfACheckerDeviceColors_CmykUnderRgbIntent_ReportedOnce`.

**PdfACheckerDeviceColors_UnusedOrAllowed_NotReported**: RGB and gray content, CMYK that nothing uses (a color space,
shading, image, pattern, or form in the resources), an ICC-based space with a DeviceCMYK alternate, an ICC-based image,
an indexed space over an ICC-based space, the base of an uncolored pattern, an annotation color array, a Type 3 font
that shows no text, one that `Q` restores away before text is shown, an uncolored glyph, an image soft mask, and
soft-mask groups (RGB, and DeviceCMYK content or `/CS` under the RGB intent, which veraPDF does not examine) give no
issue. `/CMYK cs` and `/CMYK CS` without a resource, with an ICC-based RGB resource called `CMYK`, and a color space
name without a resource (the abbreviations are no direct names for the operators, ISO 32000-1, 8.6.3, as in veraPDF)
give no issue. This scenario is tested by `PdfACheckerDeviceColors_UnusedOrAllowed_NotReported`.

**PdfACheckerDeviceColors_OutputIntentOfAnotherColorSpace_AllowsItsOwnSpaceOnly**: with a CMYK output intent CMYK
content and a CMYK shading are clean and RGB is reported; with a gray output intent both are reported, RGB first. This
scenario is tested by `PdfACheckerDeviceColors_OutputIntentOfAnotherColorSpace_AllowsItsOwnSpaceOnly`.

**PdfACheckerDeviceColors_RgbAbbreviationUnderCmykIntent_IsAResourceNameForTheOperators**: `/RGB cs` under a CMYK output
intent is the lookup of a resource called `RGB` and gives no issue (as with veraPDF 1.30.4), whereas `/DeviceRGB cs` is
reported. This scenario is tested by
`PdfACheckerDeviceColors_RgbAbbreviationUnderCmykIntent_IsAResourceNameForTheOperators`.

**PdfACheckerDeviceColors_DefaultColorSpaces_ExemptInTheResourcesOfTheContent**: a `DefaultCMYK` that is ICC-based or
calibrated exempts the page, a shading, an image, and the group color space of the page, and a form, cell, or annotation
appearance that carries it in its own resources; it does not exempt a form or cell that has other or no resources of
its own, and a default that is a device, DeviceN, or separation space does not count; `DefaultRGB` serves a CMYK output
intent and does not serve CMYK. This scenario is tested by
`PdfACheckerDeviceColors_DefaultColorSpaces_ExemptInTheResourcesOfTheContent`.

**PdfACheckerDeviceColors_DefaultColorSpaceComponentCount_NotVerifiedAsVeraPdfDoesNot**: sixteen defaults whose family
or component count does not fit the device space they replace (a `DefaultCMYK` that is ICC-based with `/N` 3, 1, or
none, with the header of another color space, `CalGray`, `CalRGB`, or `Lab`, and a `DefaultRGB` that is ICC-based with
`/N` 4 or 1, `CalGray`, `CalRGB`, or `Lab`) allow the device space and give no issue, as veraPDF 1.30.4 accepts all of
them (probes), with the two matching defaults as controls. This scenario is tested by
`PdfACheckerDeviceColors_DefaultColorSpaceComponentCount_NotVerifiedAsVeraPdfDoesNot`.

**PdfACheckerDeviceColors_EveryPart_MessageNamesTheClause**: the message names the clause and the part for PDF/A-1
(6.2.3.3), PDF/A-2, PDF/A-3, and PDF/A-4 (6.2.4.3, with the blending space). This scenario is tested by
`PdfACheckerDeviceColors_EveryPart_MessageNamesTheClause`.

**PdfACheckerDeviceColors_Part4PageRules_PageIntentAndBlendingSpace**: for eleven documents the verdict of PDF/A-3 and
PDF/A-4 differs as veraPDF's does: a page-level output intent replaces the document's, an ICC-based or `CalRGB`
blending space of the page allows its kind, a device space as blending space and the blending space of a form do not,
and PDF/A-3 ignores all of it. This scenario is tested by
`PdfACheckerDeviceColors_Part4PageRules_PageIntentAndBlendingSpace`.

**PdfACheckerDeviceColors_NoUsableOutputIntent_OnlyTheOutputIntentIssue**: with no intent, an intent without a
profile, and an intent with a truncated profile the document gets `MissingOutputIntent` or `InvalidOutputIntent` and no
device color issue. This scenario is tested by `PdfACheckerDeviceColors_NoUsableOutputIntent_OnlyTheOutputIntentIssue`.

**PdfACheckerDeviceColors_Part4NoOutputIntentAnywhere_OnlyTheOutputIntentIssue**: a PDF/A-4 document with CMYK content
and no output intent in the catalog or on the page gets `MissingOutputIntent` only (veraPDF also fails its device
colors). This scenario is tested by `PdfACheckerDeviceColors_Part4NoOutputIntentAnywhere_OnlyTheOutputIntentIssue`.

**PdfACheckerDeviceColors_Part4PageOnlyIntents_ScansEachPageWithItsOwnIntent**: for PDF/A-4 documents whose catalog has
no output intent and whose first page has one (seven documents, probes validated with veraPDF 1.30.4, flavour 4: a CMYK
intent with RGB drawn, with CMYK drawn, with gray drawn, an RGB intent with CMYK and with RGB drawn, and the same
with a second page that has no intent) the first page is scanned with its own intent, `MissingOutputIntent` stays, the
second page is not scanned, and the message names the intent of the page; the same documents as PDF/A-3 get no device
color issue. This scenario is tested by `PdfACheckerDeviceColors_Part4PageOnlyIntents_ScansEachPageWithItsOwnIntent`.

**PdfACheckerDeviceColors_Part4MessageNamesTheIntentThatApplied**: for PDF/A-4, an RGB intent of the page over a CMYK
intent of the document names the RGB intent; a page without an intent of its own names the one of the document and not
the page that has one; pages with an RGB and a gray intent over a CMYK intent of the document name both. This scenario
is tested by `PdfACheckerDeviceColors_Part4MessageNamesTheIntentThatApplied`.

**PdfACheckerDeviceColors_ManyUses_OneIssuePerSpaceWithPlacesAndCount**: CMYK on six pages gives one issue that lists
the first four places and counts the other two. This scenario is tested by
`PdfACheckerDeviceColors_ManyUses_OneIssuePerSpaceWithPlacesAndCount`.

**PdfACheckerDeviceColors_UseOnLaterPage_NamesThatPage**: CMYK on the second page only is reported for page 2. This
scenario is tested by `PdfACheckerDeviceColors_UseOnLaterPage_NamesThatPage`.

**PdfACheckerDeviceColors_FreeTextAnnotationWithCmykTextColor_ReportedFromItsAppearance**: a free text annotation that
PdfKit writes with a CMYK text color is reported from its appearance stream, and one with an RGB text color is not. This
scenario is tested by `PdfACheckerDeviceColors_FreeTextAnnotationWithCmykTextColor_ReportedFromItsAppearance`.

**PdfACheckerDeviceColors_LoopingPatternAndForm_TerminatesAndReportsOnce**: a tiling cell that selects itself and a form
that draws itself end the scan, and the CMYK in them is reported once. This scenario is tested by
`PdfACheckerDeviceColors_LoopingPatternAndForm_TerminatesAndReportsOnce`.

**PdfACheckerDeviceColors_DamagedAndHostileContent_NeverThrows**: content that does not parse, a stream with a filter
that cannot be decoded, a dangling `/Contents`, resources and annotations of the wrong type, a color space that
contains itself, a chain of forms, and a fan-out of forms each end without an
exception. This scenario is tested by `PdfACheckerDeviceColors_DamagedAndHostileContent_NeverThrows`.

**PdfACheckerDeviceColors_SpentBudget_ReportsAnIncompleteScan**: with the default budget the scan of a page of 10,001
shadings reaches a CMYK fill after them; with a budget of 10,000 operations (the internal constructor) the scan ends
early, does not throw, and adds one `DeviceColorSpace` issue that says the device colors could not be checked completely
(naming `MaxOperations` and the page), instead of passing the document. This scenario is tested by
`PdfACheckerDeviceColors_SpentBudget_ReportsAnIncompleteScan`.

**PdfACheckerDeviceColors_FanOutOfForms_ScansEachFormOnce**: forms that draw each other ten times, six levels deep (a
million draws of the innermost), are scanned to a CMYK fill after them under a budget of 1,000 operations, with no
incomplete-scan issue and at most 200 operations used, because a form is scanned once however often it is drawn. This
scenario is tested by `PdfACheckerDeviceColors_FanOutOfForms_ScansEachFormOnce`.

**PdfACheckerDeviceColors_ChainOfForms_ScansToTheEnd**: 2,000 forms that draw one another, with CMYK in the innermost,
are scanned to the end (the queue is iterative, so no depth limit applies): the CMYK is reported in a form, and no
incomplete-scan issue is added. This scenario is tested by `PdfACheckerDeviceColors_ChainOfForms_ScansToTheEnd`.

**PdfACheckerDeviceColors_ContentBeyondTheRunLimits_ReportsNoSilentPass**: a page with 100,001 shadings (more than the
limits of a single interpreter run, which the scan no longer has), followed by a DeviceCMYK fill, is scanned to its end
under the budget of the scan, and the fill is reported; with a budget of 1,000 parsed value units that the content
exceeds, the scan reports the incomplete scan. This scenario is tested by
`PdfACheckerDeviceColors_ContentBeyondTheRunLimits_ReportsNoSilentPass`.

**PdfACheckerDeviceColors_Type3TextOperands_AgreeWithVeraPdf**: with a Type 3 font whose glyph procedure fills in
DeviceCMYK, a page that selects it and shows text with an empty string, an empty hexadecimal string, a string of a line
continuation only, an empty array, an array of numbers only, an array with an empty string, a nested array, no operand,
too few operands for `"`, or with a `Tf` that has an extra size or a name instead of the size or no size, gives one
`DeviceColorSpace` issue, and a page with a second `Tf` without operands, a first `Tf` operand that is a number, or a
font selected without text shown gives none; each verdict is veraPDF 1.30.4's for the same document. This scenario is
tested by `PdfACheckerDeviceColors_Type3TextOperands_AgreeWithVeraPdf`.

**PdfACheckerDeviceColors_ContentBeyondTheByteBudget_ReportsAnIncompleteScan**: 5 KB of content against a budget of
1,000 content bytes gives exactly one `DeviceColorSpace` issue that says the device colors could not be checked
completely and names `MaxContentBytes`. This scenario is tested by
`PdfACheckerDeviceColors_ContentBeyondTheByteBudget_ReportsAnIncompleteScan`.

**PdfACheckerDeviceColors_FullQueue_ReportsAnIncompleteScan**: with the queue limit lowered to one (the internal
constructor), a page with three annotation appearances reports the incomplete scan. This scenario is tested by
`PdfACheckerDeviceColors_FullQueue_ReportsAnIncompleteScan`.

**PdfACheckerDeviceColorsParity_ReportedScenarios_SamePlacesAsTheOracle**: for each scenario of the list that uses
DeviceCMYK under the sRGB output intent, the scan and the oracle find the same places (and find some). This scenario is
tested by `PdfACheckerDeviceColorsParity_ReportedScenarios_SamePlacesAsTheOracle`.

**PdfACheckerDeviceColorsParity_AllowedScenarios_SamePlacesAsTheOracle**: for each scenario that the output intent
allows or that uses nothing, the scan and the oracle find the same places, which are none. This scenario is tested by
`PdfACheckerDeviceColorsParity_AllowedScenarios_SamePlacesAsTheOracle`.

**PdfACheckerDeviceColorsParity_DefaultColorSpaces_SamePlacesAsTheOracle**: for each of the 17 scenarios about default
color spaces (the resources of the page, form, cell, and annotation) the scan and the oracle find the same places. This
scenario is tested by `PdfACheckerDeviceColorsParity_DefaultColorSpaces_SamePlacesAsTheOracle`.

**PdfACheckerDeviceColorsParity_Part4PageRules_SamePlacesAsTheOracle**: for each of the eleven page rule scenarios, as
PDF/A-4 and as PDF/A-3, the scan and the oracle find the same places. This scenario is tested by
`PdfACheckerDeviceColorsParity_Part4PageRules_SamePlacesAsTheOracle`.

**PdfACheckerDeviceColorsParity_Part4PageOnlyIntents_SamePlacesAsTheOracle**: for six PDF/A-4 documents whose catalog
has no output intent and whose first page has one (one or two pages) the scan and the oracle find the same places. This
scenario is tested by `PdfACheckerDeviceColorsParity_Part4PageOnlyIntents_SamePlacesAsTheOracle`.

**PdfACheckerDeviceColorsParity_Probes_SamePlacesAsTheOracle**: for each probe (operands that break the signatures of
`rg`, `k`, `cs`, `scn`, and `sc`, `scn` with a name when the color space is not a pattern space, flat colors inside a
text object, Type 3 fonts that `q` and `Q` save and restore (also deeper than 256 levels and a `Q` without a `q`),
non-empty strings, hexadecimal strings, escaped parentheses, and arrays with a string, a form that inherits a font or
takes names from the page, inline image abbreviations and masks, an image drawn twice, a form that draws itself, the
cell of an uncolored pattern, comments, escaped names, and damaged syntax: unterminated, stray, mismatched, and deeply
nested delimiters, operators of more than 64 bytes, numbers of 400 digits, and 5,000 operands) the scan and the oracle
find the same places. This scenario is tested by `PdfACheckerDeviceColorsParity_Probes_SamePlacesAsTheOracle`.

**PdfACheckerDeviceColorsParity_Samples_SamePlacesAsTheOracle**: for each of the 44 documents that mirror the samples of
the build the scan and the oracle find the same places, with the page rules for the PDF/A-4 samples. This scenario is
tested by `PdfACheckerDeviceColorsParity_Samples_SamePlacesAsTheOracle`.

**PdfACheckerDeviceColorsParity_RandomContent_SamePlacesAsTheOracle**: for 400 documents of random statements (see the
verification approach), with defaults, groups, own resources of the form, and the page rules of PDF/A-4 added at random,
the scan and the oracle find the same places; a failure names the seed, the options, and the content. This scenario is
tested by `PdfACheckerDeviceColorsParity_RandomContent_SamePlacesAsTheOracle`.

**PdfACheckerDeviceColorsParity_Type3FontRestoredByQ_ExaminedOnlyWhenCurrentAtShowing**: a Type 3 font that `Q` restores
before text is shown is examined (the glyph procedure with the CMYK flat color is reported), and one that `Q` restores
away is not, as veraPDF 1.30.4 does. This scenario is tested by
`PdfACheckerDeviceColorsParity_Type3FontRestoredByQ_ExaminedOnlyWhenCurrentAtShowing`.

**PdfACheckerDeviceColorsParity_FormWithoutFontOfItsOwn_InheritsTheCurrentType3Font**: a form that shows text without
selecting a font uses the Type 3 font that is current when it is drawn, also when it is drawn first without and then
with the font. This scenario is tested by
`PdfACheckerDeviceColorsParity_FormWithoutFontOfItsOwn_InheritsTheCurrentType3Font`.

**PdfACheckerDeviceColorsParity_FormDrawnManyTimes_ScannedOnce**: a page that draws one form 100,000 times uses 100,003
operations of the budget: the operators of the page and the three of the form once. This scenario is tested by
`PdfACheckerDeviceColorsParity_FormDrawnManyTimes_ScannedOnce`.

**PdfACheckerDeviceColorsParity_SelfDrawingFormWithAnotherFont_ScannedAgainWithThatFont**: the one known difference to
the oracle, pinned: a form that shows text, selects a Type 3 font, and draws itself is scanned once more with that font,
so the glyph procedure is found, where the interpreter stopped at the recursion. This scenario is tested by
`PdfACheckerDeviceColorsParity_SelfDrawingFormWithAnotherFont_ScannedAgainWithThatFont`.

**PdfAChecker_Check_AttachmentsShareOneScanBudget_ReportedWhenSpent**: with a small scan budget passed to
the check with explicit attachment limits, a document with three PDF/A attachments that each have content uses the
budget once across the document and its attachments: the attachments after the one that spends it report the incomplete
scan, and with the default budget the attachments are clean. This scenario is tested by
`PdfAChecker_Check_AttachmentsShareOneScanBudget_ReportedWhenSpent`.

**PdfKitCore_PdfAChecker_DeviceColors_BuilderShadingInCmyk_ReportedAndRgbIsNot** (system): a shading painted with
`PaintShading` and used with `SetFillShading` in a PDF/A-3b document, saved and reopened, is reported for DeviceCMYK
(naming both uses) and not for RGB; the builder writes the CMYK document without a complaint, since it has no PDF/A
color policy. This scenario is tested by
`PdfKitCore_PdfAChecker_DeviceColors_BuilderShadingInCmyk_ReportedAndRgbIsNot`.

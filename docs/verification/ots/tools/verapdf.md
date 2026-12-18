## veraPDF Verification

This document provides the verification evidence for the veraPDF OTS tool. Requirements for this OTS tool are defined
in the veraPDF OTS Software Requirements document.

### Required Functionality

veraPDF validates PDF files against the PDF/A-2, PDF/A-3, and PDF/UA-1 validation profiles and writes an XML report with
the profile, the verdict, and the failed rules. It also reports a file that violates a profile as not compliant, with
the rule it breaks.

### Verification Approach

veraPDF has no self-validation, so it is verified by the evidence of its CI run. On the Ubuntu leg of the Build job the
sample generator writes the PDF/A-3a with PDF/UA-1, PDF/A-3b, and PDF/A-3u samples, the PDF/A-2a, PDF/A-2b, and PDF/A-2u
samples (also a PDF/A-2b sample with a PDF/A attachment), and negative controls that each break one rule (a PDF/A-3b
file with a font that is not embedded, and PDF/A-2b files with an attachment that is not PDF/A, JavaScript, and a PDF
2.0 header), veraPDF validates them, and `dotnet fileassert --results artifacts/fileassert-verapdf-{os}.trx verapdf`
asserts on the XML reports. The compliant samples show that veraPDF runs each profile and parses the files; the negative
controls show that veraPDF does not accept everything and name the rule each one breaks. The evidence exists only where
the pinned veraPDF Docker image runs, which is the Ubuntu leg. The rules of the negative controls were also confirmed on
veraPDF 1.30.4 with hand-built single-feature files during the planning of the PDF/A-2 checks, and the same rules are
tested for the checker of the library on the same samples (see the verification of the `PdfAChecker` unit).

### Test Scenarios

#### VeraPdf_PdfA3a_Compliant

**Scenario**: veraPDF validates the tagged PDF/A-3a and PDF/UA-1 sample with the PDF/A-3a profile.

**Expected**: The report names `PDF/A-3a validation profile`, states `isCompliant="true"` and never
`isCompliant="false"`, and has `failedRules="0"`, `failedChecks="0"`, and `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfUa1_Compliant

**Scenario**: veraPDF validates the same sample with the PDF/UA-1 profile.

**Expected**: The report names `PDF/UA-1 validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA3b_Compliant

**Scenario**: veraPDF validates the untagged PDF/A-3b sample with the PDF/A-3b profile.

**Expected**: The report names `PDF/A-3b validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA3u_Compliant

**Scenario**: veraPDF validates the untagged PDF/A-3u sample with the PDF/A-3u profile.

**Expected**: The report names `PDF/A-3u validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA2b_Compliant

**Scenario**: veraPDF validates the untagged PDF/A-2b sample (a PDF/A-3b document that PdfKit wrote and whose XMP
identification was changed to PDF/A-2b, without an attachment) with the PDF/A-2b profile.

**Expected**: The report names `PDF/A-2b validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA2u_Compliant

**Scenario**: veraPDF validates the untagged PDF/A-2u sample with the PDF/A-2u profile.

**Expected**: The report names `PDF/A-2u validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA2a_Compliant

**Scenario**: veraPDF validates the tagged PDF/A-2a sample with the PDF/A-2a profile.

**Expected**: The report names `PDF/A-2a validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA2b_PdfAAttachment_Compliant

**Scenario**: veraPDF validates the PDF/A-2b sample that has a PDF/A-2b document attached with the PDF/A-2b profile.

**Expected**: The report names `PDF/A-2b validation profile` and has the same compliant verdict and zero failures, so
the attachment that PDF/A-2 allows is accepted.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_NonCompliant_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-3b file that shows text in Helvetica without an embedded
font program, with the PDF/A-3b profile.

**Expected**: The report states `isCompliant="false"` and never `isCompliant="true"`, names the failed clause
`6.2.11.4.1` (the font program must be embedded), and has `failedToParse="0"`, so the file was read and judged.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA2b_Attachment_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-2b file with the Markdown source attached, with the
PDF/A-2b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.8` with the test number `5` (an
attachment of PDF/A-2 must be a PDF/A-1 or PDF/A-2 file), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA2b_JavaScript_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-2b file whose open action runs JavaScript, with the
PDF/A-2b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.5.1` with the test number `1` (the
JavaScript action is forbidden), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA2b_Pdf20Header_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-2b file whose header names PDF 2.0, with the PDF/A-2b
profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.1.2` with the test number `1` (the
header must name PDF 1.0 to 1.7), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

### Requirements Coverage

- **`PdfKit-OTS-VeraPdf-Validation`**: VeraPdf_PdfA3a_Compliant, VeraPdf_PdfUa1_Compliant, VeraPdf_PdfA3b_Compliant,
  VeraPdf_PdfA3u_Compliant, VeraPdf_PdfA2b_Compliant, VeraPdf_PdfA2u_Compliant, VeraPdf_PdfA2a_Compliant,
  VeraPdf_PdfA2b_PdfAAttachment_Compliant
- **`PdfKit-OTS-VeraPdf-ViolationDetection`**: VeraPdf_NonCompliant_Detected, VeraPdf_PdfA2b_Attachment_Detected,
  VeraPdf_PdfA2b_JavaScript_Detected, VeraPdf_PdfA2b_Pdf20Header_Detected

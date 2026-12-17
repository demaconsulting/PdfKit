## veraPDF Verification

This document provides the verification evidence for the veraPDF OTS tool. Requirements for this OTS tool are defined
in the veraPDF OTS Software Requirements document.

### Required Functionality

veraPDF validates PDF files against the PDF/A-3 and PDF/UA-1 validation profiles and writes an XML report with the
profile, the verdict, and the failed rules. It also reports a file that violates a profile as not compliant.

### Verification Approach

veraPDF has no self-validation, so it is verified by the evidence of its CI run. On the Ubuntu leg of the Build job the
sample generator writes the PDF/A-3a with PDF/UA-1, PDF/A-3b, and PDF/A-3u samples and a deliberately non-compliant
PDF/A-3b negative control, veraPDF validates them, and
`dotnet fileassert --results artifacts/fileassert-verapdf-{os}.trx verapdf` asserts on the XML reports. The compliant
samples show that veraPDF runs each profile and parses the files; the negative control shows that veraPDF does not
accept everything. The evidence exists only where the pinned veraPDF Docker image runs, which is the Ubuntu leg.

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

#### VeraPdf_NonCompliant_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-3b file that shows text in Helvetica without an embedded
font program, with the PDF/A-3b profile.

**Expected**: The report states `isCompliant="false"` and never `isCompliant="true"`, names the failed clause
`6.2.11.4.1` (the font program must be embedded), and has `failedToParse="0"`, so the file was read and judged.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

### Requirements Coverage

- **`PdfKit-OTS-VeraPdf-Validation`**: VeraPdf_PdfA3a_Compliant, VeraPdf_PdfUa1_Compliant, VeraPdf_PdfA3b_Compliant,
  VeraPdf_PdfA3u_Compliant
- **`PdfKit-OTS-VeraPdf-ViolationDetection`**: VeraPdf_NonCompliant_Detected

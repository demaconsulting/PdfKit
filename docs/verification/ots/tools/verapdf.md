## veraPDF Verification

This document provides the verification evidence for the veraPDF OTS tool. Requirements for this OTS tool are defined
in the veraPDF OTS Software Requirements document.

### Required Functionality

veraPDF validates PDF files against the PDF/A-1, PDF/A-2, PDF/A-3, PDF/A-4, and PDF/UA-1 validation profiles and writes
an XML report with the profile, the verdict, and the failed rules. It also reports a file that violates a profile as not
compliant, with the rule it breaks.

### Verification Approach

veraPDF has no self-validation, so it is verified by the evidence of its CI run. On the Ubuntu leg of the Build job the
sample generator writes the PDF/A-3a with PDF/UA-1, PDF/A-3b, and PDF/A-3u samples, the PDF/A-2a, PDF/A-2b, and PDF/A-2u
samples (also PDF/A-2b samples with a PDF/A-2b and a PDF/A-1b attachment), the PDF/A-1a and PDF/A-1b samples, the
PDF/A-4, PDF/A-4e, and PDF/A-4f samples (also a PDF/A-4 sample with JavaScript and one with a PDF/A-4 attachment), the
paint samples of PDF/A-3b, PDF/A-2b, and PDF/A-1b (gradients and tiling patterns, and soft masks where the part allows
them), the properties samples of PDF/A-3b, PDF/A-2b, and PDF/A-1b (a custom information entry and custom XMP properties
declared in an extension schema), and negative controls that each break one rule (a PDF/A-3b file with a font that is
not embedded, PDF/A-2b files with an attachment that is not PDF/A, JavaScript, and a PDF 2.0 header, PDF/A-1 files that
are untagged at level A or have a soft mask (of an image, or of a graphics state), a blend mode and alpha, a
transparency group, optional content, an embedded file, an information title that differs from the XMP title, a
cross-reference stream, or the LZW filter, a PDF/A-3b file with DeviceCMYK shadings under the sRGB output intent, a
PDF/A-3b file with an XMP property that no extension schema describes, and PDF/A-4 files that keep the information
dictionary, have no `pdfaid:rev`, have a PDF 1.7 header, have an attachment that is not PDF/A, are level F without an
embedded file, or have a page action with a key that PDF/A-4 does not allow), veraPDF validates them, and
`dotnet fileassert --results artifacts/fileassert-verapdf-{os}.trx verapdf` asserts on the XML reports. The compliant
samples show that veraPDF runs each profile and parses the files; the negative controls show that veraPDF does not
accept everything and name the rule each one breaks. The evidence exists only where the pinned veraPDF Docker image
runs, which is the Ubuntu leg. The rules of the negative controls were also confirmed on veraPDF 1.30.4 with hand-built
single-feature files during the planning of the checks, and the same rules are tested for the checker of the library on
the same samples (see the verification of the `PdfAChecker` unit). The two rules of PDF/A-1 that veraPDF 1.30 does not
report (the JPEG 2000 filter and object streams, which a PDF 1.4 file cannot have) are rules of the PdfKit checker only
and have no sample here.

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

#### VeraPdf_PdfA2b_PdfA1Attachment_Compliant

**Scenario**: veraPDF validates the PDF/A-2b sample that has a PDF/A-1b document attached with the PDF/A-2b profile.

**Expected**: The report names `PDF/A-2b validation profile` and has the same compliant verdict and zero failures, so
the PDF/A-1 attachment that PDF/A-2 allows is accepted.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA1b_Compliant

**Scenario**: veraPDF validates the untagged PDF/A-1b sample (a PDF/A-3b document that PdfKit wrote for PDF 1.4 without
transparency and without an attachment, with a `/CIDSet` added to each subset CID font, and whose XMP identification was
changed to PDF/A-1b) with the PDF/A-1b profile.

**Expected**: The report names `PDF/A-1b validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA1a_Compliant

**Scenario**: veraPDF validates the tagged PDF/A-1a sample with the PDF/A-1a profile.

**Expected**: The report names `PDF/A-1a validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA4_Compliant

**Scenario**: veraPDF validates the untagged PDF/A-4 sample (a PDF/A-3b document that PdfKit wrote for PDF 2.0, whose
XMP identification was changed to part 4 with `pdfaid:rev` 2020 and no conformance letter, and whose information
dictionary was removed) with the PDF/A-4 profile.

**Expected**: The report names `PDF/A-4 validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA4e_Compliant

**Scenario**: veraPDF validates the PDF/A-4e sample (the same document with the conformance `E`) with the PDF/A-4e
profile.

**Expected**: The report names `PDF/A-4e validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA4f_Compliant

**Scenario**: veraPDF validates the PDF/A-4f sample (the same document with the conformance `F` and the Markdown source
attached as an associated file) with the PDF/A-4f profile.

**Expected**: The report names `PDF/A-4f validation profile` and has the same compliant verdict and zero failures, so
the attachment of any format that level F allows and needs is accepted.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA4f_EmptyTree_Compliant

**Scenario**: veraPDF validates the PDF/A-4f sample whose `/EmbeddedFiles` name tree is empty (no file) with the
PDF/A-4f profile.

**Expected**: The report names `PDF/A-4f validation profile` and has the same compliant verdict and zero failures, so
level F needs the entry (rule 6.9-5) and not a file in it.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA4_JavaScript_Compliant

**Scenario**: veraPDF validates the PDF/A-4 sample whose open action runs JavaScript with the PDF/A-4 profile.

**Expected**: The report names `PDF/A-4 validation profile` and has the same compliant verdict and zero failures, so the
JavaScript that PDF/A-2 forbids is accepted by PDF/A-4.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA4_PdfAAttachment_Compliant

**Scenario**: veraPDF validates the PDF/A-4 sample that has a PDF/A-4 document attached with the PDF/A-4 profile.

**Expected**: The report names `PDF/A-4 validation profile` and has the same compliant verdict and zero failures, so the
PDF/A attachment that the base level allows is accepted.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA3b_Paint_Compliant

**Scenario**: veraPDF validates the PDF/A-3b paint sample, which paints with luminosity and alpha soft masks, a
cleared mask, axial and radial gradients (also with stop opacity), and tiling patterns, with the PDF/A-3b profile.

**Expected**: The report names `PDF/A-3b validation profile` and has the same compliant verdict and zero failures, so
the builder's soft masks (isolated transparency groups with their own resources), shadings, and tiling patterns (cells
with resources of their own, one with a nested shading) are accepted, with no
`/Group` on the page because the document has the sRGB output intent.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA2b_Paint_Compliant

**Scenario**: veraPDF validates the PDF/A-2b paint sample (the same document with the PDF/A-2b identification) with the
PDF/A-2b profile.

**Expected**: The report names `PDF/A-2b validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA1b_Paint_Compliant

**Scenario**: veraPDF validates the PDF/A-1b paint sample, which has opaque gradients and tiling patterns (one with a
gradient in the cell) and only clears the soft mask with `/SMask /None`, with the PDF/A-1b profile.

**Expected**: The report names `PDF/A-1b validation profile` and has the same compliant verdict and zero failures, so
shadings (painted and as pattern colors), tiling patterns, and the clearing mask are the paint that PDF/A-1 accepts.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA3b_Properties_Compliant

**Scenario**: veraPDF validates the PDF/A-3b properties sample, which has a custom information entry and three custom
XMP properties in two namespaces written with `SetXmpProperty`, each declared in an extension schema description (value
type `Text`, category `external`, a description), with the PDF/A-3b profile.

**Expected**: The report names `PDF/A-3b validation profile`, states `isCompliant="true"`, has no failed rule or check,
and has `failedToParse="0"`, so the declarations satisfy rules 6.6.2.3.1 to 6.6.2.3.3.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA2b_Properties_Compliant

**Scenario**: veraPDF validates the PDF/A-2b properties sample (the same document with the PDF/A-2b identification) with
the PDF/A-2b profile.

**Expected**: The report names `PDF/A-2b validation profile` and has the same compliant verdict and zero failures.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-Validation`.

#### VeraPdf_PdfA1b_Properties_Compliant

**Scenario**: veraPDF validates the PDF/A-1b properties sample with the PDF/A-1b profile.

**Expected**: The report names `PDF/A-1b validation profile` and has the same compliant verdict and zero failures, so
the custom information key needs no XMP counterpart in part 1 either and the declared properties are accepted by rule
6.7.8.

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

#### VeraPdf_PdfA1a_Untagged_Detected

**Scenario**: veraPDF validates the negative control, an untagged file that claims PDF/A-1a, with the PDF/A-1a profile.

**Expected**: The report states `isCompliant="false"`, names the failed clauses `6.8.2.2` and `6.8.3.3`, each with the
test number `1` (the structure tree and the marked content that level A needs), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA1b_SoftMask_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-1b file with an image that has a soft mask, with the
PDF/A-1b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.4` with the test number `2` (an
XObject shall not have `/SMask`), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA1b_BlendModeAlpha_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-1b file whose graphics state has the blend mode Multiply
and the constant alpha 0.5, with the PDF/A-1b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.4` with the test numbers `4` (blend
mode), `5` (stroking alpha), and `6` (nonstroking alpha), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA1b_TransparencyGroup_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-1b file with a transparency group on a page, with the
PDF/A-1b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.4` with the test number `3`, and has
`failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA1b_OptionalContent_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-1b file whose catalog has `/OCProperties`, with the
PDF/A-1b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.1.13` with the test number `1`, and
has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA1b_Attachment_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-1b file with the Markdown source attached, with the
PDF/A-1b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.1.11` with the test numbers `1` (a
file specification with `/EF`) and `2` (an `/EmbeddedFiles` name tree), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA1b_InformationMismatch_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-1b file whose information title differs from the XMP
title, with the PDF/A-1b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.7.3` with the test number `2`, and has
`failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA1b_CrossReferenceStream_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-1b file saved with a cross-reference stream, with the
PDF/A-1b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.1.4` with the test number `3` (xref
streams shall not be used), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA1b_Lzw_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-1b file with an image that uses the LZWDecode filter, with
the PDF/A-1b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.1.10` with the test number `1`, and
has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA4_InformationDictionary_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-4 file whose trailer keeps an information dictionary with
a title, with the PDF/A-4 profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.1.3` with the test numbers `4` (the
`Info` key without a `PieceInfo` entry) and `5` (an entry other than `ModDate`), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA4_RevisionMissing_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-4 file without `pdfaid:rev`, with the PDF/A-4 profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.7.3` with the test number `5`, and has
`failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA4_Header17_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-4 file whose header names PDF 1.7, with the PDF/A-4
profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.1.2` with the test number `1` (the
header shall be `%PDF-2.n`), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA4_Attachment_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-4 file with the Markdown source attached, with the
PDF/A-4 profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.9` with the test number `3` (an
embedded file shall be PDF/A-1, PDF/A-2, or PDF/A-4), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA4f_AttachmentMissing_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-4f file without an embedded file, with the PDF/A-4f
profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.9` with the test number `5` (a
PDF/A-4f file shall have an `EmbeddedFiles` entry), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA4_AdditionalActions_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-4 file whose page has an additional action with the key
`O`, with the PDF/A-4 profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.6.3` with the test number `1` (only
the keys E, X, D, U, Fo, and Bl are allowed), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA4f_AssociatedOnly_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-4f file whose only file is an associated file (`/AF`) and
that has no `/EmbeddedFiles` name tree, with the PDF/A-4f profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.9` with the test number `5`, and has
`failedToParse="0"`, so an associated file does not give the entry that level F needs.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA4f_NullFileName_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-4f file whose file specification has `/UF` with the value
null, with the PDF/A-4f profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.9` with the test number `2` (the file
specification shall contain the `F` and `UF` keys), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA4_UnknownAction_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-4 file whose open action has the action type `Bogus`, with
the PDF/A-4 profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.6.1` with the test number `1` (an
action type is not on the list of allowed types), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA2b_UnknownAction_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-2b file whose open action has the action type `Bogus`,
with the PDF/A-2b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.5.1` with the test number `1`, and has
`failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA1b_SoftMaskState_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-1b file whose graphics state has a soft mask written by
`PdfContentBuilder` (a luminosity mask with a transparency group form), with the PDF/A-1b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.4` with the test number `1` (the value
of an `/SMask` key in an ExtGState shall be `None`), and has `failedToParse="0"`. veraPDF 1.30.4 does not report the
transparency group of the mask's form (rule 6.4-3), so that is the one rule that fails.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA3b_CmykShading_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-3b file whose DeviceCMYK axial gradient (painted with `sh`
and used as a fill color) lies under the sRGB output intent, with the PDF/A-3b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.2.4.3` with the test number `3`
(DeviceCMYK shall only be used with a CMYK output intent or a default CMYK color space), has exactly one failed rule
(`failedRules="1"`), and has `failedToParse="0"`.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

#### VeraPdf_PdfA3b_UndeclaredProperty_Detected

**Scenario**: veraPDF validates the negative control, a PDF/A-3b file whose XMP metadata has a custom property in a
namespace that no extension schema describes, with the PDF/A-3b profile.

**Expected**: The report states `isCompliant="false"`, names the failed clause `6.6.2.3.1` (the property is not defined
in an extension schema), and has `failedToParse="0"`. The checker of the library reports the same sample as a
`MissingExtensionSchema` problem.

**Requirement coverage**: `PdfKit-OTS-VeraPdf-ViolationDetection`.

### Requirements Coverage

- **`PdfKit-OTS-VeraPdf-Validation`**: VeraPdf_PdfA3a_Compliant, VeraPdf_PdfUa1_Compliant, VeraPdf_PdfA3b_Compliant,
  VeraPdf_PdfA3u_Compliant, VeraPdf_PdfA2b_Compliant, VeraPdf_PdfA2u_Compliant, VeraPdf_PdfA2a_Compliant,
  VeraPdf_PdfA2b_PdfAAttachment_Compliant, VeraPdf_PdfA2b_PdfA1Attachment_Compliant, VeraPdf_PdfA1b_Compliant,
  VeraPdf_PdfA1a_Compliant, VeraPdf_PdfA4_Compliant, VeraPdf_PdfA4e_Compliant, VeraPdf_PdfA4f_Compliant,
  VeraPdf_PdfA4_JavaScript_Compliant, VeraPdf_PdfA4_PdfAAttachment_Compliant, VeraPdf_PdfA4f_EmptyTree_Compliant,
  VeraPdf_PdfA3b_Paint_Compliant, VeraPdf_PdfA2b_Paint_Compliant, VeraPdf_PdfA1b_Paint_Compliant,
  VeraPdf_PdfA3b_Properties_Compliant, VeraPdf_PdfA2b_Properties_Compliant, VeraPdf_PdfA1b_Properties_Compliant
- **`PdfKit-OTS-VeraPdf-ViolationDetection`**: VeraPdf_NonCompliant_Detected, VeraPdf_PdfA2b_Attachment_Detected,
  VeraPdf_PdfA2b_JavaScript_Detected, VeraPdf_PdfA2b_Pdf20Header_Detected, VeraPdf_PdfA1a_Untagged_Detected,
  VeraPdf_PdfA1b_SoftMask_Detected, VeraPdf_PdfA1b_BlendModeAlpha_Detected, VeraPdf_PdfA1b_TransparencyGroup_Detected,
  VeraPdf_PdfA1b_OptionalContent_Detected, VeraPdf_PdfA1b_Attachment_Detected,
  VeraPdf_PdfA1b_InformationMismatch_Detected, VeraPdf_PdfA1b_CrossReferenceStream_Detected,
  VeraPdf_PdfA1b_Lzw_Detected, VeraPdf_PdfA4_InformationDictionary_Detected, VeraPdf_PdfA4_RevisionMissing_Detected,
  VeraPdf_PdfA4_Header17_Detected, VeraPdf_PdfA4_Attachment_Detected, VeraPdf_PdfA4f_AttachmentMissing_Detected,
  VeraPdf_PdfA4_AdditionalActions_Detected, VeraPdf_PdfA4f_AssociatedOnly_Detected,
  VeraPdf_PdfA4f_NullFileName_Detected, VeraPdf_PdfA4_UnknownAction_Detected, VeraPdf_PdfA2b_UnknownAction_Detected,
  VeraPdf_PdfA1b_SoftMaskState_Detected, VeraPdf_PdfA3b_CmykShading_Detected,
  VeraPdf_PdfA3b_UndeclaredProperty_Detected

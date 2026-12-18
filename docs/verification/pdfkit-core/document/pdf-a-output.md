### PdfAOutput

#### Verification Approach

The `PdfAOutput` unit is verified with unit tests in `Document/PdfAOutputTests.cs`. Documents are built with the public
API, saved, and reopened, so the tests read what a consumer reads: the identification through `GetXmpInfo`, the raw XMP
text, the output intent and its profile stream through the object model, and the associated files through the embedded
files reader. The sRGB profile is parsed in the test byte by byte with `BinaryPrimitives`, independently of the
generator, against the constants of ICC.1:2001-04 (the offsets of the header fields, the signatures, the D50 illuminant
as the s15Fixed16 numbers `0x0000F6D6`, `0x00010000`, and `0x0000D32D`) and the values of the published sRGB transfer
function. Date expectations are hand-evaluated (a creation date of 2026-02-03 04:05:06 at an offset of -5 hours appears
in the XMP as `2026-02-03T04:05:06-05:00`). The output of the unit was also validated manually with veraPDF 1.30.4 (see
below); no validator is part of the build.

**Manual validation with veraPDF.** A tagged PDF/A-3a and PDF/UA-1 sample (an embedded OpenSans font, a heading and a
paragraph, a language, an author, a subject, an embedded Markdown source as a `Source` associated file, and an
attachment without a relationship) was written with this unit and validated with veraPDF 1.30.4 (greenfield, Java 8): it
passed the flavors `3a`, `3b`, `3u`, and `ua1`, and a PDF/A-3u file written the same way passed `3u`. This result is
recorded here and in the agent report; it is not repeated by the test run.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The generated profile has the documented header, a tag table of nine tags that are 4-byte aligned and inside the
  profile with the three curves sharing one table, a white point and colorants that add up to it, and a monotonic curve
  from 0 to 65535 that follows the sRGB function; its header check accepts it and describes each defect of a damaged
  header.
- A document enabled for PDF/A-3a with PDF/UA-1, in either order, saves with the identification of both standards, the
  extension schema description of the PDF/UA identification, the synchronized information and metadata, the output
  intent with the embedded profile, a file identifier, and the binary header comment, and the checkers find nothing.
- The three levels write their letters, and saving twice reuses the metadata stream and the output intent.
- Information set after enabling, existing metadata properties, and an existing output intent are handled as documented.
- Files embedded without a relationship become associated files with a media type and a modification date; files with
  a relationship keep it.
- An undefined level and a disposed document are refused; an encrypted document is not saved as it is and its decrypted
  copy carries the identification.

#### Test Scenarios

**PdfAOutput_SRgbProfile_Layout_IsAValidIccDisplayProfile**: the generated profile is parsed: the size equals the
length, the version is 2.1, the class, color space, connection space, and signature are `mntr`, `RGB `, `XYZ `, and
`acsp`, the illuminant is D50, the reserved bytes are zero, the nine tags are 4-byte aligned and inside the profile, the
three curve entries share one offset, the colorants add up to the white point (within 0.001), the curve has 1,024
samples from 0 to 65535 and is monotonic with the sRGB value at the middle, and the text tags are NUL terminated. This
scenario is tested by `PdfAOutput_SRgbProfile_Layout_IsAValidIccDisplayProfile`.

**PdfAOutput_CheckHeader_InvalidHeaders_Described** (error path): a short profile, a missing signature, an oversized
length, a length of zero or below the header size, a version other than 2 or 4, an unknown class or a scanner or
abstract class (only `mntr` and `prtr` are accepted), and a component count that does not match the color space are
each described, and version 4 and the class `prtr` are accepted. This scenario is tested by
`PdfAOutput_CheckHeader_InvalidHeaders_Described`.

**PdfAOutput_CheckHeader_MaxMajorVersion_LimitsTheProfileVersion** (boundary): the generated version 2 profile passes
with a maximum of 2, a version 4 profile is refused with "the profile version 4 is not 2" and passes with a maximum of
4, and version 3 is refused whatever the maximum. This scenario is tested by
`PdfAOutput_CheckHeader_MaxMajorVersion_LimitsTheProfileVersion`.

**PdfAOutput_EnablePdfA_IncompleteOrOtherPrefixExtensionSchema_CompleteDescriptionWritten** (error path): PDF/UA
metadata with the prefix `pdfuaid` or another prefix, and with no description, a lone `pdfaSchema:namespaceURI`, or a
description with the wrong prefix, ends with exactly one complete description that uses the prefix of the metadata, and
the checker finds no missing extension schema. This scenario is tested by
`PdfAOutput_EnablePdfA_IncompleteOrOtherPrefixExtensionSchema_CompleteDescriptionWritten` (four cases).

**PdfAOutput_EnablePdfA_TaggedDocument_WritesAllDocumentLevelEntries**: a tagged document with PDF/UA-1 enabled before
and after PDF/A-3a gives `pdfaid` part 3 and conformance `A`, the PDF/UA part, the title and author, the extension
schema description, no schema without a description, a producer and dates equal in the information and the XMP, the
output intent with the condition identifier, the information text, three components, and the profile bytes, the header
`%PDF-1.7` with a binary comment, a two-element identifier, and no issue from either checker. This scenario is tested by
`PdfAOutput_EnablePdfA_TaggedDocument_WritesAllDocumentLevelEntries` (both orders).

**PdfAOutput_EnablePdfA_LevelsAndRepeatedSaves_LetterWrittenAndObjectsReused**: levels A, B, and U give the letters `A`,
`B`, and `U`; two saves of one document keep the metadata reference, one output intent, and the creation date. This
scenario is tested by `PdfAOutput_EnablePdfA_LevelsAndRepeatedSaves_LetterWrittenAndObjectsReused`.

**PdfAOutput_EnablePdfA_ExistingMetadataAndInformationChangedLater_SynchronizedAtSave**: metadata with an unrelated
attribute properties and an old title, and an existing output intent, are kept or replaced as documented when the title,
subject, keywords, creator, and a creation date at another offset are set after enabling; the checker finds nothing.
This scenario is tested by `PdfAOutput_EnablePdfA_ExistingMetadataAndInformationChangedLater_SynchronizedAtSave`.

**PdfAOutput_EnablePdfA_InformationClearedAfterSave_RemovedFromXmpAtNextSave**: a PDF/A document saved with every
information value has its title, author, subject, keywords, and creator cleared and is saved again, in a full and an
incremental variant; the XMP of the result has no title, description, keywords, creator tool, or `Title`, `Author`, and
`Subject` text, and keeps the producer and the creation date. This scenario is tested by
`PdfAOutput_EnablePdfA_InformationClearedAfterSave_RemovedFromXmpAtNextSave`.

**PdfAOutput_EnablePdfA_EmbeddedFiles_BecomeAssociatedFiles**: a file added without options is read back with the
relationship `Unspecified`, the media type `application/octet-stream`, a modification date, and the associated flag; a
file with the relationship `Source` keeps it; the catalog lists both; the checker finds nothing. This scenario is tested
by `PdfAOutput_EnablePdfA_EmbeddedFiles_BecomeAssociatedFiles`.

**PdfAOutput_EnablePdfA_InvalidUse_Refused** (error path): level 99 gives `ArgumentOutOfRangeException`; a disposed
document refuses the call and the property; a document that was not enabled reports no level; an encrypted document
refuses the plain save and its decrypted copy carries part 3 and no encryption issue. This scenario is tested by
`PdfAOutput_EnablePdfA_InvalidUse_Refused`.

**PdfAOutput_EnablePdfA_LevelOfAnotherPart_Throws** (error path): each of the members of the other parts (`A1a`, `A1b`,
`A2a`, `A2b`, `A2u`, `A4`, `A4e`, `A4f`) and the undefined value 99 give `ArgumentOutOfRangeException` for the parameter
`conformance` with the message that only the PDF/A-3 levels can be written, and the level that was enabled (`A3u`) is
unchanged. This scenario is tested by `PdfAOutput_EnablePdfA_LevelOfAnotherPart_Throws`.

**PdfAOutput_PdfAConformance_Values_Pdf3FirstThenOtherParts**: the members are `A3a` 0, `A3b` 1, `A3u` 2, then `A1a` 3,
`A1b` 4, `A2a` 5, `A2b` 6, `A2u` 7, `A4` 8, `A4e` 9, and `A4f` 10, so that the values of the shipped members do not
change. This scenario is tested by `PdfAOutput_PdfAConformance_Values_Pdf3FirstThenOtherParts`.

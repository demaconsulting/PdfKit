### PdfXmpInfo

#### Verification Approach

The `PdfXmpInfo` unit is verified with unit tests in `Document/PdfXmpInfoTests.cs` (the document members also in
`Document/PdfDocumentTests.cs`). Most tests open a hand-written document from the `XmpTestPackets` helper, whose
metadata streams are XMP packets written as XML text in the two RDF forms writers produce (properties as attributes of
`rdf:Description`, and as child elements with `rdf:Alt`, `rdf:Seq`, and `rdf:Bag`), stored by the independent
`PdfTestFileBuilder`, so every property the reader must find is visible in the test and no PdfKit writer is involved in
the metadata under test. Expected values are hand-evaluated: the dates (`2024-03-05T10:20:30+02:00` is 10:20:30 at an
offset of two hours, `.5` is half a second), the PDF/A names (`PDF/A-2b`, `PDF/A-3u`), and the date forms in the
theories. Damaged and hostile packets are produced directly: text that is not XML, a document type definition, a stream
that claims `FlateDecode` and holds text, a UTF-16 packet with a byte order mark, bad integers and dates, repeated
properties, a packet without descriptions, 1,001 descriptions, a bag of 1,005 items, and a value of 70,000 characters.
The internal packet reader (`PdfXmpInfo.Read`) is called directly with parsed XML for the cases that need no document,
which the tests of this repository may do.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Dublin Core, XMP Basic, PDF schema, PDF/A, and PDF/UA values are found in the attribute form and in the element form,
  with the language alternative's default item (else its first), the sequence and bags in order, and empty items
  skipped.
- A repeated property uses its first occurrence and is reported once; properties are found in any of several
  descriptions.
- XMP dates in every accepted form are read with the offset kept, absent fields as the earliest value, and an absent
  offset as UTC; other text is refused without an exception.
- A document without a metadata stream gives null; metadata that cannot be decoded, is not well-formed, or has a
  document type definition gives an information that is not well-formed with one issue and does not throw; a value that
  is not an integer or date, a PDF/A part that is not positive, and a packet without descriptions are reported and read
  as absent.
- The numbers of descriptions and items and the length of values are bounded and reported.

#### Test Scenarios

**PdfXmpInfo_GetXmpInfo_PdfA2bAttributeForm_TypedProperties**: a PDF/A-2b packet whose properties are attributes gives
the identification `PDF/A-2b`, the creator tool, the creation date with its offset of two hours, the modification date
as midnight UTC, the producer and the keywords, no title or creators, no PDF/UA part, and no issues. This scenario is
tested by `PdfXmpInfo_GetXmpInfo_PdfA2bAttributeForm_TypedProperties`.

**PdfXmpInfo_GetXmpInfo_ElementForm_AlternativesSequencesAndBags**: a packet of child elements gives the default item
of the title, the first item of a description that has no default, the rights, the creators in order without the empty
item, the subjects, the language, the date, the creator tool, a creation date with a fraction and a negative offset, the
producer, and the identification `PDF/A-3u` with its revision and amendment. This scenario is tested by
`PdfXmpInfo_GetXmpInfo_ElementForm_AlternativesSequencesAndBags`.

**PdfXmpInfo_GetXmpInfo_PdfUa1_PartRevisionAndTitle**: a PDF/UA-1 packet gives the part 1, the revision 2024, the title,
and no PDF/A claim. This scenario is tested by `PdfXmpInfo_GetXmpInfo_PdfUa1_PartRevisionAndTitle`.

**PdfXmpInfo_GetXmpInfo_NoMetadataStream_Null** (boundary): a document without metadata, one whose `/Metadata` is a
number, and a created document give null. This scenario is tested by `PdfXmpInfo_GetXmpInfo_NoMetadataStream_Null`.

**PdfXmpInfo_GetXmpInfo_MalformedOrDtd_NotWellFormedWithIssue** and
**PdfXmpInfo_GetXmpInfo_UndecodableStream_NotWellFormedWithIssue** (error path): text that is not XML, a packet with a
document type definition (both refused by the XML member with `PdfFormatException`), and a stream that claims Flate
compression give an information that is not well-formed, without properties, with one `MetadataDefect` warning, and
nothing is thrown. These scenarios are tested by the tests of the same names.

**PdfXmpInfo_GetXmpInfo_Utf16Packet_Read**: a packet stored as UTF-16 with a byte order mark is read. This scenario is
tested by `PdfXmpInfo_GetXmpInfo_Utf16Packet_Read`.

**PdfXmpInfo_Read_BadValues_ReportedAndAbsent** (error path): a PDF/A part of 0, a PDF/UA part of text, a creation date
of text, and a modification date that is not a day give no value and four `MetadataDefect` warnings. This scenario is
tested by `PdfXmpInfo_Read_BadValues_ReportedAndAbsent`.

**PdfXmpInfo_Read_SeveralDescriptions_FirstOccurrenceWins**: the title in two descriptions gives the first and one
defect; a description of white space is absent; a PDF/A part in the second description with a blank conformance gives
`PDF/A-1`. This scenario is tested by `PdfXmpInfo_Read_SeveralDescriptions_FirstOccurrenceWins`.

**PdfXmpInfo_Read_NoDescription_IssueAndNullArgumentRefused** (boundary, error path): well-formed XML without a
description is well-formed, has no properties, and has one defect; a null packet is refused. This scenario is tested by
`PdfXmpInfo_Read_NoDescription_IssueAndNullArgumentRefused`.

**PdfXmpInfo_Read_HostilePackets_BoundedWithIssues** (boundary): 1,001 descriptions give the truncated flag and one
`LimitReached` issue named `XmpDescriptions`; a bag of 1,005 items keeps 1,000 and reports it; a value of 70,000
characters is cut to 65,536 with one defect. This scenario is tested by
`PdfXmpInfo_Read_HostilePackets_BoundedWithIssues`.

**PdfXmpInfo_PdfAIdentification_ToStringAndEquality_ByValue**: a claim of PDF/A-4 without conformance is named
`PDF/A-4`, one of PDF/A-1 with level A `PDF/A-1a`, and claims with the same values are equal. This scenario is tested by
`PdfXmpInfo_PdfAIdentification_ToStringAndEquality_ByValue`.

**PdfXmpInfo_TryGetConformance_ClaimReadFromMetadata_MapsToLevel**: claims read from the metadata of saved documents map
to the level they name when they are valid levels (PDF/A-2b, 2a, 3u, 1b, and part 4 with `pdfaid:rev` 2020 and the
letter `F` or none), and do not for part 4 without the revision, an unknown letter, or part 5; the level is the default
value when the claim does not map. This scenario is tested by
`PdfXmpInfo_TryGetConformance_ClaimReadFromMetadata_MapsToLevel`; the mapping table is tested by
`PdfAProfile_Resolve_Claim_MapsToProfile` (see the verification of the `PdfAProfile` unit).

**PdfXmpInfo_XmpDate_ValidForms_Parsed**, **PdfXmpInfo_XmpDate_InvalidText_Refused** (boundary, error path): nine valid
forms (a year, a month, a day, a time to the minute, to the second, with `Z`, with a fraction and a positive offset,
with a negative offset, and with seven or more fraction digits and surrounding white space) give the hand-evaluated
values; sixteen texts (null, empty, short, year zero, month 13, February 30, hour 25, a missing minute, a bare point,
second 60, bad or too large offsets, a space instead of `T`, trailing text, and letters) are refused with the default
value. These scenarios are tested by the tests of the same names.

**PdfDocument_Language_CatalogLang_TextOrNull**, **PdfDocument_GetXmpInfo_Metadata_ReadsEachCallAndThrowsWhenDisposed**,
**PdfDocument_GetXmpInfo_SetXmpMetadata_ReadBack** (error path): the language is the catalog text (also UTF-16), and
null when absent, empty, a number, or a missing reference; `GetXmpInfo` returns a new object on each call from the same
stream as the XMP text member, reads metadata set with `SetXmpMetadata`, and both members throw
`ObjectDisposedException` after disposal. These scenarios are tested by the tests of the same names, which belong to the
*PdfDocument* unit.

### PdfLinearization

#### Verification Approach

The `PdfLinearization` unit is verified with unit tests in `Document/PdfLinearizationTests.cs`. Most tests open a real
linearized file written by the `LinearizedTestFile` helper, which lays the file out as ISO 32000-2 Annex F and real
producers do and writes it independently of the PdfKit writer, in PDF syntax: the header with its binary comment line,
the parameter dictionary as the first object (with fixed-width `/L`, `/H`, `/E`, and `/T` values), the first-page
cross-reference section with a trailer that has `/Root` and `/Prev` and ends with `startxref 0`, the first-page objects
(catalog, first page, optional encryption dictionary, hint stream), the remaining objects (the page tree root and the
other pages), and the main cross-reference section at the end whose `startxref` points at the first-page section. The
file is written twice (once to learn the offsets, once with them and with the real file length in `/L`), so every
position in it is real. The sections are classic tables or, for the cross-reference stream variant, cross-reference
streams. Every option that makes the file differ from a valid one is explicit in the test: the page count, `/P`, no
hint stream, a missing key, an offset added to `/L`, bytes before the header, comment lines after it, and encryption.

Files that only look linearized, or are not, are written with the independent `PdfTestFileBuilder`: a classic file, a
file with a cross-reference stream, a file whose second object holds a parameter-like dictionary, files whose first
object is malformed in each way that matters (a text or real value, a zero object number, a reference, a name
instead of a number, no `/Linearized`, an array, an unterminated dictionary), and a two-revision file in the ordinary
order (original first, update last) whose first object records the correct length. Expected values are hand-evaluated
from the file: the object numbers follow the helper's documented numbering (the page tree root, the other pages, the
first-page objects), and the revision count and the order of the section offsets are asserted on the fixture first, so a
fixture that does not have the shape of a linearized file fails before the verdict is tested. The PdfKit writer is used
only where the unit's behavior under saving is the subject: an incremental save and a full save of the linearized file.

The subsystem and system scenarios are in the *Document* and *PdfKitCore* verification documents.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A file whose first object is a parameter dictionary with a numeric `/Linearized` and integer `/L`, `/O`, and `/N` is
  linearized, with the values written, for a classic table and for cross-reference streams; the first page index
  defaults to 0 and the hint stream is recorded only for an `/H` array of two or four integers.
- An ordinary file, a file whose `/Linearized` entry is not in the first object, a first object that is malformed or
  lacks a usable parameter, and a created document read as not linearized (null), without throwing.
- Bytes before the header, comment lines after it, and encryption do not hide the parameter dictionary.
- The linearization is valid only for a file that was not repaired, with the recorded length, exactly two
  cross-reference sections, and the first-page section before the main section; each failing condition is reported
  separately and makes the linearization not valid.
- A PdfKit incremental save of a linearized file reads as a later revision with a changed length (not valid); a full
  save reads as not linearized; the document in memory is unchanged by saving.
- The linearization is cached and a disposed document refuses it.

#### Test Scenarios

**PdfLinearization_Parameters_LinearizedFile_ReportsEveryValueAndIsValid**: a four-page file with `/P 2` and a hint
stream, as a classic file and as a cross-reference stream file, has two revisions with the first-page section first, the
version 1.0, the length of the file bytes, the first page object number the layout assigns (7, or 8 with the extra
stream object), the first page index 2, the page count 4, a hint stream, a matching length, no later revisions, and is
valid. This scenario is tested by `PdfLinearization_Parameters_LinearizedFile_ReportsEveryValueAndIsValid`.

**PdfLinearization_Parameters_NoFirstPageIndexAndNoHint_UsesDefaults**: a file without `/P` and without `/H` has the
first page index 0 and no hint stream and is valid. This scenario is tested by
`PdfLinearization_Parameters_NoFirstPageIndexAndNoHint_UsesDefaults`.

**PdfLinearization_Parameters_VersionWritten_ReadAsNumber**: `/Linearized` written as `1.0`, `1`, and `2.5` reads as
1.0, 1.0, and 2.5. This scenario is tested by `PdfLinearization_Parameters_VersionWritten_ReadAsNumber`.

**PdfLinearization_Detection_RequiredParameterMissing_ReadsAsNotLinearized**: a file without `/L`, without `/O`, or
without `/N` gives null. This scenario is tested by
`PdfLinearization_Detection_RequiredParameterMissing_ReadsAsNotLinearized`.

**PdfLinearization_Detection_FirstObjectNotAParameterDictionary_ReadsAsNotLinearized**: a first object whose `/L` is a
string, whose `/N` is real, whose `/O` is 0, whose `/O` is a reference, whose `/Linearized` is a string, that has no
`/Linearized`, that is an array, or that is an unterminated dictionary gives null. This scenario is tested by
`PdfLinearization_Detection_FirstObjectNotAParameterDictionary_ReadsAsNotLinearized`.

**PdfLinearization_Detection_OrdinaryAndCreatedAndLaterObject_ReadsAsNotLinearized**: a classic file, a file with
cross-reference streams, a file whose fourth object holds `/Linearized /L /O /N`, and a created document give null. This
scenario is tested by `PdfLinearization_Detection_OrdinaryAndCreatedAndLaterObject_ReadsAsNotLinearized`.

**PdfLinearization_Detection_JunkBeforeHeaderAndCommentLines_StillLinearized**: a file with a line of text before the
header and two comment lines after the header line is linearized, its recorded length is the length of all the bytes,
and it is valid. This scenario is tested by
`PdfLinearization_Detection_JunkBeforeHeaderAndCommentLines_StillLinearized`.

**PdfLinearization_Validity_RecordedLengthDiffers_NotMatchingAndNotValid**: a file that records its length one byte too
long, and one that records it one byte too short, give the recorded length, no matching length, no later revisions, and
not valid. This scenario is tested by `PdfLinearization_Validity_RecordedLengthDiffers_NotMatchingAndNotValid`.

**PdfLinearization_Validity_TrailingByteAppended_NotMatchingAndNotValid**: the valid file with one line feed appended is
not matching and not valid, and the unchanged file is valid. This scenario is tested by
`PdfLinearization_Validity_TrailingByteAppended_NotMatchingAndNotValid`.

**PdfLinearization_Validity_TwoSectionsInOrdinaryOrder_NotValid**: a file with an original revision and an update in the
ordinary order whose first object records the correct length has two revisions, a matching length, and no later
revisions, and is not valid because the newest section does not start before the oldest. This scenario is tested by
`PdfLinearization_Validity_TwoSectionsInOrdinaryOrder_NotValid`.

**PdfLinearization_Validity_RepairedFile_NotValid** (error path): a file whose two `startxref` keywords are damaged
without changing the length is repaired and has a matching length but is not valid; a file cut short is repaired, has a
length that differs, and is not valid. This scenario is tested by `PdfLinearization_Validity_RepairedFile_NotValid`.

**PdfLinearization_Detection_EncryptedFile_ReadsWithoutDecryption**: an RC4 file with an empty user password reads as
linearized with the recorded length and is valid. This scenario is tested by
`PdfLinearization_Detection_EncryptedFile_ReadsWithoutDecryption`.

**PdfLinearization_Updates_IncrementalSave_NotValidAfterwards**: a valid linearized file (classic and cross-reference
stream) is edited and saved incrementally; the update starts with the original bytes, the reopened file has three
revisions, the original recorded length, no matching length, a later revision, and is not valid, and the document that
was saved still reports the valid linearization of the file it was opened from. This scenario is tested by
`PdfLinearization_Updates_IncrementalSave_NotValidAfterwards`.

**PdfLinearization_Updates_FullSave_SavedFileNotLinearized**: a full save of the linearized document, opened again, is
not linearized and has the three pages. This scenario is tested by
`PdfLinearization_Updates_FullSave_SavedFileNotLinearized`.

**PdfLinearization_Property_CachedAndDisposed_SameInstanceThenThrows** (error path): two reads return the same
instance; after disposal the property throws `ObjectDisposedException`. This scenario is tested by
`PdfLinearization_Property_CachedAndDisposed_SameInstanceThenThrows`.

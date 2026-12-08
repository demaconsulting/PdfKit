### PdfDate

#### Verification Approach

The `PdfDate` unit is verified with unit tests in `Document/PdfDateTests.cs`. The unit is a pure function over text
with no dependencies, so no mocking is used; the expected values are `DateTimeOffset` instances built independently.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A complete date is parsed with every field and its offset.
- The offset forms (PDF 1.7 apostrophes, no apostrophes, `Z`, `Z` with a zero offset, none) are accepted.
- Partial dates, a missing prefix, and surrounding white space are accepted with defaulted fields.
- Invalid text and out-of-range fields return false; dates at the limits of the range never throw.
- Formatting writes every field with the offset in the PDF 1.7 form or `Z`, drops fractions of a second, and parses
  back to the same date and offset.

#### Test Scenarios

**PdfDate_TryParse_CompleteDate_ParsesAllFields**: `D:20240131154530+05'30` gives every field and a +05:30 offset.
This scenario is tested by `PdfDate_TryParse_CompleteDate_ParsesAllFields`.

**PdfDate_TryParse_OffsetForms_ParsesOffset**: five offset forms give the same local time with the expected offset.
This scenario is tested by `PdfDate_TryParse_OffsetForms_ParsesOffset`.

**PdfDate_TryParse_PartialDate_DefaultsMissingFields** (boundary): year only, year and month, date, date and hour,
without prefix, and with surrounding white space. This scenario is tested by
`PdfDate_TryParse_PartialDate_DefaultsMissingFields`.

**PdfDate_TryParse_InvalidText_ReturnsFalse** (error path): null, empty, prefix only, short year, words, month 13,
30 February, hour 25, minute 60, an incomplete minute, offset hours 25, `Z` with a non-zero offset, trailing text, and
year 0 are rejected. This scenario is tested by `PdfDate_TryParse_InvalidText_ReturnsFalse`.

**PdfDate_TryParse_ExtremeDates_DoesNotThrow** (boundary): the last representable instant parses; dates whose
universal time falls outside the range are rejected without an exception. This scenario is tested by
`PdfDate_TryParse_ExtremeDates_DoesNotThrow`.

**PdfDate_Format_Offsets_WritesFullDate**: a positive, a negative, a half-hour, and a zero offset give the exact
expected strings, and milliseconds are dropped. This scenario is tested by `PdfDate_Format_Offsets_WritesFullDate`.

**PdfDate_Format_ParsedBack_GivesSameDate**: a date with a -02:30 offset is formatted and parsed back to the same date
and offset. This scenario is tested by `PdfDate_Format_ParsedBack_GivesSameDate`.

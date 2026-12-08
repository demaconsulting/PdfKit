### PdfDate

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfDate` unit parses PDF date strings (ISO 32000-2 §7.9.4), such as the document information dates, into
`DateTimeOffset` values, and formats `DateTimeOffset` values as PDF date strings. It is public so that applications
can parse and write dates found elsewhere, for example in annotations. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/PdfDate.cs`.

#### Data Model

A static class without state. Parsing uses a private `ref struct` field reader over the text, so it allocates
nothing.

#### Key Methods

**TryParse(text, out value)**: parses dates such as `D:20240131154500+01'00`: the prefix, the year, month, day,
hour, minute, and second as digits, and the offset.

1. Trim white space and drop an optional `D:` prefix.
2. Read the four-digit year (required, at least 1), then month, day, hour, minute, and second as two-digit fields.
   A field that is absent or incomplete defaults to its earliest value (month and day 1, time fields 0), and every
   later field is then absent too.
3. Check the ranges: month 1 to 12, day within the month (leap years included), hour 0 to 23, minute and second 0 to
   59.
4. Read the optional offset: `Z`, `+`, or `-`, then optional hours, an optional apostrophe, and optional minutes.
   `Z` must have a zero offset; a signed offset must not exceed 14 hours, the limit of `DateTimeOffset`. Without an
   offset the date is taken as universal time, since the standard leaves its relationship to universal time unknown.
5. Accept only apostrophes and white space after the date (the PDF 1.7 form ends with `'`).
6. Reject a date whose universal time falls outside the range of `DateTime` (possible only in years 1 and 9999).

**Format(value)**: writes `D:` and the local year, month, day, hour, minute, and second as fixed-width digits with
the invariant culture, then `Z` for a zero offset or the sign, hours, and minutes of the offset in the PDF 1.7 form
`+HH'mm'`, which PDF 2.0 readers also accept. Fractions of a second are dropped. `TryParse` reads the result back as
the same date and offset.

#### Error Handling

`TryParse` never throws: null, text that is not a date, out-of-range fields, and unrepresentable dates return false
with the default value. `Format` accepts every `DateTimeOffset` (years 1 to 9999, offsets within 14 hours) and never
throws. Stateless and thread-safe.

#### Dependencies

None.

#### Callers

- **PdfDocumentInfo** — reading and writing the creation and modification dates.
- Applications — dates in other dictionaries.

## SignatureByteRange

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `SignatureByteRange` unit implements the byte range mechanics of PDF signatures (ISO 32000-2 §12.8.1): the
placeholders written before signing, their patching after the incremental save, the digest of the covered bytes, and
the checks a verifier makes on the byte range of an untrusted file.

Source file: `src/DemaConsulting.PdfKit.Signing/SignatureByteRange.cs`.

### Data Model

`ByteRangeCheck` (internal sealed record): `Values` (the four values, or empty), `IsValid`, `Problem`, `Contents` (the
signature contents decoded from the gap and trimmed to their encoded length), `CoveredRevisionIndex`, and
`CoversWholeFile`.

The unit is a static class. `PlaceholderValue` is 9 999 999 999: ten digits, enough for any offset below 10 GB, so
the written `/ByteRange` array is always 45 bytes.

### Key Methods

**CreateContentsPlaceholder(size)** and **CreateByteRangePlaceholder()**: a zero-filled hexadecimal string of `size`
bytes (written as `<` + 2 × size zeros + `>`), and an array of four distinct placeholder integers; the caller tracks
both by reference identity in `PdfSaveOptions.TrackedObjects`.

**Patch(file, contents, byteRange)**: from the written ranges (delimiters included) computes `[0, a, b, c]` with
`a` the offset of `<`, `b` the offset after `>`, and `c` the rest of the file, and writes `[0 a b c` padded with spaces
and `]` over the array, keeping its length.

**ToRanges(values)**: converts the four values of a `/ByteRange` to the two `PdfByteRange` values (offset and length)
`(values[0], values[1])` and `(values[2], values[3])` that `PdfSignatureInfo.ByteRange` and
`PdfSigningResult.ByteRange` expose; anything but four values gives an empty list.

**WriteContents(file, contents, value)**: writes the value as uppercase hexadecimal after the `<`; the remaining
zeros stay. **Capacity(contents)** is (length − 2) / 2.

**Digest(file, values, hash)** and **GetSignedBytes(file, values)**: digest or copy `[0, a)` and `[b, b + c)`.

**Check(file, byteRange, revisions, maxContentsSize)**: requires an array of exactly four non-negative integers;
`[0] == 0`, `1 ≤ a < b ≤ length`, and `c ≤ length − b` (no overflow); a gap of at least two bytes, an even number of hex
digits, at most `maxContentsSize` bytes, starting with `<`, ending with `>`, and only hexadecimal digits between;
decodes the gap and trims it to the length of its outer ASN.1 value (or its trailing zeros when it is not one value);
and finds the revision whose `EndOffset` equals `b + c`, also accepting the end without up to two end-of-line bytes
after `%%EOF`. A document without revisions (repaired) is accepted only when the range ends at the end of the file.
**FindRevision(file, revisions, end)** (internal) is that boundary search, also used by the change analyzer.

**IsInsideObject(file, values, id)**: scans back from the gap for the nearest `obj` keyword (letters followed by
whitespace or a delimiter) and forward from the gap's end for the next one, each within `MaxObjectScan` (1 MiB) bytes.
The keyword before must be an object header `N G obj` (decimal numbers of up to ten digits separated by whitespace,
preceded by whitespace, a delimiter, or the file start) with the object's number and generation, and the keyword after
must be `endobj`; an `endobj` before or a header after means the gap is outside the object. The bytes around a gap are
the signer's own signed bytes, so this textual check cannot be steered by a later revision; a signature dictionary in
an object stream has no written `/Contents` and does not pass.

### Error Handling

`PdfSigningException` when a byte range does not fit its placeholder (a file of 10 GB or more); `ArgumentException`
when contents exceed the reservation. Check and IsInsideObject never throw for malformed values: Check returns a
finding with a problem and IsInsideObject returns false.

### Dependencies

- **PdfSigningTypes** — the signing exception.
- PdfKitCore: `PdfString`, `PdfArray`, `PdfInteger` (placeholders), `PdfByteRange` and `PdfSaveResult` (written
  positions), `PdfRevision` (boundaries), and `PdfObjectId` (the object the gap must lie in).
- `System.Formats.Asn1` for the encoded length, part of the framework.

### Callers

- The PdfDocumentSigner unit creates, patches, digests, and fills the placeholders.
- The PdfSignatureVerifier unit checks byte ranges, digests covered bytes, and checks that each gap lies inside its
  signature dictionary.
- The RevisionChangeAnalyzer unit checks that an added signature's byte range ends with the revision that added it.

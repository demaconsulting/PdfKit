### JpegReader

![Images Structure](ImagesView.svg)

#### Purpose

The `JpegReader` unit reads JPEG marker segments (ITU-T T.81 Annex B). Its single responsibility is to extract the
values an image dictionary needs for JPEG data embedded unchanged, and to reject JPEG data that readers could not show
(a damaged header, or truncated entropy-coded data).

Source file: `src/DemaConsulting.PdfKit.Core/Images/JpegReader.cs`.

#### Data Model

- **JpegInfo** (internal sealed record): `Width`, `Height` (positive), `Components` (1, 3, or 4),
  `BitsPerComponent` (8), `IsProgressive`, and `AdobeTransform` (the APP14 transform byte, or null without an Adobe
  marker).

The reader is a stateless static class; the marker codes and segment layouts are named constants.

#### Key Methods

**Read(`ReadOnlySpan<byte>` data)**: reads the markers up to the first scan, then checks that the data ends properly.

- *Algorithm*:
  1. Require the start-of-image marker `FF D8` at offset 0.
  2. Loop: require `FF` at the current position, skip further `FF` fill bytes, and read the marker code (a stuffed
     `00` is rejected). Standalone markers (TEM `01`, RST0 to RST7 `D0` to `D7`) have no payload and are skipped; a
     second SOI or an EOI is rejected.
  3. Read the two-byte segment length (at least 2, within the data) and dispatch:
     - SOS `DA`: reject the scan when no frame header was read; otherwise check the scans' end (below) and return
       the frame with the Adobe transform.
     - APP14 `EE`: when the payload is at least 12 bytes and starts with `Adobe`, keep its byte 11 as the transform
       (the first Adobe marker wins).
     - SOF0 to SOF15 (`C0` to `CF` except DHT `C4`, JPG `C8`, DAC `CC`): read the frame header; a second one is
       rejected.
     - Any other segment is skipped.
  4. *Scans' end* (nothing is decoded): from the end of the first scan header, bytes other than `FF` are
     entropy-coded data; `FF 00` and RST markers belong to the data; EOI ends the image and is accepted only after at
     least one data byte since the last scan header (bytes after EOI are ignored); a second SOI is rejected; any other
     marker (a table or the next scan header of a multi-scan image) is skipped by its segment length. Data that ends
     before EOI is rejected.
- *Frame header*: only SOF0, SOF1, and SOF2 are supported. The payload length must be 6 + 3 × component count; the
  precision must be 8; the component count 1, 3, or 4; the width positive; the height positive.
- *Postconditions*: the returned values come from the single frame header before the first scan.

#### Error Handling

`PdfFormatException`, with the position in the JPEG data as `Offset`, for: no SOI; a missing marker, a stuffed zero,
or data ending inside a marker; a segment length below 2, cut off, or past the end; a second SOI or an EOI before the
scan; a scan before the frame header; a second frame header; a frame header whose length does not match its component
count, with zero width, zero components, or a precision other than 8 or 12; data ending before the scan; a scan
without entropy-coded data; and data ending before the EOI that closes the last scan.

`PdfUnsupportedFeatureException` for lossless (SOF3), hierarchical (SOF5 to SOF7), arithmetic-coded (SOF9 to SOF11),
and hierarchical arithmetic-coded (SOF13 to SOF15) frames, 12-bit precision, a component count of 2 or above 4, and a
height of zero (deferred to a DNL marker). These are valid JPEG, but readers widely lack them or PDF cannot describe
them.

#### Dependencies

- **PdfException** — `PdfFormatException` and `PdfUnsupportedFeatureException`.

#### Callers

- **PdfImage** — reads JPEG data in `FromJpeg`.

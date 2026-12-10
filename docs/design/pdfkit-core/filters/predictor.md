### Predictor

![Filters Structure](FiltersView.svg)

#### Purpose

The `Predictor` unit reverses the predictors that may be applied before `FlateDecode` or `LZWDecode` compression
(ISO 32000-2 §7.4.4.4). Its single responsibility is to turn predicted rows back into the original data for the TIFF
predictor and the PNG predictors.

Source file: `src/DemaConsulting.PdfKit.Core/Filters/Predictor.cs`.

#### Data Model

The unit is a static class with no state. Public constants name the predictor values: `None` (1), `Tiff` (2), and
`FirstPng`/`LastPng` (10 and 15). `MaxRowBytes` (`int.MaxValue / 2`) bounds the row size so that the row arithmetic,
including the PNG tag byte, cannot overflow.

The data is organized in rows of `Columns` samples; each sample has `Colors` components of `BitsPerComponent` bits,
and a row occupies `ceil(Colors × BitsPerComponent × Columns / 8)` bytes.

#### Key Methods

**Decode(byte[] data, int predictor, int colors, int bitsPerComponent, int columns)**: reverses the predictor.

- *Algorithm*:
  1. Validate the parameters: the predictor is 1, 2, or 10 to 15; `Colors` and `Columns` are positive;
     `BitsPerComponent` is 1, 2, 4, 8, or 16; the row size, computed in 128-bit arithmetic, is at most `MaxRowBytes`.
  2. Predictor 1 returns the data itself.
  3. TIFF: on a copy of the data, row by row, each component from the second sample on is replaced by the sum, modulo
     2^bits, of its stored difference and the same component one sample to the left. Components are read and written
     at their bit positions (most significant bit first; 16-bit components big-endian), so every component size is
     handled by one loop; padding bits at the end of a row are not components and are left unchanged.
  4. PNG: every row starts with a tag byte naming its PNG filter (0 None, 1 Sub, 2 Up, 3 Average, 4 Paeth), whatever
     the predictor value from 10 to 15, because the standard says the value only announces PNG prediction. Each byte
     is restored from its left neighbor (one whole sample back, `ceil(Colors × BitsPerComponent / 8)` bytes and at least
     one byte, so 3 × 4-bit samples are two bytes), the byte above, and the byte above
     and to the left, using the previous restored row (zeros for the first row). Ties in the Paeth predictor are
     broken in the order left, above, upper-left.
- *Postconditions*: The TIFF result has the same length as the input. The PNG result has the input length minus one
  tag byte per (full or partial) row. A final partial row is restored as far as it goes.

Buffers are never sized from the parameters alone — the TIFF copy has the input length and the PNG row buffers are
at most the output length — so hostile parameters cannot force a large allocation.

#### Error Handling

`PdfFormatException` is thrown for an invalid parameter or row size, and for a PNG row tag outside 0 to 4 (with the
tag's offset in the data). `ArgumentNullException` is thrown for null data. Truncated data is not an error.

#### Dependencies

- **PdfException** — `PdfFormatException`.

#### Callers

- **FilterPipeline** — after `FlateDecode` and `LZWDecode`, when `/Predictor` is not 1.

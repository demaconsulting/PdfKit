### FlateFilter

![Filters Structure](FiltersView.svg)

#### Purpose

The `FlateFilter` unit handles `FlateDecode` data (zlib, RFC 1950, wrapping deflate, RFC 1951). Its single
responsibility is the Flate format: to inflate the data tolerantly — accepting a missing header, a bad checksum,
truncation, and corruption — while bounding the output size, to inspect a zlib stream strictly without keeping its
output, and to compress data for writing.

Source files: `src/DemaConsulting.PdfKit.Core/Filters/FlateFilter.cs` and
`src/DemaConsulting.PdfKit.Core/Filters/FlateInspection.cs` (the result of `Inspect`).

#### Data Model

The unit is a static class with no shared mutable state. Each call creates:

- **DecodeOutput** — the pooled, chunked output buffer with the output limit (see the *DecodeOutput* unit). It starts
  at four times the input size (at least 4 KiB, at most 1 MiB) and grows by renting arrays, so memory follows the
  bytes really produced and a refused bomb allocates about the limit once. A back-reference reads one contiguous array
  because each chunk begins with a copy of the last 32 KiB of output.
- **Inflater** — a `ref struct` holding the input span, the read position, and a 32-bit bit buffer read least
  significant bit first.
- **HuffmanCode** — an immutable canonical Huffman code: the number of codes of each length (1 to 15) and the symbols
  in canonical order. The fixed literal/length and distance codes of RFC 1951 §3.2.6 are built once as static,
  read-only instances.

The RFC 1951 tables (length bases and extra bits, distance bases and extra bits, and the code-length order) are
static, read-only arrays.

#### Key Methods

**Decode(`ReadOnlySpan<byte>` data, long maxOutputBytes)**: decodes the data.

- *Algorithm*:
  1. Detect a zlib header: compression method 8, window exponent at most 7, and the two header bytes forming a
     multiple of 31. Skip it (and the four-byte preset-dictionary identifier when FDICT is set); otherwise decode from
     the first byte as raw deflate data.
  2. Decode blocks until the final block ends: stored blocks are copied (a block whose length check fails is
     corrupt), fixed-Huffman blocks use the static codes, and dynamic-Huffman blocks first read their code-length
     code and the run-length-coded lengths of the literal/length and distance codes.
  3. Huffman symbols are decoded canonically one bit at a time, as in the zlib reference decoder "puff": the codes of
     each length form a contiguous range, so the bits read so far either identify a symbol or the walk moves to the
     next length.
  4. Back-references are copied by the output buffer, byte by byte when source and destination overlap.
  5. Anything after the final block (the Adler-32 checksum) is ignored.
- *Preconditions*: `maxOutputBytes` is between 0 and the maximum array length.
- *Postconditions*: Returns a new array of at most `maxOutputBytes` bytes: the complete data, or the bytes decoded
  before the data ended or became invalid.

The inflate algorithm is implemented here rather than delegated to `System.IO.Compression.DeflateStream` because the
platform decoder discards the output of a read call that hits corrupt data, and its behavior on damaged input differs
between target frameworks. A local decoder gives exact, framework-independent partial output. The bit-by-bit
Huffman decode is simpler to review than table-driven decoding and is fast enough for PDF stream sizes.

**Inspect(`ReadOnlySpan<byte>` data, long maxOutputBytes, IDecodeSink sink)**: the strict reading of a zlib stream, used
to validate data that is exported unchanged (the PNG export of `ImageFileExporter`).

- *Algorithm*: the data must start with a valid two-byte zlib header without a preset dictionary (otherwise the result
  has `HasHeader` false). The deflate data is inflated by the same `Inflater` into a `DecodeOutput` that has the sink,
  so the output goes to the sink in pieces of at most 1 MiB and nothing but the 32 KiB back-reference window is kept.
  `Inflater.IsComplete` says whether the final block ended without truncation or corruption, and `Inflater.Position`
  where the deflate data ended; the four bytes there are the big-endian Adler-32 checksum, and what follows is
  counted as trailing bytes.
- *Postconditions*: returns a `FlateInspection` (header, completeness, the stored checksum and whether it is present,
  trailing bytes, inflated length). The checksum is only reported: the sink computes the Adler-32 of the inflated bytes
  itself, because platform decoders differ in whether they verify it. The caller compares them.

**Encode(`ReadOnlySpan<byte>` data)**: compresses data into a complete zlib stream.

- *Algorithm*: write the data through `System.IO.Compression.ZLibStream` at `CompressionLevel.Optimal` into a memory
  stream; disposing the compressor flushes the final block and the Adler-32 checksum.
- *Postconditions*: Returns a new array that `Decode` (and any zlib reader) restores to `data`. The exact bytes may
  differ between .NET versions, because the platform compressor changed implementation; only the round trip is
  guaranteed. No predictor is applied.

Encoding uses the platform compressor because none of the tolerance concerns of decoding apply: the input is trusted
and the output only has to be valid.

#### Error Handling

Damage never throws: every reading method signals "out of input" with a negative result, and every block decoder
returns `false` on truncation or invalid data (an invalid block type, a failed stored-length check, an over-subscribed
Huffman code, a repeat with nothing to repeat, a code without an end-of-block symbol, an undefined symbol, or a
distance reaching before the start of the output). Decoding stops and the output so far is returned. Incomplete
Huffman codes are tolerated; a bit pattern outside them is detected as an undefined symbol.

`PdfFormatException` is thrown when the output would exceed `maxOutputBytes`, before any byte beyond the limit is
written (`Decode` and `Inspect`). `ArgumentOutOfRangeException` is thrown for an invalid limit. `Inspect` does not throw
for damage: it reports it in the `FlateInspection`. `Encode` throws nothing for any input.

#### Dependencies

- **PdfException** — `PdfFormatException`.
- **DecodeOutput** — the bounded output buffer.
- **.NET BCL** — `System.IO.Compression.ZLibStream` for encoding.

#### Callers

- **FilterPipeline** — for `FlateDecode` (`Fl`), decoding and encoding.

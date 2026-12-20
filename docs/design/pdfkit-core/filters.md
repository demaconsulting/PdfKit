## Filters

![Filters Structure](FiltersView.svg)

### Overview

The `Filters` subsystem decodes stream data. PDF streams are usually stored encoded by one or more filters named in
the stream dictionary (ISO 32000-2 §7.4): compression (`FlateDecode`, `LZWDecode`, `RunLengthDecode`, and the PDF
Association's `BrotliDecode` extension), ASCII
encodings (`ASCIIHexDecode`, `ASCII85Decode`), the image compression filters, and `Crypt`. The subsystem turns the
filter entries of a stream dictionary into decoded bytes, and, for writing, encodes data for the `FlateDecode`,
`ASCIIHexDecode`, and `ASCII85Decode` filters and removes `Crypt` filters from the filter entries of streams that
leave PdfKit.

The subsystem lives in the internal `DemaConsulting.PdfKit.Filters` namespace and the `Filters/` source folder. It
contains nine units:

- **FilterPipeline** — interprets `/Filter` and `/DecodeParms`, applies the filters in order, stops before image
  filters, and enforces the output limit; it also encodes data for a list of filters and removes crypt filters with
  their aligned parameters. It is the subsystem's entry point.
- **FlateFilter** — a tolerant zlib/deflate decoder, a strict inspection of a zlib stream into a sink that keeps no
  output (`Inspect`, which validates data that is exported unchanged), and a zlib encoder.
- **Predictor** — reverses the PNG and TIFF predictors that may follow `FlateDecode`, `LZWDecode`, and `BrotliDecode`.
- **LzwFilter** — a tolerant LZW decoder with both code-width timings.
- **AsciiHexFilter** — the hexadecimal decoder and encoder.
- **Ascii85Filter** — the ASCII base-85 decoder and encoder.
- **RunLengthFilter** — the run-length (PackBits) decoder.
- **BrotliFilter** — the decoder of `BrotliDecode` data (the .NET `BrotliDecoder` under the decode limit); decode only.
- **DecodeOutput** — the bounded, pooled, chunked output buffer that `FlateFilter`, `LzwFilter`, `Ascii85Filter`,
  `RunLengthFilter`, and `BrotliFilter` write into.

The subsystem does not decode the image compression filters (`DCTDecode`, `JPXDecode`, `CCITTFaxDecode`,
`JBIG2Decode`), whose output is pixels for an image library, and it does not decrypt: streams are decrypted when they
are loaded, before their filters are applied.

### Interfaces

**FilterPipeline.Decode**: The subsystem's decoding entry point.

- *Type*: In-process internal static method,
  `Decode(PdfDictionary dictionary, ReadOnlyMemory<byte> data, IPdfObjectResolver? resolver, long maxOutputBytes)`.
- *Role*: Provider, consumed by `PdfStream.Decode` (see *PdfStream*) and, in later steps, by the cross-reference and
  object-stream readers.
- *Contract*: Returns a `PdfStreamDecodeResult` holding the decoded data and, when an image filter was reached, the
  remaining filters (by full name) and their parameters. Data with no filter to apply is returned as the same memory.
- *Constraints*: Stateless and thread-safe while the dictionary is not modified concurrently. Throws
  `PdfFormatException` for malformed entries, parameters, or data and for output beyond the limit (512 MiB by
  default), `PdfUnsupportedFeatureException` for an unknown filter that must be applied, and
  `InvalidOperationException` when an entry is an indirect reference and no resolver is given.

**FilterPipeline.Encode**: The subsystem's encoding entry point.

- *Type*: In-process internal static method, `Encode(ReadOnlySpan<byte> data, IReadOnlyList<PdfName> filters)`.
- *Role*: Provider, consumed by `PdfStream.Create` (see *PdfStream*) and by the *Writing* subsystem when it
  compresses streams on output.
- *Contract*: Returns a new array that decodes to `data` when the filters are applied in the given order. The
  encoders run from the last filter to the first; no predictor is applied.
- *Constraints*: Stateless and thread-safe. Accepts `FlateDecode`, `ASCIIHexDecode`, and `ASCII85Decode` in full or
  abbreviated form; any other filter throws `PdfUnsupportedFeatureException`, and a null list or name throws
  `ArgumentNullException`.

**FilterPipeline.TryRemoveCryptFilters**: The subsystem's crypt-filter removal for output.

- *Type*: In-process internal static method, `TryRemoveCryptFilters(PdfObject? filter, PdfObject? parameters,
  IPdfObjectResolver? resolver, out PdfObject? newFilter, out PdfObject? newParameters)`.
- *Role*: Provider, consumed by the *Writing* subsystem (`ObjectSerializer`, for every written stream) and the
  *Document* subsystem (`ObjectImporter`, for every copied stream).
- *Contract*: Returns `true` with the `/Filter` and `/DecodeParms` values that remain once every `/Crypt` filter and
  the decode parameters at its position are removed (`null` for an entry to omit); returns `false`, with the inputs,
  when there is no crypt filter. The remaining filters and parameters stay aligned, so they still decode the data.
  With a resolver, `/Filter`, `/DecodeParms`, and filter-array elements given as indirect references are followed, so
  a crypt filter named through a reference is removed too; the changed entries are returned as direct values, and
  entries without a crypt filter, references included, are returned as they are.
- *Constraints*: Pure, stateless, and thread-safe, provided the resolver is; the values passed in are never changed.
  Without a resolver, indirect entries are not followed and are returned as they are. Whatever the resolver throws
  (`PdfFormatException` for a reference cycle) propagates.

**Object model** (consumed): `PdfDictionary`, `PdfArray`, `PdfName`, `PdfNumber`, `PdfNull`, `PdfReference`, and
`IPdfObjectResolver` to read the filter entries, and `PdfStreamDecodeResult` (part of the *PdfStream* unit) to return
the outcome.

### Design

`FilterPipeline` normalizes the two dictionary entries into two aligned lists: the filter names (from a name, an array
of names, or nothing) and one parameter entry per filter (a dictionary or `PdfNull.Instance`). It then walks the list:

1. An unknown name is reported as an unsupported feature.
2. An image filter ends the walk; the remaining names (in full form) and parameters are returned with the data so far.
3. `Crypt` passes the data through.
4. Every other filter is applied by its unit. After `FlateFilter` and `LzwFilter`, the pipeline reads `/Predictor`,
   `/Colors`, `/BitsPerComponent`, and `/Columns` and calls `Predictor`; for `LzwFilter` it also reads `/EarlyChange`.

Crypt filters only make sense in an encrypted file. PdfKit decrypts every stream when it loads it and never writes
encryption, so a stream that leaves PdfKit, written to a file or copied into another document, must not name one.
`FilterPipeline.TryRemoveCryptFilters` is the single rule the *Writing* and *Document* subsystems apply for that; it
lives here because this unit already defines how `/Filter` and `/DecodeParms` pair up. The callers pass the resolver
they already hold (the document being saved, or the import source), so a crypt filter named through an indirect
`/Filter` or `/DecodeParms` is removed as well.

Encoding is the mirror image for the three filters a writer needs. `FilterPipeline.Encode` validates every name first
(so an unsupported filter is reported before any work), then applies the unit encoders from the last name to the
first, because a reader undoes them from the first to the last. Each filter keeps its encoder beside its decoder in
one unit, so the two directions of one format are reviewed together. `FlateFilter.Encode` uses the platform zlib
compressor, whose exact bytes may differ between .NET versions; only the round trip is guaranteed. The ASCII encoders
are deterministic and break their output into short lines so that files stay readable in text tools.

The individual filter units are pure functions from bytes to bytes. They know nothing of the object model: the
pipeline reads every parameter and passes plain values, so each filter can be tested and reviewed in isolation.

Damage handling is a deliberate, uniform policy so that the subsystem reads what mainstream readers read:

- **Tolerated** — a wrong or missing Flate checksum, a missing zlib header, compressed data that ends early or becomes
  invalid (the data decoded before that point is returned), missing end-of-data markers, and a truncated final
  predictor row.
- **Reported as malformed input** — data that cannot belong to its filter at all (a character outside the ASCII
  alphabets), undefined or hostile predictor parameters, and filter entries of the wrong type.

Every decoding filter (`FlateFilter`, `LzwFilter`, `AsciiHexFilter`, `Ascii85Filter`, `RunLengthFilter`,
`BrotliFilter`) takes an output
limit and checks it before writing beyond it, never allocating more than the limit. `AsciiHexFilter` cannot expand its
input, but it still honors the limit so that a caller bounding the decoded size never sees a larger buffer allocated
first. The expanding filters (`FlateFilter`, `LzwFilter`, `Ascii85Filter`, `RunLengthFilter`, `BrotliFilter`) collect
their output in a
`DecodeOutput`, which rents arrays from a private bounded pool (about 16 MiB retained between decodes at most) instead
of doubling a `byte[]`: a decompression bomb refused at the limit
allocates about the limit once (it allocated two to three times the limit before; a 64 MiB limit cost 163 MiB), and a
successful decode allocates only its exact-size result. `PdfPage.GetContentData` returns the single array of a
one-stream page without another copy. `Predictor` runs on the already bounded output of `FlateFilter` or `LzwFilter` and
never produces more bytes than it receives. Data that no filter changes (no `/Filter`, or only `Crypt`) is returned as
given without allocating, so a caller that bounds the final size of a stream checks the length of the result. A
`/Filter` array may name at most 16 filters (`FilterPipeline.MaxFilters`), so a chain cannot multiply the work of one
decode, and a caller that decodes many streams for one task passes a `FilterPipeline.DecodeBudget`, which every filter
output of all its decodes is charged to (the content interpreter bounds the content streams of a run this way).

The following diagram shows the flow of data through the pipeline for a typical image stream:

```mermaid
flowchart LR
    A[Encoded data] --> B[ASCII85Decode]
    B --> C[FlateDecode]
    C --> D[Predictor]
    D --> E{Image filter?}
    E -- no --> F[Decoded data]
    E -- DCTDecode --> G[Partial data + remaining filters]
```

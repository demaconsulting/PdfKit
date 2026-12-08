### FilterPipeline

![Filters Structure](FiltersView.svg)

#### Purpose

The `FilterPipeline` unit applies the filters of a stream. Its single responsibility is to interpret the `/Filter` and
`/DecodeParms` entries of a stream dictionary and apply the named filters in order with their parameters, stopping
before image filters and bounding every filter's output.

Source file: `src/DemaConsulting.PdfKit.Core/Filters/FilterPipeline.cs`.

#### Data Model

The unit is a static class with no mutable state.

**DefaultMaxOutputBytes**: `long` constant, 512 MiB — the default output limit of each filter, far larger than any
legitimate stream and well below the largest array .NET can allocate.

**KnownFilters**: `Dictionary<PdfName, FilterInfo>` — every accepted spelling of every known filter mapped to its
full name and kind (`Flate`, `Lzw`, `AsciiHex`, `Ascii85`, `RunLength`, `Crypt`, or `Image`). The abbreviations of
ISO 32000-2 Table 92 (`Fl`, `LZW`, `AHx`, `A85`, `RL`, `DCT`, `CCF`) map to the same entries as the full names. Built
once and only read afterwards, so concurrent lookups are safe.

**Parameter names**: private `PdfName` constants for `/Predictor`, `/Colors`, `/BitsPerComponent`, `/Columns`, and
`/EarlyChange`.

#### Key Methods

**Decode(PdfDictionary dictionary, ReadOnlyMemory<byte> data, IPdfObjectResolver? resolver, long maxOutputBytes =
DefaultMaxOutputBytes)**: decodes the data.

- *Algorithm*:
  1. Read `/Filter` into a list of names: nothing or `null` gives an empty list, a name a one-item list, and an array
     its names in order.
  2. Read `/DecodeParms` into one entry per filter, initially `PdfNull.Instance`. A single dictionary is used for
     every filter (each filter reads only the entries it knows). An array is aligned with the filters: entries beyond
     the filters are ignored, and missing, `null`, or non-dictionary entries mean no parameters. Any other value means
     no parameters.
  3. For each filter in order: report an unknown name as unsupported; at an image filter, return the data so far with
     the remaining names (converted to full names) and parameters; otherwise apply the filter (step 4).
  4. `Crypt` returns the data unchanged. `FlateDecode` and `LZWDecode` decode and then reverse the predictor when
     `/Predictor` is not 1, using the defaults of ISO 32000-2 Table 8 (`/Colors` 1, `/BitsPerComponent` 8, `/Columns`
     1, `/EarlyChange` 1). The ASCII and run-length filters decode directly. Every decoding filter, including
     `ASCIIHexDecode`, receives `maxOutputBytes` and enforces it before allocating or writing beyond it.
- *Preconditions*: `dictionary` is not null; `maxOutputBytes` is between 0 and the maximum array length.
- *Postconditions*: The dictionary and data are not modified. With no filter to apply (or only `Crypt`), the result's
  data is the input memory itself, returned as given without allocation and not checked against `maxOutputBytes`; a
  caller that bounds the final size checks the result's length. `IsComplete` is `true` exactly when no image filter
  was reached.

**ReadInteger(parms, key, defaultValue, resolver)**: returns the default for missing parameters or a `null` value,
otherwise a number truncated to an integer; any other value, or a number outside the `int` range, is malformed.

**Resolve(value, resolver, what)**: returns a direct value, following a reference through the resolver; a reference
with no resolver is a caller error.

#### Error Handling

- `ArgumentNullException` for a null dictionary and `ArgumentOutOfRangeException` for an invalid limit.
- `InvalidOperationException` when a needed entry is an indirect reference and no resolver was supplied: this is a
  misuse by the caller, not a defect of the file.
- `PdfFormatException` when `/Filter` is not a name or an array of names, a parameter is not an integer, or a filter
  unit reports malformed data or output beyond the limit (propagated unchanged).
- `PdfUnsupportedFeatureException` for an unknown filter that must be applied. Unknown filters after an image filter
  are only reported in the result, since PdfKit never applies them.
- Whatever the resolver throws propagates unchanged.

#### Dependencies

- **FlateFilter**, **LzwFilter**, **AsciiHexFilter**, **Ascii85Filter**, **RunLengthFilter**, **Predictor** — the
  filter algorithms.
- **PdfDictionary**, **PdfArray**, **PdfName**, **PdfObject** (`PdfNull`, `PdfNumber`, `PdfReference`,
  `IPdfObjectResolver`) — reading the filter entries.
- **PdfStream** — `PdfStreamDecodeResult`, the result type.
- **PdfException** — `PdfFormatException` and `PdfUnsupportedFeatureException`.

#### Callers

- **PdfStream** — `Decode` and `GetDecodedData` delegate to this unit.
- Later steps: the cross-reference stream and object stream readers decode their stream data through this unit.

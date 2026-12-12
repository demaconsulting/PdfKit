### PdfStream

![Objects Structure](ObjectsView.svg)

#### Purpose

The `PdfStream` unit represents PDF stream objects, which carry page content, images, fonts, and other bulk data.
Its single responsibility is to keep a stream dictionary and the stream's encoded data together, to give access to
the decoded data, and to create new streams from decoded data and chosen filters.

Source files: `src/DemaConsulting.PdfKit.Core/Objects/PdfStream.cs` and
`src/DemaConsulting.PdfKit.Core/Objects/PdfStreamDecodeResult.cs`.

#### Data Model

**Dictionary**: `PdfDictionary` — the stream dictionary (for example `/Filter` and `/DecodeParms`). The reference
never changes; the dictionary itself is mutable.

**EncodedData**: `ReadOnlyMemory<byte>` — the stream data after decryption and before the stream filters are applied.
The memory is not copied; the caller must not modify it afterwards. Invariant: the data length is authoritative; the
stream does not keep `/Length` in step, and a writer derives `/Length` from the data.

The stream is not synchronized: concurrent reads are safe, modifying its dictionary needs exclusive access.

**PdfStreamDecodeResult**: the immutable outcome of decoding.

- **Data**: `ReadOnlyMemory<byte>` — fully decoded data, or the input expected by the first remaining filter. With no
  filter to apply it is the stream's encoded data itself.
- **RemainingFilters**: `IReadOnlyList<PdfName>` — the filters not applied, by full name, starting with an image
  filter; empty when decoding is complete.
- **RemainingDecodeParms**: `IReadOnlyList<PdfObject>` — one entry per remaining filter: its parameter dictionary (the
  stream's own object, not a copy) or `PdfNull.Instance`.
- **IsComplete**: `bool` — `true` exactly when `RemainingFilters` is empty.
- *Invariant*: the two lists have the same length (checked by the internal constructor). The constructor is internal
  because only the library produces results.

#### Key Methods

**PdfStream(PdfDictionary dictionary, ReadOnlyMemory<byte> encodedData)**: stores both as given.

- *Preconditions*: `dictionary` is not null; `encodedData` may be empty.
- *Postconditions*: `Dictionary` is the same instance; `EncodedData` is the same memory.

**Create(ReadOnlySpan<byte> data, IReadOnlyList<PdfName>? filters = null, PdfDictionary? dictionary = null)**
(static): creates a stream holding `data` encoded with `filters`.

- *Algorithm*:
  1. Encode the data with `FilterPipeline.Encode` (see *FilterPipeline*) before touching the dictionary, so a refused
     filter leaves the caller's dictionary unchanged. `null` filters mean none.
  2. Use the given dictionary as is (or a new one), remove `/DecodeParms` (no predictor is applied), and set
     `/Filter` to the single name for one filter, an array of the names for several, or remove it for none.
     `/Length` is left alone, because a writer derives it from the data.
- *Postconditions*: `GetDecodedData()` of the result equals `data`; the encoded data is a new array, so the caller may
  reuse its buffer.

**Decode(IPdfObjectResolver? resolver = null)**: decodes the data through the filters named in the dictionary.

- *Algorithm*: delegates to `FilterPipeline.Decode` (see *FilterPipeline*) with the default output limit.
- *Postconditions*: The stream is unchanged; every call decodes afresh (nothing is cached, which keeps the stream
  immutable apart from its dictionary).

**GetDecodedData(IPdfObjectResolver? resolver = null)**: calls the internal `DecodeToArray` with
`DefaultMaxDecodedBytes` (internal, 64 MiB; it was 512 MiB in 0.1.0-beta.2) and returns the data as a new array the
caller owns. `DefaultMaxDecodedBytes` is the one constant that is also the default of
`PdfInterpreterOptions.MaxContentBytes` and the limit of the joined page content, so every public decoding entry point
has the same default budget. **GetDecodedData(resolver, maxBytes)** (public) is the same with a chosen limit on the
output of each filter; a `maxBytes` that is negative or larger than `Array.MaxLength` is refused with
`ArgumentOutOfRangeException`, and output beyond it (including unfiltered data longer than it) is refused with
`PdfFormatException` while decoding, so a bomb is not inflated. `MaxDecodedBytes` (internal, 512 MiB) is
`FilterPipeline.DefaultMaxOutputBytes`; the Document subsystem uses it as the budget for the cached object streams
and embedded files, which are not content.

**DecodeToArray(resolver, maxOutputBytes)** (internal): calls `DecodeCompletely` and returns the array the last filter
produced as it is when it holds exactly the decoded data and is not the encoded data's own array, so the decoded data
is not copied a second time; otherwise (unfiltered data, or a slice) it copies the data into a new array.
`PdfFontProgram.GetData` uses it with the 64 MiB program limit.

**DecodeCompletely(resolver, maxOutputBytes)** (internal): delegates to `FilterPipeline.Decode` with the given output
limit; when an image filter remains it throws `PdfUnsupportedFeatureException` naming that filter, and when the data
(including unfiltered or `Crypt`-only data, which the pipeline returns as given) is longer than `maxOutputBytes` it
throws `PdfFormatException`; otherwise it
returns the decoded data without copying (unfiltered data is the encoded data itself). `PdfPage` uses it to decode each
content stream within the room left by the page content limit. **DecodeCompletely(resolver, budget)** (internal) is the
same with a `FilterPipeline.DecodeBudget` shared by several decodes, which every filter's output is charged to; the
content interpreter and `PdfPage` use it for the content streams of a run, and `PdfDocumentFont` for font streams.

**ToString()**: returns the encoded data length (`stream (120 bytes)`).

#### Error Handling

The constructor throws `ArgumentNullException` for a null dictionary. `Create` throws `ArgumentNullException` for a
null filter name and `PdfUnsupportedFeatureException` for a filter that cannot be encoded (propagated from
`FilterPipeline.Encode`). A `/Length` entry that disagrees with the data
is not an error: files often declare a wrong length, so the data actually held is what counts.

`Decode` and `GetDecodedData` propagate what `FilterPipeline` throws: `PdfFormatException` for malformed filter
entries, parameters, or data and for output beyond the limit, `PdfUnsupportedFeatureException` for an unknown filter,
and `InvalidOperationException` when an entry is an indirect reference and no resolver was given. `GetDecodedData`
also throws `PdfUnsupportedFeatureException` when an image filter prevents full decoding.

#### Dependencies

- **PdfObject** — base class.
- **PdfDictionary** — the stream dictionary.
- **PdfName** — the remaining filter names of a decode result.
- **FilterPipeline** — decoding and encoding the data (see *Filters*).
- **PdfArray** — the `/Filter` array of a stream created with several filters.
- **PdfException** — `PdfUnsupportedFeatureException` from `GetDecodedData`.

#### Callers

- **Consumers** read stream dictionaries, encoded data, and decoded data, for example page content streams, and
  create new streams to add to a document.
- **FilterPipeline** constructs `PdfStreamDecodeResult` instances.

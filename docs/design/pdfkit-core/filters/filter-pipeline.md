### FilterPipeline

![Filters Structure](FiltersView.svg)

#### Purpose

The `FilterPipeline` unit applies the filters of a stream. Its single responsibility is to interpret the `/Filter` and
`/DecodeParms` entries of a stream dictionary and apply the named filters in order with their parameters, stopping
before image filters and bounding every filter's output. For writing, it also encodes data so that the named filters
decode it again, and removes the `Crypt` filters from a stream's filter entries, because PdfKit never writes
encryption.

Source file: `src/DemaConsulting.PdfKit.Core/Filters/FilterPipeline.cs`.

#### Data Model

The unit is a static class with no mutable state; `DecodeBudget` is the one mutable type it defines, owned by its
caller.

**DefaultMaxOutputBytes**: `long` constant, 512 MiB — the default output limit of each filter, far larger than any
legitimate stream and well below the largest array .NET can allocate.

**MaxFilters**: `int` constant, 16 — the largest number of filters a `/Filter` array may name. Real streams name one to
three; each filter may produce up to the output limit, so a longer chain would multiply the work of one decode.

**DecodeBudget** (internal nested sealed class): `Limit`, `Used`, and `Remaining` bytes, with `Charge(bytes)` (at most
up to the limit) and `Exhaust()`; shared by several decodes so that a caller (the content interpreter, for the streams
of one run) bounds their output together. Not thread-safe, but it may also charge a `BudgetCounter` (the internal
counter of the `Foundation` folder that `PdfInterpreterBudget` is made of) that several budgets on several threads
share: every charge is then also taken from that counter, and `Remaining` is what both have left.

**KnownFilters**: `Dictionary<PdfName, FilterInfo>` — every accepted spelling of every known filter mapped to its
full name and kind (`Flate`, `Lzw`, `Brotli`, `AsciiHex`, `Ascii85`, `RunLength`, `Crypt`, or `Image`). The
abbreviations of
ISO 32000-2 Table 92 (`Fl`, `LZW`, `AHx`, `A85`, `RL`, `DCT`, `CCF`) map to the same entries as the full names;
`BrotliDecode` is registered under its full name only, because the Brotli extension defines no abbreviation. Built
once and only read afterwards, so concurrent lookups are safe.

**Parameter names**: private `PdfName` constants for `/Predictor`, `/Colors`, `/BitsPerComponent`, `/Columns`, and
`/EarlyChange`.

**CryptFilter**: private `PdfName` constant `/Crypt`, the filter that `TryRemoveCryptFilters` removes.

#### Key Methods

**Decode(PdfDictionary dictionary, `ReadOnlyMemory<byte>` data, IPdfObjectResolver? resolver, long maxOutputBytes =
DefaultMaxOutputBytes)**: decodes the data.

- *Algorithm*:
  1. Read `/Filter` into a list of names: nothing or `null` gives an empty list, a name a one-item list, and an array
     its names in order; an array of more than `MaxFilters` names is malformed.
  2. Read `/DecodeParms` into one entry per filter, initially `PdfNull.Instance`. A single dictionary is used for
     every filter (each filter reads only the entries it knows). An array is aligned with the filters: entries beyond
     the filters are ignored, and missing, `null`, or non-dictionary entries mean no parameters. Any other value means
     no parameters.
  3. For each filter in order: report an unknown name as unsupported; at an image filter, return the data so far with
     the remaining names (converted to full names) and parameters; otherwise apply the filter (step 4).
  4. `Crypt` returns the data unchanged. `FlateDecode`, `LZWDecode`, and `BrotliDecode` decode and then reverse the
     predictor when
     `/Predictor` is not 1, using the defaults of ISO 32000-2 Table 8 (`/Colors` 1, `/BitsPerComponent` 8, `/Columns`
     1, `/EarlyChange` 1; `BrotliDecode` has no `/EarlyChange`). The ASCII and run-length filters decode directly.
     Every decoding filter, including
     `ASCIIHexDecode`, receives `maxOutputBytes` and enforces it before allocating or writing beyond it.
- *Preconditions*: `dictionary` is not null; `maxOutputBytes` is between 0 and the maximum array length.
- *Postconditions*: The dictionary and data are not modified. With no filter to apply (or only `Crypt`), the result's
  data is the input memory itself, returned as given without allocation and not checked against `maxOutputBytes`; a
  caller that bounds the final size checks the result's length. `IsComplete` is `true` exactly when no image filter
  was reached.

**Decode(PdfDictionary dictionary, `ReadOnlyMemory<byte>` data, IPdfObjectResolver? resolver, DecodeBudget budget)**:
decodes the data as above, charging a shared budget (`DecodeCore` implements both overloads).

- *Algorithm*: each decoding filter (`Crypt` excepted) receives as its limit what the budget has left (at most
  `DefaultMaxOutputBytes`) and is charged its output when it completes (`ApplyCharged`). When it fails, a Flate, LZW,
  Brotli, or
  run-length filter — which tolerate damaged data and fail only when their output does not fit, or their predictor
  parameters are malformed — spends what is left (`Exhaust`); another filter, whose output is smaller than its input, is
  charged its input. Data that no filter changes is charged its length, and refused (spending the budget) when it
  exceeds what is left.
- *Postconditions*: `budget.Used` has grown by every filter output of the decode (intermediate outputs of a chain
  included), or by what the failure was charged; the budget never exceeds its limit.

**Encode(`ReadOnlySpan<byte>` data, `IReadOnlyList<PdfName>` filters)**: encodes data for a `/Filter` list.

- *Algorithm*:
  1. Look up every name in `KnownFilters` before encoding; a name that is unknown or whose kind is not `Flate`,
     `AsciiHex`, or `Ascii85` is refused.
  2. Copy the data, then apply the unit encoders (`FlateFilter.Encode`, `AsciiHexFilter.Encode`,
     `Ascii85Filter.Encode`) from the last filter to the first, because a reader undoes them from the first to the
     last.
- *Preconditions*: `filters` is not null and holds no null name.
- *Postconditions*: Returns a new array; decoding it with `Decode` through a dictionary whose `/Filter` lists the same
  names yields `data`. With no filters, the result is a copy of `data`. No predictor is applied.

**TryRemoveCryptFilters(PdfObject? filter, PdfObject? parameters, IPdfObjectResolver? resolver, out PdfObject?
newFilter, out PdfObject? newParameters)** (static, pure): computes the `/Filter` and `/DecodeParms` of a stream
without its crypt filters.

- *Algorithm*:
  1. With a resolver, a `/Filter` or `/DecodeParms` given as an indirect reference is followed, and so is each element
     of a filter array when it is tested for `/Crypt`. Without a resolver, references are not followed.
  2. A `/Filter` that is the name `/Crypt` is dropped together with its `/DecodeParms`.
  3. A filter array that holds `/Crypt` loses every `/Crypt` element, and a parameter array loses the elements at the
     same positions (ISO 32000-2 §7.4.10 matches them by position). A single parameter dictionary belongs to the first
     filter and is dropped when that filter is `/Crypt`; otherwise it is kept in its stored form (a reference stays a
     reference).
  4. A filter array that becomes empty, and a parameter array that becomes empty or holds only nulls, are omitted
     (`null` output).
  5. Any other value is returned as it is. When nothing is removed, the stored values are returned unchanged,
     references included.
- *Preconditions*: none; `resolver` may be null when the entries hold no references.
- *Postconditions*: Returns `true` when a crypt filter was removed; otherwise `false`, with the outputs equal to the
  inputs. The values passed in, and the objects the resolver returns, are never changed. On a removal the changed
  lists are new direct arrays (an indirect list is inlined), whose kept elements are the stored elements, possibly
  references.
- *Why here*: the pipeline is the unit that interprets `/Filter` and `/DecodeParms` pairs and owns the `Crypt`
  filter kind, so the writers and the page importer share one rule. Stream data is always held decrypted (the reader
  decrypts on load and keeps `/Crypt` in the dictionary), and a save writes its own encryption dictionary, so a stored
  crypt filter leaving PdfKit would name a filter that the written file does not define.

**ReadInteger(parms, key, defaultValue, resolver)**: returns the default for missing parameters or a `null` value,
otherwise a number truncated to an integer; any other value, or a number outside the `int` range, is malformed.

**Resolve(value, resolver, what)**: returns a direct value, following a reference through the resolver; a reference
with no resolver is a caller error.

**Follow(value, resolver)**: returns the direct value of a reference when a resolver is given, and the value itself
otherwise; used by `TryRemoveCryptFilters`, for which a reference without a resolver is not an error.

#### Error Handling

- `ArgumentNullException` for a null dictionary and `ArgumentOutOfRangeException` for an invalid limit.
- `InvalidOperationException` when a needed entry is an indirect reference and no resolver was supplied: this is a
  misuse by the caller, not a defect of the file.
- `PdfFormatException` when `/Filter` is not a name or an array of names or names more than `MaxFilters` filters, a
  parameter is not an integer, data no filter changes exceeds what a budget has left, or a filter unit reports malformed
  data or output beyond the limit (propagated unchanged, after the budget is charged).
- `PdfUnsupportedFeatureException` for an unknown filter that must be applied. Unknown filters after an image filter
  are only reported in the result, since PdfKit never applies them.
- Whatever the resolver throws propagates unchanged, including from `TryRemoveCryptFilters` (for example a
  `PdfFormatException` for an indirect filter entry that forms a reference cycle).
- `Encode` throws `ArgumentNullException` for a null filter list or name and `PdfUnsupportedFeatureException` for a
  filter it cannot encode, before encoding anything.

#### Dependencies

- **FlateFilter**, **LzwFilter**, **AsciiHexFilter**, **Ascii85Filter**, **RunLengthFilter**, **BrotliFilter**,
  **Predictor** — the
  filter algorithms.
- **PdfDictionary**, **PdfArray**, **PdfName**, **PdfObject** (`PdfNull`, `PdfNumber`, `PdfReference`,
  `IPdfObjectResolver`) — reading the filter entries.
- **PdfStream** — `PdfStreamDecodeResult`, the result type.
- **PdfException** — `PdfFormatException` and `PdfUnsupportedFeatureException`.
- **PdfContentInterpreter** — owns `BudgetCounter`, the shared counter that a `DecodeBudget` may also charge.

#### Callers

- **PdfStream** — `Decode` and `GetDecodedData` delegate to this unit, and `Create` encodes through it; its internal
  `DecodeCompletely(resolver, budget)` decodes with a `DecodeBudget` for the content interpreter and `PdfPage`.
- **ObjectSerializer** — removes the crypt filters of every stream it writes with `TryRemoveCryptFilters`, passing the
  save's resolver (see *Writing*).
- **ObjectImporter** — removes the crypt filters of every stream it copies with `TryRemoveCryptFilters`, passing the
  source resolver (see *Document*).
- Later steps: the cross-reference stream and object stream readers decode their stream data through this unit.

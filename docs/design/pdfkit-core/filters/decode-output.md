### DecodeOutput

![Filters Structure](FiltersView.svg)

#### Purpose

The `DecodeOutput` unit is the bounded output buffer of the expanding decoding filters (`FlateFilter`, `LzwFilter`,
`Ascii85Filter`, `RunLengthFilter`). Its single responsibility is to collect decoded bytes under the output limit
while keeping the memory allocated near the number of bytes produced, so that a decompression bomb stopped by the
limit costs about the limit once, not a multiple of it.

Source file: `src/DemaConsulting.PdfKit.Core/Filters/DecodeOutput.cs`.

#### Data Model

The unit is an `IDisposable` class owned by one decode call (not thread-safe). It holds:

- the limit and the filter name used in the limit error;
- the **current array**, rented from `ArrayPool<byte>.Shared`, with the index of the first output byte (`start`) and
  the index after the last written byte (`used`);
- the **completed chunks**, each an array with the range of its output bytes;
- `Count`, the total number of output bytes.

Until the output reaches 1 MiB the current array is the only array: when it is full a larger one (twice the size, at
most 1 MiB, the largest array the shared pool keeps) is rented, the bytes are copied, and the old one is returned.
After that, a full chunk is completed and a new 1 MiB array is rented. Every chunk after the first begins with a copy
of the last 32 KiB of output (the window an LZ77 back-reference can reach), which is not part of the output, so a
back-reference always reads one contiguous array.

#### Key Methods

**Write(byte)**, **Write(ReadOnlySpan<byte>)**, **GetSpan(int)** with **Advance(int)**, and **Copy(int, int)**: append
one byte, a span, bytes written in place (the span is valid until the next call), or an earlier part of the output. A
copy whose source and destination overlap repeats the most recent bytes, byte by byte; any other copy is one block
copy. Every method checks the limit first.

**ToArray()**: allocates the exact result once (uninitialized, as every byte is then written) and copies the chunks
into it in order. It is the only allocation that grows with the output.

**Dispose()**: returns every rented array to the pool; it may be called more than once.

#### Design Properties

A doubling `byte[]` allocates about twice its final size in total, and a final trimmed copy adds the output size once
more, so a bomb stopped at a limit cost two to three times the limit (measured before this unit: a 64 MiB limit
allocated 163 MiB, 8 MiB allocated 19.7 MiB). Pooled arrays are reused by every later decode, so refusing a bomb now
allocates at most about the limit on a cold pool (8 MiB limit: 8.0 MiB; 64 MiB: 58 MiB) and nothing on a warm one. A
successful decode allocates the exact result and, on a cold pool, the chunks once. A unit test measures the
allocation of filling the output to its limit with a generous margin; it is a regression test and is not linked to a
requirement, because allocation is a design property rather than observable behavior.

The pooled arrays are not cleared when returned: nothing reads beyond the written bytes, and the arrays stay inside
the process.

#### Error Handling

`PdfFormatException` is thrown, before anything is written, when the bytes would take the output past the limit; the
message names the filter and the limit. The caller validates the limit (between zero and the maximum array length).

#### Dependencies

- **PdfException** — `PdfFormatException`.
- **.NET BCL** — `System.Buffers.ArrayPool<byte>`.

#### Callers

- **FlateFilter**, **LzwFilter**, **Ascii85Filter**, **RunLengthFilter** — each decodes into one `DecodeOutput` in a
  `using` declaration.

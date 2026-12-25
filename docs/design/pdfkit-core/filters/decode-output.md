### DecodeOutput

![Filters Structure](FiltersView.svg)

#### Purpose

The `DecodeOutput` unit is the bounded output buffer of the expanding decoding filters (`FlateFilter`, `LzwFilter`,
`Ascii85Filter`, `RunLengthFilter`, `BrotliFilter`). Its single responsibility is to collect decoded bytes under the
output limit
while keeping the memory allocated near the number of bytes produced, so that a decompression bomb stopped by the
limit costs about the limit once, not a multiple of it.

Source files: `src/DemaConsulting.PdfKit.Core/Filters/DecodeOutput.cs` and
`src/DemaConsulting.PdfKit.Core/Filters/IDecodeSink.cs` (the receiver of the output of an inspecting decode).

#### Data Model

The unit is an `IDisposable` class owned by one decode call (not thread-safe). It holds:

- the limit and the filter name used in the limit error;
- the **current array**, rented from the unit's private bounded pool, with the index of the first output byte (`start`)
  and the index after the last written byte (`used`);
- the **completed chunks**, each an array with the range of its output bytes;
- `Count`, the total number of output bytes.

The pool is `ArrayPool<byte>.Create(1 MiB, 8)`: it serves arrays up to 1 MiB and keeps at most 8 arrays of each
power-of-two size, so the process retains at most about 16 MiB between decodes. A decode that rents more than the pool
keeps (a large or hostile output) hands the surplus back to a pool that drops it, and the garbage collector reclaims it.

Until the output reaches 1 MiB the current array is the only array: when it is full a larger one (twice the size, at
most 1 MiB, the largest array the pool keeps) is rented, the bytes are copied, and the old one is returned.
After that, a full chunk is completed and a new 1 MiB array is rented. Every chunk after the first begins with a copy
of the last 32 KiB of output (the window an LZ77 back-reference can reach), which is not part of the output, so a
back-reference always reads one contiguous array.

#### Key Methods

**Write(byte)**, **Write(`ReadOnlySpan<byte>`)**, **GetSpan(int)** with **Advance(int)**, and **Copy(int, int)**: append
one byte, a span, bytes written in place (the span is valid until the next call), or an earlier part of the output. A
copy whose source and destination overlap repeats the most recent bytes, byte by byte; any other copy is one block
copy. Every method checks the limit first.

**ToArray()**: allocates the exact result once (uninitialized, as every byte is then written) and copies the chunks
into it in order. It is the only allocation that grows with the output.

**Dispose()**: returns every rented array to the bounded pool (the pool keeps its share and drops the rest); it may be
called more than once. The decoders call it in a `using` declaration, so the arrays are returned on success and on
failure alike.

**Sink mode** (the optional `IDecodeSink` constructor argument): the buffer inspects its output instead of keeping it.
When the single array is full (1 MiB), the bytes after the window are given to `IDecodeSink.Consume`, the last 32 KiB
move to the start of the same array, and writing continues, so no chunk list grows and memory stays at one array.
**Flush()** gives the sink the bytes not yet delivered (the decoder calls it once after the last write). `ToArray`
throws `InvalidOperationException` in this mode, because the output is not kept.

#### Design Properties

A doubling `byte[]` allocates about twice its final size in total, and a final trimmed copy adds the output size once
more, so a bomb stopped at a limit cost two to three times the limit (measured before this unit: a 64 MiB limit
allocated 163 MiB, 8 MiB allocated 19.7 MiB). Pooled arrays are reused by later decodes, so refusing a bomb allocates at
most about the limit on a cold pool (8 MiB limit: 8.0 MiB; 64 MiB: 58 MiB). A successful decode allocates the exact
result and, on a cold pool, the chunks once. Allocation is a design property rather than observable behavior, so no
unit test measures it. A regression test (not linked to a requirement) fills an output to its limit in 4 KiB steps and
asserts the observable result: every byte is kept in order across chunks, the next byte is refused with the limit
error code, and the result has exactly the limit's length.

**Retention.** The first version rented from the shared pool, which kept every chunk returned by a large decode until
its own trimming: the working set after a 256 MiB decode measured 442-644 MiB, and a repeated failing decode allocated
nothing. The private pool bounds that: at most 8 arrays of each size up to 1 MiB, about 16 MiB in all, are kept
between decodes whatever the size of the decode (the memory a decode holds while it runs is bounded only by its output
limit). A second, deterministic regression test fills one 64 MiB `DecodeOutput` with a marker byte and disposes it,
then rents 1 MiB chunks from the pool and counts how many still hold the marker; it requires at most
`MaxPooledPerBucket` of them, because the pool can return only its bounded share, which an unbounded pool would fail
(it would serve nearly all of them). The test asserts the contents of the rented arrays, not allocation counts.

The pooled arrays are not cleared when returned: nothing reads beyond the written bytes, and the arrays stay inside
the process.

#### Error Handling

`PdfFormatException` is thrown, before anything is written, when the bytes would take the output past the limit; the
message names the filter and the limit. The caller validates the limit (between zero and the maximum array length).

#### Dependencies

- **PdfException** — `PdfFormatException`.
- **.NET BCL** — `System.Buffers.ArrayPool<byte>` (a private pool made with `ArrayPool<byte>.Create`).

#### Callers

- **FlateFilter**, **LzwFilter**, **Ascii85Filter**, **RunLengthFilter**, **BrotliFilter** — each decodes into one
  `DecodeOutput` in a
  `using` declaration.

### PdfStream

![Objects Structure](ObjectsView.svg)

#### Purpose

The `PdfStream` unit represents PDF stream objects, which carry page content, images, fonts, and other bulk data.
Its single responsibility is to keep a stream dictionary and the stream's encoded data together.

Source file: `src/DemaConsulting.PdfKit.Core/Objects/PdfStream.cs`.

#### Data Model

**Dictionary**: `PdfDictionary` — the stream dictionary (for example `/Filter` and `/DecodeParms`). The reference
never changes; the dictionary itself is mutable.

**EncodedData**: `ReadOnlyMemory<byte>` — the stream data after decryption and before the stream filters are applied.
The memory is not copied; the caller must not modify it afterwards. Invariant: the data length is authoritative; the
stream does not keep `/Length` in step, and a writer derives `/Length` from the data.

The stream is not synchronized: concurrent reads are safe, modifying its dictionary needs exclusive access.

#### Key Methods

**PdfStream(PdfDictionary dictionary, ReadOnlyMemory<byte> encodedData)**: stores both as given.

- *Preconditions*: `dictionary` is not null; `encodedData` may be empty.
- *Postconditions*: `Dictionary` is the same instance; `EncodedData` is the same memory.

**ToString()**: returns the encoded data length (`stream (120 bytes)`).

#### Error Handling

The constructor throws `ArgumentNullException` for a null dictionary. A `/Length` entry that disagrees with the data
is not an error: files often declare a wrong length, so the data actually held is what counts.

#### Dependencies

- **PdfObject** — base class.
- **PdfDictionary** — the stream dictionary.

#### Callers

- **Consumers** read stream dictionaries and encoded data, for example page content streams.

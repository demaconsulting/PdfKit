### ObjectSerializer

![Writing Structure](WritingView.svg)

#### Purpose

The `ObjectSerializer` unit writes PDF objects in PDF syntax. Its single responsibility is the exact byte form of
every object type (ISO 32000-2 §7.3) and of indirect objects and streams, written to a positioned output that can
hash what it writes.

Source files: `src/DemaConsulting.PdfKit.Core/Writing/ObjectSerializer.cs` (with `SerializerSettings`) and
`src/DemaConsulting.PdfKit.Core/Writing/PdfOutput.cs`.

#### Data Model

**SerializerSettings** (immutable record):

- **CompressStreams**: `bool` — whether eligible streams are Flate-compressed on output.
- **Remap**: `IReadOnlyDictionary<PdfObjectId, PdfObjectId>?` — written identity of each in-memory object;
  `null` writes references unchanged.
- **TrackedObjects**: `IReadOnlyCollection<PdfObject>` — values whose positions are recorded, by reference identity.
- **Resolver**: `IPdfObjectResolver?` — follows a stream's `/Filter` and `/DecodeParms` (and filter-array elements)
  given as indirect references, so a crypt filter named through a reference is not written; `null` follows none.
- **Plain** (static): no compression, no remap, nothing tracked, no resolver.

No setting turns crypt-filter removal off: crypt filters are never written (see `WriteStream`).

**ObjectSerializer** (one instance per save, not thread-safe):

- **Output**: `PdfOutput` — where the bytes go.
- **Settings**: `SerializerSettings`.
- **_inProgress**: `HashSet<PdfObject>` by reference identity — the containers currently being written, to detect a
  container that contains itself.
- **_tracked** and **_positions**: the tracked values and, for each one written, a list of `(Offset, Length)` pairs;
  exposed as **Positions**.
- **RealDecimals** (10): the decimal places kept for reals.

**PdfOutput** (one instance per save, not thread-safe):

- **Position**: `long` — bytes written through the instance, which is the offset of the next byte. It is a file
  offset because a save starts the file at the first byte written through the instance; it equals the underlying
  stream's position only when that stream started at 0, which `PdfDocument.Save` requires of a seekable stream.
- **_buffer** (16 KiB) and **_buffered** — small writes are collected and passed to the stream in blocks; writes of
  at least the buffer size bypass it.
- **_hash**: `IncrementalHash?` — the running SHA-256 hash while one is started.

#### Key Methods

**WriteValue(PdfObject value)**: writes a direct value.

- *Algorithm*: dispatch on the type. `null`, `true`, `false`; integers in invariant decimal; reals through
  `FormatReal`; names through `WriteName`; strings through `WriteString`; references as `n g R` through the remap;
  arrays as `[a b]` and dictionaries as `<</K v>>` with single spaces, entries in insertion order. Each container is
  checked by `WriteContainer` (depth and self-containment). After writing, the value's start offset and length are
  recorded when it is tracked.
- *Postconditions*: the value is unchanged; the output position advanced by exactly the bytes written.

**FormatReal(double value)** (static): rounds to 10 decimal places (midpoint away from zero), writes zero of either
sign as `0.0`, formats the shortest round-trip text, expands any exponent into plain digits (`ExpandExponent` moves
the decimal point and pads with zeros), and appends `.0` when no decimal point remains. Values whose magnitude is
below 5E-11 become `0.0`; the result always reads back as a real.

**WriteName(PdfName name)**: writes `/` and each byte, escaping bytes outside `0x21`–`0x7E`, the delimiters
`()<>[]{}/%`, and `#` as `#XX` with uppercase digits. A NUL byte cannot be expressed and is refused.

**WriteString(PdfString text)**: inside an object of an encrypted save the stored bytes are encrypted first
(`EncryptString`, with the written identity), unless the string is the direct `/Contents` of a signature dictionary
(`WriteDictionaryBody` asks `IsSignatureDictionary` once per dictionary that has a direct `/Contents` string); the
syntax is the same either way. Honors `Format`. Hexadecimal strings are uppercase digit pairs in `<>`. Literal strings
escape `\`, `(`, and `)`, write CR and LF as `\r` and `\n` (readers normalize raw line breaks in literals), and write
every other byte raw, so binary strings survive.

**WriteReference(PdfReference reference)**: with a remap, a target found in it is written with its new identity and
any other target as `null`; without a remap the identity is written unchanged.

**WriteIndirectObject(PdfObjectId id, PdfObject value)**: writes `n g obj`, a line feed, the value (a stream through
`WriteStream`), a line feed, and `endobj` with a line feed; returns the header offset. The identity is written as given
(it is already the written identity). When the settings have an encryptor (`StandardSecurityHandler`), the identity also
selects the key of the object's strings and stream data, except for the encryption dictionary (`EncryptDictionaryId`),
which stays in the clear.

**TryGetWrittenFilterEntries(PdfDictionary dictionary, IPdfObjectResolver? resolver, out PdfObject? filter, out
PdfObject? parameters)** (static): the single rule for what a stream's `/Filter` and `/DecodeParms` look like on
output. It passes the stored entries and the resolver to `FilterPipeline.TryRemoveCryptFilters` and returns `true`
with the entries to write (`null` to omit) when a crypt filter was removed, following entries given as indirect
references through the resolver. `WriteStream` uses it with `Settings.Resolver`, and `DocumentWriter` uses it to walk
the entries as they will be written, so an object that only a removed entry referred to is not reachable.

**WriteStream(PdfStream stream)** (private): `TryGetWrittenFilterEntries` computes the `/Filter` and `/DecodeParms` to
write without the crypt filters, following indirect entries through `Settings.Resolver`, and when it removed any, an
override omits or replaces each entry in its stored position; a changed entry is written inline as a direct value (an
indirect filter array naming `/Crypt` becomes a direct array without it), while entries without a crypt filter,
references included, are written as they are. This happens for every stream of every save: PdfKit never writes a stored
crypt filter, because no written file has the encryption dictionary of the source and the stream data is already
decrypted by the reader, which keeps `/Crypt` in `/Filter` and passes it through when decoding. Then, when
`ShouldCompress` (compression on, no `/Filter` and no `/DecodeParms` as written, and not a metadata stream as decided by
`StandardSecurityHandler.IsMetadataStream`: `/Type /Metadata`, with `/Subtype /XML` when present, either entry followed
when it is a reference) the data is
encoded with `FlateFilter.Encode` and `/Filter /FlateDecode` is written. The dictionary is written with `/Length`
replaced in place (or appended) by a direct integer equal to the data written; these overrides exist only in the output,
and an override without a value omits its entry. Then `stream`, a line feed, the data, a line feed, and `endstream`.

**WriteStream encryption** (private, inside `WriteStream`): after compression, for an object of an encrypted save, a
metadata stream that the document leaves unencrypted (`IsMetadataLeftInClear`) is written with `/Filter` and
`/DecodeParms` that put the `/Crypt` filter with the parameters `<< /Type /CryptFilterDecodeParms /Name /Identity >>` in
front of the filters as finally written (the stored entries without crypt filters, or `/FlateDecode` when the data was
compressed; `WithIdentityCryptFilter`: no filter gives the name and the dictionary, a name or an array
gives arrays in which the parameters stay aligned with their filters, a missing parameter is `null`, and entries given
as references are followed through the resolver); any other stream has its data encrypted (`EncryptStreamData`). The
`/Length` is then the encrypted length.

**ToBytes(PdfObject value, SerializerSettings settings)** (static): serializes a direct value into a new array through
a temporary output, with tracking disabled (bytes inside a compressed object stream cannot be patched) and without an
encryptor (the object stream that holds the bytes is encrypted as a whole).

**PdfOutput.Write / WriteByte / WriteAscii**: append bytes, add them to the running hash, and advance `Position`.
**StartHash** starts (or restarts) a SHA-256 hash; **GetHash** returns it and stops hashing. **Flush** passes the
buffer to the stream and flushes the stream; the stream is never closed.

#### Error Handling

- `InvalidOperationException` for objects that cannot be read back: a container that contains itself, nesting deeper
  than `ObjectParser.MaxNestingDepth` (64), a stream nested as a direct value (streams are indirect objects only),
  and a name with a NUL byte. The message names the problem; nothing is repaired silently.
- `ArgumentOutOfRangeException` from `FormatReal` for a non-finite value (a `PdfReal` cannot hold one).
- `ArgumentNullException` for null arguments; `ArgumentException` from `PdfOutput` for a stream that is not
  writable; `InvalidOperationException` from `GetHash` when no hash was started.
- `PdfFormatException` from the resolver when a stream's indirect `/Filter` or `/DecodeParms` cannot be followed (a
  reference cycle or an unreadable object) propagates unchanged.
- `IOException` from the stream propagates unchanged.

#### Dependencies

- **PdfObject**, **PdfName**, **PdfString**, **PdfArray**, **PdfDictionary**, **PdfStream** — the values written;
  `IPdfObjectResolver` (part of *PdfObject*) follows indirect filter entries.
- **FlateFilter** — compression on output (see *Filters*).
- **FilterPipeline** — `TryRemoveCryptFilters`, the rule that removes crypt filters with their aligned decode
  parameters (see *Filters*).
- **ObjectParser** — the `MaxNestingDepth` limit (see *Parsing*).
- **StandardSecurityHandler** — encrypts strings and stream data, and decides the exemptions (see *Security*).
- **.NET BCL** — `IncrementalHash` (SHA-256) and `Stream`.

#### Callers

- **CrossReferenceWriter** — writes trailers and cross-reference streams through the serializer.
- **DocumentWriter** — produces object-stream bodies with `ToBytes`, and walks the written filter entries of streams
  with `TryGetWrittenFilterEntries`.
- **DocumentWriter** and **IncrementalWriter** — write the header or original bytes, the objects, and the file end.

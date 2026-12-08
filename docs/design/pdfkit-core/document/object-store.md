### ObjectStore

![Document Structure](DocumentView.svg)

#### Purpose

The `ObjectStore` unit is the internal engine of a document. It reads or rebuilds the cross-reference table, sets up
decryption, and loads, decrypts, and caches indirect objects on demand. It brings together the Parsing and Security
subsystems and shields the rest of the library from their failure modes. The lazy cache and the loading guard follow
the CanvasNet reader (same owner, MIT); the per-object repair fallback, the generation checks, and the security
integration are new.

Source file: `src/DemaConsulting.PdfKit.Core/Document/ObjectStore.cs`.

#### Data Model

An instance per document holds:

- the file data (`ReadOnlyMemory<byte>`);
- the `CrossReferenceTable` (read or rebuilt) and the `StandardSecurityHandler` (null when not encrypted);
- the object cache, keyed by object number, with the generation each object was loaded for;
- the failed loads, keyed by object number, with the error each one reported;
- the `ObjectStreamReader` cache, keyed by object number of the object stream, with the total decoded size it holds
  (`CachedObjectStreamBytes`) and its budget;
- the object streams that could not be opened, keyed by object number, with their errors;
- the set of object numbers being loaded, whose size is the current nesting depth of loads;
- the lazily computed scan table for the per-object fallback, and whether it was used;
- the catalog found when the store was opened.

Exposed: `Trailer`, `Catalog`, `Sections`, `IsEncrypted`, `IsRepaired` (the table was rebuilt or the fallback was
used), and `CachedObjectStreamBytes`.

Limits:

- `MaxLoadDepth` (32): the deepest nesting of loads. A well-formed file nests a few at most (an object, its object
  stream, and an indirect `/Length`); each nested load costs about 3 KB of stack, so 32 levels stay far below the
  smallest default thread stack, while a hostile chain of thousands of distinct objects is cut off.
- `MaxObjectStreamCacheBytes` (512 MiB, `PdfStream.MaxDecodedBytes`): the default budget for the decoded object
  streams kept in the cache. The internal `Open(data, password, maxObjectStreamCacheBytes)` overload lets tests use
  a smaller budget.

#### Key Methods

**Open(data, password)**: creates the store.

1. Read the table with `CrossReferenceReader.Read`; any `PdfException` or unexpected exception means no table.
2. With a table, construct the store and look for the catalog: the trailer's `/Root` must resolve to a dictionary.
   A `PdfFormatException` while doing so, or no catalog, abandons the table.
3. Otherwise construct the store from `CrossReferenceRepair.Scan` and look for the catalog again; without one, throw
   `PdfFormatException`.

Construction calls `StandardSecurityHandler.FromTrailer(trailer, password, this)`; while it runs the handler field is
still null, so the objects it loads are not decrypted. Afterwards the caches, including the failed loads and object
streams, are cleared except for the encryption dictionary. A rebuilt table is then completed with
`CrossReferenceRepair.AddObjectStreams`, opening each object stream through `GetObject` (and so decrypting it), and the
caches are cleared again.

**GetObject(id)**:

1. Return the cached object, or the null object when it was cached for another generation.
2. Return the null object for a free or unknown number, or when the requested generation differs from the entry's
   (always 0 for compressed objects).
3. When an earlier load of the number failed, throw at once: a new exception of the same kind
   (`PdfUnsupportedFeatureException`, otherwise `PdfFormatException`) with the first error as its cause.
4. When the number is in the loading set, throw `PdfFormatException` (a cycle). When the loading set already holds
   `MaxLoadDepth` numbers, throw `PdfFormatException` (too deep). The parser treats either like any unresolvable
   `/Length` and finds the end of the stream by searching for `endstream`, so a chain of streams whose `/Length`
   refers to the next stream is read without recursing past the limit. Neither refusal is remembered as a failure,
   because the same object may load when it is requested less deeply.
5. Add the number to the loading set.
6. For an in-use entry, check that the offset lies in the data and parse with `ObjectParser.ParseIndirectObject`
   (expecting the number), passing the store as resolver for an indirect `/Length`. On `PdfFormatException`, scan
   the file once with `CrossReferenceRepair.Scan` and, when the scan found the object at another offset, parse it
   there and mark the fallback as used. Then decrypt with `handler.DecryptObject(id, value)`. A different generation
   in the object header is tolerated: the table is authoritative.
7. For a compressed entry, get the reader of the container (see `GetObjectStream`) and call
   `ReadObject(index, number)`. When the object is not in that stream and the stream has `/Extends`, search the chain
   with `ObjectStreamReader.ReadObjectFromChain`. Objects from object streams are never decrypted again.
8. Cache and return the value. On a PDF exception, or an unexpected exception wrapped in `PdfFormatException`,
   remember the error as the number's failure and throw it. Remove the number from the loading set in all cases.

Remembering failures bounds the work a damaged file can cause: an object that cannot be parsed is parsed once,
however often it is requested. In a hostile file, an object whose load failed only because a nested load was refused
(a cycle or the depth limit) stays failed for the life of the store; well-formed files never reach either refusal.

**GetObjectStream(number)** (private): returns the cached reader; throws at once (as in step 3) when opening the
stream failed before; otherwise loads the container through `GetObject` (which decrypts it) and constructs an
`ObjectStreamReader`, remembering a failure so that the stream is not decoded again for every object it holds. The
reader is kept in the cache only when its `DecodedLength` fits in what remains of the cache budget; otherwise it is
used for this load and released. Well-formed files have object streams far smaller than the 512 MiB budget, so every
object stream is decoded once; in a hostile file with larger streams, objects from streams beyond the budget cost a
decode each (time, bounded by the per-stream limit) instead of keeping memory.

Unexpected exceptions (argument, index, cast, overflow, key, format, not-supported, and invalid-operation exceptions
other than `ObjectDisposedException`) are wrapped in `PdfFormatException`; `IsUnexpectedFailure` decides.

**Resolve(value)**: `PdfReference.ResolveChain(this, value)`.

#### Recursion Bounds

Every recursive path through object loading passes through `GetObject` and is bounded by `MaxLoadDepth`: an indirect
`/Length` (parser), the container of a compressed object, indirect `/N`, `/First`, `/Filter`, and `/DecodeParms`
entries of an object stream, crypt filter entries read while decrypting, and the encryption dictionary. The other
walks are bounded on their own: `/Extends` chains are followed in a loop with a visited set
(`ObjectStreamReader.ReadObjectFromChain`), reference chains in a loop with a visited set (`PdfReference.ResolveChain`),
the page tree by `PageTree.MaxDepth` and a visited set, nested direct objects by `ObjectParser.MaxNestingDepth`, and
decryption of nested containers by `StandardSecurityHandler.MaxNestingDepth`.

#### Error Handling

- `PdfFormatException`: no catalog, a malformed encryption dictionary, an object that cannot be parsed at its entry or
  where the scan found it, an unreadable object stream, an object needed while it is itself loading or more than
  `MaxLoadDepth` loads deep, a repeated request for an object or object stream that failed before, and any
  unexpected failure of the parsing code.
- `PdfPasswordException` and `PdfUnsupportedFeatureException`: from the security handler (when opening) and from
  filters or crypt filters (when loading, and again when such a failed load is requested later).
- `ArgumentOutOfRangeException`: a negative object stream cache budget passed to the internal `Open` overload.

The store is not thread-safe.

#### Dependencies

- **CrossReferenceReader** and **CrossReferenceRepair** — the table.
- **Lexer**, **ObjectParser**, and **ObjectStreamReader** — the objects.
- **StandardSecurityHandler** — authentication and decryption.
- **PdfObject**, **PdfDictionary**, **PdfStream**, and **PdfName** — the values.
- **PdfException** — `PdfFormatException`.

#### Callers

- **PdfDocument** — opens the store and delegates object access to it.
- **StandardSecurityHandler**, **ObjectParser**, and **ObjectStreamReader** — call back through the store as their
  `IPdfObjectResolver` for indirect values.

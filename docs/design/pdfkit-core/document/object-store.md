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
- the value budget (`ObjectParser.ValueBudget`) shared by all its parsers, and the units kept by the loads completed
  inside the current load;
- the lazily computed scan table for the per-object fallback, and whether it was used;
- the catalog found when the store was opened.

Exposed: `Trailer`, `Catalog`, `Sections`, `IsEncrypted`, `IsRepaired` (the table was rebuilt or the fallback was
used), `CachedObjectStreamBytes`, and `ParsedValues` (the units charged to the value budget).

Limits:

- `MaxLoadDepth` (32): the deepest nesting of loads. A well-formed file nests a few at most (an object, its object
  stream, and an indirect `/Length`), while a hostile chain of thousands of distinct objects is cut off. The depth
  limit bounds the work of a chain; it does not by itself bound the stack, because the stack used by a nested load
  depends on the path (about 3 KB for an indirect `/Length`, more through object streams and fallbacks) and the
  thread's stack size is the caller's choice. The stack check below does that.
- Stack check: every load first calls `PdfFormatException.EnsureSufficientStack`, which refuses the load when
  `RuntimeHelpers.TryEnsureSufficientExecutionStack` reports that the calling thread is running out of stack (the
  runtime keeps a safety margin, 128 KB on 64-bit platforms). The parser, the page tree walk, and decryption make the
  same check at each level, so no recursive path can overflow the stack on a thread of any size. On a thread whose
  whole stack is within that margin (128 KB or less on 64-bit platforms), every nested structure is refused and the
  document cannot be read.
- `MaxObjectStreamCacheBytes` (512 MiB, `PdfStream.MaxDecodedBytes`): the default budget for the decoded object
  streams kept in the cache.
- `MaxParsedValues` (16 Mi units, `ObjectParser.MaxParsedValues`): the default value budget for the document. Every
  value parsed is charged by its approximate memory in units of about 32 bytes (see the ObjectParser design), so the
  objects of one document hold roughly 512 to 768 MiB at most. The cached objects and the header entries of the
  cached object streams (two units each) stay charged; the units of a failed load are returned.
- The internal `Open(data, password, maxObjectStreamCacheBytes, maxParsedValues)` overload lets tests use smaller
  limits.

Peak memory: the limits bound each kind of memory separately, so a hostile document can hold the decoded object
streams of the cache (512 MiB) and a full value budget (512 to 768 MiB) at the same time, plus the transient memory
of the load in progress (one decoded stream of up to 512 MiB, or the content of one page; see PdfPage). In the
hostile-file tests this stayed below a 1.5 GiB managed heap limit; a smaller heap limit can still run out of memory
on such a file.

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
`CrossReferenceRepair.AddObjectStreams`, opening each object stream through `GetObject` (and so decrypting it) and
charging its header entries (two units each) to the value budget, because the rebuilt table keeps an entry for each;
a stream whose header does not fit is skipped. The caches are then cleared again, and the value budget starts afresh.

**GetObject(id)**:

1. Return the cached object, or the null object when it was cached for another generation.
2. Return the null object for a free or unknown number, or when the requested generation differs from the entry's
   (always 0 for compressed objects).
3. When an earlier load of the number failed, throw at once: a new exception of the same kind
   (`PdfUnsupportedFeatureException`, otherwise `PdfFormatException`) with the first error as its cause.
4. Refuse the load with a `PdfFormatException` marked as a refusal (`PdfFormatException.Refusal`) when the number is
   in the loading set (a cycle), when the loading set already holds `MaxLoadDepth` numbers (too deep), or when
   `PdfFormatException.EnsureSufficientStack` finds the stack running low. The parser treats a refusal like any
   unresolvable `/Length` and finds the end of the stream by searching for `endstream`, so a chain of streams whose
   `/Length` refers to the next stream is read without recursing past the limit.
5. Add the number to the loading set and note the value budget's used units and the units kept by the enclosing
   load's nested loads, starting a new count for this load.
6. For an in-use entry, check that the offset lies in the data and parse with `ObjectParser.ParseIndirectObject`
   (expecting the number), passing the store as resolver for an indirect `/Length` and the shared value budget. When
   that fails with `PdfFormatException`, leave the handler and only then scan the file once with
   `CrossReferenceRepair.Scan`; when the scan found the object at another offset, parse it there and mark the
   fallback as used, otherwise rethrow the first failure (`ExceptionDispatchInfo`). Then decrypt with
   `handler.DecryptObject(id, value)`. A different generation in the object header is tolerated: the table is
   authoritative.
7. For a compressed entry, get the reader of the container (see `GetObjectStream`) and call
   `ReadObject(index, number)`. When the object is not in that stream and the stream has `/Extends`, leave the handler
   and then search the chain with `ObjectStreamReader.ReadObjectFromChain`. Objects from object streams are never
   decrypted again.
8. Cache and return the value. A PDF exception is recorded by an exception filter that returns `false`
   (`RememberFailure`), so the exception continues unchanged; an unexpected exception is wrapped in
   `PdfFormatException`, recorded, and thrown after its handler has finished. A failure is remembered only when no
   refusal caused it (the exception and its inner exceptions are checked for `IsRefusal`). In all cases remove the
   number from the loading set and settle the value budget: a successful load keeps its units; a failed load returns
   its own units but keeps those of the nested loads and object stream headers that were cached meanwhile.

Remembering failures bounds the work a damaged file can cause: an object that cannot be parsed is parsed once,
however often it is requested. A load that failed only because of a refusal is not remembered, because the same
object may load when it is requested less deeply; repeating such a request repeats at most `MaxLoadDepth` levels of
work. Well-formed files never reach a refusal.

Stack use on failure is constant per level: no handler rethrows, parses, or loads. A handler runs on top of the frames
of the throw and of the exception dispatch, so work done in a handler at every level of a deep chain would stack one
more dispatch per level (the cause of stack overflows on threads of 256 to 768 KB before this design). Failures are
therefore recorded in filters, and fallbacks run after their handlers have finished.

**GetObjectStream(number)** (private): returns the cached reader; throws at once (as in step 3) when opening the
stream failed before; otherwise loads the container through `GetObject` (which decrypts it) and constructs an
`ObjectStreamReader` with the shared value budget, which refuses a stream whose `/N` declares more header entries
than the budget has room for. A failure is remembered in a filter, as in step 8, so that the stream is not decoded
again for every object it holds. The reader is kept in the cache only when its `DecodedLength` fits in what remains
of the cache budget and its header entries (two units each) fit in the value budget; otherwise it is used for this
load and released. Well-formed files have object streams far smaller than the 512 MiB budget, so every
object stream is decoded once; in a hostile file with larger streams, objects from streams beyond the budget cost a
decode each (time, bounded by the per-stream limit) instead of keeping memory.

Unexpected exceptions (argument, index, cast, overflow, key, format, not-supported, and invalid-operation exceptions
other than `ObjectDisposedException`) are wrapped in `PdfFormatException`; `IsUnexpectedFailure` decides.

**Resolve(value)**: `PdfReference.ResolveChain(this, value)`.

#### Recursion Bounds

Every recursive path through object loading passes through `GetObject` and is bounded by `MaxLoadDepth` and by the
stack check: an indirect `/Length` (parser), the container of a compressed object, indirect `/N`, `/First`,
`/Filter`, and `/DecodeParms` entries of an object stream, crypt filter entries read while decrypting, and the
encryption dictionary. The other walks are bounded on their own: `/Extends` chains are followed in a loop with a
visited set (`ObjectStreamReader.ReadObjectFromChain`), and reference chains in a loop with a visited set
(`PdfReference.ResolveChain`); the recursive walks of the page tree (`PageTree.MaxDepth`), of nested direct objects
(`ObjectParser.MaxNestingDepth`), and of decryption of nested containers (`StandardSecurityHandler.MaxNestingDepth`)
have a fixed depth limit and make the stack check at each level as well.

The fixed limits bound the work; the stack check bounds the stack. Because the check refuses while the runtime's
safety margin is still free, and failures unwind in a single exception dispatch (see `GetObject`), no hostile file can
overflow the stack on any thread. The guarantee is that stack exhaustion becomes a `PdfFormatException`: on a thread
with an unusually small stack, a well-formed file with ordinary nesting may be refused where a larger stack would read
it. Tests run the hostile chains (an indirect `/Length` chain with wrong offsets, an indirect `/N` chain through object
streams, and an `/Extends` chain combined with indirect `/N`) on 256 KB threads.

#### Error Handling

- `PdfFormatException`: no catalog, a malformed encryption dictionary, an object that cannot be parsed at its entry or
  where the scan found it, an unreadable object stream, an object whose parsing would exceed the value budget, a
  repeated request for an object or object stream that failed before, and any unexpected failure of the parsing code;
  and, marked as a refusal and never remembered, an object needed while it is itself loading, more than
  `MaxLoadDepth` loads deep, or when the stack space left on the calling thread runs low.
- `PdfPasswordException` and `PdfUnsupportedFeatureException`: from the security handler (when opening) and from
  filters or crypt filters (when loading, and again when such a failed load is requested later).
- `ArgumentOutOfRangeException`: a negative object stream cache budget or value budget passed to the internal `Open`
  overload.

The store is not thread-safe.

#### Dependencies

- **CrossReferenceReader** and **CrossReferenceRepair** — the table.
- **Lexer**, **ObjectParser** (with its `ValueBudget`), and **ObjectStreamReader** — the objects.
- **StandardSecurityHandler** — authentication and decryption.
- **PdfObject**, **PdfDictionary**, **PdfStream**, and **PdfName** — the values.
- **PdfException** — `PdfFormatException`, its refusals, and its stack check.

#### Callers

- **PdfDocument** — opens the store and delegates object access to it.
- **StandardSecurityHandler**, **ObjectParser**, and **ObjectStreamReader** — call back through the store as their
  `IPdfObjectResolver` for indirect values.

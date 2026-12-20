### ObjectStore

![Document Structure](DocumentView.svg)

#### Purpose

The `ObjectStore` unit is the internal engine of a document. It reads or rebuilds the cross-reference table, sets up
decryption, and loads, decrypts, and caches indirect objects on demand. It brings together the Parsing and Security
subsystems and shields the rest of the library from their failure modes. The lazy cache and the loading guard follow
the CanvasNet reader (same owner, MIT); the per-object repair fallback, the generation checks, and the security
integration are new.

Source files: `src/DemaConsulting.PdfKit.Core/Document/ObjectStore.cs` and
`src/DemaConsulting.PdfKit.Core/Document/ObjectStore.RootFallback.cs` (the search for a usable catalog).

#### Data Model

An instance per document holds:

- the file data (`ReadOnlyMemory<byte>`);
- the `CrossReferenceTable` (read or rebuilt) and the `StandardSecurityHandler` (null when not encrypted, and when the
  encryption dictionary cannot be read);
- why the encryption dictionary could not be read (`EncryptionProblem`), when it could not;
- the object cache, keyed by object number, with the generation each object was loaded for;
- the failed loads, keyed by object number, with the error each one reported;
- the `ObjectStreamReader` cache, keyed by object number of the object stream, with a recency list from the least to
  the most recently used stream, the total decoded size it holds (`CachedObjectStreamBytes`) and its budget, and the
  value budget units charged for the header entries of the cached streams;
- the decode allowance: the total decoded size of every object stream decode for the document
  (`DecodedObjectStreamBytes`) and its limit, shared with the store rebuilt by repair and never reset;
- the object streams that could not be opened, keyed by object number, with their errors;
- the set of object numbers being loaded, whose size is the current nesting depth of loads;
- the value budget (`ObjectParser.ValueBudget`) shared by all its parsers, and the units kept by the loads completed
  inside the current load;
- the scan table for the per-object fallback, made when the encryption was decided or on first need, whether it was
  used, and whether that scan showed trailers disagreeing on `/Encrypt`;
- the catalog found when the store was opened, whether it was made for a page tree top (`CatalogIsSynthetic`), and what
  was used instead of the declared root (`RootFallback`).

Exposed: `Trailer`, `Catalog`, `Sections`, `IsEncrypted` (true with a handler, and when the encryption dictionary could
not be read), `Encryption` (the handler's `PdfEncryptionInfo`, null when not encrypted and when the dictionary could not
be read), `EncryptionProblem` and `IsEncryptionUnreadable` (internal), `IsRepaired` (the table was rebuilt or the
fallback was
used), `CachedObjectStreamBytes`, `DecodedObjectStreamBytes`, and `ParsedValues` (the units charged to the value
budget). `RepairNotes` (internal) forwards the notes of the repair scan, such as an object defined more than once, and
`RepairReplacements` and `UnrecordedReplacements` (internal) forward the structured form of the replacement notes, and
`HasConflictingEncrypt` (internal) forwards the finding of the repair scan, or of the scan made before the encryption
was chosen, that trailers for one root disagree on `/Encrypt`;
`ClampedGenerations`, `UnrecordedClampedGenerations`, and `ClampedGenerationStamp` (internal) report the objects whose
out-of-range generation number was read as 0: the repair scan's records for a rebuilt table, otherwise the objects
loaded so far (the store parses every object leniently about the generation, and notes a clamp once for each offset,
at most 100, with the rest counted); the stamp, the number of clamps noted, changes when a load adds one, which lets
`PdfDocument.Issues` notice that its cached list is stale;
`PdfDocument.Issues` reports them as issues.

Limits:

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
  streams kept in the least-recently-used cache.
- `MaxDecodedObjectStreamBytes` (4 GiB, eight times the cache budget): the default limit on the total decoded size of
  all object stream decodes over the life of the document, including the decodes made by repair. A stream evicted
  from the cache is decoded again when it is needed later, so without this limit a hostile file whose objects
  alternate between two streams too large to be cached together (for example 400 MiB and 200 MiB, each a few hundred
  kilobytes compressed) could make every load decode hundreds of megabytes: with 20,000 such loads, hours of work.
  Decodes are counted when they complete, and a decode starts only while the total is below the limit, so the
  decoding for one document stays below 4.5 GiB, about ten seconds of inflation. Well-formed documents decode each
  object stream once and hold far less.
- `MaxParsedValues` (16 Mi units, `ObjectParser.MaxParsedValues`): the default value budget for the document. Every
  value parsed is charged by its approximate memory in units of about 50 bytes (see the ObjectParser design); measured,
  a unit holds about 46 to 52 bytes of live objects, so the objects of one document hold roughly 0.8 to 0.9 GiB at
  most (about 800 to 870 MiB). That is about 300,000 typical objects (page and annotation dictionaries); a
  12,000-page document of 144,000 such objects used 47% of the budget. The cached objects and the header entries of
  the cached object streams (two units each) stay charged; the units of a failed load, and the header entries of an
  evicted object stream, are returned.
- The internal `ObjectStore.Limits` (a record struct; `CacheBytes`, `TotalDecodeBytes`, `ParsedValueLimit`,
  `StreamBytes`, and `SectionEntries`, with `Limits.Default` holding the defaults above and `MaxObjectStreamBytes` (512
  MiB, `PdfStream.MaxDecodedBytes`) and `MaxCrossReferenceEntries` (8,388,608,
  `CrossReferenceReader.MaxEntriesPerSection`) for the two limits that had no constant of the store) is what
  `Open(data, password, limits)` takes: the cross-reference entry limit goes to `CrossReferenceReader.Read`, the
  one-stream limit is the `maxDecodedBytes` of every `ObjectStreamReader` the store creates (also during repair), and
  the other three are the budgets above. `PdfDocument.Open` builds the set from `PdfOpenOptions.GetLimits()`, so the
  host chooses the limits per document (see *PdfDocument*); the overloads without options use `Limits.Default`, which
  keeps the behavior of earlier releases exactly. A section with more entries than its limit is unreadable like any
  damaged table, so the store repairs it. The older
  `Open(data, password, maxObjectStreamCacheBytes, maxDecodedObjectStreamBytes, maxParsedValues)` overload remains for
  tests that use smaller limits and delegates with the defaults for the other two.

Peak memory: the limits bound each kind of memory separately, so a hostile document can hold the decoded object
streams of the cache (512 MiB) and a full value budget (about 0.8 to 0.9 GiB) at the same time, roughly 1.3 to
1.4 GiB, plus the transient memory of the load in progress: a new object stream is decoded before the streams it
replaces are evicted, and decoding a stream near the 512 MiB limit briefly holds more than its size while the filter's
output buffer grows (or the content of one page is joined; see PdfPage). A hostile document can therefore need about
2 GiB of managed heap at worst. In the hostile-file tests every case stayed within a 1.5 GiB managed heap limit; under
a 1 GiB limit, decoding a single 400 MiB object stream already ran out of memory.

#### Key Methods

**Open(data, password)**: creates the store.

1. Read the table with `CrossReferenceReader.Read` and the entry limit; any `PdfException` or unexpected exception
   (an entry limit that is exceeded among them) means no table.
2. With a table whose trailer names `/Encrypt`, decide the encryption before any object is decrypted: check that
   every in-use entry's offset holds `n g obj` for its number (an unencrypted table costs nothing, and a sound
   encrypted table costs one header check per entry). Only when an offset is wrong is the file scanned, once; the
   scan is kept for the per-object fallback. When the scan's trailer names the same `/Root` but another `/Encrypt`
   setting (none, or a different encryption dictionary, as `CrossReferenceRepair.SameEncrypt` judges), a store is
   constructed from the scan table instead, so that plain data is not decrypted into garbage or with another
   dictionary; the scan reports the disagreement as `HasConflictingEncrypt`. When the scan decides the same setting,
   the file's table stays in use, and a disagreement the scan saw between other trailers is still recorded
   (`HasConflictingEncrypt` also reports the scan made here). The security handler is thus fixed before any object is
   decrypted and never replaced afterwards, however late a wrong offset would otherwise have been noticed.
3. Construct the store from the table (a scan table that leads to no catalog, or whose encryption dictionary cannot be
   read, is dropped for it) and look for the
   catalog: the trailer's `/Root` must resolve to a dictionary. A `PdfFormatException` while doing so, or no catalog,
   abandons the table. A root that is a dictionary whose `/Pages` does not resolve to a dictionary (`RootHasPages`
   false), or a store whose encryption dictionary cannot be read (`IsEncryptionUnreadable`), is kept as the **table
   store** but gets a second chance in step 4.
4. Otherwise (and for a table store as in step 3) construct the store from `CrossReferenceRepair.Scan` and look for the
   catalog again; without one, throw `PdfFormatException`. The rebuilt store replaces the table store only when it is
   **strictly better** (`IsBetterThan`): its root has a page tree where the table store's has none, or both have one and
   only the rebuilt store could read the encryption dictionary (a wrong table may have led to an object that is not the
   dictionary). When it is not better, or when building it fails for any `PdfException` or
   unexpected exception, the table store is returned, so that a document whose catalog has no pages behaves as before
   (the table, `IsRepaired` false, the sections) at the cost of one scan. With no table store, the failure is thrown.

**TryFindCatalog** (private): for a table read from the file, the trailer's `/Root` must resolve to a dictionary. For a
rebuilt table (`ObjectStore.RootFallback.cs`) the root is searched for. A root that cannot be loaded is reported as it
always was (a limit that refused it is not worked around). A root with a usable `/Pages` is the catalog, and when it
differs from the root a trailer declared (`CrossReferenceTable.DeclaredRoot`, by object number), the store records
`RootFallback` with `fallback` `catalog` (the scan chose a catalog because the declared root is none). Otherwise the
first candidate with a usable `/Pages` wins, in this order: the direct catalogs of the scan, newest first
(`CatalogIds`); the catalogs inside object streams; the page tree tops of the scan, newest first (`PageRootIds`, a
`/Type /Pages` node without `/Parent`), and the page tree tops inside object streams. A catalog becomes the trailer's
`/Root`; a page tree top gets a synthesized catalog `<< /Type /Catalog /Pages ref >>` (`CatalogIsSynthetic`; not an
object of the file, which `PdfDocument` adds as a new object through its tracker so that `Catalog` resolves it and a
save writes it), recorded with `fallback` `page-tree-root`. Objects of object streams are examined from the highest
object number, at most `MaxFallbackCandidates` (10,000), through `GetObject`, so the decode and value budgets apply.
When nothing better is found the declared root stays if it is a dictionary. `RootFallback`, the declared root as `1 0 R`
or `direct dictionary`, is reported by `PdfDocument.Issues` as `format.root-fallback`. A direct `/Root` dictionary with
a usable `/Pages` (`issue9105_other.pdf`) is the catalog as it is; saving such a document still has no catalog
reference, as before.

Construction calls `StandardSecurityHandler.FromTrailer(trailer, password, this)`; while it runs the handler field is
still null, so the objects it loads are not decrypted. Afterwards the caches, including the failed loads and object
streams, are cleared except for the encryption dictionary. A `PdfFormatException` from `FromTrailer` that is neither a
refusal nor a `limit.*` code means that the trailer's `/Encrypt` cannot be read (it is not a dictionary, a required
entry is missing, or an object it needs cannot be parsed): the store then has no handler, remembers the reason
(`EncryptionProblem`), clears the caches, and goes on, so the document opens. `PdfPasswordException` and
`PdfUnsupportedFeatureException` are never caught: a valid file that is locked or uses unsupported encryption still
fails to open. While the problem is set, `LoadDirect` returns the values as stored (a string is not decrypted, so it may
be ciphertext, which the document-level issue says) but refuses a stream, other than one with `/Type /XRef`, which is
never encrypted, with a `PdfFormatException` that has the code `encryption.unreadable`; as object streams are streams,
the objects they hold are unavailable, and the repair skips such a stream. A rebuilt table is then completed with
`CrossReferenceRepair.AddObjectStreams`, opening each object stream through `GetObject` (and so decrypting it), counting
its decode against the decode allowance, and charging its header entries (two units each) to the value budget, because
the rebuilt table keeps an entry for each; a stream whose header does not fit, or that the decode allowance refuses, is
skipped. The caches are then cleared again, and the value budget starts afresh; the decode allowance does not. The store
set up from the file's cross-reference data and the store rebuilt by repair share one decode allowance, so the limit
covers all the decoding done for the document.

**GetObject(id)**:

1. Return the cached object, or the null object when it was cached for another generation.
2. Return the null object for a free or unknown number, or when the requested generation differs from the entry's
   (always 0 for compressed objects).
3. When an earlier load of the number failed, throw at once: a new exception of the same kind
   (`PdfUnsupportedFeatureException`, `PdfPasswordException` for an object that needs the password of a document that
   was opened without one because only its embedded files are encrypted, otherwise `PdfFormatException`) with the first
   error as its cause and its code.
4. Refuse the load with a `PdfFormatException` marked as a refusal (`PdfFormatException.Refusal`) when the number is
   in the loading set (a cycle), when the loading set already holds `MaxLoadDepth` numbers (too deep), or when
   `PdfFormatException.EnsureSufficientStack` finds the stack running low. The parser treats a refusal like any
   unresolvable `/Length` and finds the end of the stream by searching for `endstream`, so a chain of streams whose
   `/Length` refers to the next stream is read without recursing past the limit.
5. Add the number to the loading set and note the value budget's units charged for objects (the used units without
   the header entries of the cached object streams) and the units kept by the enclosing load's nested loads,
   starting a new count for this load.
6. For an in-use entry, check that the offset lies in the data and parse with `ObjectParser.ParseIndirectObject`
   (expecting the number), passing the store as resolver for an indirect `/Length` and the shared value budget. When
   that fails with `PdfFormatException`, leave the handler and only then scan the file once with
   `CrossReferenceRepair.Scan`; when the scan found the object at another offset, parse it there and mark the
   fallback as used, otherwise rethrow the first failure (`ExceptionDispatchInfo`). Then decrypt with
   `handler.DecryptObject(id, value)`; without a handler because the encryption dictionary cannot be read, a stream
   other than a cross-reference stream is refused with the code `encryption.unreadable` and any other value is returned
   as stored. A different generation in the object header is tolerated: the table is
   authoritative.
7. For a compressed entry, get the reader of the container (see `GetObjectStream`) and call
   `ReadObject(index, number)`. When the object is not in that stream and the stream has `/Extends`, leave the handler
   and then search the chain with `ObjectStreamReader.ReadObjectFromChain`. Objects from object streams are never
   decrypted again.
8. Clear the modification flags of the value's direct containers with `ChangeTracker.MarkUnmodified` (after decryption,
   which rewrites strings in place, so that loading never counts as an edit), then cache and return the value. A PDF
   exception is recorded by an exception filter that returns `false` (`RememberFailure`), so the exception continues
   unchanged; an unexpected exception is wrapped in `PdfFormatException`, recorded, and thrown after its handler has
   finished. A failure is remembered only when no refusal caused it (the exception and its inner exceptions are checked
   for `IsRefusal`). In all cases remove the number from the loading set and settle the value budget: a successful load
   keeps its units; a failed load returns its own units but keeps those of the nested loads that were cached meanwhile.
   The header entries of cached object streams are accounted apart, because eviction can return them during any load:
   they stay charged while their stream is cached and are returned when it is evicted, whatever happens to the load that
   opened it.

Remembering failures bounds the work a damaged file can cause: an object that cannot be parsed is parsed once,
however often it is requested. A load that failed only because of a refusal is not remembered, because the same
object may load when it is requested less deeply; repeating such a request repeats at most `MaxLoadDepth` levels of
work. Well-formed files never reach a refusal.

Stack use on failure is constant per level: no handler rethrows, parses, or loads. A handler runs on top of the frames
of the throw and of the exception dispatch, so work done in a handler at every level of a deep chain would stack one
more dispatch per level (the cause of stack overflows on threads of 256 to 768 KB before this design). Failures are
therefore recorded in filters, and fallbacks run after their handlers have finished.

**GetObjectStream(number)** (private): returns the cached reader and moves it to the most recently used end of the
recency list; throws at once (as in step 3) when opening the stream failed before; otherwise loads the container
through `GetObject` (which decrypts it), checks the decode allowance, and constructs an `ObjectStreamReader` with the
shared value budget, which refuses a stream whose `/N` declares more header entries than the budget has room for. A
failure is remembered in a filter, as in step 8, so that the stream is not decoded again for every object it holds.
When the decode allowance has reached its limit, no decode starts and a `PdfFormatException` names the library's
resource limit; that failure is remembered for the object being loaded, like any damage, and the allowance is never
reset, so later requests fail at once. A completed decode adds its `DecodedLength` to the allowance.

The new reader is then kept as the most recently used stream (`KeepObjectStream`): the least recently used streams
are evicted until its `DecodedLength` fits in the cache budget, and further streams are evicted while its header
entries (two units each) do not fit in the value budget. Eviction returns the stream's decoded bytes to the cache
budget and its header entries to the value budget; the objects already loaded from it stay cached. A stream larger
than the whole cache budget, a stream whose header entries do not fit even with the cache empty, and a stream that a
nested load has already cached are used for this load only and released.

Well-formed files have object streams far smaller than the 512 MiB budget, so every object stream is decoded once.
Objects read in sequence from one stream decode it once, however large it is, because the stream just used is never
the one evicted. Only access that alternates between streams too large to be cached together decodes a stream again;
the decode allowance bounds that work, at the cost of refusing the rest of such a document.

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
  where the scan found it, an unreadable object stream, an object whose parsing would exceed the value budget, an
  object whose object stream is not cached once the decode allowance is used up, a repeated request for an object or
  object stream that failed before, and any unexpected failure of the parsing code;
  and, marked as a refusal and never remembered, an object needed while it is itself loading, more than
  `MaxLoadDepth` loads deep, or when the stack space left on the calling thread runs low.
- `PdfPasswordException` and `PdfUnsupportedFeatureException`: from the security handler (when opening) and from
  filters or crypt filters (when loading, and again when such a failed load is requested later).
- `ArgumentOutOfRangeException`: a negative object stream cache budget, decode limit, value budget, one-stream limit, or
  entry limit passed to an internal `Open` overload (`PdfOpenOptions` validates its ranges before the store sees them).

The store is not thread-safe.

**Accessors for saving**: `Data` is the complete original file data; `OffsetBase` is the table's
`CrossReferenceTable.OffsetBase`; `HighestObjectNumber` is the highest number in the table (free entries included,
0 for an empty table); `LoadedObjects` lists the cached objects with the identity each was loaded for, as a new list.
An incremental save writes `Data` first, numbers new objects past `HighestObjectNumber`, records offsets relative to
`OffsetBase`, and finds the edited objects among `LoadedObjects`.

#### Dependencies

- **CrossReferenceReader** and **CrossReferenceRepair** — the table.
- **ChangeTracker** — clears the modification flags of each loaded object.
- **Lexer**, **ObjectParser** (with its `ValueBudget`), and **ObjectStreamReader** — the objects.
- **StandardSecurityHandler** — authentication and decryption.
- **PdfObject**, **PdfDictionary**, **PdfStream**, and **PdfName** — the values.
- **PdfException** — `PdfFormatException`, its refusals, and its stack check.

#### Callers

- **PdfDocument** — opens the store, delegates object access to it, and reads its accessors to save incrementally.
- **StandardSecurityHandler**, **ObjectParser**, and **ObjectStreamReader** — call back through the store as their
  `IPdfObjectResolver` for indirect values.

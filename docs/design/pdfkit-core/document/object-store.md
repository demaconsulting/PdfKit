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
- the `ObjectStreamReader` cache, keyed by object number of the object stream;
- the set of object numbers being loaded;
- the lazily computed scan table for the per-object fallback, and whether it was used;
- the catalog found when the store was opened.

Exposed: `Trailer`, `Catalog`, `Sections`, `IsEncrypted`, and `IsRepaired` (the table was rebuilt or the fallback
was used).

#### Key Methods

**Open(data, password)**: creates the store.

1. Read the table with `CrossReferenceReader.Read`; any `PdfException` or unexpected exception means no table.
2. With a table, construct the store and look for the catalog: the trailer's `/Root` must resolve to a dictionary.
   A `PdfFormatException` while doing so, or no catalog, abandons the table.
3. Otherwise construct the store from `CrossReferenceRepair.Scan` and look for the catalog again; without one, throw
   `PdfFormatException`.

Construction calls `StandardSecurityHandler.FromTrailer(trailer, password, this)`; while it runs the handler field is
still null, so the objects it loads are not decrypted. Afterwards the cache is cleared except for the encryption
dictionary. A rebuilt table is then completed with `CrossReferenceRepair.AddObjectStreams`, opening each object stream
through `GetObject` (and so decrypting it), and the cache is cleared again.

**GetObject(id)**:

1. Return the cached object, or the null object when it was cached for another generation.
2. Return the null object for a free or unknown number, or when the requested generation differs from the entry's
   (always 0 for compressed objects).
3. Add the number to the loading set; if it is already there, throw `PdfFormatException`.
4. For an in-use entry, check that the offset lies in the data and parse with `ObjectParser.ParseIndirectObject`
   (expecting the number), passing the store as resolver for an indirect `/Length`. On `PdfFormatException`, scan
   the file once with `CrossReferenceRepair.Scan` and, when the scan found the object at another offset, parse it
   there and mark the fallback as used. Then decrypt with `handler.DecryptObject(id, value)`. A different generation
   in the object header is tolerated: the table is authoritative.
5. For a compressed entry, get the reader of the container (loading the container through `GetObject`, which
   decrypts it, and constructing an `ObjectStreamReader`) and call `ReadObject(index, number)`. When the object is not
   in that stream and the stream has `/Extends`, search the chain with `ObjectStreamReader.ReadObjectFromChain`.
   Objects from object streams are never decrypted again.
6. Cache and return the value; remove the number from the loading set in all cases.

Unexpected exceptions (argument, index, cast, overflow, key, format, not-supported, and invalid-operation exceptions
other than `ObjectDisposedException`) are wrapped in `PdfFormatException`; `IsUnexpectedFailure` decides.

**Resolve(value)**: `PdfReference.ResolveChain(this, value)`.

#### Error Handling

- `PdfFormatException`: no catalog, a malformed encryption dictionary, an object that cannot be parsed at its entry or
  where the scan found it, an unreadable object stream, an object needed while it is itself loading, and any
  unexpected failure of the parsing code.
- `PdfPasswordException` and `PdfUnsupportedFeatureException`: from the security handler (when opening) and from
  filters or crypt filters (when loading).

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

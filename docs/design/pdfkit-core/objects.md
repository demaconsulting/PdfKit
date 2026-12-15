## Objects

![Objects Structure](ObjectsView.svg)

### Overview

The `Objects` subsystem is the public PDF object model of PdfKitCore. It defines the in-memory form of every value
that can appear in a PDF file (ISO 32000-2 §7.3): null, boolean, integer, real, string, name, array, dictionary, and
stream, plus indirect references and the identities they point to. Every other part of the library produces or
consumes these types, and consumers use them to navigate a document beyond what the higher-level API exposes.

The subsystem lives in the `DemaConsulting.PdfKit.Objects` namespace and the `Objects/` source folder. It contains six
units:

- **PdfObject** — the abstract root `PdfObject`, the scalar types (`PdfNull`, `PdfBoolean`, `PdfNumber`,
  `PdfInteger`, `PdfReal`), indirect references (`PdfReference`, `PdfObjectId`), and the `IPdfObjectResolver`
  interface.
- **PdfName** — name objects with byte-exact equality, a factory that shares the common names, and the internal table
  of predefined well-known names.
- **PdfString** — string objects, PDF text-string decoding, and text-string creation, including the internal
  PDFDocEncoding table.
- **PdfArray** — the mutable array object.
- **PdfDictionary** — the mutable, insertion-ordered dictionary object.
- **PdfStream** — the stream object, which pairs a dictionary with encoded data, gives access to the decoded data
  (with `PdfStreamDecodeResult`), and creates new encoded streams.

The subsystem does no I/O, parsing, or decryption. Those belong to other parts of the library, which create objects of
these types. Stream decoding and encoding are offered on `PdfStream` but performed by the *Filters* subsystem.

### Interfaces

**Object types**: The public classes listed in the overview.

- *Type*: In-process .NET public types.
- *Role*: Provider.
- *Contract*: The hierarchy is closed (constructors of the abstract types are `private protected`), so consumers can
  pattern-match over the concrete types exhaustively. Scalars are immutable; `PdfArray` and `PdfDictionary` are
  mutable. No container accepts a `null` element or value; the PDF null object is `PdfNull.Instance`.
- *Constraints*: Not synchronized; concurrent reads are safe, modification needs exclusive access.

**IPdfObjectResolver**: The interface through which the object model follows indirect references.

- *Type*: In-process .NET public interface.
- *Role*: Consumed (implemented by a document or by a caller's in-memory table).
- *Contract*: `GetObject(PdfObjectId)` returns the indirect object or `PdfNull.Instance` for a missing object;
  `Resolve(PdfObject?)` returns the direct object at the end of a reference chain.
- *Constraints*: Implementations follow chains with the shared `PdfReference.ResolveChain` helper so that cycles are
  reported the same way everywhere.

**Stream decoding**: `PdfStream.Decode` and `PdfStream.GetDecodedData`.

- *Type*: In-process .NET public methods.
- *Role*: Provider (implemented by consuming the *Filters* subsystem).
- *Contract*: `Decode` returns a `PdfStreamDecodeResult` with the decoded data and any remaining image filters and
  parameters; `GetDecodedData` returns a new array of fully decoded data, limited to 64 MiB of output per filter unless
  the `maxBytes` argument of `GetDecodedData(resolver, maxBytes)` gives another limit.
- *Constraints*: Throw `PdfFormatException`, `PdfUnsupportedFeatureException`, or `InvalidOperationException` as
  described in *PdfStream*.

**Value creation**: `PdfString.FromText` and `PdfStream.Create`.

- *Type*: In-process .NET public static methods.
- *Role*: Provider, used by consumers and by the library to build values for writing.
- *Contract*: `FromText` returns a text string that reads back as the given text (PDFDocEncoding literal when
  possible, otherwise UTF-16BE hexadecimal). `Create` returns a stream whose decoded data is the given data, encoded
  with the given filters and with a matching `/Filter` entry.
- *Constraints*: `Create` throws `PdfUnsupportedFeatureException` for a filter that cannot be encoded.

**Modification tracking**: internal `IsModified` and `MarkUnmodified` on `PdfArray` and `PdfDictionary`, and the
internal `Changing` handler on `PdfDictionary`.

- *Type*: In-process .NET internal members.
- *Role*: Provider, consumed by the *Document* subsystem.
- *Contract*: Every member that changes a container's contents sets its flag; `MarkUnmodified` clears it. Assigning
  the instance an element or entry already holds changes nothing and leaves the flag as it was; an equal but
  different instance is a change. The flag covers one container, not the containers it holds. A dictionary's
  `Changing` handler, when set, is called just before each real change, and an exception from it leaves the
  dictionary unchanged.
- *Constraints*: Not synchronized, like the containers themselves.

**Typed accessors**: `PdfDictionary.Get<T>` and `PdfArray.Get<T>`.

- *Type*: In-process .NET methods.
- *Role*: Provider.
- *Contract*: Return a value as the requested type, following references when a resolver is supplied, and return
  `null` for absent, null-valued, or differently typed values.
- *Constraints*: Throw only what the resolver throws.

### Design

The units form a small layered model. `PdfObject` is the root that every other unit derives from. `PdfName` sits
beside the scalars and is the key type of `PdfDictionary`. `PdfArray` and `PdfDictionary` are the two containers;
both hold any `PdfObject` and use `IPdfObjectResolver` (from the `PdfObject` unit) for their typed accessors.
`PdfStream` composes a `PdfDictionary` with a `ReadOnlyMemory<byte>` of encoded data.

The object model never holds a back-pointer to a document. Navigation across indirect references always goes through
an explicit `IPdfObjectResolver`, which keeps the types usable without a document (for example when a document is
built in memory) and keeps references in the graph so that the file structure is preserved. Reference chains are
followed by `PdfReference.ResolveChain`, which uses a visited set so that a cycle is reported as a
`PdfFormatException` (see *PdfException*) instead of looping.

Text and bytes are kept apart. Names and strings store bytes; `PdfName.Value` and `PdfString.ToText()` present them
as text by the rules of ISO 32000-2 (UTF-8 for names, and UTF-16BE, UTF-8, or PDFDocEncoding for text strings).
Equality of names is byte-exact so that dictionary lookups match the file.

The two containers record their own modification. Each keeps a flag that every mutating member sets, so an edit made
anywhere in the object graph — even deep inside a direct dictionary — can be found later by walking the graph and
looking for a flagged container, without parent pointers. The library clears the flags after loading an object (so
decryption, which replaces string values in place, does not count as an edit), and an incremental save writes only
the objects whose graph holds a flagged container. Streams need no flag: their data is immutable, and a new stream
is a new object.

Values for writing are created with the same types that reading produces. `PdfString.FromText` chooses the most
compact text-string encoding that represents the text exactly, and `PdfStream.Create` encodes data through the
*Filters* subsystem and records the filters in the stream dictionary, so that a new stream decodes like a loaded one.

`PdfStream` keeps the data after decryption but before the stream filters are applied. Its `Decode` and
`GetDecodedData` methods delegate to the *Filters* subsystem's `FilterPipeline`, passing the stream dictionary, the
encoded data, and the caller's resolver; the result type `PdfStreamDecodeResult` belongs to this subsystem because it
is part of the public object model. `PdfStream.Create` encodes through the same unit. This is the only dependency of
the object model on another subsystem. It is
mutual at the unit level (`PdfStream` calls `FilterPipeline`, which returns the `PdfStream` unit's result type), but
no other `Filters` unit uses the object model, and `FilterPipeline` never uses the `PdfStream` class itself.

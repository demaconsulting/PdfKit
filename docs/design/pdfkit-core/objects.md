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
- **PdfName** — name objects with byte-exact equality and predefined well-known names.
- **PdfString** — string objects and PDF text-string decoding, including the internal PDFDocEncoding table.
- **PdfArray** — the mutable array object.
- **PdfDictionary** — the mutable, insertion-ordered dictionary object.
- **PdfStream** — the stream object, which pairs a dictionary with encoded data.

The subsystem does no I/O, parsing, decoding of stream filters, or decryption. Those belong to other parts of the
library, which create objects of these types.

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

`PdfStream` keeps the data after decryption but before the stream filters are applied. Decoding the filters is not
part of this subsystem.

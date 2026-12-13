### PdfNamedDestinationBuilder

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfNamedDestinationBuilder` unit registers named destinations in a document (ISO 32000-2 §12.3.2.4): names that
stand for a page with a view, which outline items, links, and actions lead to by name. It writes them into the catalog's
`/Names /Dests` name tree when the document is saved, merging them with the names the document already has, so that the
destination reader (`PdfDestination`) finds them again. It also owns the link method that makes a link annotation lead
to a name (`PdfPage.AddNamedDestinationLink`), which sits in the `PdfPage` unit. Named destinations give TOC entries and
cross-references targets that survive page insertion and are readable by name. New in PdfKit, and additive.

Source file (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfNamedDestinationBuilder.cs`. The property
`PdfDocument.NamedDestinationBuilder` and the lookup hook belong to the `PdfDocument` unit
(`PdfDocument.Destinations.cs`), the link method to the `PdfPage` unit (`PdfPage.Links.cs`), the destination description
to the `PdfAction` unit (`PdfDestinationTarget`), and the tree writing to the `TreeWriter` unit (`NameTreeEditor`,
`TreeNodePool`).

#### Data Model

**PdfNamedDestinationBuilder** (public sealed class, internal constructor, created by
`PdfDocument.NamedDestinationBuilder`): `Count`, `Names` (the registered names, unordered), `Contains(name)`,
`Add(name, destination)`, and `Set(name, destination)`. Internally: the document, the `NameTreeEditor` that writes the
tree, a dictionary of the registered names (ordinal comparison) to their destination arrays, and a changed flag.

Invariants: every registered name is 1 to 4,096 characters; every value is an explicit destination array whose page was
a page of the document when it was registered; the name tree written is the merge of the document's tree and the
registered names, in strictly ascending byte order of the encoded names.

#### Key Methods

**Add(name, destination)**: checks the name (`PdfDestinationTarget.RequireName`) and the destination (not null, not a
named destination, its page belongs to the document: `PdfDestinationTarget.ToArray`), then requires that the name is not
registered (`Contains`), stores the array under the name, and marks the builder changed. **Set(name, destination)**: the
same checks, and the array replaces the one of a registered name, or of a name the document's tree has, when the tree is
written.

**Contains(name)**: true when the builder holds the name or the document's name tree has the encoded name (a lookup with
`NameTreeReader.Find`, which does not write the pending names first, so adding many names stays linear).

**Complete()** (internal; called by every save and by `PdfDocument.FindNamedDestination`): does nothing unless names
were registered since the last write. Otherwise it encodes each name as a text string (`PdfString.FromText`, the
encoding the reader decodes with `ToText`) and has the `NameTreeEditor` merge the pairs into the `/Names /Dests` tree.
The editor writes a single node for up to 32 names and a balanced tree of nodes of at most 32 entries beyond that,
reusing the objects of earlier writes, and the existing names and the catalog's legacy `/Dests` dictionary are kept. The
pending state is cleared only after the merge succeeded, so a failed merge leaves the registered names pending and the
next call retries it. `Set` checks the document first, so a disposed document is refused as `Add` refuses it.

**AddNamedDestinationLink(rectangle, name, contents, quadPoints)** (`PdfPage`): checks the name, then adds the link
annotation of the other link methods with the action `<< /S /GoTo /D (name) >>`; it does not require the name to be
registered. It has its own name because `AddLinkAnnotation(PdfRectangle, string, …)` already takes a string, the URI.

**Lookup hook**: `PdfDocument.FindNamedDestination` calls `Complete()` first, so a link, an outline item, or an action
read from the same document sees the names registered so far without a save.

#### Error Handling

`ArgumentNullException` for a missing name or destination; `ArgumentException` for an empty or too long name, a name
that is already registered (`Add`), a named destination used as a value, and a page of another document;
`ObjectDisposedException` through the document; `InvalidOperationException` from `Complete` when the existing tree is
larger than the reader's bound (merging would lose entries) or no object number is left; `PdfFormatException` when the
catalog cannot be loaded.

**Approximations (the contract).** A name is registered for an explicit destination only. A name that exists only in
the catalog's legacy `/Dests` dictionary is not seen by `Contains`; a name registered here is found first for a string
name, as the reader prefers the name tree. A page that is removed from the document after a name was registered for it
leaves a stale destination, as for outline items. The builder is not thread-safe, like the document.

#### Dependencies

- **PdfDocument** — the catalog, `AddObject`, and the tracker's `Set` (through the editor's pool), and the lookup that
  calls `Complete`; **TreeWriter** unit — `NameTreeEditor` and `TreeNodePool`; **NameTreeReader** — `Find` for
  `Contains`.
- **PdfAction** unit — `PdfDestinationTarget` (validation, array, name encoding) and `PdfDestination`, which reads the
  names back. **Objects subsystem** — `PdfArray`, `PdfString`, `PdfObject`.

#### Callers

- **PdfDocument** — `NamedDestinationBuilder`, and every save through `CompleteCatalogWriters`.
- Applications — register the targets of their table of contents and cross-references.

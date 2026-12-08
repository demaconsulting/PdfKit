### PdfPage

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfPage` unit represents one page of a document: its dictionary, its effective geometry, its resources, and its
content, and lets applications set the geometry and replace or append content. It also contains `PdfRectangle`, the
normalized rectangle used for the media box and crop box, and `PdfPageSize`, the common paper sizes. The content
concatenation logic was extracted from the CanvasNet content-stream reader (same owner, MIT).

Source files: `src/DemaConsulting.PdfKit.Core/Document/PdfPage.cs`, `Document/PdfRectangle.cs`, and
`Document/PdfPageSize.cs`.

#### Data Model

`PdfPage` is a sealed class with an internal constructor, created by `PageTree`. It holds the resolver (the owning
document), the immutable properties `Index`, `ObjectId` (null for a page written directly inside `/Kids`),
`Dictionary`, and `Resources`, and the settable effective `MediaBox`, `CropBox`, and `Rotation`, kept in fields. It
also keeps the crop box declared for the page before it was limited to the media box (null when none), the internal
`Ancestors` (the `PageTreeNode` path from the root to the parent, recorded by `PageTree`), and the internal `Tracker`,
the owning document's `ChangeTracker`, set by `PdfDocument` when it builds the page list (null for a page outside a
document). Invariant: `CropBox` is the declared crop box limited to `MediaBox`, or `MediaBox`.

`PdfPageSize` is a static class with the read-only `PdfRectangle` properties `Letter` (612 × 792), `Legal`
(612 × 1008), `A3` (841.89 × 1190.55), `A4` (595.28 × 841.89), and `A5` (419.53 × 595.28), all at the origin.

`PdfRectangle` is a readonly record struct with `Left`, `Bottom`, `Right`, and `Top`, normalized on construction so
that `Left` ≤ `Right` and `Bottom` ≤ `Top`, and the derived `Width` and `Height`. It has value equality.

#### Key Methods

**GetContentStreams()**: resolves `/Contents` through the resolver; a stream gives one entry, an array gives each
element that resolves to a stream, and anything else gives none. Returns a new read-only list.

**GetContentData()**: calls the internal `GetContentData(maxBytes)` with `MaxContentBytes`, 512 MiB
(`PdfStream.MaxDecodedBytes`, the decoded size limit of one stream).

**GetContentData(maxBytes)** (internal): decodes the content streams one at a time and joins the parts with a line
feed between consecutive parts (ISO 32000-2 §7.8.2 allows the division at any token boundary, so a separator keeps
tokens apart). Each part is decoded with `PdfStream.DecodeCompletely(resolver, room)`, where the room is the limit less
the parts and separators already kept, so no filter produces more than the page can still accept; an unfiltered part,
which no filter limits, is checked against the room as well. As soon as the room is negative or a part does not fit,
`PdfFormatException` is thrown and later parts are not decoded. A page that names one decompression bomb many times
therefore holds at most the limit in decoded parts, plus the joined array of the same size, instead of one copy per
reference. Returns a new array; empty for a blank page.

Peak memory while reading content is about two to three times the limit: the parts kept (up to the limit), the joined
array (up to the limit), and the growing output buffer of the filter decoding the current part, which may be
reallocated as it grows. A hostile page that names a 64 MiB decompression bomb 40 times peaked at about 1.3 to 1.6 GB
of working set before it was refused; the decoded data the page keeps never exceeds the limit.

**MediaBox (set)**: writes `/MediaBox` with `PdfRectangle.ToPdfArray`, stores the value, and recomputes the crop box
as the declared crop box limited to the new media box.

**CropBox (set)**: writes `/CropBox` as given, stores it as the declared crop box, and reports it limited to the media
box (the media box when they do not overlap), as `PageTree` does when reading.

**Rotation (set)**: refuses values that are not multiples of 90 (`ArgumentOutOfRangeException`), normalizes into 0 to
270, and writes `/Rotate` as an integer.

**SetContent(bytes)**: requires the tracker (`InvalidOperationException` otherwise), adds `PdfStream.Create(bytes)`
as a new object (unfiltered; a save compresses it), and sets `/Contents` to its reference.

**AppendContent(bytes)**: adds the new stream like `SetContent`, then: an existing array (direct, or the resolved
target of a reference) gains the reference in place; a referenced stream becomes `[old new]`; a direct stream, which
cannot be saved inside an array, is first added as an object of its own; no content (or a non-stream) becomes the new
reference. Readers join the parts with white space, so the new bytes follow the old ones.

**PdfRectangle(left, bottom, right, top)**: orders each pair of coordinates; throws `ArgumentOutOfRangeException` for
a coordinate that is not finite.

**PdfRectangle.ToPdfArray()** (internal): `[left bottom right top]`, with whole coordinates (below 10^15 in
magnitude) as integers and others as reals.

**PdfRectangle.TryRead(value, resolver, out rectangle)** (internal): accepts an array of exactly four numbers, each
possibly indirect.

**PdfRectangle.Intersect(other)** (internal): the overlap, or null when the rectangles share no region.

#### Error Handling

- `ObjectDisposedException` from the content methods once the document is disposed (the resolver refuses).
- `PdfFormatException` when a content stream cannot be loaded or decoded, or the joined content would exceed the
  content limit (512 MiB); `PdfUnsupportedFeatureException` for an unknown or image filter.
- `ArgumentNullException` for null constructor arguments and `ArgumentOutOfRangeException` for non-finite
  coordinates and rotations that are not multiples of 90.
- `InvalidOperationException` from the content methods of a page without a tracker; `ObjectDisposedException` from
  them after the document is disposed (the tracker is closed).

A page from before a structural edit of its document is out of date (its index and inherited values describe the old
tree); the document's page list is rebuilt after every such edit. The dictionaries the page returns are the
document's own mutable objects. Not thread-safe.

#### Dependencies

- **PdfStream** — decoding, `MaxDecodedBytes` (the value of the content limit), and `Create` for new content.
- **ChangeTracker** — adds the new content streams to the document.
- **PdfDictionary**, **PdfArray**, **PdfName**, and **PdfObject** — `/Contents`, rectangle arrays, and `/Rotate`.
- **PdfException** — `PdfFormatException`.

#### Callers

- **PageTree** — creates the pages and reads rectangles.
- **PdfDocument** — returns the pages, sets their tracker, and creates rectangles for new pages; applications use
  them.
- **PageEditor** and **ObjectImporter** — read the pages' dictionaries and ancestors, and write rectangles.

### PdfPage

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfPage` unit represents one page of a document: its dictionary, its effective geometry, its resources, and its
content. It also contains `PdfRectangle`, the normalized rectangle used for the media box and crop box. The content
concatenation logic was extracted from the CanvasNet content-stream reader (same owner, MIT).

Source files: `src/DemaConsulting.PdfKit.Core/Document/PdfPage.cs` and `Document/PdfRectangle.cs`.

#### Data Model

`PdfPage` is a sealed class with an internal constructor, created by `PageTree`. It holds the resolver (the owning
document) and the immutable properties `Index`, `ObjectId` (null for a page written directly inside `/Kids`),
`Dictionary`, `MediaBox`, `CropBox`, `Rotation`, and `Resources`.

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

**PdfRectangle(left, bottom, right, top)**: orders each pair of coordinates; throws `ArgumentOutOfRangeException` for
a coordinate that is not finite.

**PdfRectangle.TryRead(value, resolver, out rectangle)** (internal): accepts an array of exactly four numbers, each
possibly indirect.

**PdfRectangle.Intersect(other)** (internal): the overlap, or null when the rectangles share no region.

#### Error Handling

- `ObjectDisposedException` from the content methods once the document is disposed (the resolver refuses).
- `PdfFormatException` when a content stream cannot be loaded or decoded, or the joined content would exceed the
  content limit (512 MiB); `PdfUnsupportedFeatureException` for an unknown or image filter.
- `ArgumentNullException` for null constructor arguments and `ArgumentOutOfRangeException` for non-finite
  coordinates.

The properties are immutable; the dictionaries they return are the document's own mutable objects. Not thread-safe.

#### Dependencies

- **PdfStream** — decoding, and `MaxDecodedBytes`, the value of the content limit.
- **PdfDictionary**, **PdfArray**, **PdfName**, and **PdfObject** — `/Contents` and rectangle arrays.
- **PdfException** — `PdfFormatException`.

#### Callers

- **PageTree** — creates the pages and reads rectangles.
- **PdfDocument** — returns the pages; applications use them.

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

**GetContentData()**: decodes each content stream with `PdfStream.GetDecodedData(resolver)` and joins the parts with a
line feed between consecutive parts (ISO 32000-2 §7.8.2 allows the division at any token boundary, so a separator
keeps tokens apart). Returns a new array; empty for a blank page.

**PdfRectangle(left, bottom, right, top)**: orders each pair of coordinates; throws `ArgumentOutOfRangeException` for
a coordinate that is not finite.

**PdfRectangle.TryRead(value, resolver, out rectangle)** (internal): accepts an array of exactly four numbers, each
possibly indirect.

**PdfRectangle.Intersect(other)** (internal): the overlap, or null when the rectangles share no region.

#### Error Handling

- `ObjectDisposedException` from the content methods once the document is disposed (the resolver refuses).
- `PdfFormatException` when a content stream cannot be loaded or decoded, or the joined content would exceed the
  largest array; `PdfUnsupportedFeatureException` for an unknown or image filter.
- `ArgumentNullException` for null constructor arguments and `ArgumentOutOfRangeException` for non-finite
  coordinates.

The properties are immutable; the dictionaries they return are the document's own mutable objects. Not thread-safe.

#### Dependencies

- **PdfStream** — decoding.
- **PdfDictionary**, **PdfArray**, **PdfName**, and **PdfObject** — `/Contents` and rectangle arrays.
- **PdfException** — `PdfFormatException`.

#### Callers

- **PageTree** — creates the pages and reads rectangles.
- **PdfDocument** — returns the pages; applications use them.

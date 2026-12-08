### ResourceRegistry

![Content Structure](ContentView.svg)

#### Purpose

The `ResourceRegistry` unit gives the resources that content uses their objects and names. `ResourceRegistry` names a
resource reference in the resource dictionary of one page or form, uniquely per category and without overwriting
existing names; `DocumentResourceCache` adds each font, image, and graphics state to a document once, so that every page
and form of the document shares the same object, and completes the document's fonts when the document asks for its
final objects.

Source files: `src/DemaConsulting.PdfKit.Core/Content/ResourceRegistry.cs` and `Content/DocumentResourceCache.cs`.

#### Data Model

`ResourceRegistry` (internal sealed class) holds the target `Resources` dictionary, the resolver, and per category
used so far a private `Category` record: the category subdictionary (edited in place) and a
`Dictionary<PdfReference, PdfName>` of the names of the references it holds. The static category names are
`FontCategory` (`/Font`), `XObjectCategory` (`/XObject`), and `ExtGStateCategory` (`/ExtGState`).

`DocumentResourceCache` (internal sealed class) holds the document's `AddObject` callback and resolver and three
dictionaries: `PdfFont` → `PdfFontResource` and `PdfImage` → `PdfReference` keyed by reference identity, and
`PdfExtGState` → `PdfReference` keyed by value (record equality). A list keeps the font resources in the order they
were created, the order in which they are completed.

#### Key Methods

**ResourceRegistry.GetName(category, prefix, reference)**: on the first use of a category, resolves its entry; a
dictionary (direct, or followed through a reference) is used in place, anything else is replaced by a new direct
dictionary; the references it already holds are indexed (the first name of a reference wins). A reference already
indexed returns its name; otherwise the first `{prefix}{n}` (n = 1, 2, …) that the live category dictionary does not
contain is added for the reference and returned. A second registry over the same dictionary indexes the names the
first added, so a page keeps one name per resource across builders.

**DocumentResourceCache.GetFont(font)**: `font.CreateResource(AddObject)` on first use, cached per instance and
appended to the completion order.

**DocumentResourceCache.CompleteFonts(setObject)**: calls `PdfFontResource.Complete(setObject)` on every cached font
resource once, in the order the fonts were first used, so saved output is deterministic. The document passes its
change tracker's `Set` as the callback, before every save and before its pages are imported elsewhere; resources of
fonts that embed nothing do nothing.

**DocumentResourceCache.GetImage(image)**: `image.AddTo(AddObject)` on first use, cached per instance.

**DocumentResourceCache.GetGraphicsState(state)**: `AddObject(state.ToDictionary())` on first use, cached per value.

#### Error Handling

Null arguments throw `ArgumentNullException` and an empty prefix `ArgumentException`. Whatever the callback or the
resolver throws (`ObjectDisposedException` for a disposed document) propagates; nothing is cached for a failed add, so
a later call tries again. A damaged category value is replaced rather than reported, as damage tolerance. Not
thread-safe.

#### Dependencies

- **PdfFont** and **PdfFontResource** (Fonts subsystem) — `CreateResource` and `Complete`.
- **PdfImage** (Images subsystem) — `AddTo`.
- **PdfExtGState** — `ToDictionary`.
- **PdfDictionary**, **PdfName**, **PdfReference**, **PdfObject**, and **IPdfObjectResolver** (Objects subsystem).

#### Callers

- **PdfContentBuilder** — names fonts, images, forms, and graphics states, and gets their objects from the cache.
- **PdfFormXObject** — its target creates a registry over the form's resources and adds the form through the cache.
- **PdfPage** and **PdfDocument** (Document subsystem) — the page target creates a registry over the page's own
  resources; the document creates the cache, hands it to its pages and forms, and calls `CompleteFonts` before saving
  and before its pages are imported.

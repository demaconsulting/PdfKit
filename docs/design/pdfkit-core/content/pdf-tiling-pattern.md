### PdfTilingPattern

![Content Structure](ContentView.svg)

#### Purpose

The `PdfTilingPattern` unit is the public description of a colored tiling pattern (ISO 32000-2 §8.7.3): the SVG
`pattern` element, kept as vector content. Its single responsibility is to hold a validated cell (bounding box, steps,
matrix, and a callback that draws the cell) independent of any document and to produce the pattern stream that a
document stores for it. The unit includes `PdfTilingPatternOptions` (the steps and the matrix).

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfTilingPattern.cs` and
`Content/PdfTilingPatternOptions.cs`.

#### Data Model

`PdfTilingPattern` is a public sealed class and immutable: `BoundingBox` (`PdfRectangle`, the cell in pattern space),
`XStep` and `YStep` (the options' values, or the width and height of the cell), and `Matrix` (`PdfMatrix`, the pattern's
own matrix). The constructor is private; `Colored` is the factory. It holds the `Action<PdfContentBuilder>` that draws
the cell. It is compared by instance, so the document cache keys patterns by instance.

`PdfTilingPatternOptions` is a public sealed record with `XStep` and `YStep` (nullable; a value must be a finite number
greater than zero, checked on init) and `Matrix` (the identity by default) and a static `Default`.

#### Key Methods

**Colored(boundingBox, draw, options)**: checks that the callback is not null and that the cell has an area, and returns
a new pattern with paint type 1 (colored) and tiling type 1 (constant spacing). Nothing is drawn until the pattern is
used. Uncolored patterns (paint type 2) are not supported: no use case of the library needs them.

**Draw(builder)** (internal): runs the callback with the builder of the cell. The document cache creates the builder
over a `StreamContentTarget`, so the cell has its own resource dictionary, cannot be tagged, and is not guarded for
untagged drawing; the cache finishes the builder when the callback did not.

**CreateStream(resources, content, matrix)** (internal): the pattern stream
`<</Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [...] /XStep s /YStep s /Resources r [/Matrix m]>>`
whose data is the content of the cell. `/Matrix` is the pattern's own matrix followed by `matrix` (the matrix of the
use, from the pattern's coordinates to the default coordinate system of the page or form) and is left out for the
identity. The resource dictionary is always written, empty when the cell uses nothing, because a content stream must not
inherit resource names.

#### Error Handling

`ArgumentNullException` for a null callback; `ArgumentException` for a cell with no area;
`ArgumentOutOfRangeException` (from the options) for a step that is not a finite number greater than zero. A cell that
uses its own pattern, directly or through another pattern, and a cell that tags its content are refused by the cache and
the builder with `InvalidOperationException`; whatever the callback throws propagates, and the objects and cache entries
the callback added before it failed are discarded (see **ResourceRegistry**: the object numbers they used stay unused).
Immutable and thread-safe as long
as the callback is.

#### Dependencies

- **PdfContentBuilder** — the type of the cell callback; the cache draws the cell with it.
- **PdfRectangle**, **PdfMatrix** (Foundation) — the cell and the matrices.
- **PdfStream**, **PdfDictionary**, **PdfArray**, **PdfName**, **PdfInteger**, **PdfReal**, and **PdfObject** (Objects
  subsystem) — the objects written.

#### Callers

- **PdfContentBuilder** — `SetFillPattern` and `SetStrokePattern`.
- **ResourceRegistry** (`DocumentResourceCache`) — draws the cell once per document and adds one pattern stream per
  matrix.
- Applications create patterns.

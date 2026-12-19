### PdfShading

![Content Structure](ContentView.svg)

#### Purpose

The `PdfShading` unit is the public description of an axial or radial gradient (a PDF shading, ISO 32000-2 §8.7.4): the
SVG `linearGradient` and `radialGradient`, kept as vector content. Its single responsibility is to hold a validated
gradient (geometry, color stops, extension) independent of any document and to produce the objects a document stores for
it: the shading dictionary with its color function, and, for a gradient with stop opacity, the luminosity soft mask that
carries the opacities. The unit includes `PdfGradientStop` (one stop), `PdfShadingKind`, and `PdfShadingOptions` (the
extension of the ends).

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfShading.cs`, `Content/PdfGradientStop.cs`,
`Content/PdfShadingKind.cs`, and `Content/PdfShadingOptions.cs`.

#### Data Model

`PdfShading` is a public sealed class and immutable: `Kind`, `Start` and `End` (`PdfPoint`: the axial points or the
circle centers), `StartRadius` and `EndRadius` (0 for an axial shading), `Stops` (a private array copy, exposed as
`IReadOnlyList<PdfGradientStop>`), `ColorSpace` (the device color space that all stops share), `Options`, and
`HasTransparency` (any stop opacity below 1). The constructor is private; `Axial` and `Radial` are the factories. It is
compared by instance, so the document cache keys shadings by instance.

`PdfGradientStop` is a public sealed record with `Offset`, `Color` (`PdfColor`), and `Opacity` (default 1), validated in
its constructor (offset and opacity are numbers from 0 to 1). `PdfShadingOptions` is a public sealed record with
`ExtendStart` and `ExtendEnd` (both true by default, the SVG spread method `pad`) and a static `Default`.
`PdfShadingKind` is the enumeration `Axial`, `Radial`.

#### Key Methods

**Axial(start, end, stops, options)** and **Radial(startCenter, startRadius, endCenter, endRadius, stops, options)**:
check the coordinates and radii, check the stops (not null, at least two, none null, offsets that do not decrease, one
color space), reject coincident axial points, equal circles, and radii that are both 0, and return a new shading. The
stops are copied.

**ToDictionary()** (internal): the shading dictionary `<</ShadingType 2|3 /ColorSpace /DeviceXxx /Coords [...]
/Function f /Extend [s e]>>`; the function is a direct dictionary.

**CreateFunction()** (internal): splits the input range 0 to 1 into pieces: a constant piece `[0, first offset]` when
the first stop is after 0, a linear piece between each two stops whose offsets differ (equal offsets are a hard edge and
leave no zero-length piece), and a constant piece `[last offset, 1]` when the last stop is before 1. Each piece is an
exponential function (`/FunctionType 2`, `/C0`, `/C1`, `/N 1`). One piece is the function itself; several are a
stitching function (`/FunctionType 3`) with `/Bounds` the interior boundaries (strictly increasing, because no piece has
zero length) and `/Encode [0 1 0 1 ...]`. Where stops share the offset 0 or 1 the part beyond that end takes the color
of the inner stop.

**AlphaMask** (internal, lazy and thread-safe): for a shading with stop opacity, a luminosity `PdfSoftMaskDefinition`
over the bounding box `[-32767 -32767 32767 32767]` (the largest real number PDF/A allows; the mask is in the
coordinate system in effect when it is applied, whose extent is not known) whose group paints, with
`PdfContentBuilder.PaintShading`, a DeviceGray shading with the same kind, geometry, options, and offsets and the stop
opacities as gray levels. Null for an opaque shading. One mask per shading, so a document holds one graphics state, one
group form, and one gray shading for it however often the gradient is painted.

#### Error Handling

`ArgumentNullException` for null stops; `ArgumentOutOfRangeException` for coordinates that are not finite and radii that
are negative or not finite, and for a stop offset or opacity outside 0 to 1; `ArgumentException` for fewer than two
stops, a null stop, decreasing offsets, stops of different color spaces, coincident axial points, and equal or zero
radial circles. Immutable and thread-safe.

#### Dependencies

- **PdfSoftMaskDefinition** — the luminosity mask of the stop opacities.
- **PdfContentBuilder** — `PaintShading`, used by the mask group's callback.
- **ContentWriter** — the device color space names.
- **PdfColor**, **PdfDeviceColorSpace**, **PdfPoint**, and **PdfRectangle** (Foundation) — colors, spaces, points, and
  the mask bounding box.
- **PdfDictionary**, **PdfArray**, **PdfName**, **PdfInteger**, **PdfReal**, **PdfBoolean**, and **PdfObject** (Objects
  subsystem) — the objects written.

#### Callers

- **PdfContentBuilder** — `PaintShading`, `SetFillShading`, and `SetStrokeShading`.
- **ResourceRegistry** (`DocumentResourceCache`) — adds the shading and shading pattern dictionaries once per document.
- Applications create shadings.

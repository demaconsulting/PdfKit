### PdfPath

![Interpretation Structure](InterpretationView.svg)

#### Purpose

The `PdfPath` unit is the path of content interpretation (ISO 32000-2 §8.5): the immutable path in page space that
painting and clipping events carry, its segments, and the internal builder that constructs it from the path
construction operators.

Source files: `src/DemaConsulting.PdfKit.Core/Interpretation/PdfPath.cs`, `PdfPathSegment.cs`,
`PdfPathSegmentKind.cs`, and `PathBuilder.cs`.

#### Data Model

`PdfPath` (public sealed class): `Segments` (a read-only copy), `IsEmpty`, and `Empty`.

`PdfPathSegment` (public readonly record struct): `Kind` (`PdfPathSegmentKind`: `MoveTo`, `LineTo`, `CurveTo`,
`ClosePath`, `Rectangle`) and `Point1` to `Point4` (`(double X, double Y)`); `PointCount` is 1 for moves and lines, 3
for curves (two control points and the end point), 4 for rectangles (corners in operand order), and 0 for closes.

`PathBuilder` (internal sealed class): `_segments`, `_currentPoint`, and `_subpathStart` (both in user space, because
`v`, `y`, and `h` refer to them), with `HasCurrentPoint` and `IsEmpty`.

Invariants: every point of a path is finite (the builder refuses points whose transformation is not); a rectangle is a
closed subpath of its own.

#### Key Methods

**PathBuilder.MoveTo / LineTo / CurveTo / Rectangle (…, transform)**: transform the points with the CTM given by the
caller (content cannot change the CTM inside a path object) and add one segment; `CurveTo` takes a null first control
point for `v` (the current point is used) and the caller passes the end point as the second control point for `y`.
Each returns false — adding nothing — when a point is not finite, and `LineTo`/`CurveTo` also when there is no current
point. `Rectangle` makes its first corner the current point and subpath start.

**PathBuilder.ClosePath()**: adds a close and returns to the subpath start; false without a subpath.

**PathBuilder.Build(close)**: a new `PdfPath` of the segments, after adding a close when asked and the last segment is
not already a close or a rectangle. **Clear()** ends the path.

**PdfPath.GetBounds()**: the box of every point, control points included (so it contains every curve), or null for no
points. **PdfPathSegment.GetPoint(index)**: one of the points the kind uses.

#### Error Handling

`PdfPath` throws `ArgumentNullException` for null segments; `GetPoint` throws `ArgumentOutOfRangeException` for an
index the kind does not use. The builder never throws: it refuses with a false result, and the interpreter reports
the operation.

#### Dependencies

- **PdfMatrix** (Content subsystem) — the transformation.
- **PdfRectangle** (PdfPage unit, Document subsystem) — the bounds.

#### Callers

- **PdfContentInterpreter** — builds paths for painting, clipping, form bounding boxes, and text clips.
- **PdfContentDevice** — path and clip events carry paths.
- Applications — read the segments in their devices.

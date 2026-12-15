### PdfMatrix

![Content Structure](ContentView.svg)

#### Purpose

The `PdfMatrix` unit is the public transformation matrix `[a b c d e f]` of ISO 32000-2 §8.3.4. Its single
responsibility is to represent, create, combine, and apply affine transformations with PDF's row-vector convention, as
the operand of `cm` and `Tm` and the `/Matrix` of a form XObject.

Source file: `src/DemaConsulting.PdfKit.Core/Foundation/PdfMatrix.cs`.

#### Data Model

`PdfMatrix` is a public readonly record struct with the six finite `double` elements `A`, `B`, `C`, `D`, `E`, and `F`,
set by the constructor, which refuses an element that is not finite. It has value equality and no other state. The
default value has all elements zero; `Identity` is `[1 0 0 1 0 0]`.

#### Key Methods

**Translation(tx, ty)**, **Scaling(sx, sy)**: `[1 0 0 1 tx ty]` and `[sx 0 0 sy 0 0]`.

**Rotation(degrees)**: normalizes the angle into 0 to 360; 0, 90, 180, and 270 give exact elements (0, 1, −1),
other angles `cos` and `sin` of the angle in radians; the matrix is `[cos sin −sin cos 0 0]` (counterclockwise).

**Multiply(other)**: the product `this × other`, so that transforming by the product equals transforming by `this`
and then by `other`; `m.Multiply(ctm)` is the matrix in effect after `m cm`.

**Transform(x, y)**: the point `(a·x + c·y + e, b·x + d·y + f)`, as a `PdfPoint`.

**TryInvert(out inverse)**: the inverse `[d/Δ −b/Δ −c/Δ a/Δ (c·f − d·e)/Δ (b·e − a·f)/Δ]` with `Δ = a·d − b·c`; returns
false (and the identity) when `Δ` is zero or not finite, or any element of the inverse is not finite (a determinant that
underflows to zero included), so a degenerate matrix never divides by zero. It maps display space back to page space.

**ToString()**: `[a b c d e f]` in the invariant culture.

#### Error Handling

The constructor and the factories throw `ArgumentOutOfRangeException` for an element or angle that is not finite;
`Multiply` throws it when the product overflows. Immutable and thread-safe.

#### Dependencies

- **PdfPoint** (PdfPage unit, Document subsystem) — the point that `Transform(x, y)` returns.

#### Callers

- **PdfContentBuilder** — `Transform`, `Translate`, `Scale`, `Rotate`, `SetTextMatrix`, and placements.
- **ContentWriter** — writes the six elements as operands.
- **PdfFormXObject** — the form matrix.
- **PdfDocument** (Document subsystem) — the identity as the default form matrix.
- **PdfContentInterpreter**, **TextPositioner**, **PdfGraphicsState**, and the events (Interpretation subsystem) — the
  CTM, text matrices, text rendering matrices, form and glyph matrices, and placements.
- Applications compute transformations and transformed points.

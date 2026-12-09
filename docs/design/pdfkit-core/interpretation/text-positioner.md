### TextPositioner

![Interpretation Structure](InterpretationView.svg)

#### Purpose

The `TextPositioner` unit holds the text matrices of a running content stream and computes the text arithmetic of ISO
32000-2 §9.4. Its single responsibility is exact text positioning, kept apart from the interpreter so that every
formula is checked on its own.

Source file: `src/DemaConsulting.PdfKit.Core/Interpretation/TextPositioner.cs`.

#### Data Model

`TextPositioner` (internal sealed class): `TextMatrix` (Tm) and `LineMatrix` (Tlm), both identity initially. The
matrices are not part of the graphics state (`q` does not save them), so the interpreter keeps one positioner per
running content stream.

#### Key Methods

**Reset()** (`BT`): Tm = Tlm = identity. **SetMatrix(matrix)** (`Tm`): Tm = Tlm = matrix.

**MoveLine(tx, ty)** (`Td`, and `TD` and `T*` after the interpreter sets the leading): Tlm = [1 0 0 1 tx ty] × Tlm,
Tm = Tlm. **Advance(tx, ty)** (after a glyph or a `TJ` number): Tm = [1 0 0 1 tx ty] × Tm; Tlm unchanged. Both return
false and change nothing when an element of the result is not finite.

**GetGlyphDisplacement(width, state, applyWordSpacing, vertical)** (static): horizontal (w0 × Tfs + Tc + Tw) × Th,
vertical w1 × Tfs + Tc + Tw, with Tw only when `applyWordSpacing` (the interpreter sets it for the single-byte code
32) and Th = Tz / 100.

**GetAdjustment(amount, state, vertical)** (static): a `TJ` number n moves by −n / 1000 × Tfs × Th horizontally or
−n / 1000 × Tfs vertically.

**TryGetRenderingMatrix(state, out matrix)**: Trm = [Tfs × Th 0 0 Tfs 0 Trise] × Tm × CTM; false when not finite.

**TryMultiply(first, second, out product)** and **TryCreate(a, b, c, d, e, f, out matrix)** (static): matrix product
(first applied first) and construction that return false instead of throwing when an element is not finite; the
interpreter uses them for `cm`, `Tm`, form matrices, and Type 3 glyph matrices.

#### Error Handling

No method throws: results that are not finite are refused with a false result (the identity is returned as the out
value), and the interpreter reports the operation. Hostile numbers therefore never stop interpretation or poison later
positions.

#### Dependencies

- **PdfMatrix** (Content subsystem) — the matrices.
- **PdfGraphicsState** — the text state parameters (Tfs, Tc, Tw, Tz, Trise) and the CTM.

#### Callers

- **PdfContentInterpreter** — text positioning, glyph advances, `TJ` adjustments, glyph positions, and the matrix
  arithmetic of `cm`, forms, and Type 3 glyphs.

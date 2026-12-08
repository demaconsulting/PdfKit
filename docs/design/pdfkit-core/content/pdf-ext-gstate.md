### PdfExtGState

![Content Structure](ContentView.svg)

#### Purpose

The `PdfExtGState` unit is the public graphics state parameter set for transparency: fill opacity, stroke opacity, and
the blend mode, which content applies with `gs` (ISO 32000-2 §8.4.5 and §11.3.5). Its single responsibility is to hold
checked transparency parameters and produce the parameter dictionary a document stores for them.

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfExtGState.cs` and `Content/PdfBlendMode.cs`.

#### Data Model

`PdfExtGState` is a public sealed record with three optional `init` properties backed by fields: `FillAlpha`
(`double?`, 0 to 1, `/ca`), `StrokeAlpha` (`double?`, 0 to 1, `/CA`), and `BlendMode` (`PdfBlendMode?`, `/BM`). A
property left null is not written, so it keeps the value in effect. Record equality compares the three values, so
equal states share one dictionary in a document.

`PdfBlendMode` is a public enumeration of the 16 blend modes, `Normal`, `Multiply`, `Screen`, `Overlay`, `Darken`,
`Lighten`, `ColorDodge`, `ColorBurn`, `HardLight`, `SoftLight`, `Difference`, `Exclusion`, `Hue`, `Saturation`,
`Color`, and `Luminosity`, whose member names are the PDF names.

#### Key Methods

**FillAlpha / StrokeAlpha (init)**: accept null or a value from 0 to 1.

**BlendMode (init)**: accepts null or a defined value.

**ToDictionary()** (internal): `<</Type /ExtGState>>` plus `/ca` and `/CA` as reals and `/BM` as the mode's name, each
only when set.

#### Error Handling

The `init` accessors throw `ArgumentOutOfRangeException` for an opacity outside 0 to 1 (including NaN) and an undefined
blend mode, so an invalid state never exists. Immutable and thread-safe.

#### Dependencies

- **PdfDictionary**, **PdfName**, and **PdfReal** (Objects subsystem) — the parameter dictionary.

#### Callers

- **PdfContentBuilder** — `SetGraphicsState`.
- **ResourceRegistry** — `DocumentResourceCache.GetGraphicsState` adds the dictionary once per document.
- Applications create states.

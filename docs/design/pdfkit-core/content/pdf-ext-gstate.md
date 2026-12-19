### PdfExtGState

![Content Structure](ContentView.svg)

#### Purpose

The `PdfExtGState` unit is the public graphics state parameter set for transparency: fill opacity, stroke opacity, the
blend mode, and the soft mask, which content applies with `gs` (ISO 32000-2 §8.4.5 and §11.3.5). Its single
responsibility is to hold checked transparency parameters and produce the parameter dictionary a document stores for
them.

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfExtGState.cs` and `Content/PdfBlendMode.cs`.

#### Data Model

`PdfExtGState` is a public sealed record with four optional `init` properties: `FillAlpha`
(`double?`, 0 to 1, `/ca`), `StrokeAlpha` (`double?`, 0 to 1, `/CA`), `BlendMode` (`PdfBlendMode?`, `/BM`), and
`SoftMask` (`PdfSoftMaskDefinition?`, `/SMask`). A property left null is not written, so it keeps the value in effect.
Record equality compares the four values, the soft mask by instance, so equal states that hold the same mask share one
dictionary in a document.

`PdfBlendMode` is a public enumeration of the 16 blend modes, `Normal`, `Multiply`, `Screen`, `Overlay`, `Darken`,
`Lighten`, `ColorDodge`, `ColorBurn`, `HardLight`, `SoftLight`, `Difference`, `Exclusion`, `Hue`, `Saturation`,
`Color`, and `Luminosity`, whose member names are the PDF names.

#### Key Methods

**FillAlpha / StrokeAlpha (init)**: accept null or a value from 0 to 1.

**BlendMode (init)**: accepts null or a defined value.

**ToDictionary(softMask)** (internal): `<</Type /ExtGState>>` plus `/ca` and `/CA` as reals, `/BM` as the mode's name,
and `/SMask` as the value that the resource cache built for `SoftMask` (the name `/None` or a soft-mask dictionary,
see **PdfSoftMaskDefinition**), each only when set. The state does not build the mask itself: drawing the mask group
needs the document, which the document-independent record does not have, so the cache passes the entry in.

#### Error Handling

The `init` accessors throw `ArgumentOutOfRangeException` for an opacity outside 0 to 1 (including NaN) and an undefined
blend mode, so an invalid state never exists. Immutable and thread-safe.

#### Dependencies

- **PdfDictionary**, **PdfName**, and **PdfReal** (Objects subsystem) — the parameter dictionary.
- **PdfSoftMaskDefinition** — the type of `SoftMask`.

#### Callers

- **PdfContentBuilder** — `SetGraphicsState`.
- **ResourceRegistry** — `DocumentResourceCache.GetGraphicsState` adds the dictionary once per document.
- Applications create states.

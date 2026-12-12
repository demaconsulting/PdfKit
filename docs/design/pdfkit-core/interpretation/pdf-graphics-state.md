### PdfGraphicsState

![Interpretation Structure](InterpretationView.svg)

#### Purpose

The `PdfGraphicsState` unit is the device-independent graphics state of content interpretation (ISO 32000-2 §8.4). Its
single responsibility is to hold, immutably, the state every event reports, so that devices need no state tracking of
their own and may keep the state they receive.

Source files: `src/DemaConsulting.PdfKit.Core/Interpretation/PdfGraphicsState.cs`, `PdfColorState.cs`,
`PdfDashPattern.cs`, `PdfSoftMask.cs`, and `PdfSoftMaskSubtype.cs`.

#### Data Model

`PdfGraphicsState` (public sealed record with `init` properties) and its initial values (`Initial`, ISO 32000-2
Tables 51 and 52):

- Transformation: `Transform` (identity).
- Line style: `LineWidth` (1), `LineCap` (butt), `LineJoin` (miter), `MiterLimit` (10), `Dash` (solid).
- Rendering: `RenderingIntent` (`/RelativeColorimetric`), `Flatness` (1).
- Color: `FillColor` and `StrokeColor` (`PdfColorState.Initial`: DeviceGray 0).
- Text state: `CharacterSpacing` (0), `WordSpacing` (0), `HorizontalScaling` (100), `Leading` (0), `Font` (null),
  `FontSize` (0), `FontResourceName` (null), `TextRenderingMode` (fill), `TextRise` (0).
- Transparency: `StrokeAlpha` (1), `FillAlpha` (1), `BlendMode` (`/Normal`), `SoftMask` (null), `SoftMaskInfo` (null),
  `AlphaIsShape` (false), `TextKnockout` (true).
- Overprint and stroke adjustment: `StrokeAdjustment` (false), `StrokeOverprint` (false), `FillOverprint` (false),
  `OverprintMode` (0).
- Parameters: `LastExtGState` (null), the last graphics state parameter dictionary applied.

`IsTextInvisible` is derived: the rendering mode is 3. The text matrices are not part of the state (ISO 32000-2
§9.4.2), and the clipping path is not tracked, only its page-space bounds (`ClipBounds`, null) and whether they are
empty (`IsClipEmpty`, false), described below.

`PdfSoftMask` (public sealed positional record `PdfSoftMask(PdfDictionary Dictionary, PdfMatrix Transform)`):
`Dictionary` (the soft-mask dictionary, the same instance as `PdfGraphicsState.SoftMask`), `Transform` (the CTM when
`gs` set the mask), and the `init` properties `Subtype` (`PdfSoftMaskSubtype`: `Unknown` = 0, `Alpha` = 1,
`Luminosity` = 2), `Group` (`PdfStream?`, the resolved `/G` form), `Backdrop` (`IReadOnlyList<double>?`, `/BC`; null
when absent, malformed, or longer than 32), and `TransferFunction` (`PdfObject?`, the resolved `/TR` as written).
`PdfGraphicsState.SoftMask` is unchanged (the raw dictionary; not obsolete, so code written against `0.1.0-beta.1`
compiles and binds as before); `SoftMaskInfo` is the typed view the interpreter sets with it, and code that sets one
with `with` must set both. Adding the property changes `Equals` and `ToString` of the state, which are not a contract.

`PdfColorState` (public sealed record): `ColorSpaceName` (required `PdfName`), `ColorSpace` (`PdfObject?`, the
resolved space; null when the resources do not define it), `Components` (required `IReadOnlyList<PdfObject>`), the
derived `PatternName` (a trailing name), `Pattern` (`PdfObject?`: the pattern object the interpreter resolved from the
`/Pattern` resources when `scn`/`SCN` named it — a stream for a tiling pattern, a dictionary for a shading pattern —
null otherwise and for every other color operator), `GetValues()` (the numbers), and `Initial` (DeviceGray,
component 0).

`PdfDashPattern` (public sealed record): `Lengths` (a read-only copy), `Phase`, the derived `IsSolid`, and `Solid`;
equality compares the lengths element by element and the phase by bits.

#### Key Methods

The records have no behavior beyond their properties; changes use `with` expressions, which copy the record and share
every unchanged reference. `PdfColorState.ToString()` gives `/DeviceRGB 1 0 0`; `PdfDashPattern.ToString()` gives
`[3 2] 1`.

**Clip bounds.** `ClipBounds` (`PdfRectangle?`, null when nothing clips) and `IsClipEmpty` (false initially) are
ordinary record members, so copy on write, `q`, and `Q` carry them. `WithClip(bounds)` (internal) returns the state with
the bounds intersected: an empty clip stays empty, a null (pathless) clip changes nothing, the first clip must have an
area, and a later one must overlap the current bounds in an area, or the clip becomes empty. `IsOutsideClip(box)` is
true for an empty clip, or when the box lies strictly outside the bounds on some side (touching is inside), so a box is
never reported outside unless nothing of it can be inside the **bounds**. Approximation: the bounds over-cover the clip
path.

#### Error Handling

`PdfDashPattern` throws `ArgumentNullException` for null lengths. The records otherwise accept any value: the
interpreter checks operands before it changes the state.

#### Dependencies

- **PdfMatrix** and the graphics enumerations `PdfLineCap`, `PdfLineJoin`, and `PdfTextRenderingMode` (Content
  subsystem).
- **PdfDocumentFont** (Fonts subsystem) — the current font.
- **PdfObject**, **PdfName**, **PdfDictionary**, and **PdfStream** (Objects subsystem) — colors, blend modes, soft
  masks, their group forms, and parameter dictionaries.

#### Callers

- **PdfContentInterpreter** — creates and changes the state.
- **PdfContentDevice** — every event carries the state.
- **TextPositioner** — reads the text state parameters and the CTM.
- Applications — read the state in their devices.

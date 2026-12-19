### PdfSoftMaskDefinition

![Content Structure](ContentView.svg)

#### Purpose

The `PdfSoftMaskDefinition` unit is the public description of a soft mask for the graphics state: an alpha mask or a
luminosity mask whose mask group is drawn by a content callback, or the mask that clears the mask in effect (ISO
32000-2 §11.6.5.2). Its single responsibility is to hold a mask (kind, bounding box, options, callback) independent of
any document and to produce the objects a document stores for it: the transparency group form of the mask and the
`/SMask` entry of the graphics state. The unit includes `PdfSoftMaskOptions`, the options of a luminosity mask.

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfSoftMaskDefinition.cs` and
`Content/PdfSoftMaskOptions.cs`.

#### Data Model

`PdfSoftMaskDefinition` is a public sealed class and immutable: `Subtype` (`PdfSoftMaskSubtype?`, the existing public
enumeration of the interpreter; null for the clearing mask), `BoundingBox` (`PdfRectangle`, the bounding box of the
group), `Options` (`PdfSoftMaskOptions`), `IsNone`, and a private `Action<PdfContentBuilder>?` callback (null only for
the clearing mask). The constructor is private; `None` is a static singleton and `Alpha` and `Luminosity` are the
factories. It is compared by instance, so the document cache keys the group forms by instance.

`PdfSoftMaskOptions` is a public sealed record with `ColorSpace` (`PdfDeviceColorSpace`, validated on `init`, default
DeviceGray, the group color space of a luminosity mask), `Backdrop` (`PdfColor?`, `/BC`), and a static `Default`.

#### Key Methods

**Alpha(boundingBox, draw)** and **Luminosity(boundingBox, draw, options)**: check that `draw` is not null and the
bounding box has an area, resolve `options` (null means `Default`), and for a luminosity mask check that a backdrop is
in the color space of the group; they return a new definition. Nothing is drawn at creation: the callback runs when a
document first uses the mask.

**CreateGroupForm(resources, content)** (internal): the stream of the group form XObject: `/Type /XObject /Subtype /Form
/BBox` (the bounding box), `/Resources` (the dictionary the stream target collected, always written), and `/Group`
from `PdfTransparencyGroup` with `IsIsolated = true` and `ColorSpace` set for a luminosity mask only. The content is
unfiltered; a save compresses it.

**CreateEntry(group)** (internal): the value of `/SMask`: the name `/None` for the clearing mask, otherwise
`<</Type /Mask /S /Alpha|/Luminosity /G group>>` with `/BC` (the backdrop's components) for a luminosity mask that has
a backdrop. The default backdrop (black) is left out.

**Draw(builder)** (internal): runs the callback on the builder of the group.

#### Error Handling

The factories throw `ArgumentNullException` for a null callback, `ArgumentException` for a bounding box without area or
for a backdrop in another color space than the group, and the `init` accessor of `ColorSpace` throws
`ArgumentOutOfRangeException` for an undefined color space. Exceptions of the callback propagate through the resource
cache (see **ResourceRegistry**), which discards the objects and cache entries the callback added before it failed (the
object numbers they used stay unused). Immutable and thread-safe as far as the callback is.

#### Dependencies

- **PdfTransparencyGroup** (PdfFormXObject unit) — the group attributes dictionary.
- **PdfContentBuilder** — the parameter type of the callback.
- **PdfRectangle**, **PdfColor**, and **PdfDeviceColorSpace** (Foundation) — the bounding box, backdrop, and color
  space.
- **PdfSoftMaskSubtype** (Interpretation subsystem) — the public enumeration of mask kinds, reused for `Subtype`.
- **ContentWriter** — the device color space names, through `PdfTransparencyGroup`.
- **PdfDictionary**, **PdfArray**, **PdfName**, **PdfReal**, **PdfReference**, **PdfStream**, and **PdfObject**
  (Objects subsystem) — the objects written.

#### Callers

- **PdfExtGState** — holds the mask in `SoftMask`.
- **ResourceRegistry** (`DocumentResourceCache`) — draws the group once per document and builds the `/SMask` entry.
- Applications create masks.

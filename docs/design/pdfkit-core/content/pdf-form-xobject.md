### PdfFormXObject

![Content Structure](ContentView.svg)

#### Purpose

The `PdfFormXObject` unit is the public form XObject (ISO 32000-2 §8.10): a self-contained piece of content with its
own resources, drawn once with a content builder and painted by any number of pages and forms of its document. It also
holds the transparency group attributes (§11.6.6) a form may carry.

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfFormXObject.cs` and `Content/PdfTransparencyGroup.cs`.

#### Data Model

`PdfFormXObject` (public sealed class, internal constructor) holds `BoundingBox` (`PdfRectangle`), `Matrix`
(`PdfMatrix`), `Group` (`PdfTransparencyGroup?`), the internal `ResourceCache` of its document (which also identifies
the document), a flag that its content has been begun, and `Reference` (`PdfReference?`, null until finished);
`IsFinished` is `Reference is not null`. A private nested `FormContentTarget` implements `IContentTarget` with the
form's own resource dictionary and a registry created on first use; its `Owner` is the form, which is how the content
builder numbers the marked content of a tagged form per form and exempts it from the untagged-content guard. A form's
tagged content is completed by the StructureWriting subsystem when the document is saved (the form's `/StructParents`
and the `/Stm` and `/Pg` of its marked-content references); the form itself only identifies itself.

`PdfTransparencyGroup` (public sealed record) has `ColorSpace` (`PdfDeviceColorSpace?`, checked on init), `IsIsolated`, and
`IsKnockout`.

#### Key Methods

**BeginContent()**: refuses a second call; returns a `PdfContentBuilder` over the form's target.

**FormContentTarget.WriteContent(content)** → **Store(resources, content)**: builds the dictionary
`/Type /XObject /Subtype /Form /BBox` (from `PdfRectangle.ToPdfArray`), `/Matrix` as six reals unless it is the
identity, `/Resources` (the form's dictionary), and `/Group` (from `PdfTransparencyGroup.ToDictionary`) when set; adds
`PdfStream.Create(content, null, dictionary)` (unfiltered; the save compresses it) through the cache's callback and
stores the reference.

**PdfTransparencyGroup.ToDictionary()** (internal): `<</Type /Group /S /Transparency>>` plus `/CS` (the device color
space name), `/I true`, and `/K true` only when set.

#### Error Handling

`BeginContent` throws `InvalidOperationException` when called twice. The builder refuses drawing an unfinished form
(so a form cannot draw itself) and a form of another document. `ObjectDisposedException` from the cache callback
propagates out of `Finish`, leaving the form unfinished. The constructor throws `ArgumentNullException` for a null
cache; `PdfTransparencyGroup` throws `ArgumentOutOfRangeException` for an undefined color space. Not thread-safe.

#### Dependencies

- **PdfContentBuilder** — the builder of the form's content and the `IContentTarget` contract.
- **ResourceRegistry** — the form's registry and the document cache.
- **ContentWriter** — the color space name of a group.
- **PdfMatrix** — the form matrix.
- **PdfRectangle** (PdfPage unit, Document subsystem) — the bounding box.
- **PdfStream**, **PdfDictionary**, **PdfArray**, **PdfName**, **PdfReal**, **PdfBoolean**, and **PdfReference**
  (Objects subsystem).

#### Callers

- **PdfDocument** (Document subsystem) — `CreateFormXObject`.
- **PdfContentBuilder** — `DrawForm` checks the form's document and reference.
- Applications draw the form's content and paint it.

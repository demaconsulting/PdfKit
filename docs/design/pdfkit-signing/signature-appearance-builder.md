## SignatureAppearanceBuilder

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `SignatureAppearanceBuilder` unit draws the appearance stream of a signature widget: an empty form for an invisible
signature, the default manifestation of an electronic signature (21 CFR 11.50: printed name, date and time, and
meaning), or a caller-drawn appearance. It also provides the public appearance options and the details passed to a
custom drawing.

Source files: `src/DemaConsulting.PdfKit.Signing/PdfSignatureAppearance.cs`, `PdfSignatureAppearanceContext.cs`, and
`SignatureAppearanceBuilder.cs`.

### Data Model

`PdfSignatureAppearance` (public sealed class, init-only): `Rectangle` (page space; required for a new field, null for
an existing one), `Font` (Helvetica), `FontSize` (null to fit; 1 to 72 when set), `ShowBorder` (true), and `Draw`
(`Action<PdfContentBuilder, PdfSignatureAppearanceContext>`, or null).

`PdfSignatureAppearanceContext` (public sealed class, internal constructor): `Width` and `Height` as displayed,
`SignerName`, `SigningTime`, `Reason`, `Location`, and `Certificate`.

Constants: maximum automatic font size 12 points, minimum 4 points, padding 3 points, border width 0.75 points.

### Key Methods

**BuildInvisible(document)**: a form XObject with `/BBox [0 0 0 0]` and empty content.

**Build(document, rectangle, rotation, appearance, context)**: creates a form XObject whose bounding box is
`[0 0 width height]` as displayed (width and height swapped on pages rotated by 90 or 270 degrees) and whose matrix is
the counterclockwise rotation by the page rotation, so the content reads upright: viewers fit the transformed bounding
box into the widget rectangle (ISO 32000-2 §12.5.5). Draws with the callback or the default content and finishes the
form.

**DefaultLines(context)**: "Signed by: name", "Date: yyyy-MM-dd HH:mm:ss zzz" (invariant culture), "Meaning: reason"
and "Location: location" when given.

**FitFontSize(font, lines, width, height)**: the minimum of 12 points, the width available inside the padding divided
by the widest line at size 1, and the height available divided by the number of lines times the line height at size
1 — both scale linearly with the size.

The default content strokes the border inside the bounding box and shows the lines from the top, the first baseline one
ascent below the padding, one line height apart.

### Error Handling

`PdfSigningException` for default text the font cannot encode (naming the text and suggesting an embedded font) and for
an automatic size below 4 points. Exceptions of a custom drawing propagate unchanged.

### Dependencies

- **PdfSigningTypes** — the signing exception.
- PdfKitCore: `PdfDocument.CreateFormXObject`, `PdfFormXObject`, `PdfContentBuilder`, `PdfFont`, `PdfStandardFont`,
  `PdfColor`, `PdfMatrix`, and `PdfRectangle`.

### Callers

- The PdfDocumentSigner unit draws the appearance of every visible or invisible signature.

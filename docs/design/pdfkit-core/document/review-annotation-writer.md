### ReviewAnnotationWriter

![Document Structure](DocumentView.svg)

#### Purpose

The `ReviewAnnotationWriter` unit writes the review annotations that `PdfPage` adds (ISO 32000-2 §12.5.6): notes (text
annotations, also as hidden review-state changes), free text, and the four text markups (highlight, underline,
strikeout, and squiggly underline). It builds the annotation dictionaries with the entries every markup annotation has
(position, text, author, subject, dates, unique name, color, opacity, page, and the annotation replied to), adds the
popup with its back link, draws the appearance streams that make the annotations visible and printable, wraps the text
of free text to its box, and holds the options records that describe an annotation to the page methods, so that no
caller writes dictionary layout, `/QuadPoints`, `/Popup`, or appearance rules. The reader side (`PdfTextAnnotation`,
`PdfFreeTextAnnotation`, `PdfTextMarkupAnnotation`, and the reply and review-state members) is the *PdfAnnotation* unit;
this unit writes what that unit reads back. New in PdfKit, and additive.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `ReviewAnnotationWriter.cs`, `ReviewAppearance.cs`,
`FreeTextAppearance.cs`, `PdfMarkupAnnotationOptions.cs`, `PdfTextAnnotationOptions.cs`,
`PdfFreeTextAnnotationOptions.cs`, and `PdfAnnotationReplyType.cs`. The public methods that
use them (`AddTextAnnotation`, `AddFreeTextAnnotation`, `AddHighlightAnnotation`, `AddUnderlineAnnotation`,
`AddStrikeOutAnnotation`, `AddSquigglyAnnotation`) belong to the *PdfPage* unit (`PdfPage.Review.cs`), and the snapshot
of a new annotation (`PdfAnnotation.ReadAdded`) to the *PdfAnnotation* unit.

#### Data Model

**ReviewAnnotationWriter** (internal sealed class, one instance per annotation): holds the page and the
`PdfMarkupAnnotationOptions` of the annotation, and the instant of its creation (`DateTimeOffset.UtcNow`, used for the
creation date when the options give none). **AddedAnnotation** (internal readonly record struct): the reference and
the position in `/Annots` of an annotation and of its popup (−1 and no reference without one).

**PdfMarkupAnnotationOptions** (public sealed record): `Author`, `Subject`, `CreationDate`, `ModificationDate`, `Name`,
`Color`, `Opacity` (0 to 1, default 1), `InReplyTo`, `ReplyType` (`PdfAnnotationReplyType`: `Reply` or `Group`),
`IncludePopup`, and `PopupRectangle`. **PdfTextAnnotationOptions**: `Markup`, `Icon` (default `Note`), `IsOpen`,
`State`, and `StateModel`. **PdfFreeTextAnnotationOptions**: `Markup`, `Font` (default Helvetica), `FontSize` (12),
`TextColor` (black), `Justification` (left), and `BorderWidth` (1). Each has a static `Default`, `init`-only properties
that check their value (`ArgumentOutOfRangeException`, `ArgumentNullException`, `ArgumentException` for an empty icon),
and, where values depend on one another, an internal `Validate()`. The family options compose
`PdfMarkupAnnotationOptions` in `Markup`, so a property is declared once.

**ReviewAppearance** and **FreeTextAppearance** (internal static classes): stateless. Each appearance is a form XObject
created with `PdfDocument.CreateFormXObject` whose bounding box is the annotation rectangle and drawn in page space
with a `PdfContentBuilder`, so no matrix is needed and the viewer maps the box onto the rectangle one to one.

Invariants: every annotation written has `/Type /Annot`, `/Subtype`, `/Rect`, `/F` with the print flag, `/NM`, `/M`,
`/CreationDate`, `/P` (when the page is an indirect object), and `/AP << /N … >>`; a reply has `/IRT` and `/RT` of an
annotation that is an indirect object listed in the page's `/Annots`; a popup has `/Parent` and follows its parent in
`/Annots`.

#### Key Methods

**CreateMarkup(subtype, rectangle, contents, flags, defaultColor)**: writes the common entries. The creation date is the
option or the creation instant of the writer; the modification date is its option or the creation date; the name is its
option or a new GUID; the dates are written with `PdfDate.Format` (whole seconds) as text strings. `/C` holds the
components of the color of the options, else of the default color of the type (none when both are null, as for free
text, whose color is its background); `/CA` is written only below 1. `/T`, `/Subj`, and `/Contents` are written when not
null (`PdfString.FromText`). A reply is checked here, before any object is added: the annotation to reply to must have
an object identifier and be listed in the page's `/Annots` (`ArgumentException`), and `/IRT` and `/RT` (`R` or `Group`)
are written.

**Append(annotation, appearance, rectangle, isOpen)**: puts the reference of the appearance form in `/AP /N`, adds the
annotation and appends it to the page (`PdfPage.AppendAnnotation`). When the options ask for a popup (`IncludePopup` or
a `PopupRectangle`), the popup annotation is added after it: `/Subtype /Popup`, the given rectangle or a default one of
200 by 100 points to the right of the annotation with its top edge aligned, `/Parent`, and `/Open` as the annotation's
state; the annotation gets `/Popup`.

**ReviewAppearance.CreateIcon(document, rectangle, icon, fill, opacity)**: draws the icon in a 20 by 20 unit box scaled
to the smaller side of the rectangle and centered (`q`, `cm` translation and scale, the fill color, black stroke of
width 1): for `Comment` a rounded rectangle with a tail and two text lines, for every other name (`Note`, `Help`, `Key`,
and so on) a page with a folded corner and three text lines. An opacity below 1 sets an `/ExtGState` with `ca` and `CA`.

**ReviewAppearance.CreateMarkup(document, subtype, quadrilaterals, bounds, color, opacity)**: the form's box is the
bounds of the quadrilaterals. A highlight fills each quadrilateral (`m l l l h f`) under a graphics state with the blend
mode Multiply and the opacity (`BM`, `ca`, `CA`), so the text below stays readable. The other kinds stroke with the
color and a line width of a fourteenth of the height of the quadrilateral, between 0.5 and 1.5 points, along the
quadrilateral's own axes (the bottom and top edges are interpolated, so rotated and skewed areas work): an underline at
12 % of the height above the bottom edge, a strikeout at 45 %, and a squiggly underline as a zigzag at 10 % with an
amplitude of a tenth of the height (at most 1.5 points) and a peak every 2 points. A quadrilateral without a height or a
length draws nothing for a squiggly underline.

**FreeTextAppearance.Create(document, rectangle, contents, options)**: fills the rectangle with the background color of
the options when it has one, strokes the border inset by half its width with the text color, and, when the rectangle is
larger than twice the border plus the 2 point margin and the text is not empty, draws the text: a clip to the area
inside the border and margin, `BT`, the font and size, and one `Td` and `Tj` per line, the first baseline one ascent
(`Metrics.Ascent`) below the top of the area and the following ones a line height (`PdfFont.GetLineHeight`) lower. Each
line starts at the left edge, or centered or at the right edge by the justification (an offset that is never negative,
so a line wider than the area starts at the left edge and the clip cuts it).

**FreeTextAppearance.Wrap(font, fontSize, text, width)**: ends a line at a line feed, a carriage return, or a carriage
return and line feed; within a paragraph it adds words (split at spaces, empty entries dropped, so runs of spaces
collapse) while the measured width (`PdfFont.MeasureWidth`) fits; a word that does not fit starts the next line; a word
wider than the line is broken between characters (Unicode scalar values) at the width. An empty paragraph is an empty
line.

**PdfAnnotation.ReadAdded(page, added, inReplyTo)** (in the *PdfAnnotation* unit): reads only the new entries of
`/Annots` (one for the annotation and one for its popup) with the reader of `PdfAnnotation.ReadPage` (`ReadEntry`), so
adding many annotations stays linear, sets `InReplyTo` to the given annotation and `Popup` (with the popup's parent) to
the new popup, and throws `InvalidOperationException` when the new entry cannot be read. The `Replies` of the annotation
replied to are not changed: the snapshot is the one of the time it was read, and a page read again has them.

#### Error Handling

`ArgumentException` from `CreateMarkup` for a reply to an annotation without an identifier or not on the page, from
`PdfMarkupAnnotationOptions.Validate` for a group without a target, and from `PdfTextAnnotationOptions.Validate` for a
state without an annotation to reply to, a state that is not a state of its model (`Review`: `None`, `Accepted`,
`Rejected`, `Cancelled`, `Completed`; `Marked`: `Marked`, `Unmarked`), and a model without a state. The values of the
options are refused when they are set. `ObjectDisposedException` from the document's objects once it is disposed.
The page methods check their own arguments before this unit is used (see *PdfPage*).

**Approximations (the contract).** The generated appearances are simple: no shaping or hyphenation, no rich text
(`/RC`), no callouts, and two icon shapes. The default appearance string names the font `F1`, as the appearance stream
does, and the interactive form's default resources are not changed, so a viewer that edits the text may substitute its
own font. A highlight uses transparency, which PDF/A-1 does not allow. A state change is hidden, which PDF/A does not
allow. The snapshot returned for a new annotation does not list replies added later. Not thread-safe, like the page.

#### Dependencies

- **PdfPage** — the page's dictionary, resolver, object identifier, and `AppendAnnotation`; **PdfDocument** —
  `CreateFormXObject` for the appearance forms; **ChangeTracker** — adds the annotation objects (through the page).
- **PdfContentBuilder**, **PdfFormXObject**, **PdfExtGState**, **PdfBlendMode** (Content subsystem) — draw the
  appearance streams; **PdfFont**, **PdfStandardFont**, **PdfEmbeddedFont** (Fonts) — the text of free text and its
  measurement; **PdfColor**, **PdfRectangle**, **PdfQuadrilateral**, **PdfPoint** (Foundation).
- **PdfDate** — the date strings; **PdfAnnotation** — the typed snapshots, `ReadEntry` and the subclasses
  (`PdfTextAnnotation`, `PdfFreeTextAnnotation`, `PdfTextMarkupAnnotation`, `PdfPopupAnnotation`).
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfInteger`, `PdfReal`, `PdfBoolean`,
  `PdfReference`.

#### Callers

- **PdfPage** — the six `Add...Annotation` members.
- Applications — create the options records and pass them to the page methods; a tagged document attaches the returned
  annotations with `PdfStructureElementBuilder.AddAnnotation`.

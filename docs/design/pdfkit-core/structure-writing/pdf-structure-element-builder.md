### PdfStructureElementBuilder

![StructureWriting Structure](StructureWritingView.svg)

#### Purpose

The `PdfStructureElementBuilder` unit is one structure element being written to a tagged PDF: its type, text
properties, attributes, classes, and kids (child elements, tagged content, and annotations). It is created by
`PdfStructureBuilder`, which adds the element's `/StructElem` dictionary to the document and as the next kid of its
parent at once. The element stays *open* until `End` (or `Dispose`), which may happen pages later: a table element can
stay open while its rows are tagged on several pages. Properties and attributes are written to the dictionary as they
are set and can change until the document is saved, also after `End`. The unit records what the caller says and keeps
the bookkeeping of open and ended elements; it infers no structure and does not check that element types form a
sensible hierarchy. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStructureElementBuilder.cs`.

#### Data Model

A public sealed class that implements `IDisposable`; not thread-safe, like its document. State: the builder that
created it, the element's dictionary and reference, an attribute dictionary per attribute owner (in the order the
owners were first set), the class names (in the order they were added), the kids array (created with the first kid),
the number of child elements still open, the identifier, and the page of its own integer kids (`/Pg`).

Public properties: `Parent` (null for a child of the structure tree root), `Type` (the structure type as written: a
standard type name or the name of a custom type), `StandardType` (its own type, or the type the role map maps it to),
`IsOpen`, and `ObjectId`; and the text properties `Title` (`/T`), `Language` (`/Lang`), `AlternateDescription`
(`/Alt`), `ActualText`, and `Expansion` (`/E`), each written as a text string and removed by null, and `Id` (`/ID`).
Internal members give `PdfStructureBuilder` and `PdfContentBuilder` the reference, the dictionary, the builder, the
page of the kids, and `AddKid`.

#### Key Methods

**BeginChild(type)** and **BeginChild(customType, mapsTo)**: begin a child element of a standard type or of a custom
type through the builder, as the next kid of this element.

**End** and **Dispose**: end the element so that it gets no more kids; ending again does nothing, and `Dispose` is
`End`. Ending reports to the parent and the builder, which counts the open elements a save checks.

**AddClass(className)**: adds a class (`/C`, a name for one class and an array for several) that must be defined with
`DefineClass`.

**SetAttribute(owner, key, value)**: sets an attribute for an attribute owner. One attribute dictionary (`/O` names the
owner) is kept per owner; the element's `/A` is that dictionary, or an array of them when several owners are used. A
value that is set again replaces the old one. The typed members call it with the standard owners: the properties
**BoundingBox** (`/BBox`) and **Placement** (`/Placement`) for `Layout`, **TableScope** (`/Scope`) and **TableSummary**
(`/Summary`) for `Table`, and **ListNumbering** (`/ListNumbering`) for `List` (each reads back the value last set;
`null` removes the attribute and an owner dictionary left empty; an undefined enumeration value throws
`ArgumentOutOfRangeException`), and the methods **SetCellSpan** (`/RowSpan` and `/ColSpan`, a span of 1 not written and
an earlier value removed) and **SetTableHeaders** (`/Headers`, the identifiers of header cells) for `Table`; the
multi-argument changes stay methods.

**AddAnnotation(page, annotation)**: adds an annotation of a page, given as a reference or as a `PdfAnnotation` read
from the page, by way of the builder: the element gets an object reference kid (`/OBJR` with `/Pg` and `/Obj`) and the
annotation a `/StructParent` key that leads back to the element through the parent tree.

**AddKid(kid)** (internal): appends a marked-content identifier, a marked-content or object reference dictionary, or an
element reference to the kids, in the order attached, which is the logical reading order.

#### Error Handling

Invalid arguments throw `ArgumentNullException` (a null owner, key, value, list, identifier, summary, page, or
annotation), `ArgumentException` (the owner entry `/O` as an attribute key, a class name that is empty or already added,
an annotation reference that does not lead to a dictionary or is not in the page's `/Annots`, an annotation that is not
an indirect object, a custom type that is empty or a standard type name, and an identifier another element already has),
and `ArgumentOutOfRangeException` (an enumeration value or a type that is not defined, a span below 1).
`InvalidOperationException` is thrown for a state that cannot work: a child, kid, or annotation added to an ended
element, ending an element while a child is still open, a class that the class map does not define, an annotation that
already belongs to the structure, a page of another document, a custom type the role map maps elsewhere, and an
identifier set while an existing ID tree that the builder did not write is present.

#### Dependencies

- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfInteger`, `PdfReference`.
- **PdfStructureBuilder** — creates the element, registers identifiers, checks classes, adds annotations, and counts
  the open elements.
- **Document subsystem** — `PdfPage` and `PdfAnnotation` for the annotation overloads.

#### Callers

- **PdfStructureBuilder** — creates every element.
- **PdfContentBuilder** (Content subsystem) — `Tag` attaches content as kids of an element.

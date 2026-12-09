### PdfStructureAttribute

![Structure Structure](StructureView.svg)

#### Purpose

The `PdfStructureAttribute` unit gives structure elements their attributes (ISO 32000-2 §14.7.6): the attribute
objects of the element (`/A`) and of its attribute classes (`/C` through the root's `/ClassMap`), the lookup of an
attribute with own attributes taking precedence, and the standard table, list, and layout attributes with their
defaults, which conversion needs for table spans and headers and list numbering.

Source files: `src/DemaConsulting.PdfKit.Core/Structure/PdfStructureAttribute.cs` and `StructureAttributeReader.cs`
(with `StructureClass`).

#### Data Model

`PdfStructureAttribute` (public sealed class, internal constructor): `Owner` (`/O`, or null), `Namespace` (the `/NS`
of an `/NSO` object), `Dictionary` (a stream's dictionary for a stream object), `Revision` (the integer after the
object in `/A`; 0 when absent and for class attributes, whose revisions belong to each element's class reference),
`ClassName` (null for own attributes), and the resolver for `Get`.

`StructureClass` (internal sealed class): the class name, its attribute objects in order, and an index from (owner,
standard key) to the first attribute object of that owner defining the key, built once by looking up each of the 8
standard attributes in each attribute object (a fixed cost per object, however many keys it has). Other keys are found
by scanning the attribute objects in order.

`StructureAttributeReader` (internal static class): stateless; the names of the standard attributes (`StandardKeys`,
which classes index) and their default values (`/None` and `/Inline`), and the valid scopes (`/Row`, `/Column`,
`/Both`).

#### Key Methods

**Get(key)**: the attribute's value, resolved tolerantly; null when absent.

**StructureAttributeReader.Read(element, reader)**:

1. `/A`: a dictionary or stream is one object; an array is read entry by entry, each entry costing one node, an
   object followed by a non-negative integer taking it as its revision; other entries are `InvalidAttribute` issues.
2. `/C`: a name or an array, each entry costing one node; names are kept as written (revisions dropped) and each class
   the class map defines is attached once, at its first name (read once through the tree reader's cache); other entries
   are `InvalidAttribute` issues.
3. When the element has own attributes or classes, the standard attributes are read with `GetAttribute`: `/Table`
   `/RowSpan` and `/ColSpan` (integers of at least 1, else 1), `/Headers` (an array of strings, read once per array
   object through the tree reader's `ReadHeaders`, each entry costing one node before it is resolved; other entries
   dropped; when the budget runs out part way, the identifiers read so far are kept and cached, and the walk ends),
   `/Scope` (`/Row`, `/Column`, or `/Both`), `/Summary` (a string); `/List` `/ListNumbering` (a name, else `/None`);
   `/Layout` `/Placement` (a name, else `/Inline`) and `/BBox` (four numbers). Every malformed value falls back to its
   default and one `InvalidAttribute` issue names them all.

Returns false when the node budget ran out (in `/A`, `/C`, or `/Headers`), which ends the walk.

**ReadClass(name, value, reader)**: reads a class map value like `/A`, each entry costing one node during the walk,
with revision 0; null when it has no attribute object. Charging matters because many classes may name one huge array:
each class is read once, but distinct classes would otherwise multiply the array's length.

#### Error Handling

Never throws for malformed attributes: entries that are not attribute objects or class names are skipped and
reported, malformed standard values use their defaults and are reported once per element, and values that cannot be
loaded are absent. `Get` throws `ArgumentNullException` for a null key; `ObjectDisposedException` propagates.

Work is bounded by the tree's node limit: own attribute objects, class names, class attribute objects, and `/Headers`
identifier entries (once per array object) each cost a node, classes are read once and attached once per element, and
the class index costs a fixed amount per attribute object, so neither shared arrays nor repeated class names nor
attribute objects with many keys nor long header arrays multiply the work. The other standard attributes are single
values (`/BBox` must have exactly four entries).

#### Dependencies

- **PdfStructureElement** — the element whose lists and typed values it fills.
- **PdfStructureTree** — the tree reader's node budget, issues, resolution, class cache, text and header caches.
- **StructureRoleMap** — the namespace of `/NSO` attribute objects.
- **PdfPage** (Document subsystem; `PdfRectangle` for `/BBox`), **NameTreeReader**, and the **Objects subsystem**.

#### Callers

- **PdfStructureTree** — reads each element's attributes and the classes during the walk; `GetClassAttributes`.
- **PdfStructureElement** — `GetAttribute` and `Attributes`.
- Applications.

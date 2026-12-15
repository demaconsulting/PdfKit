### PdfStructureElement

![Structure Structure](StructureView.svg)

#### Purpose

The `PdfStructureElement` unit is the vocabulary of a read structure tree: the structure element with its kids, types,
properties, inherited values, and attributes, and the two kinds of content kids, marked-content references and object
references. Consumers walk these nodes to convert a document by its logical structure.

Source files: `src/DemaConsulting.PdfKit.Core/Structure/PdfStructureNode.cs`, `PdfStructureElement.cs`,
`PdfMarkedContentReference.cs`, and `PdfObjectReference.cs`.

#### Data Model

`PdfStructureNode` (public abstract class with a private protected constructor): `Parent` (null for kids of the root),
`IndexInParent` (the position among the parent's kids, or among the root's elements), `Page` (own `/Pg` else
inherited; null when none), and the internal `PageIndex` (-1 without a page).

`PdfStructureElement` (public sealed class, internal constructor): `Dictionary`, `ObjectId` (null for a direct
dictionary), `Type` (`/S`, or `/NonStruct`), `StandardType`, `HeadingLevel` (derived from the standard type),
`Namespace`, `Depth` (1 for the root's kids), `Kids` (a read-only view of the list filled while reading),
`EnumerateElements()` (a method that lists the kids that are elements; it allocates nothing until it is enumerated),
`Id` (`PdfString`), `Title`, `Language`, `EffectiveLanguage`, `AlternateDescription`, `ActualText`, `Expansion`,
`Classes`, `Attributes` (a read-only view over the own attribute list and the classes' shared lists, never copied), and
the typed attributes `RowSpan` and `ColSpan` (1), `TableHeaders` (empty), `TableScope`, `TableSummary`, `ListNumbering`
(`/None`), `Placement` (`/Inline`), and `BoundingBox`. The internal lists of kids, own attributes, and classes are
filled by the readers of the `PdfStructureTree` and `PdfStructureAttribute` units; the typed values are set by the
attribute reader. Invariants: `Depth` is the parent's plus one; every kid's `Parent` is the element and `IndexInParent`
its position.

`PdfMarkedContentReference` (public sealed class): `Mcid` (at least 0), `Dictionary` (null for an integer kid),
`Stream`, `StreamId`, `StreamOwner`, and `IsInPageContent` (no stream).

`PdfObjectReference` (public sealed class): `Dictionary`, `ObjectId` (null when `/Obj` is direct), and `Object`.

#### Key Methods

**GetAttribute(owner, key)**: searches the element's own attribute objects in order for one of the owner that defines
the key, then each class in order through its (owner, key) index; returns the first value, resolved tolerantly. Costs
the number of own objects and classes, both charged to the read's node budget.

**Attributes**: a view whose count is the own count plus the classes' counts and whose indexer finds the segment of an
index; enumeration concatenates the segments.

**ToString()**: the type, the standard type, and the identifier (`/Heading1 (H1) 12 0 R`); `MCID 3`, `MCID 2 in 110 0
R`, and `OBJR 120 0 R` for the references.

#### Error Handling

The nodes are built from validated values and never throw for document content. `GetAttribute` throws
`ArgumentNullException` for null arguments and resolves values tolerantly (an object that cannot be loaded is null);
`ObjectDisposedException` propagates. Immutable after the read; `GetAttribute` follows the document's thread-safety
rules.

#### Dependencies

- **PdfStructureAttribute** — the attribute objects and shared classes the element holds.
- **StructureRoleMap** — the heading level of the standard type, and the namespace type.
- **PdfPage** (Document subsystem) and the **Objects subsystem**.

#### Callers

- **PdfStructureTree** — creates the nodes.
- **PdfStructureAttribute** — fills the attributes and typed values.
- **PdfStructureContent** and **PdfLogicalStructure** — walk the nodes.
- Applications.

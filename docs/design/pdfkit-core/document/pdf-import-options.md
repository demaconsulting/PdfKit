### PdfImportOptions

![Document Structure](DocumentView.svg)

#### Purpose

The public `PdfImportOptions` unit holds the choices that control which document-level features travel with pages
imported from another document: the outline items that lead to the pages, the form fields whose widgets are on them,
the logical structure of their tagged content, and the document information. The pages and everything they draw are
always copied; the options decide only what else of the source is carried to the target for them. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/PdfImportOptions.cs`.

#### Data Model

A sealed class of init-only properties, immutable once initialized and safe to share between threads:

- `Default` (static): the shared instance with every default value, used by an import without options.
- `ImportOutlines` (default true): append the source's outline items that lead to imported pages.
- `OutlineTitle` (default null): the title of one new outline item that holds the imported items, or null to append
  them under the target's outline root.
- `ImportFormFields` (default true): add the form fields whose widgets are on imported pages to the target's form.
- `ImportStructure` (default true): add the logical structure of the tagged content of imported pages to the target's
  structure tree.
- `StructureWrapper` (default null): the `PdfStandardStructureType` of one new element that holds the imported
  elements, or null to add them under the structure tree root; an undefined value is refused.
- `InsertIndex` (default null): the position of the first imported page, or null to append; a negative value is refused.
- `CopyDocumentInfo` (default false): let a target without descriptive document information take the source's.

`OutlineTitle` applies only with `ImportOutlines`, and `StructureWrapper` only with `ImportStructure`. The rules that
the options select (what happens to dead outline items, name collisions of fields, signature fields, role map
conflicts) are documented on the properties and implemented by *PageFeatureEditor*.

#### Key Methods

N/A - the unit holds data only. The properties are plain initializers; `Default` is created once by a static
initializer.

#### Error Handling

N/A - the options validate only what a single property can decide: `StructureWrapper` and `InsertIndex` refuse a value
that is not defined or negative with `ArgumentOutOfRangeException` when they are initialized. Every other combination is
meaningful, and a null `OutlineTitle` or `StructureWrapper` selects the placement without a group item.

#### Dependencies

- **PdfStandardStructureType** — the type of the structure wrapper (*StructureWriting* subsystem).

#### Callers

- **PdfDocument** — `ImportPages` and `AppendDocument`, which take the options (null means `Default`) and read
  `InsertIndex` for the position.
- **PageFeatureEditor** — reads the options to decide which features to import.

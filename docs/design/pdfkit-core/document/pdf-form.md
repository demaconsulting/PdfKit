### PdfForm

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfForm` unit reads the interactive form (AcroForm, ISO 32000-2 §12.7) of a document from the catalog's
`/AcroForm` into a snapshot: the field tree with its full names, types, flags, and inherited attributes; the values of
text, choice, and button fields; the widgets that show the fields on pages; and the form's own entries. A form holds
text that page content does not: what people typed and chose. An application that extracts, converts, or reviews a
filled-in document needs the values, the export values of check boxes and radio buttons, and every selection of a
multiple selection list, and it must get them from damaged and hostile files without the read failing or growing
without bound. The unit exists so that every consumer shares one reading of the field tree, one set of inheritance and
button-state rules, and one set of bounds.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfForm.cs` (the snapshot, the lookups, the widget page
lookup, and the issue list), `PdfForm.Reader.cs` (the bounded, cycle-safe walk, the inheritance, and the value, option,
and button-state decoding), `PdfFormField.cs`, `PdfFormWidget.cs`, `PdfFormChoiceOption.cs`, `PdfFormFieldType.cs`, and
`PdfFormFieldFlags.cs`. `PdfDocument.Form.cs` (the lazy property) belongs to the `PdfDocument` unit. The issue kind
`FormDefect` and its factory (`IssueFactory.CreateFormDefect`) belong to the `Foundation` folder, which holds the issue
model. The signing library keeps its own `SignatureFieldReader`, which needs the raw signature dictionaries and the
field lock and DocMDP rules and has security-relevant bounds pinned by its own tests; `PdfFormField.Dictionary` and
`ObjectId` (and the widget's) are public so that the two readings can be joined, and a later refactor stays possible.

#### Data Model

- **PdfForm** (public sealed partial class, private constructor, created by `Read` or `CreateAbsent`): `Dictionary`,
  `IsPresent` (false for the form of a document without `/AcroForm`, which has an empty dictionary, no fields, and no
  issues), `Fields` (every
  node depth first), `RootFields`, `TerminalFields`, `NeedAppearances`, `DefaultAppearance`, `Quadding`,
  `DefaultResources`, `SignatureFlags`, `FilledFieldCount`, `SignedFieldCount`, `IsTruncated`, `Issues` (a snapshot of a
  lock-guarded list), `FindField`, and `FindWidget`. Private state: the document (the resolver), the widgets by object
  identifier, the lazily built field-by-name table and annotation-to-page table (under a lock), the issue list with a
  message set, and the decoding caches of the reader.
- **PdfFormField**: `FullName` (built on first use from the walked parents), `PartialName`, `FieldType`,
  `RawFieldType`, `Flags`, `Parent`, `Children`, `IsTerminal`, `ObjectId`, `Dictionary`, `RawValue`, `Value`,
  `SelectedValues`, `SelectedDisplayValues`, `Options`, `HasValue`, `IsChecked`, `ExportValue`, `RawDefaultValue`,
  `DefaultValue`, `AlternateName`, `MappingName`, `MaxLength`, `DefaultAppearance`, `Quadding`, and `Widgets`. The
  reader fills the children and widgets while it walks and calls `Complete` once to derive the button state and the
  value summary.
- **PdfFormWidget**: `Field`, `Dictionary`, `ObjectId`, `Rectangle` (null when invalid), `Flags`, `AppearanceState`,
  `OnState`, `IsChecked`, `ExportValue`, the three captions, and the lazily resolved `PageIndex`, `DisplayRectangle`,
  and `GetAnnotation()`.
- **PdfFormChoiceOption** (record struct): `ExportValue`, `DisplayValue`. **PdfFormFieldType**: `Unknown`,
  `PushButton`, `CheckBox`, `RadioButton`, `Text`, `ComboBox`, `ListBox`, `Signature`. **PdfFormFieldFlags** (`uint`
  flags): the bits of ISO 32000-2 Tables 226 to 234 at their positions; `RichText` and `RadiosInUnison` share a bit.
- Bounds (internal constants): a depth of 64 fields, 10,000 fields, 1,000 widgets per field, 200,000 `/Fields` and
  `/Kids` entries examined in all, 10,000 options or selected values, 1 MiB of text per value (also the largest decoded
  value stream), 1,024 characters per partial name and 4,096 per full name, 1,000,000 page annotation entries searched
  for the pages of widgets, and 100 defect issues.

Invariants: a node dictionary appears at most once among the fields and widgets; `Parent` and `Children` agree;
every widget belongs to the field that lists it; a terminal field's `Children` is empty.

#### Key Methods

**Read(catalog, document)** (internal): resolves `/AcroForm` tolerantly; a dictionary gives a new `PdfForm`, anything
else the absent form of **CreateAbsent(document)** (internal; `IsPresent` false, nothing read). The constructor reads
the form's own entries first (the fields inherit the default appearance and quadding from them), then walks the tree,
then counts.

**ReadFieldTree**: iterative, with a stack of frames, each holding a `/Fields` or `/Kids` array and the position in it,
so depth costs no call stack and a huge array is neither copied nor queued whole. Every entry examined counts against
200,000. An entry must resolve to a dictionary and be new (a set of dictionary instances; the document yields one
instance per object), so a cycle, a repeated root, a self-referencing field, and a kid shared by two parents end at the
second visit with a `FormDefect` issue and the later occurrence skipped. A kid of a field that has no `/T` and no
`/Kids` is a **widget** of that field; any other kid, and every entry of `/Fields`, is a **field**. A field without kids
that is itself a widget annotation (`/Subtype /Widget` or a `/Rect`) is a merged field and widget: its one widget is its
own dictionary. Depth, field count, and widgets per field are bounds that cut the walk with a `LimitReached` issue. The
parent of a field is the field whose array listed it, never its `/Parent` entry.

**CreateField**: computes the inherited attributes by passing the nearest raw entry down the frames (`/FT`, `/Ff`, `/V`,
`/DV`, `/DA`, `/Q`, `/Opt`, `/MaxLen`; an entry of the field, even a zero, overrides; the null object counts as
absent), classifies the type, and decodes by type. The default appearance and quadding fall back to the form's; a
quadding outside 0 to 2 is ignored.

**Classify**: `Btn` is a push button when the push flag is set (which wins), a radio button with the radio flag, a check
box otherwise; `Tx` is text; `Ch` is a combo box with the combo flag, a list box otherwise; `Sig` is a signature; any
other or missing type is `Unknown`, with the raw name kept.

**Values**: a text value is a string (`PdfString.ToText`, PDFDocEncoding or UTF-16), a name, or a stream decoded within
1 MiB (rich text); anything else is reported and ignored. The decoded text, and the text of a name (also a button
state), is cut to 1 MiB of characters. Results are cached by the instance of the raw value, so 10,000 fields that
inherit one large value decode it once. A choice field's value is a string or an array of strings (`SelectedValues`, in
order; at most 10,000 elements); `SelectedDisplayValues` maps each export value through the options and keeps a value
the options do not list. `/Opt` entries are a string (export and display) or an array of the export value and the
display text; other entries are skipped and reported; the parsed list is cached by the array instance.

**Button states** (ISO 32000-2 §12.7.5.2.3 and §12.7.5.2.4). A widget's `OnState` is the first key of its `/AP /N`
(then `/D`) dictionary other than `Off` (the keys are distinct, so this looks at most two). A widget is **checked**
when its `/AS` is a name other than `Off`; without `/AS` it follows the field's value: checked when the value is a state
other than `Off` and the widget's on-state equals it (a widget without appearances: when it is the field's only
widget). The **export value** of a checked widget is its state (its `/AS`, else its on-state, else the field's value),
mapped by `MapExportValue`: a state name that is a decimal number `n` reads as entry `n` of the field's `/Opt` when
there is one, any other name stands for itself. A field's value is a name (or a string); the field is **checked** when
that value is not `Off`, and, when it has no value, when one of its widgets is checked; its `ExportValue` is the mapped
value, else the export value of its first checked widget. `Value` of a button is its `ExportValue`.

**Widgets**: the rectangle is read with `PdfRectangle.TryRead` (normalized); `Flags` is `/F` as `PdfAnnotationFlags`;
the captions come from `/MK`. `PageIndex` is resolved on first use: `/P` through `PdfDocument.FindPageIndex`, else one
scan of the pages' `/Annots` arrays shared by all widgets (a map from annotation dictionary to page index, within
1,000,000 entries), else null. `DisplayRectangle` maps the rectangle with the page's display transformation;
`GetAnnotation` finds the widget's dictionary among `page.GetAnnotations()`.

**Counts**: `FilledFieldCount` counts the terminal fields other than push buttons and signature fields that have a
value; `SignedFieldCount` the terminal signature fields whose value is a dictionary.

#### Error Handling

Malformed data never throws: entries that cannot be used are skipped and reported as `PdfIssue` values of kind
`FormDefect` (a missing or non-array `/Fields`, an entry that is not a dictionary or cannot be loaded, a node listed
twice, a `/Kids` or `/Opt` entry that is not an array, an option or value of the wrong type, a value stream that cannot
be decoded), and every limit that cuts the read short is reported as `LimitReached` with the `LimitName`
`FormFieldDepth`, `FormFields`, `FormEntries`, `FormWidgets`, `FormOptions`, `FormValueLength`, `FormNameLength`,
`FormFullNameLength` (a full name longer than 4,096 characters is cut, and fields that share the cut name are found as
the first of them), or `FormAnnotationScan`, with `IsTruncated` set. `NameTreeReader.TryResolve` turns `PdfException`
into absence; `ObjectDisposedException` propagates (`PdfDocument.Form`, `PageIndex`, `DisplayRectangle`, and
`GetAnnotation` throw it once the document is disposed). Each distinct message is recorded once; at most 100 defects are
kept, followed by one that says later ones are not recorded, while limit issues are always kept (there are few distinct
ones), so a truncated form always says why. The issue list is guarded by a lock because a page lookup can append to it;
the rest of the snapshot is fixed once the form is read, so the form is snapshot-safe and not immutable: every member
may be used from several threads, and `Issues` may grow after the first read.

**Approximations (the contract).** The selection indexes (`/I`) are ignored (the value takes precedence); XFA data and
JavaScript are not read; appearances are not interpreted; names and values longer than the bounds are cut; the snapshot
does not follow later edits of the catalog; a radio button group whose widgets are named fields with their own `/T` is
read as separate fields that inherit the type and flags.

#### Dependencies

- **NameTreeReader** — the shared tolerant resolution.
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfStream` (value decoding),
  `PdfInteger`, `PdfBoolean`, `PdfReference`, `PdfObjectId`, `IPdfObjectResolver`; **PdfException** — the damage it
  tolerates.
- **PdfPage**, **PdfRectangle**, **PdfDisplayRectangle**, **PdfQuadrilateral**, and **PdfAnnotation** — widget pages,
  rectangles, and annotations; **PdfDocument** — `FindPageIndex` and `Pages`.
- **PdfIssue**, `PdfIssueKind`, and `IssueFactory` (the `Foundation` folder, which holds the issue model and the
  construction shared with the Extraction subsystem).

#### Callers

- **PdfDocument** — `Form` reads it on first access.
- Applications — list the fields and read their values.

---
name: API Design
description: Follow these standards when adding or changing the public API of the PdfKit libraries.
globs: ["src/DemaConsulting.PdfKit.Core/**/*.cs", "src/DemaConsulting.PdfKit.Layout/**/*.cs", "src/DemaConsulting.PdfKit.Signing/**/*.cs", "src/DemaConsulting.PdfKit.CJK/**/*.cs", "src/**/PublicAPI.*.txt"]
---

# Required Standards

Read these standards first before applying this standard:

- **`coding-principles.md`** - Universal coding principles and quality gates
- **`csharp-language.md`** - C# language conventions and API documentation

# About This Standard

This standard is specific to the PdfKit repository: it is **repository-local** and is not part of the shared Agents
template, so a template sync must leave it in place. It governs the public surface of the four libraries (Core, Layout,
Signing, CJK), which is consumed by other applications and by the `pdfkit` tool. Every rule is checkable in review or
by the `Microsoft.CodeAnalysis.PublicApiAnalyzers` package; the rules that the analyzers cannot check are verified by
the reviewer. The API is pre-1.0, so a rule may be satisfied by a breaking change, but a breaking change is never
silent: it appears in `PublicAPI.Unshipped.txt` and goes with a minor version bump. Deprecated members are
removed without `[Obsolete]` stubs.

# Public API Governance

- **Baseline files**: each library has one `PublicAPI.Shipped.txt` (the released surface) and one
  `PublicAPI.Unshipped.txt` (changes since the last release) at the project root. One pair covers every target
  framework because all of them compile the same source; do not introduce `#if` around public members.
- **Every public change updates the files**: adding, changing, or removing a public or protected member requires the
  matching `PublicAPI.Unshipped.txt` entry in the same pull request. The analyzer rules RS0016 (undeclared public API),
  RS0017 (declared API no longer exists), RS0036, and RS0037 (nullable annotations) are build errors, so an undeclared
  change does not compile.
- **Removals and changes** use the `*REMOVED*` prefix in `PublicAPI.Unshipped.txt` for a member that is in
  `PublicAPI.Shipped.txt`; a member that was only ever in `PublicAPI.Unshipped.txt` is edited or deleted there.
- **Generating entries**: run `dotnet format analyzers <project> --diagnostics RS0016 --severity info`, then review
  every generated line; never accept the output without reading it, because the diff of `PublicAPI.Unshipped.txt` is
  the review of the API change.
- **Release**: when a version is released, the contents of `PublicAPI.Unshipped.txt` move to
  `PublicAPI.Shipped.txt` (a `*REMOVED*` entry deletes the member it names from the Shipped file and is not copied; the
  Shipped file stays sorted ignoring case, as the analyzer writes it) and `PublicAPI.Unshipped.txt` is reset to the
  `#nullable enable` header line. The step is part of the release process in `CONTRIBUTING.md`.
- **Overload sets**: RS0026 and RS0027 are enforced for Core and Layout and there is no project-wide suppression. The
  analyzer checks only the members that are new since the last release. The one exception is an overload set whose
  members differ in the type of their first parameter, so that a call can never match two of them, and share the same
  optional tail (`PdfDocument.Open`, `PdfPage.AddLinkAnnotation`, `PdfContentInterpreter.Run`): each member of such a
  set carries a `[SuppressMessage]` for both rules with a justification. Any other overload set is reduced to one method
  with optional parameters, or the extra overload has no optional parameters.
- **No `InternalsVisibleTo` for libraries**: Layout, Signing, and the tool use only the public API of Core, so the
  public surface is the single contract. `InternalsVisibleTo` is allowed only for the test assemblies.
- **Two categories, no middle tier**: a type or member is either public or internal (or private). A public member has
  a use case for a downstream project, real or clearly foreseeable, and is documented in the XML documentation and in
  the user guide with its correct use. A member that only another PdfKit assembly needs is not public for that reason
  alone. There is no experimental or preview tier: `[Experimental]` and `[Obsolete]` are never applied to the public
  API (a test in each library checks this), because a mark that says "may change" is a symptom of an undocumented use
  case. Where a seam is public, the documentation states its contract: what the library guarantees and what the caller
  owns.

# Naming

- Every public type starts with `Pdf`, except the public interfaces, which start with `IPdf` (`IPdfIssue`,
  `IPdfObjectResolver`, `IPdfPredefinedCMapProvider`, `IPdfSigner`, `IPdfTimestampClient`). Library-specific result
  models use `PdfLayout*` in Layout and `Pdf*` in Signing.
- **Verbs** have one meaning each across the libraries:
  - `Open` builds a document from a path, stream, or bytes; `Create` makes a new empty writer object.
  - `Load` parses a font, ICC profile, or function from bytes or objects and **throws** `PdfException` for bad data;
    it never returns null. `TryLoad` returns `bool` with an `out` result and never throws for data errors.
  - `Read` builds a read-model snapshot from a document; `Extract` runs the interpreter for content;
    `Analyze` is the Layout entry point; `Check` is a conformance validator that returns issues; `Verify` is
    cryptographic; `Parse` turns text or bytes into a value without a document.
  - `From*` is a static factory converting a value; `To*` is a conversion; `Add*`, `Insert*`, `Remove*`, `Move*`, and
    `Set*` are mutators; `Get*` computes or takes a parameter; `Find*` returns null when absent;
    `Enumerate*` is a lazy `IEnumerable<T>`; `Begin*`/`End*` is a scoped pair.
- **Booleans**: state is `Is*`, `Has*`, or `Can*`. Option flags may be verb phrases (`IncludeImages`,
  `ApplyActualText`). No bare adjectives or verbs (`Isolated`, `Fill`, `Applied`, `Marked`).
- **Indexes** are zero-based and named `...Index` (`PageIndex`); `Number` is only for PDF object and generation numbers.
  `Count` is only on collections, elsewhere `XCount`. `Depth` is tree depth; `Level` only where the PDF specification
  says level.
- **Dates**: `CreationDate` and `ModificationDate` (the PDF terms) everywhere; other instants are `...Time`.
- **Parsed versus raw**: the parsed model has the plain name and the raw COS object has the `Raw` prefix
  (`ColorSpace`, `RawColorSpace`). Never add an `Info` or `Function` suffix to disambiguate.
- **Enums**: flags enums are plural nouns with `[Flags]` and `None = 0`; other enums are singular. The rule S2344 (no
  `Flags` suffix) is suppressed, with the justification that the PDF specification calls the values flags, on
  `PdfAnnotationFlags` and `PdfFormFieldFlags`.
- **`Code`** is reserved for the machine-readable diagnostic code (see *Diagnostics*); a PDF character code is
  `CharacterCode`.
- **Callbacks** for interpreter operations are named `BeforeOperation` and `AfterOperation`.

# Properties Versus Methods

A property is O(1) or cached, free of side effects, throws nothing except `ObjectDisposedException`, and returns the
same value on repeated calls. The one exception is the `init` accessor of an options property, which validates its
value and throws `ArgumentOutOfRangeException` or `ArgumentNullException` (see *Options*). Anything that parses,
allocates a fresh snapshot, takes a parameter, or can fail with `PdfException` is a method. Lazy sequences are
`Enumerate*()` methods, never properties.

# Failure Model

- **Caller mistakes** throw BCL exceptions: `ArgumentNullException.ThrowIfNull`, `ArgumentOutOfRangeException`,
  `InvalidOperationException` for object state, and `ObjectDisposedException`.
- **Bad or hostile PDF data** throws the `PdfException` family with a stable `Code` from `PdfErrorCodes`. Tolerant
  readers never throw for damage: they record an issue.
- **`Try*` and `Find*`** never throw for data problems. Use `Try*` (bool and `out`) when the caller needs to
  distinguish failure from a value, `Find*` (nullable) when absence is an ordinary result, and a throwing method when a
  failure means the caller cannot continue.
- **Optional features**: the read model of an optional document feature (Form, PageLabels, OptionalContent) is never
  null and exposes `IsPresent`. Null is only for scalar or value-like results (for example Encryption and XMP
  metadata).

# Diagnostics

- Every diagnostic implements `IPdfIssue` with `Code`, `Severity`, `Message`, and the location (`PageIndex`,
  `ObjectId`) where one exists. The shared concrete type is `PdfIssue` with a `Kind` and a `Code`.
- `Kind` is the coarse category a caller switches on; `Code` is the stable fine-grained identifier. Every kind maps to
  exactly one `PdfErrorCodes` constant, the map is covered by a test, and every code is documented as stable.
- **`limit.*` means a budget was exhausted.** A code of the `limit` family is used only when a configured budget or a
  resource limit was spent by real work (`limit.exceeded`, `limit.decoded-size`, `limit.nesting-depth`,
  `limit.issues-exceeded`). A bound on the shape of one input that costs nothing to refuse (a predictor row size, a
  declared entry count) is malformed data and has a `format.*` code. A spent decoded-size limit has the same code
  (`limit.decoded-size`) as an exception and as an issue, and an issue that reports a spent limit sets `LimitName`
  (and `ResourceCategory` where the limit is about a resource). Consumers never match message text.
- A checker or reader family may add its own location data; `PdfContentIssue` stays separate because its location is
  a byte or operation position.
- Results expose `IReadOnlyList<...> Issues`; never `out issues` parameters and never `string` warnings. A method that
  returns a value together with the issues found while reading it returns `PdfReadResult<TValue, TIssue>` (a record
  that deconstructs) and is named `Read...` (`ParseWithIssues` for a parser); the matching `Get...` method returns the
  value alone.
  A truncated result sets `IsTruncated` and records a `LimitReached` issue whose `LimitName` equals the option property
  name.

# Options

- An options type is a `sealed record` named `Pdf<Feature>Options` with `init`-only properties validated in the `init`
  accessor (`ArgumentOutOfRangeException`, `ArgumentNullException` for a null that is not allowed) and a
  `static Default`; `null` means `Default` at the API boundary. A check that depends on several properties, or on a
  nested object, is an internal `Validate()` called when the options are used; the ratio options of Layout (words,
  lines, blocks, figures, reading order, headers and footers, geometric regions) are checked that way because their
  values depend on each other.
- `options` is the last parameter before `CancellationToken`. Limits are named `Max*`.
- An options type never re-declares a property of another options type: it composes the other type and documents where
  the value comes from. A boolean that changes an algorithm is an options property or an enum, not a method flag.
- **Passwords** are not part of an options type: `password` stays an optional parameter of the `Open` methods (second
  optional parameter, source-compatible), until a future verification-options type replaces it for every family.

# Overloads, Cancellation, and Async

- No overload pairs exist only to add a `CancellationToken` or a default: use one method with a trailing optional
  `CancellationToken cancellationToken = default`. RS0026 and RS0027 enforce this.
- Input-source overloads are limited to `string path`, `Stream`, and `ReadOnlyMemory<byte>` or `ReadOnlySpan<byte>`
  (`byte[]` converts implicitly). An overload set never mixes optional parameters on two members.
- A distinct method name is used only when behavior differs, never when only a parameter type differs.
- Methods are synchronous by default; `...Async` with `Task<T>` is only for external I/O such as a signer or a
  time-stamp authority.

# Builders

Builders have one of three documented lifecycles, with no hybrids:

- **Content builders** (`PdfContentBuilder`) are fluent and store their result only on an explicit `Finish()`; an
  abandoned builder stores nothing.
- **Document-feature builders** (outline, named destination, embedded file, structure) are deferred and complete
  implicitly and idempotently before save and before the matching read model is read; they have no `Finish`.
- **Scoped builders** (`PdfStructureElementBuilder`, `PdfMarkedContentScope`) are `IDisposable`, and `End()` is
  equivalent to `Dispose()`.

Single-valued scalars are properties (`Title`, `Language`); multi-argument or validated changes are `Set*` methods, and
the two styles are never mixed for the same kind of value. Collection builders expose `Add`, `Count`, `Names`, and
`Contains` uniformly. Behavior switches such as replacing an existing outline are an explicit method
(`PdfOutlineBuilder.Replace()`) or a constructor or `Add` parameter, not a mutable property. `Language` is the
document's (`PdfDocument.Language`); a builder does not repeat it.

# Collections and Immutability

- Return `IReadOnlyList<T>` or `IReadOnlyDictionary<TKey, TValue>` snapshots; return `byte[]` only for owned binary
  copies (`GetBytes()`, `ToArray()`) and `ReadOnlyMemory<byte>` for no-copy views. Do not return `List<T>` or `T[]`
  unless the contract is documented as "edit then write back". Accept `IEnumerable<T>` or `ReadOnlySpan<T>`.
- Data models are `sealed record` or `readonly record struct`; read views are `sealed class` with `internal init`;
  mutable domain objects (`PdfDocument`, `PdfPage`, builders) say so in their documentation.

# Units and Coordinates

- Everything is in points (1/72 inch); angles are in degrees.
- `PdfRectangle` (left, bottom, right, top) and `PdfQuadrilateral` are default user space; the `Pdf*Display*` types are
  top-left-origin display space after rotation and `UserUnit`.
- Points are `PdfPoint`, never tuples such as `(double X, double Y)`; sizes use `Width` and `Height`. Add `FromSize`
  style factories rather than a third constructor argument order.
- Colors use the PdfKit color and color-space types, not raw component arrays, except in the `Raw*` members.

# Namespaces

Public Core types live in `DemaConsulting.PdfKit` (flat), with `DemaConsulting.PdfKit.Objects` for COS objects;
Layout, Signing, and CJK use their own namespace. The folder namespaces (`.Fonts`, `.Parsing`, and so on) contain only
internal types. The public namespaces stay flat; the package is not split by subsystem. A test in the system tests of
each library (for example `PdfKitCore_PublicNamespaces_FolderNamespaces_ContainOnlyInternalTypes`) fails when a public
type is in another namespace.

# Internal Layering

The source folders of Core are layers, so that a change in a foundation type does not ripple through unrelated folders.
The layers are 0 Foundation (the root files, `Foundation`, `Objects`, `Filters`), 1 (`Parsing`, `Security`,
`Functions`, `Images`, `Writing`, `Fonts`), 2 (`Content`, `Document`, `StructureWriting`, `Interpretation`), and 3
(`Extraction`, `Structure`). A folder uses only types of its own layer or a lower layer, with the few upward
dependencies and same-layer cycles that `PdfKitCoreTests.Architecture.cs` lists and justifies. A new type that several
folders share goes to `Foundation` (geometry, colors, the issue model); a new folder gets a layer in that test, and a
new upward dependency is a design decision that is added to the list with its reason.

# Thread Safety

Every public class carries a "Thread safety" remark that states one of three levels: immutable, snapshot-safe, or not
thread-safe. An immutable snapshot never has a growing `Issues` list.

# Quality Checks

- [ ] `PublicAPI.Unshipped.txt` of each changed library lists every public change, and the diff was reviewed
- [ ] No `[Experimental]` or `[Obsolete]` mark, stub, or `InternalsVisibleTo` for a library was added, and an
      RS0026/RS0027 suppression only on an overload set the standard names as an exception
- [ ] Every new public member has a downstream use case and is documented (XML documentation and user guide) with its
      correct use; otherwise it is internal
- [ ] Names follow the verb, boolean, index, date, and raw/parsed rules
- [ ] Failures follow the failure model; absent optional features return a never-null read model
- [ ] Diagnostics implement `IPdfIssue` and map every kind to one stable `PdfErrorCodes` constant
- [ ] Options are validated sealed records, with `CancellationToken` as a trailing optional parameter
- [ ] The XML documentation, design and verification documents, and the user guide describe the changed API

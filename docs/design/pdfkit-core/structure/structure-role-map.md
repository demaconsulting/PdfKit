### StructureRoleMap

![Structure Structure](StructureView.svg)

#### Purpose

The internal `StructureRoleMap` unit resolves the structure types producers write (`/Heading1`, `/Normal`) to the
standard structure types consumers act on (`/H1`, `/P`), through the structure tree root's `/RoleMap` (ISO 32000-2
§14.7.3) and, in PDF 2.0, the role maps of structure namespaces (§14.7.4). It also holds the public
`PdfStructureNamespace` type, which identifies an element's namespace.

Source files: `src/DemaConsulting.PdfKit.Core/Structure/StructureRoleMap.cs` and `PdfStructureNamespace.cs`.

#### Data Model

`StructureRoleMap` (internal sealed class): the root's role map (or null), a function giving the namespace of a
`/RoleMapNS` array's namespace entry, the resolver, and a memo from (type, namespace) to (standard type or null, cycle
flag). Constants: `MaxChain` = 32; the PDF 1.7 standard types (Document, Part, Art, Sect, Div, BlockQuote, Caption, TOC,
TOCI, Index, NonStruct, Private, P, H, H1–H6 (and, in the PDF 2.0 set, `Hn` for any `n` up to `Int32.MaxValue`), L, LI,
Lbl, LBody, Table, TR, TH, TD, THead, TBody, TFoot, Span, Quote, Note, Reference, BibEntry, Code, Link, Annot, Ruby, RB,
RT, RP, Warichu, WT, WP, Figure, Formula, Form) and the PDF 2.0 additions (DocumentFragment, Aside, Title, FENote, Sub,
Em, Strong, Artifact, and H*n* for any n of at least 1).

`PdfStructureNamespace` (public sealed class, internal constructor): `Uri` (`/NS`), `Dictionary`, `IsStandard` (the URI
is `http://iso.org/pdf/ssn` or `http://iso.org/pdf2/ssn`), and the internal `IsPdf2` and `RoleMap` (`/RoleMapNS`). One
instance per namespace dictionary, created by the tree reader, so namespaces compare by identity.

#### Key Methods

**IsStandardType(type, pdf2)**: membership in the PDF 1.7 set, or for PDF 2.0 also the additions and numbered
headings.

**GetHeadingLevel(type)**: n for `H`*n* with n of at least 1 written without a leading zero; null otherwise (and for
plain `H`).

**Resolve(type, ns, out cycle)**: returns the memo when present. Otherwise follows the chain: a type standard in its
namespace (no namespace or the PDF 1.7 namespace: the PDF 1.7 set; the PDF 2.0 namespace: the PDF 2.0 set) ends it; a
memoized pair ends it with that result; a pair seen before in this chain, or more than `MaxChain` pairs, is a cycle;
otherwise the next pair comes from the root's role map (a name, in the PDF 1.7 namespace) for standard namespaces and
no namespace, or from the namespace's `/RoleMapNS` (a name in the PDF 1.7 namespace, or `[type namespace]`); a type
not mapped ends it without a standard type. The result is memoized for the starting pair.

#### Error Handling

Never throws for malformed role maps: values that are not names or arrays, and arrays whose first entry is not a name,
end the chain without a standard type; values that cannot be loaded are absent. Cycles give no standard type and the
cycle flag, which the tree reader reports once per type. Null arguments throw `ArgumentNullException`. Not thread-safe
(the memo is updated); used by one tree.

#### Dependencies

- **NameTreeReader** (Document subsystem) — tolerant resolution.
- **Objects subsystem** — the dictionaries, arrays, names, and strings of the role maps.

#### Callers

- **PdfStructureTree** — resolves each element's type during the walk and `GetStandardType`; creates the namespaces.
- **PdfStructureElement** — `HeadingLevel`.
- **PdfStructureAttribute** — the namespace of `/NSO` attributes.

### PdfAChecker

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfAChecker` unit looks for common problems that keep a document from conforming to PDF/A-3 (ISO 19005-3) and
reports them as `PdfAIssue` values, in the way `PdfUaChecker` does for PDF/UA. It is a checker, not a validator: it
reports what a consumer of the object model can see, and an empty result means that none of the listed problems was
found, not that the document conforms. Color spaces, glyph widths, annotation appearances, the details of the XMP
packet, and most other requirements are not checked, so a PDF/A validator such as veraPDF is still needed for
conformance. The rules follow the requirements of ISO 19005-3 that can be decided from the object model, and PdfKit's
PDF/A-3a output was validated with veraPDF 1.30 (see the verification). Transparency is allowed in PDF/A-3 and is not
checked; LZW, JavaScript, external content, the automatic optional content states, and the other forbidden features are.
The unit is additive.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfAChecker.cs` (the public checker and the document-level
checks), `PdfAObjectScan.cs` (the internal scan of the reachable objects), `PdfAIssue.cs`, and `PdfAIssueKind.cs`. The
checker also uses `PdfAMetadata.FindNamespacesWithoutDescription` and `PdfIccProfiles.CheckHeader` of the `PdfAOutput`
unit.

#### Data Model

`PdfAChecker` is a static class without state. A problem is a `PdfAIssue`: an immutable record of a `PdfAIssueKind` and
a message. The kinds are `MissingIdentification`, `IdentificationMismatch`, `NotTagged`, `MissingLanguage`,
`MissingOutputIntent`, `InvalidOutputIntent`, `MissingExtensionSchema`, `InformationMismatch`, `MissingFileIdentifier`,
`VersionNotSupported`, `Encrypted`, `FontNotEmbedded`, `MissingUnicodeMapping`, `ForbiddenFilter`, `ForbiddenAction`,
`ExternalContent`, `ForbiddenFeature`, and `EmbeddedFileNotAssociated`. `PdfAObjectScan` is an internal single-use class
that holds the visited objects (a set of object identifiers and a stack), the counts, and the names found.

#### Key Methods

**Check(document)**: returns the problems in this order:

1. The identification, from `GetXmpInfo`: no XMP, unreadable XMP, or no `pdfaid:part` (`MissingIdentification`); a part
   other than 3 or a conformance other than `A`, `B`, or `U` (`IdentificationMismatch`). The level used for the rules
   below is the conformance of the metadata, else the level `EnablePdfA` chose, else `B`.
2. For level A: not tagged (`PdfStructureTree.IsTagged`, `NotTagged`) and no `/Lang` (`MissingLanguage`).
3. The file: encryption (`IsEncrypted` or an `/Encrypt` entry, `Encrypted`); for an opened file only, a header version
   after 1.7 (`VersionNotSupported`) and no `/ID` of two strings (`MissingFileIdentifier`).
4. The output intents: none of the subtype `GTS_PDFA1` (`MissingOutputIntent`); for each, no
   `/OutputConditionIdentifier`, no `/DestOutputProfile` stream, no `/N`, a stream that cannot be decoded, or a profile
   whose header `CheckHeader` refuses, and more than one distinct profile (`InvalidOutputIntent`): profiles are compared
   by the object a reference names, and a direct profile stream by identity, so two different direct streams are two
   profiles; an intent without a profile stream is already reported and does not take part in the comparison.
5. The metadata: every namespace used by a property of a description that PDF/A does not predefine and no complete
   extension schema description (schema name, namespace, prefix, and a property, in a `pdfaExtension:schemas` bag)
   covers (`MissingExtensionSchema`); and every information entry that is present, an empty string included, whose
   XMP property is different or absent (`InformationMismatch`; an empty entry agrees only with an XMP property that is
   present and empty, which the checker finds in the packet because the typed reader gives null for both an absent and
   an empty property), with the
   author compared to the creators joined with `; ` or to one creator, and the dates compared as instants to the second.
6. The catalog: `/AA`, `/NeedAppearances true`, `XFA`, and `/AS` in the default or another optional content
   configuration (`ForbiddenFeature`).
7. The scan of the objects reachable from the catalog and the information dictionary: a font whose font program is not
   embedded, once per font (`FontNotEmbedded`); for levels A and U a font without a usable `/ToUnicode` (a stream that
   decodes and maps at least one code to non-empty text, `PdfDocumentFont.HasToUnicode`; a dangling reference, a value
   that is not a stream, or an unreadable CMap, or a CMap with no mapping or only empty destinations counts as none)
   unless it is a
   non-symbolic simple font with a standard encoding or a composite font with a predefined CMap other than the identity
   ones (`MissingUnicodeMapping`); then once per document: the forbidden actions by name (`JavaScript`, including a
   `/JS` entry; `Launch`, `Sound`, `Movie`, `ResetForm`, `ImportData`, `Hide`, `SetOCGState`, `Rendition`, `Trans`,
   `GoTo3DView`, and a named action other than `NextPage`, `PrevPage`, `FirstPage`, and `LastPage`; `ForbiddenAction`),
   annotations of the subtypes `Sound`, `Movie`, `Screen`, `3D`, and `RichMedia`, and graphics states with `/TR` other
   than `Identity` or `Default` or `/TR2` other than `Default` (`ForbiddenFeature`), the count of streams with the
   `LZWDecode` or `Crypt` filter (`ForbiddenFilter`), and the count of streams with `/F`, `/FFilter`, or `/FDecodeParms`
   (`ExternalContent`).
8. The embedded files, from `PdfDocument.EmbeddedFiles`: a file without `/AFRelationship`, without a media type, or not
   listed in an `/AF` array (`EmbeddedFileNotAssociated`, one issue per file naming the missing parts).

**PdfAObjectScan.Run()**: pushes the catalog and the information dictionary, then pops objects until none is left or two
million objects were visited. A reference is visited once (by identifier) and resolved; a stream contributes its
dictionary; every dictionary value and array item is pushed. No recursion is used, so nesting is not limited, and no
stream is decoded. A font dictionary of the subtypes `Type0`, `Type1`, `TrueType`, and `MMType1` is loaded with
`PdfDocumentFont.Load`, whose `Program` is null when no font program is embedded (the standard fonts).

**Relation to `PdfFontInventory`.** The checker does not use the font inventory and the inventory does not use the
checker. The scopes differ: the scan reaches every object reachable from the catalog and also needs the ToUnicode state
of each font (which needs `PdfDocumentFont.Load`), while the inventory walks only the resources the pages can reach and
loads nothing but the descriptor. Where a font is page-reachable the two agree on whether its program is embedded (both
test for a font file stream in the font descriptor, and the inventory's `IsEmbedded` equals `Program != null`), and a
test of the `PdfFontInventory` unit proves the agreement. A Type 3 font is embedded for the inventory, and the scan does
not load a `Type3` font.

**Relation to `PdfJavaScriptInventory`.** The checker does not use the JavaScript inventory and the inventory does not
use the checker. The scan reports every kind of forbidden action in every object reachable from the catalog, without
locations, and the inventory lists only JavaScript, with its location, trigger, page, field, and source, from the
catalog, the pages, the annotations, and the form fields. On the documents the inventory covers the two agree on whether
JavaScript is present (the scan tests for the same `/JS` entry), and a test of the `PdfJavaScriptInventory` unit proves
the agreement. The scan also finds a `/JS` entry in objects that nothing reaches through those places, which the
inventory does not list.

#### Error Handling

`Check` throws `ArgumentNullException` for a null document, `ObjectDisposedException` when the document has been
disposed, and `PdfFormatException` when the catalog cannot be loaded. Unreadable metadata, an unreadable information
dictionary (left out of the comparison with the XMP metadata), an object that cannot be loaded, and a profile that
cannot be decoded are reported or skipped, never thrown. The checker does not change the
document, except that reading `EmbeddedFiles` first writes the pending files of the embedded file builder into the name
tree, as every reader of them does. It is stateless and thread-safe for a document that is safe on the calling thread. A
document that was built in memory should be saved and reopened before it is checked, because saving writes the
identifier and synchronizes the metadata.

#### Dependencies

- **Document subsystem** — `PdfDocument` (catalog, trailer, information, XMP info and document, embedded files,
  language, revisions, resolving), `PdfXmpInfo`, `PdfDocumentInfo`, `PdfEmbeddedFiles`, and the `PdfAOutput` unit's
  `PdfAMetadata` and `PdfIccProfiles`.
- **Structure subsystem** — `PdfStructureTree` (is the document tagged).
- **Fonts subsystem** — `PdfDocumentFont` (the embedded font program of a font dictionary).
- **Objects subsystem** — the object model walked by the scan.

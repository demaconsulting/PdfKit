### PdfAChecker

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfAChecker` unit looks for common problems that keep a document from conforming to the PDF/A level it claims, or
to a level the caller names (ISO 19005), and reports them as `PdfAIssue` values, in the way `PdfUaChecker` does for
PDF/UA. It is a checker, not a validator: it reports what a consumer of the object model can see, and an empty result
means that no rule of the level that was resolved was found broken, not that the document conforms. Color spaces, glyph
widths, annotation appearances, the details of the XMP packet, and most other requirements are not checked, so a PDF/A
validator such as veraPDF is still needed for conformance. The rules follow the requirements of ISO 19005 that can be
decided from the object model, and are cross-checked against veraPDF 1.30 on the sample documents (see the
verification).

The checker has one rule set and the level selects how the rules apply: each level is a row of data in the internal
`PdfAProfile` unit (see its design), and `PdfAChecker` and `PdfAObjectScan` read the profile instead of testing for a
part. This version checks PDF/A-1 (levels A and B), PDF/A-2 (levels A, B, and U), PDF/A-3 (levels A, B, and U), and
PDF/A-4 (the base level, E, and F). Every member of `PdfAConformance` is checked; for a claim of a part that does not
exist (not 1 to 4) the checker reports one `UnsupportedConformance` issue and applies no rule. That is the
contract against a silent pass: an empty result is returned only for a level that was resolved and checked. The unit is
additive, except that `Check(document)` became `Check(document, conformance = null)` (see the migration chapter of the
user guide).

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfAChecker.cs` (the public method, the identification
resolution, and the order of the rules), `PdfAChecker.Parts.cs` (the level A, file, output intent, metadata, and catalog
rules), `PdfAChecker.EmbeddedFiles.cs` (the embedded file and attachment rules), `PdfAObjectScan.cs` (the internal scan
of the reachable objects), `PdfAIssue.cs`, and `PdfAIssueKind.cs`. The checker also uses `PdfAMetadata` and
`PdfIccProfiles` of the `PdfAOutput` unit and `PdfAProfile`.

#### Data Model

`PdfAChecker` is a static partial class without state. A problem is a `PdfAIssue`: an immutable record of a
`PdfAIssueKind` and a message, with the stable `Code` of the kind. The kinds are `MissingIdentification`,
`IdentificationMismatch`, `NotTagged`, `MissingLanguage`, `MissingOutputIntent`, `InvalidOutputIntent`,
`MissingExtensionSchema`, `InformationMismatch`, `MissingFileIdentifier`, `VersionNotSupported`, `Encrypted`,
`FontNotEmbedded`, `MissingUnicodeMapping`, `ForbiddenFilter`, `ForbiddenAction`, `ExternalContent`, `ForbiddenFeature`,
`EmbeddedFileNotAssociated`, `UnsupportedConformance` (`pdfa.unsupported-conformance`), and `EmbeddedFileNotPdfA`
(`pdfa.embedded-file-not-pdfa`). Messages state the problem in terms of the checked part (for example "PDF/A-2 needs PDF
1.0 to 1.7"); callers match `Kind` and `Code`, not the message. `PdfAObjectScan` is an internal single-use class that
holds the profile, the visited objects (a set of object identifiers and a stack), the counts, and the names found.

#### Key Methods

**Check(document, conformance = null)**: refuses a null document (`ArgumentNullException`) and an undefined level
(`ArgumentOutOfRangeException`), then runs `CheckNested(document, conformance, 0)`:

1. *Resolve the profile* (`ResolveProfile`). Without a requested level the claim of `GetXmpInfo().PdfA` decides:
   - no claim (no XMP, unreadable XMP, or no `pdfaid:part`): `MissingIdentification`, and the document is also checked
     as the level `EnablePdfA` chose or PDF/A-3b, so the result is never empty for an unmarked document;
   - a part that has no profile (not 1 to 4): `UnsupportedConformance` and nothing else;
   - a known part with a letter or revision that is not valid for it (`PdfAProfile.Resolve` gives a problem, for
     example PDF/A-4 without `pdfaid:rev` 2020): `IdentificationMismatch` with the problem text, and the profile of the
     base level of the part.

   With a requested level the rules of that level apply: a document without a claim gives `MissingIdentification`; and
   a claim that does not satisfy the level (`PdfAProfile.IsSatisfiedBy`; in PDF/A-4 the letter must match exactly) gives
   `IdentificationMismatch` that names both ("The XMP metadata claims PDF/A-3b; the document is checked as
   PDF/A-2b."). The check continues with the rules of the requested level.
2. *Run the rules of the profile* (`Run`), in this order:
   1. Level A: not tagged (`PdfStructureTree.IsTagged`, when the profile `RequiresTags`, `NotTagged`) and no `/Lang`
      when it `RequiresLanguage` (PDF/A-3a only: a PdfKit rule that veraPDF does not apply, `MissingLanguage`).
   2. The file: the information dictionary when the profile `RestrictsInformationDictionary` (PDF/A-4, also for a
      document that was not saved yet): an `/Info` entry in the trailer without `/PieceInfo` in the catalog is one
      `ForbiddenFeature` issue (veraPDF 6.1.3-4), and an information dictionary with an entry other than `/ModDate` is
      one more that names the entries (6.1.3-5); encryption (`IsEncrypted` or an `/Encrypt` entry, `Encrypted`); for an
      opened file only, a header version outside the profile's range (`VersionNotSupported`: 1.0 to 1.7 for PDF/A-1,
      PDF/A-2, and PDF/A-3, and 2.0 to 2.9, `%PDF-2.n`, for PDF/A-4), no `/ID` of two strings (`MissingFileIdentifier`),
      and, when the profile forbids them (PDF/A-1, which is based on PDF 1.4), a cross-reference stream or a
      hybrid-reference section in a revision (`PdfRevision.IsCrossReferenceStream` or `HybridStreamOffset`,
      `ForbiddenFeature`) and objects stored in object streams (`PdfDocument.HasObjectStreams`, from the compressed
      entries of the cross-reference table, `ForbiddenFeature`). "Based on PDF 1.4" states which features PDF/A-1 allows
      and is enforced by those rules and the ones for transparency, optional content, and the `JPXDecode` filter; it is
      not a rule about the header. ISO 19005-1, 6.1.2 asks for the form `%PDF-1.n`, and veraPDF 1.30 (rule 6.1.2-1) only
      for `%PDF-n.m` at offset 0, so a PDF/A-1 file with the header `%PDF-1.0`, `%PDF-1.3`, `%PDF-1.5`, or `%PDF-1.7` is
      accepted (verified with veraPDF) and the range stays 1.0 to 1.7.
   3. The output intents: none of the subtype `GTS_PDFA1` (`MissingOutputIntent`); for each, no
      `/OutputConditionIdentifier`, no `/DestOutputProfile` stream, no `/N`, a stream that cannot be decoded, or a
      profile whose header `CheckHeader` refuses (a major version above the profile's maximum, 2 for PDF/A-1 and 4 for
      the other parts, or not 2 or 4, a class other than `mntr` or `prtr`, a size, signature, or color space that does
      not fit), and more than one distinct
      profile (`InvalidOutputIntent`): profiles are compared by the object a reference names, and a direct profile
      stream by identity, so two different direct streams are two profiles; an intent without a profile stream is
      already reported and does not take part in the comparison.
   4. The metadata, when the profile `RequiresExtensionSchemas` (PDF/A-1 to PDF/A-3; PDF/A-4 has no extension schema
      rules): every namespace used by a property of a description
      that PDF/A does not predefine and no complete extension schema description (schema name, namespace, prefix, and a
      property, in a `pdfaExtension:schemas` bag) covers (`MissingExtensionSchema`); and, when it
      `RequiresInfoXmpEquivalence` (PDF/A-1 only), every information entry that is present, an empty string included,
      whose XMP property is different or absent (`InformationMismatch`; an empty entry agrees only with an XMP property
      that is present and empty, which the checker finds in the packet because the typed reader gives null for both an
      absent and an empty property), with the author compared to the one creator (an author whose XMP metadata lists
      more than one `dc:creator` is its own mismatch, as in veraPDF rule 6.7.3-3), and the dates compared as instants to
      the second.
   5. The catalog: `/AA` when the profile forbids it, `/NeedAppearances true`, `XFA`, and, for `/OCProperties`, the
      entry itself when the profile forbids optional content (PDF/A-1) and otherwise `/AS` in the default or another
      optional content configuration (`ForbiddenFeature`).
   6. The scan of the objects reachable from the catalog and the information dictionary: a font whose font program is
      not embedded, once per font (`FontNotEmbedded`); when the profile `RequiresUnicode` a font without a usable
      `/ToUnicode` (a stream that decodes and maps at least one code to non-empty text, `PdfDocumentFont.HasToUnicode`;
      a dangling reference, a value that is not a stream, or an unreadable CMap, or a CMap with no mapping or only empty
      destinations counts as none) unless it is a non-symbolic simple font with a standard encoding or a composite font
      with a predefined CMap other than the identity ones (`MissingUnicodeMapping`); then once per document: the
      action types that the profile does not allow (`AllowedActions`, an allow-list in every part, as in veraPDF
      rules 6.6.1-1 of PDF/A-1 and PDF/A-4 and 6.5.1-1 of PDF/A-2 and PDF/A-3; `ForbiddenAction`). PDF/A-1 allows only
      `GoTo`, `GoToR`, `Thread`, `URI`, `Named`, and `SubmitForm`; PDF/A-2 and PDF/A-3 also `GoToE`; PDF/A-4 and 4f
      also `JavaScript`, `RichMediaExecute`, and `GoToDp`; and 4e also `SetOCGState` and `GoTo3DView`. A type that
      ISO 32000 defines (`PdfAProfile.KnownActions`) and the profile does not allow is named ("The document uses the
      Launch action, which PDF/A forbids"; a `/JS` entry counts as `JavaScript` when the profile does not allow it); a
      type that ISO 32000 does not define is reported once per type ("an action of the unknown type Bogus; PDF/A-2
      allows only the action types ... (ISO 19005-2, 6.5.1)"); and an action dictionary without `/S` is counted in one
      issue that names the allowed types and the clause. A named action other than `NextPage`, `PrevPage`, `FirstPage`,
      and `LastPage` is reported as `Named {name}`. Annotation types that the profile does
      not allow (an allow-list, below), the count of pages with `/AA` when the profile forbids it, the keys of an `/AA`
      dictionary of the catalog, a page, or an annotation that is not a widget that the profile does not allow
      (`AllowedAdditionalActionKeys`, PDF/A-4: only `E`, `X`, `D`, `U`, `Fo`, and `Bl`; one issue that names the keys
      found, `ForbiddenFeature`), and graphics states
      with `/TR` other than `Identity` or `Default` or `/TR2` other than `Default` (`ForbiddenFeature`), the count of
      streams with the `LZWDecode` or `Crypt` filter (`ForbiddenFilter`), and the count of streams with `/F`,
      `/FFilter`, or `/FDecodeParms` (`ExternalContent`). The scan also applies the rules that a profile switches on
      (PDF/A-1): the count of streams with the `JPXDecode` filter (`ForbidsJpx`, `ForbiddenFilter`); each kind of
      transparency found, one issue per kind (`ForbidsTransparency`, `ForbiddenFeature`): an image dictionary with a
      non-null `/SMask`, a graphics state (a dictionary without `/Subtype` and with no `/Type` or `/Type /ExtGState`)
      with an `/SMask` other than `None`, a `/BM` (a name, or the first name of an array) other than `Normal` or
      `Compatible`, or a `/ca` other than 1.0, a graphics state or annotation with a `/CA` other than 1.0, and a
      dictionary whose `/Group` has `/S /Transparency` (a page or a form); embedded files (`ForbidsEmbeddedFiles`),
      reported once as `ForbiddenFeature` however they are embedded: a file specification (no `/Type` or `/Filespec`)
      with an `/EF` dictionary, a dictionary with an `/EmbeddedFiles` entry (the name dictionary), or a file that
      `PdfDocument.EmbeddedFiles` lists, which includes the files that the embedded file builder has not written yet;
      and the count of widget annotations (`/A` or `/AA`) and form fields (`/AA`) with actions
      (`ForbidsFormFieldActions`, `ForbiddenFeature`).
   7. The embedded files, from `PdfDocument.EmbeddedFiles` (`CheckEmbeddedFiles`), unless the profile forbids them
      (PDF/A-1, reported by the scan). The snapshot is read first, so that the files of the embedded file builder are
      in the name tree. When the profile `RequiresEmbeddedFile` (PDF/A-4f, veraPDF 6.9-5) the name dictionary of the
      catalog must have an `/EmbeddedFiles` entry whose value is not null, or one `EmbeddedFileNotAssociated` issue is
      reported: veraPDF asks for the entry and not for a file in it (verified with veraPDF 1.30: an empty tree
      passes, and a file that is only in `/AF`, or only attached by a file attachment annotation, or an entry with
      the value null, fails), so the check does not use the snapshot. *The list must be complete (fail closed).* The
      snapshot is bounded and skips what it cannot list; when `PdfEmbeddedFiles.SkippedCount` is not 0 (a file
      specification that names an external file, is not a dictionary, or has no embedded stream; the pages could not
      be read) or `IsTruncated` is set, one issue says that the embedded files could not be checked completely, with
      the count and the first reason, and that the files left out were not checked. Its kind follows what the level
      asks of an attachment: `EmbeddedFileNotPdfA` when the profile limits attachments to PDF/A files and
      `EmbeddedFileNotAssociated` otherwise. Then, for each file: `/F` and `/UF` (when the profile requires the
      names) must be strings after resolving (a null, a missing entry, and a value of another type are missing, as in
      veraPDF rules 6.8-2 and 6.9-2; an empty string passes), and the file needs `/AFRelationship`, a media type, or a
      place in an `/AF` array when the profile requires them; each lack is one `EmbeddedFileNotAssociated` issue that
      names what is missing; and, when the profile limits attachments to PDF/A files (`AttachmentParts`, PDF/A-2:
      parts 1 and 2; the base level of PDF/A-4: parts 1, 2, and 4), a file that is not one gets one
      `EmbeddedFileNotPdfA` issue that gives the reason.

**Attachment check and its budget (`CheckAttachment`, `AttachmentBudget`)**: one call of `Check` shares a budget between
the document and the attachments inside attachments: at most 256 MiB of decoded data in all (`MaxTotalAttachmentBytes`)
and at most 1,000 attachments examined in all (`MaxExaminedAttachments`), besides the limit of 64 MiB for one file
(`MaxAttachmentBytes`) and the depth of 2. The limits are internal constants (an internal method
`CheckWithAttachmentBudget` lets a test use small ones); the checker has no options, because the limits only keep a
hostile file from using unbounded memory and time, and an ordinary document is far below them. An attachment is decoded
with the smaller of the 64 MiB limit and what is left of the byte budget and the bytes are charged to the budget. When
the budget is used up, an attachment that is larger than what is left is reported with the reason "cannot be verified
because its data cannot be read or is larger than the N bytes that one check may still decode" and uses the rest up, and
every further attachment is not examined: one `EmbeddedFileNotPdfA` issue per document level names how many were not
verified, the first one, and the limits ("so the document is not reported as clean"). An attachment inside an attachment
that is not verified makes the attachment that holds it fail its check, so the failure reaches the document. The
attachment check decodes the file (`GetBytes(limit)`); the data must have `%PDF-` within its first 1024 bytes, open with
`PdfDocument.Open`, claim a level (`GetXmpInfo().PdfA`) that is a valid level of an allowed part, and pass
`CheckNested(nested, claimedLevel, depth + 1, budget)` with no issue. The nesting is limited to a depth of 2: an
attachment of an attachment of an attachment is reported as one that cannot be verified (it uses no budget). Every
failure becomes a reason of the issue ("is not a PDF file", "does not claim a PDF/A level in its XMP metadata", "claims
PDF/A-3b", "claims PDF/A-1b but fails its check (1 issue; the first: ...)", "cannot be verified because it cannot be
opened as a PDF file", "is nested more than 2 levels deep and cannot be verified"); a `PdfException` is caught and
becomes a reason, never an exception. An attachment that claims PDF/A-1 is checked with the rules of its level like any
other nested document. veraPDF validates an attachment completely and PdfKit checks only what it can see, which the
message says.

**PdfAObjectScan.Run()**: pushes the catalog and the information dictionary, then pops objects until none is left or two
million objects were visited. A reference is visited once (by identifier) and resolved; a stream contributes its
dictionary; every dictionary value and array item is pushed. No recursion is used, so nesting is not limited, and no
stream is decoded. *Actions.* Because the action types are an allow-list, an action is found where veraPDF finds one,
not in every dictionary with an `/S` entry (a structure element and a transparency group have one): a dictionary with
`/Type /Action` or with a known action type in `/S`, wherever it is; the value of `/A` of an annotation, an outline
item, or a form field (a dictionary with `/Subtype`, `/Title`, `/FT`, or `/T`, not a movie annotation and not a
structure element, whose `/A` holds attributes); each value of an `/AA` dictionary; the value of `/OpenAction` when it
is a dictionary (an array is a destination); and the `/Next` of an action (a dictionary or an array of them). The chain
is followed with a stack and a set of the references already followed, so a long or looping chain is safe, and each
action dictionary is checked once. veraPDF reports an action dictionary without `/S` and one with `/S /Bogus` in each of
these places, in PDF/A-1, PDF/A-2, PDF/A-3, and PDF/A-4 (4e and 4f), which is what the checker does. A font dictionary
of the subtypes `Type0`, `Type1`, `TrueType`, and `MMType1` is loaded with `PdfDocumentFont.Load`, whose `Program` is
null when no font program is embedded (the standard fonts). An annotation is a dictionary with `/Type /Annot`, an entry
of an `/Annots` array, or (for the subtypes `Sound`, `Movie`, `Screen`, `3D`, and `RichMedia`, which no other dictionary
has) a dictionary without `/Type`; its subtype must be in the profile's allow list. Another kind of dictionary with a
similar subtype, such as an image, is not an annotation.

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

`Check` throws `ArgumentNullException` for a null document, `ArgumentOutOfRangeException` for an undefined level,
`ObjectDisposedException` when the document has been disposed, and `PdfFormatException` when the catalog cannot be
loaded. Unreadable metadata, an unreadable information dictionary (left out of the comparison with the XMP metadata), an
object that cannot be loaded, a profile that cannot be decoded, and an attachment that cannot be read or opened are
reported or skipped, never thrown. An attachment that is not examined because a budget is used up, and a list of
embedded files that is cut short or lacks a file that could not be listed, are reported, never passed. A claim of a part
that is not checked is reported as `UnsupportedConformance`, and a document without a claim as `MissingIdentification`,
so no case that leaves the level unresolved returns an empty list. The checker does not change the document, except that
reading `EmbeddedFiles` first writes the pending files of the embedded file builder into the name tree, as every reader
of them does. It is stateless and thread-safe for a document that is safe on the calling thread. A document that was
built in memory should be saved and reopened before it is checked, because saving writes the identifier and synchronizes
the metadata.

#### Coverage per Part

| Rule | PDF/A-1 | PDF/A-2 | PDF/A-3 |
| --- | --- | --- | --- |
| Identification, tags, Unicode | Checked | Checked | Checked |
| `/Lang` | Not required | Not required | Level A (PdfKit) |
| Header version | 1.0 to 1.7 | 1.0 to 1.7 | 1.0 to 1.7 |
| Cross-reference streams (6.1.4-3) | Forbidden | Allowed | Allowed |
| Object streams | Forbidden (PdfKit) | Allowed | Allowed |
| `JPXDecode` | Forbidden (PdfKit) | Allowed | Allowed |
| Transparency (6.4, 6.5.3-1) | Forbidden | Allowed | Allowed |
| `/OCProperties` (6.1.13-1) | Forbidden | Allowed | Allowed |
| Info and XMP (6.7.3) | Must agree | None | None |
| Extension schemas | Required | Required | Required |
| Output intent ICC version | 2 | 2 or 4 | 2 or 4 |
| Embedded files | Forbidden (6.1.11) | PDF/A-1 or 2 | Any, associated |
| `/F` and `/UF` of attachments | n/a | Required | Required |
| Relationship, media type | n/a | Not required | Required |
| `/AF` listing of attachments | n/a | Not required | Required |
| Additional actions (`/AA`) | Catalog, fields | Catalog, pages | The same |
| Action types | 6 allowed | 7 allowed (allow-list) | The same |
| Annotation types | PDF 1.4 list | ISO 32000-1 list | The same |

PDF/A-4 (4e, 4f) differs from the others in these rules:

| Rule | PDF/A-4 (4e, 4f) |
| --- | --- |
| Identification | `pdfaid:rev` 2020; letters E and F; no tags, Unicode, or language rules |
| Header version | `%PDF-2.n` (2.0 to 2.9) |
| Info dictionary (6.1.3-4, 6.1.3-5) | Absent unless `/PieceInfo`; only `/ModDate` |
| Extension schemas | None |
| Cross-reference and object streams, `JPXDecode`, transparency, `/OCProperties` | Allowed (`/AS` still forbidden) |
| Output intent ICC version | 2 or 4 |
| Embedded files | Base: PDF/A-1, 2, or 4 files; 4e, 4f: any; 4f: an `/EmbeddedFiles` tree, may be empty (6.9-5) |
| Attachment details | `/F`, `/UF`, relationship, and media type; no `/AF` listing |
| Additional actions (`/AA`) | Keys E, X, D, U, Fo, and Bl only (6.6.3-1) |
| Action types | Allow-list: PDF/A-2 types, JavaScript, RichMediaExecute, GoToDp; 4e: +SetOCGState, GoTo3DView |
| Annotation types | ISO 32000-1 list and Projection; 4e adds 3D and RichMedia; 4f adds FileAttachment |

Not checked in any part: color spaces and default color spaces, ICC profiles of `ICCBased` spaces, image details,
halftones, rendering intents, content stream operators, fonts beyond "embedded, with a Unicode map for levels A and U"
(for PDF/A-1 also the `/CIDSet` that each subset CID font needs, 6.3.5-3, which PdfKit does not write and the checker
does not look for; for PDF/A-4 also the `.notdef` glyph, 6.2.10.9-1), implementation limits, stream, cross-reference,
and end-of-line syntax, annotation flags and appearances, the actions of widget annotations (6.4.1-1, all parts but
PDF/A-1), form fields, the syntax of the XMP packet, digital signatures, optional content configuration details (the
names and the order of PDF/A-4, 6.10), `Requirements`, `AlternatePresentations`, and `PresSteps` entries (PDF/A-4,
6.11 and 6.12), the structure of 3D and rich media content, page-level output intents (PDF/A-4), and the complete
validation of embedded PDF files. PdfKit is stricter than veraPDF 1.30 in these places: `/Lang` for
PDF/A-3a, an output intent that is always required, the ban on the Crypt filter even with the Identity filter, an
attachment that cannot be verified or an embedded file list that is incomplete, and for PDF/A-1 the
`JPXDecode` filter and object streams, which veraPDF does not
report on their own (a file with object streams has a cross-reference stream, which veraPDF reports).

#### Dependencies

- **Document subsystem** — `PdfDocument` (catalog, trailer, information, XMP info and document, embedded files,
  language, revisions, resolving, open from bytes), `PdfXmpInfo`, `PdfAIdentification`, `PdfDocumentInfo`,
  `PdfEmbeddedFiles`, the `PdfAOutput` unit's `PdfAMetadata` and `PdfIccProfiles`, and the `PdfAProfile` unit.
- **Structure subsystem** — `PdfStructureTree` (is the document tagged).
- **Fonts subsystem** — `PdfDocumentFont` (the embedded font program of a font dictionary).
- **Objects subsystem** — the object model walked by the scan.

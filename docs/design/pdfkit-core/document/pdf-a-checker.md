### PdfAChecker

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfAChecker` unit looks for common problems that keep a document from conforming to the PDF/A level it claims, or
to a level the caller names (ISO 19005), and reports them as `PdfAIssue` values, in the way `PdfUaChecker` does for
PDF/UA. It is a checker, not a validator: it reports what a consumer of the object model can see, and an empty result
means that no rule of the level that was resolved was found broken, not that the document conforms. Device colors are
checked against the output intent (see below), but other color rules (`DeviceGray`, overprint, rendering intents, the
validity of the ICC profiles of color spaces), glyph widths, the details of the XMP packet, and most other requirements
are not checked, so a PDF/A
validator such as veraPDF is still needed for conformance. The rules follow the requirements of ISO 19005 that can be
decided from the object model, and are cross-checked against veraPDF 1.30 on the sample documents (see the
verification).

The checker has one rule set and the level selects how the rules apply: each level is a row of data in the internal
`PdfAProfile` unit (see its design), and `PdfAChecker` and `PdfAObjectScan` read the profile instead of testing for a
part. This version checks PDF/A-1 (levels A and B), PDF/A-2 (levels A, B, and U), PDF/A-3 (levels A, B, and U), and
PDF/A-4 (the base level, E, and F). Every member of `PdfAConformance` is checked; for a claim of a part that does not
exist (not 1 to 4) the checker reports one `UnsupportedConformance` issue and applies no rule. That is the
contract against a silent pass: an empty result is returned only for a level that was resolved and checked. The unit's
`Check(document, conformance = null)` takes an optional conformance level, and without one the checker resolves the
level the document claims.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfAChecker.cs` (the public method, the identification
resolution, and the order of the rules), `PdfAChecker.Parts.cs` (the level A, file, output intent, metadata, and catalog
rules), `PdfAChecker.EmbeddedFiles.cs` (the embedded file and attachment rules), `PdfAObjectScan.cs` (the internal scan
of the reachable objects), `PdfADeviceColors.cs` (the internal scan of the device colors that the content uses),
`PdfAIssue.cs`, and `PdfAIssueKind.cs`. The checker also uses `PdfAMetadata` and
`PdfIccProfiles` of the `PdfAOutput` unit and `PdfAProfile`, and `PdfADeviceColors` reads content with the scan
mode of the `PdfContentParser` unit and takes the limits of its scan from `PdfInterpreterBudget` of the
`PdfContentInterpreter` unit.

#### Data Model

`PdfAChecker` is a static partial class without state. A problem is a `PdfAIssue`: an immutable record of a
`PdfAIssueKind` and a message, with the stable `Code` of the kind. The kinds are `MissingIdentification`,
`IdentificationMismatch`, `NotTagged`, `MissingLanguage`, `MissingOutputIntent`, `InvalidOutputIntent`,
`MissingExtensionSchema`, `InformationMismatch`, `MissingFileIdentifier`, `VersionNotSupported`, `Encrypted`,
`FontNotEmbedded`, `MissingUnicodeMapping`, `ForbiddenFilter`, `ForbiddenAction`, `ExternalContent`, `ForbiddenFeature`,
`EmbeddedFileNotAssociated`, `UnsupportedConformance` (`pdfa.unsupported-conformance`), `EmbeddedFileNotPdfA`
(`pdfa.embedded-file-not-pdfa`), and `DeviceColorSpace` (`pdfa.device-color-space`, additive: the kind is last, value
20). Messages state the problem in terms of the checked part (for example "PDF/A-2 needs PDF
1.0 to 1.7"); callers match `Kind` and `Code`, not the message. `PdfAObjectScan` is an internal single-use class that
holds the profile, the visited objects (a set of object identifiers and a stack), the counts, and the names found.
`PdfADeviceColors` is an internal single-use class (not a `PdfContentDevice`) that holds the profile, the signatures
of the output intents, a queue of work items (content streams still to scan, each with the resources it takes names from
and the resources of its own), the set of scans it queued (a stream or Type 3 font with its resources, font, and page
rules, compared by reference), and for each device space the places found, of which the first four are listed.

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
      accepted (verified with veraPDF) and the range stays 1.0 to 1.7. A file with no valid `%PDF-` header (opened with
      an assumed version 1.4, `PdfDocument.HasValidHeader` false) is one `VersionNotSupported` issue as well, also when
      the repair scan left no revisions, so that the assumed version never passes the header check.
   3. The output intents: none of the subtype `GTS_PDFA1` (`MissingOutputIntent`); for each, no
      `/OutputConditionIdentifier`, no `/DestOutputProfile` stream, no `/N`, a stream that cannot be decoded, or a
      profile whose header `CheckHeader` refuses (a major version above the profile's maximum, 2 for PDF/A-1 and 4 for
      the other parts, or not 2 or 4, a class other than `mntr` or `prtr`, a size, signature, or color space that does
      not fit), and more than one distinct
      profile (`InvalidOutputIntent`): profiles are compared by the object a reference names, and a direct profile
      stream by identity, so two different direct streams are two profiles; an intent without a profile stream is
      already reported and does not take part in the comparison.
   4. The metadata, when the profile `RequiresExtensionSchemas` (PDF/A-1 to PDF/A-3; PDF/A-4 has no extension schema
      rules): every namespace used by a property of a description that PDF/A does not predefine and no complete
      extension schema description (schema name, namespace, prefix, and a property, in a `pdfaExtension:schemas` bag)
      covers (`MissingExtensionSchema`), and every property (element or attribute) of a non-predefined namespace whose
      description is complete but whose `pdfaProperty:name` entries do not include it (`MissingExtensionSchema`, naming
      the prefix, the local name, and the namespace; once per property, found by
      `PdfAMetadata.FindUndeclaredProperties`; the individual properties and value types of the predefined schemas are
      not checked); and, when it `RequiresInfoXmpEquivalence` (PDF/A-1 only), every information entry that is present,
      an empty string included, whose XMP property is different or absent (`InformationMismatch`; an empty entry agrees
      only with an XMP property that is present and empty, which the checker finds in the packet because the typed
      reader gives null for both an absent and an empty property), with the author compared to the one creator (an
      author whose XMP metadata lists more than one `dc:creator` is its own mismatch, as in veraPDF rule 6.7.3-3), and
      the dates compared as instants to the second.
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
      streams with the `LZWDecode` or `Crypt` filter (`ForbiddenFilter`), the count of streams with the `BrotliDecode`
      filter, which no part of PDF/A allows (a `ForbiddenFilter` issue of its own, for every level, so that the message
      above is unchanged; the scan walks the objects reachable from the catalog, so a Brotli object stream or
      cross-reference stream, which is not reachable, is not counted), and the count of streams with `/F`,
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
   7. The device colors (`PdfADeviceColors`, below; `DeviceColorSpace`): `DeviceRGB` or `DeviceCMYK` that the content
      uses although the output intent does not allow it.
   8. The embedded files, from `PdfDocument.EmbeddedFiles` (`CheckEmbeddedFiles`), unless the profile forbids them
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

**PdfADeviceColors.Run()**: the rule is ISO 19005-1, 6.2.3.3 and ISO 19005-2 to 19005-4, 6.2.4.3 (veraPDF 6.2.3.3-1 and
-2, 6.2.4.3-2 and -3): `DeviceRGB` or `DeviceCMYK` may be used only when the output intent has an RGB or CMYK color
space (bytes 16 to 19 of the ICC header of the first `GTS_PDFA1` intent with a readable profile) or a
device-independent `DefaultRGB` or `DefaultCMYK` color space is in the resources of the content that uses it. The scan
decides *use* and not presence: veraPDF fails a file that uses a space and passes one that only holds an unused
resource (a color space, shading, image, pattern, or form that nothing uses), and so does the scan.

- *No usable intent.* When the catalog has no readable `GTS_PDFA1` profile (the signature must be `RGB `, `CMYK`, or
  `GRAY`), the scan adds nothing for PDF/A-1 to PDF/A-3: `MissingOutputIntent` or `InvalidOutputIntent` fails the
  document already, and a device color issue for every space would be noise. PDF/A-4 decides per page, because a page
  can have an output intent of its own (see *PDF/A-4* below): `Run` goes on when the catalog has none, and `ScanPage`
  skips a page that has neither an intent of its own nor the document's, which the catalog check already failed. veraPDF
  is stricter for such a page (it fails 6.2.4.3 tests 2 and 3 for any device color, verified with probes); the checker
  leaves that to the output intent issue, which stays. `DeviceGray` is not examined, because veraPDF only asks that some
  intent exists (rule 6.2.4.3-4).
- *Driven by the lean scan reader.* The scan does not interpret content. It decodes each content stream within the
  shared budget and reads its operators with `PdfContentParser.TryReadScan`, the internal scan mode of the parser, which
  builds no operands, operations, glyphs, or graphics state, and returns for each operator only what the scan needs: the
  operators `rg RG` and `k K` (when their last three or four operands are numbers, as the interpreter requires), `cs CS`
  (a name operand), `scn SCN` (numbers and a final name: the pattern; `sc` and `SC` never select a pattern), `sh`, `Do`,
  inline images (with the parameter names expanded), `Tf`, `q`, `Q`, and the text showing operators, with the name
  operand where one is used. A color space operator names a device space directly only with the four names `DeviceGray`,
  `DeviceRGB`, `DeviceCMYK`, and `Pattern` (ISO 32000-1, 8.6.3); any other name, `RGB`, `CMYK`, and `G` included, is a
  resource of `/ColorSpace`, and a name without a resource is no use of a device space (the abbreviations are inline
  image names, and veraPDF 1.30.4 reads the operators the same way, verified with probes). The color space reader
  (`Collect`) honors the abbreviations wherever it reads a space (inline images, image and shading dictionaries, the
  base of an indexed space), which is stricter than veraPDF in those places and fails closed. A color space object is
  followed through the base of an `Indexed` space and the alternate of a `Separation` or `DeviceN` space and through
  names that the resources define, to a depth of 8, with a set of the arrays being read; the alternate of an `ICCBased`
  space and the base of an uncolored pattern's `[/Pattern base]` space are not examined, as veraPDF does not. The `/CS`
  of the transparency group of a page or of a stream that starts counts as a use (a `/Group` of subtype
  `/Transparency`). The only graphics state followed is the current font, and only when it is a Type 3 font: `Tf`
  selects it (by the `/Font` resource named by its first operand, whatever follows; any other first operand, or none,
  clears the font; and the font's `/Subtype`), `q` saves and `Q` restores it (a stack of 256 levels as in the
  interpreter; deeper saves are counted and matched by restores), and a form that is drawn inherits it. Text shown with
  a Type 3 font queues every glyph procedure of the font once (any `Tj`, `TJ`, `'`, or `"`, whatever its operands, an
  empty string or array and a missing operand included, as veraPDF examines the glyph procedures for any text showing
  operator). The scan keeps nothing of the content, so its cost is that of decoding and tokenizing it (the parity tests
  compare it with the interpreter-based scan it replaced, except for the operands of the text operators and `Tf`, which
  the explicit Type 3 tests pin to veraPDF).
- *The queue.* What needs content scanned is queued and scanned after the content that reached it, until the queue is
  empty (iteratively: nothing is nested, so no depth limit applies and a chain of any length is followed, with at most
  100,000 streams waiting): a form that `Do` draws (with its own `/Resources`, else the resources of the content that
  draws it for names, and the Type 3 font that is current), the cell of a tiling pattern that `scn` selects (set, not
  painted: veraPDF reports it at the selection; a cell that selects another pattern queues that one; the color operators
  of the cell of an uncolored pattern, `/PaintType 2`, are ignored, except the flat colors), every glyph procedure of a
  Type 3 font that showed text (not only the shown glyphs, as in veraPDF; the `/Resources` of the font serve a procedure
  that has none), and the appearance streams of the annotations of the page (`/N`, `/R`, and `/D`, also each state of a
  dictionary; the annotation flags and `/AS` are not looked at, as in veraPDF). A shading pattern (`/PatternType 2`)
  counts its shading's color space where the color is selected. A stream is scanned once for a key of the stream, the
  resources it takes names from, the Type 3 font it inherits, whether content draws it, and (PDF/A-4) the output intent
  and blending space of the page, so a form that a page draws a hundred thousand times, or that many pages share, is
  scanned once. The result does not depend on what the key leaves out, because the content decides the uses and the key
  holds everything else that decides them (the output intent and the default color spaces).
- *Default color spaces.* `DefaultRGB` and `DefaultCMYK` count only when they are an `ICCBased`, `CalRGB`, `CalGray`, or
  `Lab` color space, and only in the `/Resources` of the content that uses the color: the resources of the page for the
  page, and the stream's own `/Resources` for a form, cell, or appearance stream. A form without `/Resources` has none:
  it does not take those of the page, which is how veraPDF reads them (verified with probes). `DeviceN`, `Separation`,
  and a device space as a default do not count. The component count is not verified: like veraPDF 1.30.4, which
  accepted all sixteen mismatches that were probed (an ICC-based default with another `/N`, with a header of another
  color space, or without `/N`, `CalGray`, `CalRGB`, and `Lab` for either default), the scan lets any default of the
  four families allow the device space. ISO 32000-1, 8.6.5.6 requires a default to have the component count of the
  device space it replaces, so the author has to make sure of it; the checker agrees with veraPDF by default (FileAssert
  relies on that), and a strict variant would be a documented deviation.
- *PDF/A-4 (`PdfAProfile.DeviceColorsUsePageContext`).* The output intent of the page (`/OutputIntents` of the page
  dictionary) replaces the one of the document (and applies when the catalog has none: `Run` does not return early for
  this profile, and a page without an effective intent is skipped), and the blending space of the page (the `/CS` of its
  `/Group`, an `ICCBased` space with 3 or 4 components or a `CalRGB` space) allows the device space of its kind. The
  blending space of a form and a device space as blending space do not count (veraPDF 6.2.4.3 tests 2 and 3 for PDF/A-4,
  verified with probes). The one definition of the intent that applies is `GetIntent()` (the page's, else the
  document's), shared by the allowance check and by the message. PDF/A-1 to PDF/A-3 look at the output intent of the
  document only.
- *Result.* One `DeviceColorSpace` issue per device space and document (RGB first): "The document uses DeviceCMYK (a
  shading in the page content (page 1), ...), but its output intent has an RGB color space; PDF/A-3 allows DeviceCMYK
  only with a CMYK output intent or a DefaultCMYK color space in the resources of the content (ISO 19005-3, 6.2.4.3)."
  The first four places are listed (what is used, in which content, on which page) and the others counted. The color
  space the message names is the one of the output intent that applied to the reported places (`Finding.Intents`, set
  when a place is not allowed): for PDF/A-4 the intent of the page, else the document's, and when the pages differ the
  message lists them ("the output intents that apply (of the document and of its pages) have RGB and gray color
  spaces"), so that it never names a color space that no reported place used.
- *Soft-mask groups.* ISO 19005 applies the rule to all content, but veraPDF 1.30 does not look into the group of a
  soft mask: it reports neither DeviceCMYK in the content of the group nor in its `/CS`. The scan does not look into
  it either, because the checker must agree with veraPDF by default (FileAssert relies on that agreement), and there is
  no switch. A strict reading of ISO 19005 would flag a device color in a soft-mask group, so this is a documented
  limit of the check.
- *Failure behavior.* A page or stream that cannot be read is skipped (`PdfException` caught), and a looping pattern or
  form is scanned once. The limits are never a silent pass. The scan charges the shared `PdfInterpreterBudget` (20
  million operations, 32 million parsed value units, 256 MiB of decoded content by default; the other counters are not
  used): the decoded bytes of each stream (a `DecodeBudget` over the budget), the value units the parser reads, and one
  operation for each operator. There are no limits of a single run, and no limit of nesting. One budget is held in the
  `AttachmentBudget` of a call of `Check` and passed to the scan of the document and of every attachment that is
  examined, so that a call cannot use more than one budget however many attachments it examines. The scan treats as
  incomplete a spent operation budget (`MaxOperations`), spent content bytes (`MaxContentBytes`) or parsed values
  (`MaxContentValues`), a `PdfException` with another `limit.*` code or a refusal of the stack, and a full queue (more
  than 100,000 content streams waiting): when any of them happens the scan stops what it cannot continue (a spent
  operation budget ends all scanning) and adds one more `DeviceColorSpace` issue ("The device colors of the document
  could not be checked completely, because a limit was reached (...; page N); ... so the document is not reported as
  clean"), also when it found a device color, because content that was not scanned may use more. Damage that the parser
  tolerates (an operand that does not match, a missing resource, a stray delimiter) is not a limit and adds no issue.
  The scan never throws, except `ObjectDisposedException` for a document that was disposed. One difference to the scan
  it replaced is documented in the tests: a form that draws itself while a Type 3 font is current that it did not start
  with is scanned once more with that font, where the interpreter stopped at the recursion.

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
object that cannot be loaded, a profile that cannot be decoded (it gives no color space to the device color scan),
content that cannot be read or interpreted (skipped by the device color scan), and an attachment that cannot be read or
opened are reported or skipped, never thrown. An attachment that is not examined because a budget is used up, and a list
of embedded files that is cut short or lacks a file that could not be listed, are reported, never passed. A claim of a
part that is not checked is reported as `UnsupportedConformance`, and a document without a claim as
`MissingIdentification`, so no case that leaves the level unresolved returns an empty list. The checker does not change
the document, except that reading `EmbeddedFiles` first writes the pending files of the embedded file builder into the
name tree, as every reader of them does. It is stateless and thread-safe for a document that is safe on the calling
thread. A document that was built in memory should be saved and reopened before it is checked, because saving writes the
identifier and synchronizes the metadata.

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
| Device colors (6.2.3.3, 6.2.4.3) | 6.2.3.3, document intent | 6.2.4.3, document intent | The same |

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
| Device colors (6.2.4.3) | Page intent replaces the document's; the page's ICC or calibrated blending space counts |
| Annotation types | ISO 32000-1 list and Projection; 4e adds 3D and RichMedia; 4f adds FileAttachment |

Not checked in any part: color space rules other than the device color rule (default color spaces are read only to
exempt it, `DeviceGray`, the validity of the ICC profiles of `ICCBased` spaces), image details,
halftones, rendering intents, content stream operators, fonts beyond "embedded, with a Unicode map for levels A and U"
(for PDF/A-1 also the `/CIDSet` that each subset CID font needs, 6.3.5-3, which PdfKit does not write and the checker
does not look for; for PDF/A-4 also the `.notdef` glyph, 6.2.10.9-1), implementation limits, stream, cross-reference,
and end-of-line syntax, annotation flags and appearances, the actions of widget annotations (6.4.1-1, all parts but
PDF/A-1), form fields, the syntax of the XMP packet, digital signatures, optional content configuration details (the
names and the order of PDF/A-4, 6.10), `Requirements`, `AlternatePresentations`, and `PresSteps` entries (PDF/A-4,
6.11 and 6.12), the structure of 3D and rich media content, the validity of page-level output intents (PDF/A-4; the
device color rule reads their color space), and the complete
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
- **Content subsystem** — `PdfContentParser` (the internal scan mode, `TryReadScan`, which reads the operators of a
  content stream without building them) and `PdfContentOperation` (the expansion of the parameters of an inline image).
- **Interpretation subsystem** — `PdfInterpreterBudget` only, the limits shared by the scan of a document and of its
  attachments (the same layer, an accepted dependency cycle of the internal layering). The interpreter itself is not
  used.
- **Objects subsystem** — the object model walked by the scan.
